using UnityEngine;
using UnityEngine.UI;

namespace VREscape
{
    /// <summary>
    /// 플레이어 시야 앞에 천천히 따라오는 안내 문구 (머리에 딱 붙지 않게 해서 멀미 방지)
    /// </summary>
    public class HintDisplay : MonoBehaviour
    {
        public static HintDisplay Instance { get; private set; }

        public Text text;
        public CanvasGroup group;
        public float distance = 1.6f;
        public float heightOffset = -0.2f;
        public float followSpeed = 2f;

        Transform cam;
        float hideAt;
        bool snapNext = true;

        void Awake()
        {
            Instance = this;
            if (group) group.alpha = 0f;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static void Show(string message, float duration = 6f)
        {
            if (Instance == null) return;
            if (Instance.text) Instance.text.text = message;
            Instance.hideAt = Time.time + duration;
        }

        void LateUpdate()
        {
            if (cam == null)
            {
                var c = Camera.main;
                if (c != null) cam = c.transform;
                else
                {
                    var rig = FindFirstObjectByType<OVRCameraRig>();
                    if (rig != null) cam = rig.centerEyeAnchor;
                }
                if (cam == null) return;
            }

            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 target = cam.position + fwd * distance + Vector3.up * heightOffset;
            if (snapNext) { transform.position = target; snapNext = false; }
            else transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));

            Vector3 away = transform.position - cam.position;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);

            if (group)
            {
                float a = Time.time < hideAt ? 1f : 0f;
                group.alpha = Mathf.MoveTowards(group.alpha, a, Time.deltaTime * 2f);
            }
        }
    }
}
