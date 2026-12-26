using UnityEngine;
using UnityEngine.SceneManagement;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 씬(Mobile)이 열리면 MobileLocalization 과 MobileApp 을 만듭니다. 씬에는 아무것도 두지 않습니다.
    /// </summary>
    /// <remarks>
    /// 모바일 빌드에는 Mobile 씬 하나만 들어갑니다(Tools > Desktop Schedule > 모바일). 에디터에서 Mobile 씬을 열고 플레이하면 같은 화면을 확인할 수 있고,
    /// 데스크톱 씬(Main)에서는 아무것도 하지 않습니다.
    /// </remarks>
    public static class MobileBoot
    {
        #region Constants

        public const string SceneName = "Mobile";

        #endregion

        #region Private Helpers

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (SceneManager.GetActiveScene().name != SceneName || Object.FindAnyObjectByType<MobileApp>() != null)
            {
                return;
            }

            GameObject go = new GameObject("MobileApp");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<MobileLocalization>();
            go.AddComponent<MobileApp>();
        }

        #endregion
    }
}
