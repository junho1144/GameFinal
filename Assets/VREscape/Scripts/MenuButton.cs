using UnityEngine;
using UnityEngine.UI;

namespace VREscape
{
    /// <summary>UI 버튼 → 씬 전환 (시작 / 메인메뉴 / 종료)</summary>
    [RequireComponent(typeof(Button))]
    public class MenuButton : MonoBehaviour
    {
        public enum ButtonAction { StartGame, MainMenu, Quit, ToggleReducedScare }
        public ButtonAction action;
        [Tooltip("토글 버튼의 글자 (상태 표시용)")]
        public Text label;

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(OnClick);
            RefreshLabel();
        }

        void RefreshLabel()
        {
            if (action == ButtonAction.ToggleReducedScare && label != null)
                label.text = GameSettings.ReducedScare ? "점프스케어 완화: 켜짐" : "점프스케어 완화: 꺼짐";
        }

        void OnClick()
        {
            switch (action)
            {
                case ButtonAction.StartGame: SceneLoader.Load(SceneLoader.Game); break;
                case ButtonAction.MainMenu: SceneLoader.Load(SceneLoader.MainMenu); break;
                case ButtonAction.Quit: SceneLoader.Quit(); break;
                case ButtonAction.ToggleReducedScare:
                    GameSettings.ReducedScare = !GameSettings.ReducedScare;
                    RefreshLabel();
                    break;
            }
        }
    }
}
