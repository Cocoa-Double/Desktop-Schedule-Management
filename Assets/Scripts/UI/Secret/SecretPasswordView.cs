using System;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Secret
{
    /// <summary>
    /// 비밀번호를 받는 창. 시작할 때의 잠금 화면과, 설정의 비밀 모드 켜기·끄기·비밀번호 바꾸기에 같이 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 무엇을 물을지(제목, 설명, 칸 1~3개, 단추 글)는 Open 에 넘기는 SecretPasswordRequest 가 정합니다. 글은 이미 바꾼 문장으로 받습니다
    /// (잠금 화면은 현지화가 준비되기 전에 뜨므로 앱이 직접 고른 글을 넘김).
    /// 칸은 ● 로 가려 보이고, Enter 는 확인, Esc 는 취소(취소 단추가 있을 때)입니다. 확인 중(SetBusy)에는 단추를 누를 수 없습니다.
    /// '위험' 단추(예: 데이터 지우고 새로 시작)는 한 번 누르면 확인 글로 바뀌고, 한 번 더 눌러야 실행합니다.
    /// </para>
    /// <para>
    /// 다른 창보다 위에 그립니다. 같은 오브젝트의 ScreenPanelHitTester 가 열린 동안 클릭을 받게 합니다. 닫을 때 칸의 글을 비웁니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SecretPasswordView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const int GuiDepth = -70;
        private const string FieldControlPrefix = "SecretField";

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 너비(UI 크기 1배 기준, 픽셀). 높이는 내용에 맞춥니다.")]
        [SerializeField]
        private float _width = 420f;

        private readonly DeferredActions _deferred = new DeferredActions();
        private SecretPasswordRequest _request;
        private string[] _values = Array.Empty<string>();
        private string _error;
        private string _busyText;
        private bool _isDangerArmed;
        private bool _isFocusRequested;
        private Rect _rect;
        private UiStyles _styles;

        //== 지난 그리기에서 잰 내용 높이. 창 높이가 모자라 아래가 잘리지 않게 한다
        private float _contentHeight;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _request != null; }
        }

        public bool IsBusy
        {
            get { return _busyText != null; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            _deferred.RunOnLayout();
            if (_request == null)
            {
                return;
            }

            GUI.depth = GuiDepth;
            _styles = UiStyles.Get(_fontSize);
            _styles.Begin();

            HandleKeys(Event.current);
            UpdateRect();
            DrawWindow();
        }

        #endregion

        #region Public API

        public void Open(SecretPasswordRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            _deferred.Add(() =>
            {
                _request = request;
                _values = new string[Mathf.Clamp(request.FieldLabels != null ? request.FieldLabels.Length : 1, 1, 3)];
                for (int i = 0; i < _values.Length; i++)
                {
                    _values[i] = string.Empty;
                }

                _error = null;
                _busyText = null;
                _isDangerArmed = false;
                _isFocusRequested = true;
            });
        }

        public void Close()
        {
            _deferred.Add(() =>
            {
                _request = null;
                _values = Array.Empty<string>();
                _error = null;
                _busyText = null;
                GUIUtility.keyboardControl = 0;
            });
        }

        /// <summary>확인 중이면 글을 보이고 단추를 막습니다. null 이면 풉니다.</summary>
        public void SetBusy(string busyText)
        {
            _deferred.Add(() => _busyText = busyText);
        }

        /// <summary>틀렸을 때 등 빨간 글. 칸을 비우고 첫 칸에 초점을 둡니다.</summary>
        public void SetError(string error)
        {
            _deferred.Add(() =>
            {
                _error = error;
                _busyText = null;
                for (int i = 0; i < _values.Length; i++)
                {
                    _values[i] = string.Empty;
                }

                _isFocusRequested = true;
            });
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _request != null && _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        #endregion

        #region Private Helpers

        private void HandleKeys(Event current)
        {
            if (current.type != EventType.KeyDown)
            {
                return;
            }

            if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter)
            {
                current.Use();
                _deferred.Add(Submit);
            }
            else if (current.keyCode == KeyCode.Escape && _request.CancelLabel != null)
            {
                current.Use();
                _deferred.Add(Cancel);
            }
        }

        private void UpdateRect()
        {
            UiStyles s = _styles;
            float width = Mathf.Min(_width * s.Scale, Screen.width);
            float padding = s.Px(20f);
            float textWidth = width - padding * 2f;
            float height = padding * 2f + s.Title.CalcHeight(new GUIContent(_request.Title), textWidth) + s.Px(6f);
            if (string.IsNullOrEmpty(_request.Body) == false)
            {
                height += s.Label.CalcHeight(new GUIContent(_request.Body), textWidth) + s.Px(10f);
            }

            height += _values.Length * (s.SmallLabel.CalcHeight(new GUIContent("A"), textWidth) + s.Px(32f + 6f));
            string message = _busyText ?? _error;
            if (string.IsNullOrEmpty(message) == false)
            {
                height += s.ErrorLabel.CalcHeight(new GUIContent(message), textWidth) + s.Px(4f);
            }

            height += s.Px(10f + 34f);
            if (_request.DangerLabel != null)
            {
                height += s.Px(8f + 28f);
            }

            //== 글꼴·여백 때문에 어림이 모자라면 지난번 실제로 잰 높이를 쓴다
            height = Mathf.Max(height, _contentHeight + padding * 2f);
            height = Mathf.Min(height, Screen.height);
            _rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        }

        private void DrawWindow()
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.Window.Draw(_rect, false, false, false, false);
            }

            float padding = s.Px(20f);
            Rect area = new Rect(_rect.x + padding, _rect.y + padding, _rect.width - padding * 2f, _rect.height - padding * 2f);
            GUILayout.BeginArea(area);
            GUILayout.BeginVertical();

            //== 글은 바깥 여백(좌우 4)을 뺀 너비로 준다. area 너비 그대로 주면 오른쪽으로 여백만큼 넘쳐 가운데 제목이 칸·단추보다 오른쪽으로 밀린다
            float textWidth = area.width - s.Label.margin.horizontal;
            GUILayout.Label(_request.Title, s.Title, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(6f));
            if (string.IsNullOrEmpty(_request.Body) == false)
            {
                GUILayout.Label(_request.Body, s.Label, GUILayout.Width(textWidth));
                GUILayout.Space(s.Px(10f));
            }

            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && IsBusy == false;
            for (int i = 0; i < _values.Length; i++)
            {
                string label = _request.FieldLabels != null && i < _request.FieldLabels.Length ? _request.FieldLabels[i] : string.Empty;
                GUILayout.Label(label, s.SmallLabel);
                GUI.SetNextControlName(FieldControlPrefix + i);
                _values[i] = GUILayout.PasswordField(_values[i] ?? string.Empty, '●', s.TextField, GUILayout.Height(s.Px(32f)));
                GUILayout.Space(s.Px(6f));
            }

            if (_busyText != null)
            {
                GUILayout.Label(_busyText, s.SmallLabel, GUILayout.Width(textWidth));
            }
            else if (_error != null)
            {
                GUILayout.Label(_error, s.ErrorLabel, GUILayout.Width(textWidth));
            }

            GUILayout.Space(s.Px(10f));
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(_request.SubmitLabel, s.Button, GUILayout.Height(s.Px(34f))))
            {
                _deferred.Add(Submit);
            }

            if (_request.CancelLabel != null && UiControls.LayoutButton(_request.CancelLabel, s.SecondaryButton, GUILayout.Height(s.Px(34f))))
            {
                _deferred.Add(Cancel);
            }

            GUILayout.EndHorizontal();

            if (_request.DangerLabel != null)
            {
                GUILayout.Space(s.Px(8f));
                string danger = _isDangerArmed ? _request.DangerConfirmLabel ?? _request.DangerLabel : _request.DangerLabel;
                if (UiControls.LayoutButton(danger, s.SmallButton, GUILayout.Height(s.Px(28f))))
                {
                    _deferred.Add(PressDanger);
                }
            }

            GUI.enabled = wasEnabled;
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                float measured = GUILayoutUtility.GetLastRect().yMax;
                if (Mathf.Abs(measured - _contentHeight) > 0.5f)
                {
                    _contentHeight = measured;
                }
            }

            GUILayout.EndArea();

            if (_isFocusRequested && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(FieldControlPrefix + "0");
                _isFocusRequested = false;
            }
        }

        private void Submit()
        {
            if (_request == null || IsBusy)
            {
                return;
            }

            _error = null;
            _isDangerArmed = false;
            string[] values = (string[])_values.Clone();
            _request.OnSubmit?.Invoke(values);
        }

        private void Cancel()
        {
            if (_request == null || IsBusy)
            {
                return;
            }

            Action onCancel = _request.OnCancel;
            _request = null;
            _values = Array.Empty<string>();
            GUIUtility.keyboardControl = 0;
            onCancel?.Invoke();
        }

        private void PressDanger()
        {
            if (_request == null || IsBusy)
            {
                return;
            }

            if (_isDangerArmed == false)
            {
                _isDangerArmed = true;
                return;
            }

            _isDangerArmed = false;
            _request.OnDanger?.Invoke();
        }

        #endregion
    }

    /// <summary>비밀번호 창에 물을 것.</summary>
    public sealed class SecretPasswordRequest
    {
        public string Title { get; set; }

        public string Body { get; set; }

        /// <summary>칸 이름(1~3개). 예: 지금 비밀번호, 새 비밀번호, 한 번 더.</summary>
        public string[] FieldLabels { get; set; }

        public string SubmitLabel { get; set; }

        /// <summary>null 이면 취소 단추와 Esc 가 없습니다(잠금 화면).</summary>
        public string CancelLabel { get; set; }

        /// <summary>null 이면 위험 단추가 없습니다.</summary>
        public string DangerLabel { get; set; }

        /// <summary>위험 단추를 한 번 누른 뒤 보일 확인 글.</summary>
        public string DangerConfirmLabel { get; set; }

        /// <summary>확인을 누르면 칸의 글들(순서대로).</summary>
        public Action<string[]> OnSubmit { get; set; }

        public Action OnCancel { get; set; }

        public Action OnDanger { get; set; }
    }
}
