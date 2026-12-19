using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>방화벽: 위아래로 미끄러지며 열리고 닫힘 (자체 제작 Interactable 오브젝트)</summary>
    public class Firewall : MonoBehaviour
    {
        [Tooltip("열릴 때 이동 거리 (m)")]
        public float travel = 3.05f;
        [Tooltip("열리는 방향 (기본: 바닥으로 내려감)")]
        public Vector3 direction = Vector3.down;
        public float speed = 1.0f;
        public AudioSource moveSound;

        Vector3 closedPos;
        bool isOpen;
        bool initialized;

        void Awake() { Init(); }

        void Init()
        {
            if (initialized) return;
            closedPos = transform.localPosition;
            initialized = true;
        }

        Vector3 OpenPos => closedPos + direction.normalized * travel;

        public bool IsOpen => isOpen;

        public void SetOpenInstant(bool open)
        {
            Init();
            isOpen = open;
            transform.localPosition = open ? OpenPos : closedPos;
        }

        public void Open() { Init(); isOpen = true; if (moveSound) moveSound.Play(); }
        public void Close() { Init(); isOpen = false; if (moveSound) moveSound.Play(); }

        void Update()
        {
            Vector3 target = isOpen ? OpenPos : closedPos;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
        }
    }
}
