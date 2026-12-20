using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 점프스케어 완화 모드가 켜져 있으면 SCP-173 이미지를 무섭지 않은 그림으로 바꿈.
    /// (메인 메뉴의 "점프스케어 완화" 버튼으로 설정, 저장됨)
    /// </summary>
    public class StatueSkin : MonoBehaviour
    {
        public Renderer target;
        public Material softMaterial;
        [Tooltip("완화 이미지일 때 판의 가로 크기 (m)")]
        public float softWidth = 0.97f;
        [Tooltip("완화 모드에서는 끌리는 소리도 끔")]
        public AudioSource scrapeSound;

        void Start()
        {
            if (!GameSettings.ReducedScare || target == null || softMaterial == null) return;
            target.sharedMaterial = softMaterial;
            var s = target.transform.localScale;
            target.transform.localScale = new Vector3(softWidth, s.y, s.z);
            if (scrapeSound == null)
            {
                var ctrl = GetComponent<SCP173Controller>();
                if (ctrl != null) scrapeSound = ctrl.scrapeSound;
            }
            if (scrapeSound) scrapeSound.mute = true;
        }
    }
}
