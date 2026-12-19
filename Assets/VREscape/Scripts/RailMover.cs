using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// Camera Rig 루트에 붙여서 웨이포인트를 따라 천천히 이동시킴.
    /// 회전은 하지 않음 (멀미 방지: 방향 전환은 플레이어가 직접 몸/고개로).
    /// loopPoints를 계속 돌다가 RequestExit() 이후 loopPoints[0]에 도착하면 exitPoints로 빠져나감.
    /// </summary>
    public class RailMover : MonoBehaviour
    {
        public Transform[] loopPoints;
        public Transform[] exitPoints;

        [Tooltip("평소 이동 속도 (m/s). 멀미가 나면 낮추세요")]
        public float speed = 0.5f;
        [Tooltip("탈출 단계 이동 속도 (m/s)")]
        public float escapeSpeed = 0.75f;

        public event System.Action PathCompleted;

        bool moving;
        bool exitRequested;
        bool onExitPath;
        int index;

        void Start()
        {
            if (loopPoints != null && loopPoints.Length > 0 && loopPoints[0] != null)
            {
                transform.position = loopPoints[0].position;
                index = loopPoints.Length > 1 ? 1 : 0;
            }
        }

        public void StartMoving() { moving = true; }
        public void StopMoving() { moving = false; }
        public void RequestExit() { exitRequested = true; }

        void Update()
        {
            if (!moving || loopPoints == null || loopPoints.Length == 0) return;

            Transform target = onExitPath ? exitPoints[index] : loopPoints[index];
            if (target == null) return;

            float spd = exitRequested ? escapeSpeed : speed;
            transform.position = Vector3.MoveTowards(transform.position, target.position, spd * Time.deltaTime);

            if ((transform.position - target.position).sqrMagnitude > 0.0001f) return;

            if (onExitPath)
            {
                index++;
                if (index >= exitPoints.Length)
                {
                    moving = false;
                    PathCompleted?.Invoke();
                }
            }
            else if (index == 0 && exitRequested && exitPoints != null && exitPoints.Length > 0)
            {
                onExitPath = true;
                index = 0;
            }
            else
            {
                index = (index + 1) % loopPoints.Length;
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            DrawChain(loopPoints, true);
            Gizmos.color = Color.green;
            if (loopPoints != null && loopPoints.Length > 0 && exitPoints != null && exitPoints.Length > 0
                && loopPoints[0] && exitPoints[0])
                Gizmos.DrawLine(loopPoints[0].position, exitPoints[0].position);
            DrawChain(exitPoints, false);
        }

        static void DrawChain(Transform[] pts, bool loop)
        {
            if (pts == null) return;
            for (int i = 0; i < pts.Length - 1; i++)
                if (pts[i] && pts[i + 1]) Gizmos.DrawLine(pts[i].position, pts[i + 1].position);
            if (loop && pts.Length > 1 && pts[0] && pts[pts.Length - 1])
                Gizmos.DrawLine(pts[pts.Length - 1].position, pts[0].position);
        }
    }
}
