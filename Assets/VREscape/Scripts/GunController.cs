using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 총: Distance Grab(멀리서 컨트롤러로 가리키고 GRIP) + Ray 사격(TRIGGER).
    /// GRIP을 놓으면 플레이어 앞 거치대(홀스터)로 돌아감.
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

        [Header("Grab")]
        public float grabRange = 6f;
        public float nearGrabDistance = 0.25f;
        [Tooltip("손에 쥐었을 때 컨트롤러 기준 위치")]
        public Vector3 heldLocalPosition = new Vector3(0f, 0.04f, 0.03f);
        [Tooltip("조준 방향이 어색하면 X값을 조절하세요 (예: 30 또는 -30)")]
        public Vector3 heldLocalEuler = Vector3.zero;

        [Header("Shoot")]
        public float shootRange = 40f;
        public float fireCooldown = 0.25f;

        OVRCameraRig rig;
        OVRInput.Controller hand = OVRInput.Controller.None;
        LineRenderer laser, pointerL, pointerR;
        float nextFire;
        Vector3 baseScale;
        int defaultLayer;

        public bool IsHeld => hand != OVRInput.Controller.None;

        void Awake()
        {
            baseScale = transform.localScale;
            defaultLayer = gameObject.layer;
            laser = LineUtil.Create("GunLaser", laserMaterial, 0.006f);
            pointerL = LineUtil.Create("GrabPointer_L", pointerMaterial, 0.004f);
            pointerR = LineUtil.Create("GrabPointer_R", pointerMaterial, 0.004f);
        }

        void OnDisable()
        {
            if (laser) laser.enabled = false;
            if (pointerL) pointerL.enabled = false;
            if (pointerR) pointerR.enabled = false;
        }

        void LateUpdate()
        {
            if (rig == null)
            {
                rig = FindFirstObjectByType<OVRCameraRig>();
                if (rig == null) return;
            }

            if (IsHeld) UpdateHeld();
            else UpdateFree();
        }

        // ---------- 거치대에 있을 때: 가리키고 GRIP으로 잡기 ----------
        void UpdateFree()
        {
            laser.enabled = false;
            bool hoverR = TryHand(OVRInput.Controller.RTouch, rig.rightControllerAnchor, pointerR);
            if (IsHeld) return;
            bool hoverL = TryHand(OVRInput.Controller.LTouch, rig.leftControllerAnchor, pointerL);
            if (IsHeld) return;
            transform.localScale = baseScale * ((hoverR || hoverL) ? 1.15f : 1f);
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
            StartCoroutine(Haptic(c, 0.3f, 0.05f));
        }

        // ---------- 손에 들었을 때: 레이저 조준 + TRIGGER 사격 ----------
        void UpdateHeld()
        {
            if (!OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, hand))
            {
                Release();
                return;
            }

            Vector3 o = muzzle ? muzzle.position : transform.position;
            Vector3 d = muzzle ? muzzle.forward : transform.forward;
            bool hit = Physics.Raycast(o, d, out RaycastHit h, shootRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            laser.enabled = true;
            laser.SetPosition(0, o);
            laser.SetPosition(1, hit ? h.point : o + d * shootRange);

            if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, hand) && Time.time >= nextFire)
            {
                nextFire = Time.time + fireCooldown;
                if (shotSound) shotSound.Play();
                if (muzzleFlash) muzzleFlash.Play();
                StartCoroutine(Haptic(hand, 0.7f, 0.08f));

                if (hit)
                {
                    var target = h.collider.GetComponentInParent<IShootable>();
                    if (target != null) target.OnShot(h.point);
                }
            }
        }

        void Release()
        {
            hand = OVRInput.Controller.None;
            laser.enabled = false;
            if (holster)
            {
                transform.SetParent(holster, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
            else
            {
                transform.SetParent(null, true);
            }
            transform.localScale = baseScale;
            SetLayerRecursive(transform, defaultLayer);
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
