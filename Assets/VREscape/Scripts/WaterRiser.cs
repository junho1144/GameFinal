using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>방 안에 차오르는 물</summary>
    public class WaterRiser : MonoBehaviour
    {
        public float startHeight = 0.02f;
        [Tooltip("물이 차오르는 최대 높이 (m). 눈높이보다 낮게")]
        public float maxHeight = 1.0f;
        [Tooltip("최대 높이까지 걸리는 시간(초). 이 시간 안에 버튼을 못 쏘면 실패")]
        public float riseDuration = 150f;
        public float drainSpeed = 0.25f;
        public Renderer waterRenderer;

        enum State { Idle, Rising, Draining }
        State state = State.Idle;

        public bool IsFull => state == State.Rising && transform.position.y >= maxHeight - 0.0005f;
        public float Progress => Mathf.InverseLerp(startHeight, maxHeight, transform.position.y);

        void Start()
        {
            if (!waterRenderer) waterRenderer = GetComponent<Renderer>();
            SetY(startHeight);
            if (waterRenderer) waterRenderer.enabled = false;
        }

        public void StartRising()
        {
            state = State.Rising;
            if (waterRenderer) waterRenderer.enabled = true;
        }

        public void Drain() { state = State.Draining; }

        void Update()
        {
            float y = transform.position.y;
            if (state == State.Rising)
            {
                y = Mathf.MoveTowards(y, maxHeight, (maxHeight - startHeight) / Mathf.Max(1f, riseDuration) * Time.deltaTime);
            }
            else if (state == State.Draining)
            {
                y = Mathf.MoveTowards(y, startHeight, drainSpeed * Time.deltaTime);
                if (y <= startHeight + 0.0001f)
                {
                    state = State.Idle;
                    if (waterRenderer) waterRenderer.enabled = false;
                }
            }
            SetY(y);
        }

        void SetY(float y)
        {
            var p = transform.position;
            p.y = y;
            transform.position = p;
        }
    }
}
