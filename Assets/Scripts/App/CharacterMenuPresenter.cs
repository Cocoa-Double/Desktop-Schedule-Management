using System.Collections.Generic;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.UI;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 캐릭터를 우클릭하면 메뉴를 엽니다. 메뉴에는 시트의 모든 애니메이션과 종료가 있고, 애니메이션을 고르면 캐릭터가 재생합니다.
    /// </summary>
    /// <remarks>
    /// Character 와 UI 는 서로 모르므로 App 이 둘을 잇습니다. 메뉴 항목을 늘릴 때는 BuildItems 에 추가합니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterMenuPresenter : MonoBehaviour
    {
        #region Constants

        private const string EmptyLabel = "(애니메이션 없음)";
        private const string QuitLabel = "종료";

        #endregion

        #region Fields

        [SerializeField]
        private CharacterAnimator _character;

        [SerializeField]
        private CharacterPointer _pointer;

        [SerializeField]
        private ContextMenuView _menuView;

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

            _items.Add(ContextMenuItem.CreateSeparator());
            _items.Add(new ContextMenuItem(QuitLabel, QuitApplication));
        }

        //== 에디터에서는 Application.Quit 가 아무것도 하지 않는다
        private static void QuitApplication()
        {
            Log.Info("[CharacterMenu] 우클릭 메뉴에서 종료.");
            Application.Quit();
        }

        #endregion
    }
}
