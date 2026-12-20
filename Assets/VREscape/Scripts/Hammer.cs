using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 망치: 시작하면 시야 왼쪽 앞에 떠 있음 → 왼손 GRIP으로 집음(놓지 않음).
    /// LEFT TRIGGER(또는 왼손을 빠르게 휘두르기) → 앞으로 내려치기.
    /// 시야 안에 있고 가까운 장애물만 부서짐.
    /// </summary>
    public class Hammer : MonoBehaviour
    {
        [Header("References")]
        public Transform holster;
        [Tooltip("휘두를 때 회전하는 부분 (손잡이+머리)")]
        public Transform pivot;
        public Material pointerMaterial;
        public ParticleSystem swingTrail;
        public ParticleSystem hitBurst;
        public AudioSource swingSound;
        public AudioSource hitSound;
        public AudioSource grabSound;

        [Header("Start position (시야 왼쪽 앞)")]
        public float viewDistance = 0.45f;
        public float viewHeight = -0.25f;
        public float viewSide = -0.2f;
        public float followSpeed = 3f;

        [Header("Grab")]
        public float grabRange = 6f;
        public float nearGrabDistance = 0.3f;
        public Vector3 heldLocalPosition = new Vector3(0f, -0.04f, 0.02f);
        public Vector3 heldLocalEuler = new Vector3(35f, 0f, 0f); // 앞으로 살짝 기울여 쥠

        [Header("Swing")]
        public float swingDuration = 0.2f;
        public float swingAngle = 100f;
        [Tooltip("플레이어로부터 이 거리(m) 안의 장애물을 부술 수 있음")]
        public float reach = 2.2f;
        [Tooltip("장애물이 시야 중앙에서 이 각도 안에 있어야 부서짐")]
        public float viewAngle = 70f;
        [Tooltip("왼손을 이 속도(m/s) 이상으로 휘두르면 자동으로 내려침")]
        public float swingSpeedThreshold = 2.2f;
        public float cooldown = 0.35f;

        OVRCameraRig rig;
        LineRenderer pointer;
        bool held;
        bool placed;
        float swingT = -1f;
        bool hitDone;
        float nextSwing;
        float grabbedAt;
        Vector3 baseScale;

        public bool IsHeld => held;

        void Awake()
        {
            baseScale = transform.localScale;
            pointer = LineUtil.Create("HammerPointer", pointerMaterial, 0.004f);
        }

        void OnDisable() { if (pointer) pointer.enabled = false; }

        void LateUpdate()
        {
            if (rig == null)
            {
                rig = FindFirstObjectByType<OVRCameraRig>();
                if (rig == null) return;
            }

            if (!held)
            {
                FollowView();
                UpdateFree();
                return;
            }
            HandleInput();
            AnimateSwing();
        }

        // ---------- 잡기 전: 시야 왼쪽 앞에 떠 있음 ----------
        void FollowView()
        {
            if (holster == null || rig.centerEyeAnchor == null) return;
            Transform cam = rig.centerEyeAnchor;
            bool tracking = cam.localPosition.sqrMagnitude > 0.01f;

            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = rig.transform.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            Vector3 targetPos = cam.position + fwd * viewDistance + right * viewSide + Vector3.up * viewHeight;
            Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);

            if (!placed && tracking)
            {
                holster.SetPositionAndRotation(targetPos, targetRot);
                placed = true;
                return;
            }
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            holster.position = Vector3.Lerp(holster.position, targetPos, k);
            holster.rotation = Quaternion.Slerp(holster.rotation, targetRot, k);
        }

        void UpdateFree()
        {
            Transform anchor = rig.leftControllerAnchor;
            if (anchor == null) { pointer.enabled = false; return; }

            Vector3 o = anchor.position;
            Vector3 d = anchor.forward;
            bool hit = Physics.Raycast(o, d, out RaycastHit h, grabRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                       && h.collider.transform.IsChildOf(transform);
            bool near = Vector3.Distance(o, transform.position) < nearGrabDistance;

            pointer.enabled = true;
            pointer.SetPosition(0, o);
            pointer.SetPosition(1, hit ? h.point : o + d * 0.6f);
            transform.localScale = baseScale * ((hit || near) ? 1.12f : 1f);

            if ((hit || near) && OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch))
                Grab(anchor);
        }

        void Grab(Transform anchor)
        {
            held = true;
            grabbedAt = Time.time;
            transform.SetParent(anchor, false);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = Quaternion.Euler(heldLocalEuler);
            transform.localScale = baseScale;
            SetLayerRecursive(transform, 2);
            pointer.enabled = false;
            if (holster) holster.gameObject.SetActive(false);
            if (grabSound) grabSound.Play();
            StartCoroutine(Haptic(0.3f, 0.05f));
        }

        // ---------- 잡은 후: 휘두르기 ----------
        void HandleInput()
        {
            if (Time.time < nextSwing || swingT >= 0f) return;
            bool pressed = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch);
            // 집는 동작 자체가 휘두르기로 인식되지 않도록 집은 직후 0.6초는 손 휘두르기 무시
            bool swung = Time.time - grabbedAt > 0.6f &&
                         OVRInput.GetLocalControllerVelocity(OVRInput.Controller.LTouch).magnitude > swingSpeedThreshold;
            if (!pressed && !swung) return;

            swingT = 0f;
            hitDone = false;
            nextSwing = Time.time + cooldown;
            if (swingSound) swingSound.Play();
            StartCoroutine(Haptic(0.5f, 0.08f));
        }

        void AnimateSwing()
        {
            if (swingT < 0f || pivot == null) return;
            swingT += Time.deltaTime / Mathf.Max(0.05f, swingDuration);

            float a = swingT < 0.45f
                ? Mathf.SmoothStep(0f, 1f, swingT / 0.45f)
                : Mathf.SmoothStep(1f, 0f, (swingT - 0.45f) / 0.55f);
            pivot.localRotation = Quaternion.Euler(swingAngle * a, 0f, 0f);

            // 내려치는 동안 머리에서 바람 궤적 파티클
            // 머리(카메라) 바로 앞에서는 궤적을 만들지 않음 → 시야가 뿌옇게 덮이는 현상 방지
            if (swingTrail != null && swingT < 0.5f && rig.centerEyeAnchor != null &&
                Vector3.Distance(swingTrail.transform.position, rig.centerEyeAnchor.position) > 0.4f)
                swingTrail.Emit(6);

            if (!hitDone && swingT >= 0.45f)
            {
                hitDone = true;
                TryHit();
            }
            if (swingT >= 1f)
            {
                swingT = -1f;
                pivot.localRotation = Quaternion.identity;
            }
        }

        void TryHit()
        {
            Transform cam = rig.centerEyeAnchor;
            if (cam == null) return;

            Obstacle best = null;
            float bestDist = reach;
            foreach (var o in Obstacle.All)
            {
                if (o == null || o.Broken) continue;
                Vector3 center = o.transform.position + Vector3.up * 0.5f;
                Vector3 flat = center - cam.position;
                flat.y = 0f;
                float dist = flat.magnitude;
                if (dist >= bestDist) continue;
                if (Vector3.Angle(cam.forward, center - cam.position) > viewAngle) continue; // 시야 밖이면 무시
                bestDist = dist;
                best = o;
            }

            if (best != null)
            {
                Vector3 hitPoint = best.transform.position + Vector3.up * 0.5f;
                if (hitBurst != null)
                {
                    hitBurst.transform.position = hitPoint;
                    hitBurst.Emit(60);
                }
                best.Break(cam.position);
                if (hitSound) hitSound.Play();
                StartCoroutine(Haptic(1f, 0.25f));
            }
            else
            {
                StartCoroutine(Haptic(0.2f, 0.05f));
            }
        }

        static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        static IEnumerator Haptic(float amplitude, float duration)
        {
            OVRInput.SetControllerVibration(1f, amplitude, OVRInput.Controller.LTouch);
            yield return new WaitForSeconds(duration);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        }
    }
}
