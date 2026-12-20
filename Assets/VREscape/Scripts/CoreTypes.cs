using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VREscape
{
    /// <summary>총에 맞을 수 있는 오브젝트 (수도관 밸브, 초록 버튼 등)</summary>
    public interface IShootable
    {
        void OnShot(Vector3 hitPoint);
    }

    /// <summary>메인 메뉴에서 바꾸는 설정 (기기에 저장됨)</summary>
    public static class GameSettings
    {
        const string ReducedScareKey = "VREscape_ReducedScare";

        /// <summary>점프스케어 완화 모드: SCP-173을 무섭지 않은 이미지로 표시</summary>
        public static bool ReducedScare
        {
            get => PlayerPrefs.GetInt(ReducedScareKey, 0) == 1;
            set { PlayerPrefs.SetInt(ReducedScareKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }

    /// <summary>씬 이름과 씬 전환을 한 곳에서 관리</summary>
    public static class SceneLoader
    {
        public const string MainMenu = "MainMenu";
        public const string Game = "Game";
        public const string Success = "Success";
        public const string Fail = "Fail";

        public static void Load(string sceneName)
        {
            SceneManager.LoadScene(sceneName);
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    public static class LineUtil
    {
        public static LineRenderer Create(string name, Material mat, float width, bool tiled = false)
        {
            var go = new GameObject(name);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            if (mat != null) lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = tiled ? LineTextureMode.Tile : LineTextureMode.Stretch;
            lr.enabled = false;
            return lr;
        }
    }
}
