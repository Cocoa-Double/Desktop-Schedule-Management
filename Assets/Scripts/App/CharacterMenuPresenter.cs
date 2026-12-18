using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.UI;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 캐릭터를 우클릭하면 메뉴를 엽니다. 메뉴에는 시트의 모든 애니메이션, 구글 캘린더에 올리기, 종료가 있고, 애니메이션을 고르면 캐릭터가 재생합니다.
    /// </summary>
    /// <remarks>
    /// Character 와 UI 는 서로 모르므로 App 이 둘을 잇습니다. 메뉴 항목을 늘릴 때는 BuildItems 에 추가합니다.
    /// 메뉴가 열린 동안 창이 클릭을 받게 하려면 ContextMenuView 와 같은 오브젝트에 ContextMenuHitTester 를 붙입니다.
    /// 종료는 트레이 메뉴(DesktopWindow 내장 항목)에도 있습니다.
    /// AppBootstrap 을 연결하면 '구글 캘린더에 올리기'가 생기고, 연동 중에는 눌리지 않는 '구글 연동 중…'으로 바뀝니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterMenuPresenter : MonoBehaviour
    {
        #region Constants

        private const string EmptyLabel = "(애니메이션 없음)";
        private const string QuitLabel = "종료";
        private const string GooglePushLabel = "구글 캘린더에 올리기";
        private const string GooglePushingLabel = "구글 연동 중…";

        #endregion

        #region Fields

        [SerializeField]
        private CharacterAnimator _character;

        [SerializeField]
        private CharacterPointer _pointer;

        [SerializeField]
        private ContextMenuView _menuView;

        [Tooltip("구글 연동 메뉴를 보일 때 연결합니다. 비우면 메뉴에 나오지 않습니다.")]
        [SerializeField]
        private AppBootstrap _app;

        private readonly List<ContextMenuItem> _items = new List<ContextMenuItem>();
        private readonly List<string> _clipNames = new List<string>();

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_character == null || _pointer == null || _menuView == null)
            {
                Log.Warning("[CharacterMenu] 캐릭터, 포인터, 메뉴 뷰 중 연결되지 않은 것이 있어 우클릭 메뉴를 끈다.");
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked += OnCharacterRightClicked;
            }
        }

        private void OnDisable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked -= OnCharacterRightClicked;
            }
        }

        #endregion

        #region Private Helpers

        private void OnCharacterRightClicked(Vector2 screenPosition)
        {
            //== 끄는 중에는 열지 않는다. 끌기가 끝나면 놓는 자리에서 메뉴가 갑자기 뜨는 것을 막는다
            DesktopWindow window = DesktopWindow.Current;
            if (window != null && window.IsDragging)
            {
                return;
            }

            BuildItems();
            _menuView.Open(_items, screenPosition);
        }

        //== 메뉴를 열 때마다 새로 만든다. 재생 중 표시와 시트 변경이 바로 반영된다
        private void BuildItems()
        {
            _items.Clear();

            _character.GetClipNames(_clipNames);
            string currentClip = _character.CurrentClipName;
            for (int i = 0; i < _clipNames.Count; i++)
            {
                string clipName = _clipNames[i];
                _items.Add(new ContextMenuItem(clipName, () => _character.PlayClip(clipName), clipName == currentClip));
            }

            if (_clipNames.Count == 0)
            {
                _items.Add(new ContextMenuItem(EmptyLabel, null));
            }

            if (_app != null)
            {
                _items.Add(ContextMenuItem.CreateSeparator());
                _items.Add(_app.IsGooglePushing
                    ? new ContextMenuItem(GooglePushingLabel, null)
                    : new ContextMenuItem(GooglePushLabel, _app.PushToGoogle));
            }

            _items.Add(ContextMenuItem.CreateSeparator());
            _items.Add(new ContextMenuItem(QuitLabel, QuitApplication));
        }

        //== DesktopWindow 가 있으면 설정·위치를 저장하고 끈다(에디터에서는 플레이 모드를 끝냄)
        private static void QuitApplication()
        {
            Log.Info("[CharacterMenu] 우클릭 메뉴에서 종료.");
            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.Quit();
                return;
            }

            Application.Quit();
        }

        #endregion
    }
}
