using UnityEngine;
using UnityEngine.UI;

namespace VREscape
{
    /// <summary>UI 버튼 → 씬 전환 (시작 / 메인메뉴 / 종료)</summary>
    [RequireComponent(typeof(Button))]
    public class MenuButton : MonoBehaviour
    {
        public enum ButtonAction { StartGame, MainMenu, Quit }
        public ButtonAction action;

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(OnClick);
        }

        void OnClick()
        {
            switch (action)
            {
                case ButtonAction.StartGame: SceneLoader.Load(SceneLoader.Game); break;
                case ButtonAction.MainMenu: SceneLoader.Load(SceneLoader.MainMenu); break;
                case ButtonAction.Quit: SceneLoader.Quit(); break;
            }
        }
    }
}
