using System.Collections.Generic;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 현재 목표(파이프 밸브 / 초록 버튼)를 강조: 천천히 맥동하는 후광 + 색 조명 + 위아래로 움직이는 화살표.
    /// 목표가 활성일 때만 켜지고, 완료되면 자동으로 꺼짐. (깜빡임 없이 0.8Hz로 부드럽게 맥동)
    /// </summary>
    public class ObjectiveMarker : MonoBehaviour
    {
        public enum Kind { Pipe, Button }

        public Kind kind;
        public BreakablePipe pipe;
        public TargetButton button;
        public Color color = Color.green;

        public Light glowLight;
        public Transform halo;
        public Transform arrow;
        public float lightIntensity = 2.5f;

        public static readonly List<ObjectiveMarker> Active = new List<ObjectiveMarker>();

        Vector3 haloBase;
        Vector3 arrowBase;
        bool isActive;

        public bool IsActive => isActive;
        public Vector3 TargetPosition => transform.position;

        void Awake()
        {
            if (halo) haloBase = halo.localScale;
            if (arrow) arrowBase = arrow.localPosition;
            SetVisible(false);
        }

        void OnDisable() { Active.Remove(this); }

        void Update()
        {
            var gf = GameFlowManager.Instance;
            bool want = false;
            if (gf != null)
            {
                if (kind == Kind.Pipe)
                    want = gf.Phase == GamePhase.Fire && pipe != null && !pipe.Broken;
                else
                    want = gf.Phase == GamePhase.Flooding && button != null && !button.Pressed;
            }

            if (want != isActive)
            {
                isActive = want;
                SetVisible(want);
                if (want) { if (!Active.Contains(this)) Active.Add(this); }
                else Active.Remove(this);
            }
            if (!isActive) return;

            float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f * Mathf.PI * 0.8f);
            if (halo) halo.localScale = haloBase * (0.85f + 0.3f * p);
            if (glowLight) glowLight.intensity = lightIntensity * (0.6f + 0.4f * p);
            if (arrow) arrow.localPosition = arrowBase + Vector3.up * (0.12f * Mathf.Sin(Time.time * 2f * Mathf.PI * 0.6f));
        }

        void SetVisible(bool v)
        {
            if (glowLight) glowLight.enabled = v;
            if (halo) halo.gameObject.SetActive(v);
            if (arrow) arrow.gameObject.SetActive(v);
        }
    }
}
