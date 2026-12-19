using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>초록 형광 버튼. 총으로 맞추면 꺼짐</summary>
    public class TargetButton : MonoBehaviour, IShootable
    {
        public Renderer rend;
        public Material idleMaterial;
        public Material armedMaterial;
        public Material pressedMaterial;
        public AudioSource hitSound;

        bool armed;
        bool pressed;
        public bool Pressed => pressed;

        void Awake() { if (!rend) rend = GetComponent<Renderer>(); }

        public void SetArmed(bool value)
        {
            armed = value;
            if (!pressed && rend) rend.sharedMaterial = value ? armedMaterial : idleMaterial;
        }

        public void OnShot(Vector3 hitPoint)
        {
            if (!armed || pressed) return;
            pressed = true;
            if (rend && pressedMaterial) rend.sharedMaterial = pressedMaterial;
            if (hitSound) hitSound.Play();
            StartCoroutine(Punch());
            var gf = GameFlowManager.Instance;
            if (gf != null) gf.OnButtonHit();
        }

        IEnumerator Punch()
        {
            Vector3 s = transform.localScale;
            float t = 0f;
            while (t < 0.25f)
            {
                t += Time.deltaTime;
                transform.localScale = s * (1f - 0.25f * Mathf.Sin(t / 0.25f * Mathf.PI));
                yield return null;
            }
            transform.localScale = s;
        }
    }
}
