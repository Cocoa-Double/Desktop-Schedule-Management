#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Text;
using DesktopSchedule.Core.Platform;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Unity 플레이어 창을 테두리 없는 투명·최상위 창으로 바꾼다.
    /// </summary>
    /// <remarks>
    /// DwmExtendFrameIntoClientArea로 창 전체를 DWM 프레임으로 확장하면 카메라가 그린 알파가 그대로 투명도가 된다.
    /// 클릭 통과는 WS_EX_LAYERED + WS_EX_TRANSPARENT 조합으로 켜고 끈다. LAYERED만 켜고 속성을 지정하지 않으면 창이 안 보이므로 LWA_ALPHA 255로 고정한다.
    /// 전제: Player Settings에서 DXGI flip model swapchain 끄기, HDR 끄기, 카메라 배경 알파 0.
    /// </remarks>
    public sealed class WindowsDesktopOverlay : IDesktopOverlay
    {
        #region Constants

        private const string UnityWindowClassName = "UnityWndClass";

        #endregion

        #region Fields

        private IntPtr _hWnd;

        private bool _isClickThrough;

        #endregion

        #region Properties

        public bool IsSupported
        {
            get { return true; }
        }

        //== 창 핸들을 찾지 못했으면 IntPtr.Zero
        public IntPtr WindowHandle
        {
            get { return _hWnd; }
        }

        #endregion

        #region Public API

        public void Apply()
        {
            if (EnsureWindow() == false)
            {
                return;
            }

            //== 테두리·캡션 제거
            NativeMethods.SetWindowLongPtr(_hWnd, NativeMethods.GWL_STYLE, new IntPtr(NativeMethods.WS_POPUP | NativeMethods.WS_VISIBLE));

            //== 클릭 통과 토글을 위해 LAYERED를 켠다. 작업 표시줄 숨김(WS_EX_TOOLWINDOW)은 종료 수단(캐릭터 우클릭 메뉴)이 생긴 뒤에 적용한다
            SetExStyle(GetExStyle() | NativeMethods.WS_EX_LAYERED);
            NativeMethods.SetLayeredWindowAttributes(_hWnd, 0, 255, NativeMethods.LWA_ALPHA);

            //== 창 전체를 DWM 프레임으로 확장해 알파 투명화
            NativeMethods.Margins margins = new NativeMethods.Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            NativeMethods.DwmExtendFrameIntoClientArea(_hWnd, ref margins);

            //== 주 모니터 전체 크기로 배치
            int width = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSCREEN);
            int height = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSCREEN);
            NativeMethods.SetWindowPos(_hWnd, NativeMethods.HWND_TOPMOST, 0, 0, width, height, NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);
        }

        public void SetTopMost(bool isTopMost)
        {
            if (EnsureWindow() == false)
            {
                return;
            }

            IntPtr insertAfter = isTopMost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST;
            NativeMethods.SetWindowPos(_hWnd, insertAfter, 0, 0, 0, 0, NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        public void SetClickThrough(bool isClickThrough)
        {
            if (EnsureWindow() == false || _isClickThrough == isClickThrough)
            {
                return;
            }

            long exStyle = GetExStyle();
            if (isClickThrough)
            {
                exStyle |= NativeMethods.WS_EX_TRANSPARENT;
            }
            else
            {
                exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
            }

            SetExStyle(exStyle);
            _isClickThrough = isClickThrough;
        }

        #endregion

        #region Private Helpers

        private long GetExStyle()
        {
            return NativeMethods.GetWindowLongPtr(_hWnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        }

        private void SetExStyle(long exStyle)
        {
            NativeMethods.SetWindowLongPtr(_hWnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
        }

        private bool EnsureWindow()
        {
            if (_hWnd == IntPtr.Zero)
            {
                _hWnd = FindUnityWindow();
            }

            return _hWnd != IntPtr.Zero;
        }

        //== 현재 프로세스가 소유한 UnityWndClass 창을 찾는다 (GetActiveWindow는 포커스가 없으면 실패하므로 쓰지 않음)
        private static IntPtr FindUnityWindow()
        {
            uint processId = (uint)Process.GetCurrentProcess().Id;
            IntPtr found = IntPtr.Zero;
            StringBuilder className = new StringBuilder(64);

            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                NativeMethods.GetWindowThreadProcessId(hWnd, out uint windowProcessId);
                if (windowProcessId != processId)
                {
                    return true;
                }

                className.Length = 0;
                NativeMethods.GetClassName(hWnd, className, className.Capacity);
                if (className.ToString() != UnityWindowClassName)
                {
                    return true;
                }

                found = hWnd;
                return false;
            }, IntPtr.Zero);

            return found;
        }

        #endregion
    }
}
#endif
