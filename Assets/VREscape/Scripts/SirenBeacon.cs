using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 천장의 회전 경광등: 켜지면 붉은 스포트라이트가 방을 계속 돌며 비춤.
    /// (1회전 2.5초 — 빠른 깜빡임이 아닌 느린 회전이라 광과민 주의사항 준수)
    /// </summary>
    public class SirenBeacon : MonoBehaviour
    {
        public Transform rotor;
        public Light[] lights;
        public Renderer beaconRenderer;
        public Color glowColor = new Color(1f, 0.1f, 0.05f);
        [Tooltip("초당 회전 각도")]
        public float degreesPerSecond = 144f;
        public float lightIntensity = 60f;

        bool on;
        Material matInstance;

        void Awake()
        {
            if (beaconRenderer) matInstance = beaconRenderer.material;
            SetOn(false);
        }

        public void SetOn(bool value)
        {
            on = value;
            if (lights != null)
                foreach (var l in lights) if (l) { l.enabled = value; l.intensity = lightIntensity; }
            if (matInstance)
            {
                matInstance.EnableKeyword("_EMISSION");
                matInstance.SetColor("_EmissionColor", value ? glowColor * 2f : glowColor * 0.1f);
            }
        }

        void Update()
        {
            if (!on || rotor == null) return;
            rotor.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
        }
    }
}
