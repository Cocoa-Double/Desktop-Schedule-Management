using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>창 신호 종류.</summary>
    public enum WindowSignalType
    {
        //== 작업 표시줄 단추가 깜빡이기 시작함(HSHELL_FLASH)
        Flash = 0,

        //== 최상위 창이 새로 보임(EVENT_OBJECT_SHOW)
        Show = 1,

        //== 창이 앞으로 옴(EVENT_SYSTEM_FOREGROUND)
        Foreground = 2
    }

    /// <summary>다른 앱 창에서 온 신호 하나. 프로세스 이름·클래스·크기만 담고 창 제목·내용은 읽지 않습니다.</summary>
    public readonly struct WindowSignal
    {
        public WindowSignal(WindowSignalType type, string processName, string className, int width, int height, bool isTopmost, bool isToolWindow, bool hasOwner)
        {
            Type = type;
            ProcessName = processName;
            ClassName = className;
            Width = width;
            Height = height;
            IsTopmost = isTopmost;
            IsToolWindow = isToolWindow;
            HasOwner = hasOwner;
        }

        public WindowSignalType Type { get; }

        public string ProcessName { get; }

        public string ClassName { get; }

        public int Width { get; }

        public int Height { get; }

        public bool IsTopmost { get; }

        public bool IsToolWindow { get; }

        public bool HasOwner { get; }

        /// <summary>메신저 자체 알림 창처럼 보이는지: 항상 위 도구 창(작업 표시줄에 안 보임), 주인 창 없음.</summary>
        public bool IsToolPopup
        {
            get { return IsTopmost && IsToolWindow && HasOwner == false; }
        }
    }

    /// <summary>
    /// Windows 알림을 쓰지 않는 메신저(카카오톡 등)의 새 메시지를 알아채려고, 다른 앱 창의 신호(작업 표시줄 깜빡임, 새 팝업 창, 앞으로 옴)를 받습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 보이지 않는 창 하나를 만들어 셸 훅(RegisterShellHookWindow)으로 깜빡임을 받고, SetWinEventHook(WINEVENT_OUTOFCONTEXT)으로 창 보임·앞으로 옴을 받습니다.
    /// 둘 다 메인 스레드의 메시지 처리 중에 불리고(Unity 가 메시지를 돌림), 받은 신호는 Drain 으로 넘깁니다. 어느 신호를 메신저로 볼지는 Core 의 MessengerSignalRules 가 정합니다.
    /// </para>
    /// <para>
    /// 받은 신호는 그때 쓰고 버립니다. 어떤 앱이 앞에 있었는지 기록하거나 저장하지 않습니다(사용 기록을 남기지 않는 원칙, docs/ARCHITECTURE.md §0).
    /// 예외는 사용자가 누른 진단 기록(StartCapture)뿐이며, 그때도 규칙에 나오는 메신저 프로세스의 창 클래스·크기·신호 종류만 파일에 적습니다.
    /// </para>
    /// <para>
    /// 에디터에서는 동작하지 않습니다(도메인을 다시 읽을 때 훅 콜백이 사라져 에디터가 멈출 수 있음). Windows 빌드에서만 켜집니다.
    /// 메신저가 업데이트되어 안 잡히면 docs/MESSENGER_SIGNALS.md 를 따라 진단 기록으로 확인하고 규칙을 고칩니다.
    /// </para>
    /// </remarks>
    public sealed class WindowSignalWatcher : IDisposable
    {
        #region Fields

        private readonly List<WindowSignal> _signals = new List<WindowSignal>();
        private readonly Dictionary<uint, string> _processNames = new Dictionary<uint, string>();
        private readonly StringBuilder _classBuffer = new StringBuilder(256);
        private Func<string, bool> _captureFilter;
        private List<string> _capture;
        private DateTime _captureEndAt;
        private string _capturePath;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static WindowSignalWatcher _active;
        private static readonly WndProc WndProcDelegate = OnWindowMessage;
        private static readonly WinEventProc WinEventDelegate = OnWinEvent;
        private IntPtr _window;
        private IntPtr _showHook;
        private IntPtr _foregroundHook;
        private uint _shellMessage;
        private const string WindowClassName = "NekoScheduleSignalWindow";
#endif

        #endregion

        #region Properties

        /// <summary>신호를 받고 있는지(Windows 빌드에서 훅을 걸었는지).</summary>
        public bool IsAvailable { get; private set; }

        /// <summary>진단 기록 중인지.</summary>
        public bool IsCapturing
        {
            get { return _capture != null; }
        }

        #endregion

        #region Initialization

        public WindowSignalWatcher()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_active != null)
            {
                return;
            }

            try
            {
                Start();
            }
            catch (Exception)
            {
                Stop();
            }
