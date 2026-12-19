using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 플레이어가 바라보고 있으면 멈추고, 시선을 떼면 다가옴. 닿으면 실패.
    /// </summary>
    public class SCP173Controller : MonoBehaviour
    {
        [Tooltip("시선 판정에 쓰는 지점 (머리 근처)")]
        public Transform lookTarget;
        [Tooltip("안 보고 있을 때 이동 속도 (m/s)")]
        public float moveSpeed = 1.33f;
        public float killDistance = 1.0f;
        [Tooltip("화면 중앙에서 이 각도 이내여야 '보고 있음'으로 판정")]
        public float viewAngle = 35f;
        [Tooltip("방화벽이 열린 뒤 움직이기 시작할 때까지 대기 시간")]
        public float activationDelay = 2.5f;
        public AudioSource scrapeSound;

        bool active;
        float activeAt;
        Transform cam;

        public bool IsObserved { get; private set; }

        public void Activate()
        {
            active = true;
            activeAt = Time.time + activationDelay;
        }

        void Update()
        {
            if (!active) return;

            if (cam == null)
            {
                var c = Camera.main;
                if (c) cam = c.transform;
                else
                {
                    var rig = FindFirstObjectByType<OVRCameraRig>();
                    if (rig) cam = rig.centerEyeAnchor;
                }
                if (cam == null) return;
            }

            IsObserved = CheckObserved();
            bool moving = false;

            if (Time.time >= activeAt && !IsObserved)
            {
                Vector3 target = cam.position;
                target.y = transform.position.y;
                Vector3 to = target - transform.position;
                if (to.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                    transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
                    moving = true;
                }
            }

            if (scrapeSound)
            {
                if (moving && !scrapeSound.isPlaying) scrapeSound.Play();
                else if (!moving && scrapeSound.isPlaying) scrapeSound.Stop();
            }

            Vector3 flat = cam.position - transform.position;
            flat.y = 0f;
            if (Time.time >= activeAt && flat.magnitude < killDistance)
            {
                active = false;
                var gf = GameFlowManager.Instance;
                if (gf != null) gf.Lose();
            }
        }

        bool CheckObserved()
        {
            Vector3 p = lookTarget ? lookTarget.position : transform.position + Vector3.up * 1.6f;
            Vector3 dir = p - cam.position;
            float dist = dir.magnitude;
            if (dist < 0.001f) return true;
            if (Vector3.Angle(cam.forward, dir) > viewAngle) return false;

            // 벽 등에 가려져 있으면 안 보는 것으로 판정
            if (Physics.Raycast(cam.position, dir / dist, out RaycastHit h, dist + 0.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return h.collider.transform.IsChildOf(transform);
            return true;
        }
    }
}
