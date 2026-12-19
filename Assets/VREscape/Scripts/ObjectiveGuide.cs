using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 플레이어 시야 아래쪽에 떠서 가장 가까운 목표를 가리키는 작은 화살표.
    /// 목표를 이미 보고 있으면 숨김. (머리에 고정하지 않고 부드럽게 따라와 멀미 방지)
    /// </summary>
    public class ObjectiveGuide : MonoBehaviour
    {
        public GameObject visual;
        public float distance = 0.8f;
        public float heightOffset = -0.35f;
        public float hideAngle = 25f;
        public float followSpeed = 4f;

        Transform cam;
        Material mat;
        bool snap = true;

        void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0).gameObject;
            if (visual != null)
            {
                var rends = visual.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0 && rends[0].sharedMaterial != null)
                {
                    mat = new Material(rends[0].sharedMaterial);
                    foreach (var r in rends) r.sharedMaterial = mat;
                }
                visual.SetActive(false);
            }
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

            ObjectiveMarker best = null;
            float bestDist = float.MaxValue;
            foreach (var m in ObjectiveMarker.Active)
            {
                if (m == null) continue;
                float d = (m.TargetPosition - cam.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = m; }
            }

            bool show = best != null && Vector3.Angle(cam.forward, best.TargetPosition - cam.position) > hideAngle;
            if (visual != null && visual.activeSelf != show) visual.SetActive(show);
            if (!show) { snap = true; return; }

            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 targetPos = cam.position + fwd * distance + Vector3.up * heightOffset;

            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = snap ? targetPos : Vector3.Lerp(transform.position, targetPos, k);

            Vector3 to = best.TargetPosition - transform.position;
            if (to.sqrMagnitude > 0.0001f)
            {
                var look = Quaternion.LookRotation(to.normalized, Vector3.up);
                transform.rotation = snap ? look : Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            snap = false;

            if (mat != null) mat.SetColor("_BaseColor", best.color);
        }
    }
}