#endif
        }

        #endregion

        #region Public API

        /// <summary>그동안 받은 신호를 results 에 옮기고 개수를 돌려줍니다.</summary>
        public int Drain(List<WindowSignal> results)
        {
            int count = _signals.Count;
            results.AddRange(_signals);
            _signals.Clear();
            FinishCaptureIfDue();
            return count;
        }

        /// <summary>
        /// 진단 기록을 시작합니다. seconds 동안 filter 가 true 인 프로세스(메신저)의 신호를 모아 path 에 적습니다. 이미 기록 중이면 false.
        /// </summary>
        public bool StartCapture(int seconds, string path, Func<string, bool> filter)
        {
            if (IsAvailable == false || _capture != null)
            {
                return false;
            }

            _capture = new List<string> { "# Neko Schedule 메신저 창 신호 기록 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "# 시각\t신호\t프로세스\t클래스\t크기\t항상위\t도구창\t주인창" };
            _captureEndAt = DateTime.Now.AddSeconds(seconds);
            _capturePath = path;
            _captureFilter = filter;
            return true;
        }

        public void Dispose()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Stop();
#endif
        }

        #endregion

        #region Private Helpers

        private void Add(WindowSignal signal)
        {
            _signals.Add(signal);
            if (_capture != null && _captureFilter != null && _captureFilter(signal.ProcessName))
            {
                _capture.Add($"{DateTime.Now:HH:mm:ss.fff}\t{signal.Type}\t{signal.ProcessName}\t{signal.ClassName}\t{signal.Width}x{signal.Height}\t{signal.IsTopmost}\t{signal.IsToolWindow}\t{signal.HasOwner}");
            }
        }

        private void FinishCaptureIfDue()
        {
            if (_capture == null || DateTime.Now < _captureEndAt)
            {
                return;
            }

            try
            {
                File.WriteAllLines(_capturePath, _capture, new UTF8Encoding(false));
            }
            catch (Exception)
            {
                //== 기록은 진단용이라 실패해도 앱 동작에는 영향 없음
            }

            _capture = null;
            _captureFilter = null;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private void Start()
        {
            IntPtr instance = GetModuleHandle(null);
            WNDCLASSEX windowClass = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX)),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WndProcDelegate),
                hInstance = instance,
                lpszClassName = WindowClassName
            };

            RegisterClassEx(ref windowClass);
            _window = CreateWindowEx(0, WindowClassName, string.Empty, WsPopup, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (_window == IntPtr.Zero)
            {
                return;
            }

            _active = this;
            _shellMessage = RegisterWindowMessage("SHELLHOOK");
            bool isShellHooked = RegisterShellHookWindow(_window);
            _showHook = SetWinEventHook(EventObjectShow, EventObjectShow, IntPtr.Zero, WinEventDelegate, 0, 0, WinEventOutOfContext | WinEventSkipOwnProcess);
            _foregroundHook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, WinEventDelegate, 0, 0, WinEventOutOfContext | WinEventSkipOwnProcess);
            IsAvailable = isShellHooked || _showHook != IntPtr.Zero;
        }

        private void Stop()
        {
            if (_showHook != IntPtr.Zero)
            {
                UnhookWinEvent(_showHook);
                _showHook = IntPtr.Zero;
            }

            if (_foregroundHook != IntPtr.Zero)
            {
                UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }

            if (_window != IntPtr.Zero)
            {
                DeregisterShellHookWindow(_window);
                DestroyWindow(_window);
                _window = IntPtr.Zero;
                UnregisterClass(WindowClassName, GetModuleHandle(null));
            }

            if (_active == this)
            {
                _active = null;
            }

            IsAvailable = false;
        }

        //== 창 하나의 프로세스 이름·클래스·크기·모양을 읽어 신호로 넘긴다
        private void Report(WindowSignalType type, IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || hwnd == _window)
            {
                return;
            }

            GetWindowThreadProcessId(hwnd, out uint processId);
            string processName = GetProcessName(processId);
            if (string.IsNullOrEmpty(processName))
            {
                return;
            }

            _classBuffer.Length = 0;
            GetClassName(hwnd, _classBuffer, _classBuffer.Capacity);
            GetWindowRect(hwnd, out RECT rect);
            long exStyle = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
            bool hasOwner = GetWindow(hwnd, GwOwner) != IntPtr.Zero;
            Add(new WindowSignal(type, processName, _classBuffer.ToString(), rect.Right - rect.Left, rect.Bottom - rect.Top, (exStyle & WsExTopmost) != 0, (exStyle & WsExToolWindow) != 0, hasOwner));
        }

        private string GetProcessName(uint processId)
        {
            if (_processNames.TryGetValue(processId, out string cached))
            {
                return cached;
            }

            string name = null;
            IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (process != IntPtr.Zero)
            {
                StringBuilder path = new StringBuilder(1024);
                int size = path.Capacity;
                if (QueryFullProcessImageName(process, 0, path, ref size))
                {
                    name = Path.GetFileName(path.ToString());
                }

                CloseHandle(process);
            }

            //== 프로세스 번호는 다시 쓰일 수 있어 너무 오래 들고 있지 않는다
            if (_processNames.Count > 256)
            {
                _processNames.Clear();
            }

            _processNames[processId] = name;
            return name;
        }

        [AOT.MonoPInvokeCallback(typeof(WndProc))]
        private static IntPtr OnWindowMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
        {
            WindowSignalWatcher watcher = _active;
            if (watcher != null && message == watcher._shellMessage && message != 0)
            {
                try
                {
                    if (wParam.ToInt64() == HShellFlash)
                    {
                        watcher.Report(WindowSignalType.Flash, lParam);
                    }
                }
                catch (Exception)
                {
                    //== 다른 앱 창을 읽다 실패해도 무시
                }

                return IntPtr.Zero;
            }

            return DefWindowProc(hwnd, message, wParam, lParam);
        }

        [AOT.MonoPInvokeCallback(typeof(WinEventProc))]
        private static void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int objectId, int childId, uint threadId, uint time)
        {
            WindowSignalWatcher watcher = _active;
            if (watcher == null || objectId != ObjIdWindow || childId != 0 || hwnd == IntPtr.Zero)
            {
                return;
            }

            try
            {
                if (eventType == EventSystemForeground)
                {
                    watcher.Report(WindowSignalType.Foreground, hwnd);
                }
                else if (GetAncestor(hwnd, GaRoot) == hwnd)
                {
                    watcher.Report(WindowSignalType.Show, hwnd);
                }
            }
            catch (Exception)
            {
                //== 다른 앱 창을 읽다 실패해도 무시
            }
        }

        #region Native

        private const uint WsPopup = 0x80000000;
        private const int GwlExStyle = -20;
        private const long WsExTopmost = 0x00000008;
        private const long WsExToolWindow = 0x00000080;
        private const uint GwOwner = 4;
        private const uint GaRoot = 2;
        private const long HShellFlash = 0x8006;
        private const uint EventObjectShow = 0x8002;
        private const uint EventSystemForeground = 0x0003;
        private const uint WinEventOutOfContext = 0x0000;
        private const uint WinEventSkipOwnProcess = 0x0002;
        private const int ObjIdWindow = 0;
        private const uint ProcessQueryLimitedInformation = 0x1000;

        private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int objectId, int childId, uint threadId, uint time);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX windowClass);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool UnregisterClass(string className, IntPtr instance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);

        [DllImport("user32.dll")]
        private static extern bool RegisterShellHookWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool DeregisterShellHookWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc callback, uint processId, uint threadId, uint flags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        #endregion
#endif

        #endregion
    }
}
