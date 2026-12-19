using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 2D 이미지 판이 항상 플레이어(카메라)를 바라보게 함. 좌우(Y축)로만 회전.
    /// </summary>
    public class Billboard : MonoBehaviour
    {
        Transform cam;

        void LateUpdate()
        {
            if (cam == null)
            {
                var c = Camera.main;
                if (c != null) cam = c.transform;
                else
                {
                    var rig = FindFirstObjectByType<OVRCameraRig>();
                    if (rig != null) cam = rig.centerEyeAnchor;
                }
                if (cam == null) return;
            }

            Vector3 away = transform.position - cam.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
