using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VREscape
{
    /// <summary>
    /// 메뉴 씬용 Ray 인터랙션: 컨트롤러로 버튼을 가리키고 TRIGGER로 누름.
    /// (버튼에 BoxCollider가 있어야 함 — 자동 생성기가 붙여줌)
    /// </summary>
    public class VRRayPointer : MonoBehaviour
    {
        public Material pointerMaterial;
        public AudioSource clickSound;
        public float range = 15f;
        public Color normalColor = new Color(0.12f, 0.35f, 0.45f, 1f);
        public Color hoverColor = new Color(0.2f, 0.75f, 0.95f, 1f);

        OVRCameraRig rig;
        LineRenderer lineL, lineR;
        Button hoverL, hoverR;

        void Awake()
        {
            lineL = LineUtil.Create("MenuPointer_L", pointerMaterial, 0.005f);
            lineR = LineUtil.Create("MenuPointer_R", pointerMaterial, 0.005f);
        }

        void LateUpdate()
        {
            if (rig == null)
            {
                rig = FindFirstObjectByType<OVRCameraRig>();
                if (rig == null) return;
            }
            hoverR = Process(OVRInput.Controller.RTouch, rig.rightControllerAnchor, lineR, hoverR);
            hoverL = Process(OVRInput.Controller.LTouch, rig.leftControllerAnchor, lineL, hoverL);
        }

        Button Process(OVRInput.Controller c, Transform anchor, LineRenderer line, Button previous)
        {
            if (anchor == null) { line.enabled = false; return null; }

            Vector3 o = anchor.position;
            Vector3 d = anchor.forward;
            Vector3 end = o + d * range;
            Button current = null;

            if (Physics.Raycast(o, d, out RaycastHit h, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                end = h.point;
                current = h.collider.GetComponent<Button>();
            }

            line.enabled = true;
            line.SetPosition(0, o);
            line.SetPosition(1, end);

            if (previous != current)
            {
                Tint(previous, false);
                Tint(current, true);
            }

            if (current != null && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, c))
            {
                StartCoroutine(Haptic(c));
                if (clickSound) clickSound.Play();
                current.onClick.Invoke();
            }
            return current;
        }

        void Tint(Button b, bool hover)
        {
            if (b == null || b.targetGraphic == null) return;
            b.targetGraphic.color = hover ? hoverColor : normalColor;
        }

        static IEnumerator Haptic(OVRInput.Controller c)
        {
            OVRInput.SetControllerVibration(1f, 0.4f, c);
            yield return new WaitForSeconds(0.05f);
            OVRInput.SetControllerVibration(0f, 0f, c);
        }
    }
}
