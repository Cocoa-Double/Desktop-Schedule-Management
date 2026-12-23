using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 마우스 커서 화살표 꼬리에 발바닥 키링을 매달아 따라다니게 합니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 시스템 커서는 그대로 두고, Overlay 창 위에 키링만 그립니다. 커서가 캐릭터나 UI 위에 있을 때(창이 클릭을 받는 상태, DesktopWindow.IsSolid)만 보이고,
    /// 바탕화면이나 다른 프로그램 위로 나가면 HideDelay 만큼 기다렸다가 숨깁니다. 히트 테스트가 경계에서 잠깐 바뀌어도 깜빡이지 않게 하려는 것입니다.
    /// 다시 나타날 때는 정면으로 다시 매답니다. 켜고 끄기는 설정 창 일반 탭(SettingsController)이 IsShown 으로 합니다.
    /// </para>
    /// <para>
    /// 키링은 좌우로 흔들지 않고 화살표 꼬리 바로 아래에 똑바로 매달려 커서와 함께 움직입니다. 원판은 도트가 뭉개지지 않게 기울이지 않고, 사슬은 칸 단위로 찍습니다.
    /// </para>
    /// <para>
    /// 회전: 시트는 PixelLab 8방향 회전(0번 정면, 순서대로 한 바퀴)입니다. 커서를 가로로 움직인 만큼 꼬임(초당 바퀴)이 붙어 빙글 돌고,
    /// 꼬임이 줄면 가까운 정면으로 풀려 돌아옵니다. 왼쪽 버튼을 누르면 한 바퀴 크게 돕니다.
    /// </para>
    /// <para>
    /// 클릭 통과: 키링은 커서 끝(핫스팟)에서 떨어진 화살표 꼬리 아래에만 그려지므로, 커서 아래 픽셀로 판정하는 히트 테스트에 걸리지 않습니다.
    /// 크기: 시스템 커서 크기(배율·포인터 크기 설정 반영)를 32 로 나눈 정수 배로 키웁니다. 정수 배라 도트가 그대로입니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CursorCharm : MonoBehaviour
    {
        #region Constants

        //== 꼬임이 이보다 작으면 정면으로 풀려 돌아간다(초당 바퀴)
        private const float SettleSpin = 0.3f;
        private const float SettleRate = 5f;

        //== 이보다 멀리 한 번에 움직이면(다른 모니터에서 돌아옴 등) 돌리지 않는다(배율 1 기준 픽셀)
        private const float TeleportDistance = 600f;

        //== 캐릭터·UI 밖으로 나간 뒤 이만큼 지나야 숨긴다(초). 경계에서 깜빡이지 않게
        private const float HideDelay = 0.12f;

        #endregion

        #region Fields

        [Tooltip("회전 시트. 가로 한 줄, 0번이 정면. Filter Mode 는 Point, 압축 없음.")]
        [SerializeField]
        private Texture2D _sheet;

        [Tooltip("시트 칸 수.")]
        [Min(1)]
        [SerializeField]
        private int _frameCount = 8;

        [Tooltip("칸 왼쪽 위에서 고리 꼭대기까지(시트 픽셀). build_cursor_charm.py 가 출력한 값.")]
        [SerializeField]
        private Vector2 _ringAnchor = new Vector2(22f, 0f);

        [Tooltip("커서 칸(시스템 커서 크기) 대비 사슬을 거는 자리. 기본은 Windows 기본 화살표의 꼬리 끝.")]
        [SerializeField]
        private Vector2 _attachRatio = new Vector2(0.25f, 0.56f);

        [Tooltip("사슬 칸 수(배율 1 기준).")]
        [Min(1)]
        [SerializeField]
        private int _chainLinks = 7;

        [Tooltip("자동으로 정한 배율에 더할 값. 키링을 더 크게 보고 싶을 때.")]
        [Min(0)]
        [SerializeField]
        private int _sizeBoost;

        [Tooltip("가로로 1 픽셀(배율 1 기준) 움직일 때 붙는 꼬임(초당 바퀴).")]
        [SerializeField]
        private float _spinPerPixel = 0.004f;

        [Tooltip("최대 꼬임(초당 바퀴).")]
        [SerializeField]
        private float _maxSpin = 3f;

        [Tooltip("꼬임이 줄어드는 빠르기(초당 비율).")]
        [SerializeField]
        private float _spinDecay = 1.5f;

        [Tooltip("클릭할 때 붙는 꼬임(초당 바퀴).")]
        [SerializeField]
        private float _clickSpin = 2f;

        [Tooltip("사슬 밝은 칸 색.")]
        [SerializeField]
        private Color _chainLight = new Color32(0xc8, 0xcf, 0xe3, 0xff);

        [Tooltip("사슬 어두운 칸 색.")]
        [SerializeField]
        private Color _chainDark = new Color32(0x6a, 0x7a, 0x9c, 0xff);

        [Tooltip("IMGUI 그리기 순서. 작을수록 위에 그린다. 모든 창보다 위에 두도록 아주 작게.")]
        [SerializeField]
        private int _guiDepth = -1000;

        private bool _hasState;
        private bool _visible;
        private int _scale = 1;
        private Vector2 _anchor;
        private float _spin;
        private float _phase;
        private float _lastDirection = 1f;
        private bool _wasButtonDown;
        private float _outsideTime;

        #endregion

        #region Properties

        /// <summary>키링을 보일지. 끄면 그리지 않고, 켜면 커서 아래에 다시 매답니다.</summary>
        public bool IsShown
        {
            get { return enabled; }
            set { enabled = value; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_sheet == null)
            {
                Log.Warning("[CursorCharm] 시트가 연결되지 않아 키링을 그리지 않는다.");
                return;
            }

            _sheet.filterMode = FilterMode.Point;
            _sheet.wrapMode = TextureWrapMode.Clamp;
        }

        private void OnDisable()
        {
            _hasState = false;
            _visible = false;
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            _visible = false;
            if (_sheet == null || DesktopSpace.TryGetCursor(out Vector2Int cursor) == false)
            {
                _hasState = false;
                return;
            }

            RectInt client = DesktopSpace.ClientRect;
            if (client.Contains(cursor) == false || IsOverContent() == false)
            {
                _hasState = false;
                return;
            }

            int cursorSize = WindowsPointer.CursorSize;
            _scale = Mathf.Max(1, Mathf.FloorToInt(cursorSize / (float)WindowsPointer.DefaultCursorSize + 0.25f)) + _sizeBoost;

            //== IMGUI 좌표(창 왼쪽 위 원점, y 아래로)로 바꾼다. 데스크톱 좌표와 방향이 같아 원점만 뺀다
            Vector2 anchor = new Vector2(cursor.x - client.x + Mathf.Round(_attachRatio.x * cursorSize), cursor.y - client.y + Mathf.Round(_attachRatio.y * cursorSize));
            if (_hasState == false || (anchor - _anchor).magnitude > TeleportDistance * _scale)
            {
                Hang(anchor);
            }

            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdateSpin(anchor, deltaTime);
            UpdateClick();
            _anchor = anchor;
            _visible = true;
        }

        private void OnGUI()
        {
            if (_visible == false || Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUI.depth = _guiDepth;
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            GUI.matrix = Matrix4x4.identity;

            //== 사슬은 꼬리에서 똑바로 아래로, 고리 꼭대기는 사슬 바로 아래 칸.
            //== 고리 가운데(칸 경계)가 짝수 폭이라 1칸 사슬은 가운데 바로 왼쪽 칸에 오도록 한 칸 오른쪽을 고리 가운데로 둔다
            Vector2 ring = _anchor + new Vector2(_scale, _chainLinks * _scale);
            DrawChain(_anchor);
            DrawCharm(ring);

            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        #endregion

        #region Private Helpers

        //== 커서가 캐릭터나 UI 위에 있는지. 창이 클릭을 받는 상태로 본다. 나간 직후에는 잠깐 더 보인 것으로 친다
        private bool IsOverContent()
        {
            DesktopWindow window = DesktopWindow.Current;
            if (window == null || window.IsSolid)
            {
                _outsideTime = 0f;
                return true;
            }

            _outsideTime += Time.unscaledDeltaTime;
            return _hasState && _outsideTime < HideDelay;
        }

        //== 커서 바로 아래에 정면으로 다시 매단다
        private void Hang(Vector2 anchor)
        {
            _anchor = anchor;
            _spin = 0f;
            _phase = 0f;
            _hasState = true;
        }

        private void UpdateSpin(Vector2 anchor, float deltaTime)
        {
            float moved = (anchor.x - _anchor.x) / _scale;
            if (Mathf.Abs(moved) > 0.5f)
            {
                _lastDirection = Mathf.Sign(moved);
            }

            _spin = Mathf.Clamp(_spin + moved * _spinPerPixel, -_maxSpin, _maxSpin);
            _spin *= Mathf.Exp(-_spinDecay * deltaTime);
            _phase += _spin * deltaTime;

            //== 꼬임이 거의 풀리면 가까운 정면(정수 바퀴)으로 돌아간다
            if (Mathf.Abs(_spin) < SettleSpin)
            {
                float front = Mathf.Round(_phase);
                _phase = Mathf.Lerp(_phase, front, 1f - Mathf.Exp(-SettleRate * deltaTime));
            }

            //== 바퀴 수가 커지면 소수 정밀도가 떨어지므로 정수 부분을 덜어 낸다
            if (Mathf.Abs(_phase) > 1000f)
            {
                _phase -= Mathf.Round(_phase);
            }
        }

        private void UpdateClick()
        {
            bool down = WindowsPointer.IsLeftButtonDown;
            if (down && _wasButtonDown == false)
            {
                _spin = Mathf.Clamp(_spin + _clickSpin * _lastDirection, -_maxSpin, _maxSpin);
            }

            _wasButtonDown = down;
        }

        //== 화살표 꼬리에서 고리 꼭대기 바로 위까지 칸 단위로 찍는다. 밝은 칸·어두운 칸을 번갈아 고리 사슬처럼 보이게 한다
        private void DrawChain(Vector2 from)
        {
            int s = _scale;
            for (int i = 0; i < _chainLinks; i++)
            {
                GUI.color = i % 2 == 0 ? _chainLight : _chainDark;
                GUI.DrawTexture(new Rect(from.x, from.y + i * s, s, s), Texture2D.whiteTexture);
            }
        }

        private void DrawCharm(Vector2 ring)
        {
            int frame = Mathf.FloorToInt(_phase * _frameCount + 0.5f) % _frameCount;
            if (frame < 0)
            {
                frame += _frameCount;
            }

            float cellWidth = _sheet.width / (float)_frameCount;
            float cellHeight = _sheet.height;
            Rect rect = new Rect(ring.x - _ringAnchor.x * _scale, ring.y - _ringAnchor.y * _scale, cellWidth * _scale, cellHeight * _scale);
            Rect uv = new Rect(frame / (float)_frameCount, 0f, 1f / _frameCount, 1f);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(rect, _sheet, uv);
        }

        #endregion
    }
}
