using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 왼손 망치: 처음부터 왼손에 들려 있음.
    /// LEFT TRIGGER(또는 왼손을 빠르게 휘두르기) → 앞으로 내려치는 애니메이션 + 가까운 장애물 파괴.
    /// </summary>
    public class Hammer : MonoBehaviour
    {
        [Tooltip("휘두를 때 회전하는 부분 (손잡이+머리)")]
        public Transform pivot;
        public Vector3 heldLocalPosition = new Vector3(0f, -0.02f, 0.02f);
        public Vector3 heldLocalEuler = new Vector3(-20f, 0f, 0f);

        [Header("Swing")]
        public float swingDuration = 0.35f;
        public float swingAngle = 85f;
        [Tooltip("플레이어로부터 이 거리(m) 안의 장애물을 부술 수 있음")]
        public float reach = 2.2f;
        [Tooltip("왼손을 이 속도(m/s) 이상으로 휘두르면 자동으로 내려침")]
        public float swingSpeedThreshold = 2.2f;
        public float cooldown = 0.45f;

        public AudioSource swingSound;
        public AudioSource hitSound;

        OVRCameraRig rig;
        bool attached;
        float swingT = -1f;
        bool hitDone;
        float nextSwing;

        void LateUpdate()
        {
            if (rig == null)
            {
                rig = FindFirstObjectByType<OVRCameraRig>();
                if (rig == null) return;
            }
            if (!attached) Attach();
            if (!attached) return;

            HandleInput();
            AnimateSwing();
        }

        void Attach()
        {
            if (rig.leftControllerAnchor == null) return;
            transform.SetParent(rig.leftControllerAnchor, false);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = Quaternion.Euler(heldLocalEuler);
            SetLayerRecursive(transform, 2);
            attached = true;
        }

        void HandleInput()
        {
            if (Time.time < nextSwing || swingT >= 0f) return;
            bool pressed = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch);
            bool swung = OVRInput.GetLocalControllerVelocity(OVRInput.Controller.LTouch).magnitude > swingSpeedThreshold;
            if (!pressed && !swung) return;

            swingT = 0f;
            hitDone = false;
            nextSwing = Time.time + cooldown;
            if (swingSound) swingSound.Play();
        }

        void AnimateSwing()
        {
            if (swingT < 0f || pivot == null) return;
            swingT += Time.deltaTime / Mathf.Max(0.05f, swingDuration);

            float a = swingT < 0.45f
                ? Mathf.SmoothStep(0f, 1f, swingT / 0.45f)
                : Mathf.SmoothStep(1f, 0f, (swingT - 0.45f) / 0.55f);
            pivot.localRotation = Quaternion.Euler(swingAngle * a, 0f, 0f);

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
                Vector3 d = o.transform.position - cam.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < bestDist) { bestDist = dist; best = o; }
            }

            if (best != null)
            {
                best.Break(cam.position);
                if (hitSound) hitSound.Play();
                StartCoroutine(Haptic(0.9f, 0.15f));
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
