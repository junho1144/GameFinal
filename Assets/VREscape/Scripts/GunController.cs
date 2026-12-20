using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 총: 시작하면 플레이어 시야 바로 앞에 떠 있음(시선을 따라옴).
    /// 컨트롤러로 가리키거나 가까이 대고 GRIP → 손에 붙고 다시 놓지 않음. TRIGGER로 사격.
    /// </summary>
    public class GunController : MonoBehaviour
    {
        [Header("References")]
        public Transform holster;
        public Transform muzzle;
        public Material laserMaterial;
        public Material pointerMaterial;
        public AudioSource shotSound;
        public ParticleSystem muzzleFlash;
        public AudioSource impactSound;
        public AudioSource grabSound;

        [Header("Laser FX")]
        public Material beamMaterial;
        public ParticleSystem impactSparks;
        public ParticleSystem impactGlow;
        public float beamWidth = 0.05f;
        public float beamTime = 0.12f;
        public int sparkCount = 25;

        [Header("Start position (시야 바로 앞)")]
        public float viewDistance = 0.45f;
        public float viewHeight = -0.22f;
        public float viewSide = 0.2f;
        public float followSpeed = 3f;

        [Header("Grab")]
        public float grabRange = 6f;
        public float nearGrabDistance = 0.3f;
        [Tooltip("손에 쥐었을 때 컨트롤러 기준 위치")]
        public Vector3 heldLocalPosition = new Vector3(0f, 0.04f, 0.03f);
        [Tooltip("조준 방향이 어색하면 X값을 조절하세요 (예: 30 또는 -30)")]
        public Vector3 heldLocalEuler = Vector3.zero;

        [Header("Shoot")]
        public float shootRange = 40f;
        public float fireCooldown = 0.25f;

        OVRCameraRig rig;
        OVRInput.Controller hand = OVRInput.Controller.None;
        LineRenderer laser, pointerL, pointerR, beam;
        float beamTimer;
        Vector3 beamEnd;
        float nextFire;
        Vector3 baseScale;
        bool placed;

        public bool IsHeld => hand != OVRInput.Controller.None;

        void Awake()
        {
            baseScale = transform.localScale;
            laser = LineUtil.Create("GunLaser", laserMaterial, 0.008f, true); // 평소: 점선
            pointerL = LineUtil.Create("GrabPointer_L", pointerMaterial, 0.004f);
            pointerR = LineUtil.Create("GrabPointer_R", pointerMaterial, 0.004f);
            beam = LineUtil.Create("LaserBeam", beamMaterial != null ? beamMaterial : laserMaterial, beamWidth);
        }

        void OnDisable()
        {
            if (laser) laser.enabled = false;
            if (pointerL) pointerL.enabled = false;
            if (pointerR) pointerR.enabled = false;
            if (beam) beam.enabled = false;
        }

        void LateUpdate()
        {
            if (rig == null)
            {
                rig = FindFirstObjectByType<OVRCameraRig>();
                if (rig == null) return;
            }

            if (IsHeld)
            {
                UpdateHeld();
            }
            else
            {
                FollowView();
                UpdateFree();
            }
        }

        // ---------- 잡기 전: 시야 바로 앞에 떠 있음 ----------
        void FollowView()
        {
            if (holster == null || rig.centerEyeAnchor == null) return;
            Transform cam = rig.centerEyeAnchor;
            bool tracking = cam.localPosition.sqrMagnitude > 0.01f; // 헤드셋 위치가 잡히기 전엔 기다림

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
            laser.enabled = false;
            pointerL.enabled = false; // 왼손은 망치
            bool hoverR = TryHand(OVRInput.Controller.RTouch, rig.rightControllerAnchor, pointerR);
            if (IsHeld) return;
            transform.localScale = baseScale * (hoverR ? 1.15f : 1f);
        }

        bool TryHand(OVRInput.Controller c, Transform anchor, LineRenderer line)
        {
            if (anchor == null) { line.enabled = false; return false; }

            Vector3 o = anchor.position;
            Vector3 d = anchor.forward;
            bool hit = Physics.Raycast(o, d, out RaycastHit h, grabRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                       && h.collider.transform.IsChildOf(transform);
            bool near = Vector3.Distance(o, transform.position) < nearGrabDistance;

            line.enabled = true;
            line.SetPosition(0, o);
            line.SetPosition(1, hit ? h.point : o + d * 0.6f);

            if ((hit || near) && OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, c))
            {
                Grab(c, anchor);
                return true;
            }
            return hit || near;
        }

        void Grab(OVRInput.Controller c, Transform anchor)
        {
            hand = c;
            transform.SetParent(anchor, false);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = Quaternion.Euler(heldLocalEuler);
            transform.localScale = baseScale;
            SetLayerRecursive(transform, 2); // Ignore Raycast: 내 총이 레이를 가리지 않게
            pointerL.enabled = false;
            pointerR.enabled = false;
            if (holster) holster.gameObject.SetActive(false); // 거치대 링 숨김
            if (grabSound) grabSound.Play();
            StartCoroutine(Haptic(c, 0.3f, 0.05f));
        }

        // ---------- 잡은 후: 손에서 떨어지지 않음, TRIGGER로 사격 ----------
        void UpdateHeld()
        {
            Vector3 o = muzzle ? muzzle.position : transform.position;
            Vector3 d = muzzle ? muzzle.forward : transform.forward;
            bool hit = Physics.Raycast(o, d, out RaycastHit h, shootRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            // 총구가 눈 바로 앞이면 레이저 선이 시야를 덮으므로 숨김
            bool nearEye = rig.centerEyeAnchor != null && Vector3.Distance(o, rig.centerEyeAnchor.position) < 0.2f;
            laser.enabled = !nearEye;
            laser.SetPosition(0, o);
            laser.SetPosition(1, hit ? h.point : o + d * shootRange);

            // 발사된 레이저 빔: 굵고 밝게 번쩍였다가 가늘어지며 사라짐
            if (beamTimer > 0f)
            {
                beamTimer -= Time.deltaTime;
                float k = Mathf.Clamp01(beamTimer / beamTime);
                beam.enabled = k > 0f && !nearEye;
                beam.startWidth = beamWidth * k;
                beam.endWidth = beamWidth * 0.6f * k;
                beam.SetPosition(0, o);
                beam.SetPosition(1, beamEnd);
            }
            else if (beam.enabled) beam.enabled = false;

            if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, hand) && Time.time >= nextFire)
            {
                nextFire = Time.time + fireCooldown;
                if (shotSound) shotSound.Play();
                if (muzzleFlash) muzzleFlash.Emit(1);
                StartCoroutine(Haptic(hand, 1f, 0.12f)); // 발사 진동

                beamEnd = hit ? h.point : o + d * shootRange;
                beamTimer = beamTime;

                if (hit)
                {
                    if (impactSparks)
                    {
                        impactSparks.transform.SetPositionAndRotation(h.point, Quaternion.LookRotation(h.normal));
                        impactSparks.Emit(sparkCount);
                    }
                    if (impactSound)
                    {
                        impactSound.transform.position = h.point;
                        impactSound.Play();
                    }
                    if (impactGlow)
                    {
                        impactGlow.transform.position = h.point + h.normal * 0.02f;
                        impactGlow.Emit(1);
                    }
                    var target = h.collider.GetComponentInParent<IShootable>();
                    if (target != null) target.OnShot(h.point);
                }
            }
        }

        static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        static IEnumerator Haptic(OVRInput.Controller c, float amplitude, float duration)
        {
            OVRInput.SetControllerVibration(1f, amplitude, c);
            yield return new WaitForSeconds(duration);
            OVRInput.SetControllerVibration(0f, 0f, c);
        }
    }
}
