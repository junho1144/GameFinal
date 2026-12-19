using System.Collections.Generic;
using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 레일 위의 장애물(나무 상자 / 오크통). 레일이 앞에서 멈추고, 망치로 부수면 파편이 날아감.
    /// </summary>
    public class Obstacle : MonoBehaviour
    {
        public static readonly List<Obstacle> All = new List<Obstacle>();

        public GameObject visual;
        public Material debrisMaterial;
        public ParticleSystem dust;
        public AudioSource breakSound;
        public int debrisCount = 12;
        public Vector3 debrisArea = new Vector3(0.8f, 0.9f, 0.8f);

        bool broken;
        bool hinted;

        public bool Broken => broken;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>레일이 이 장애물 앞에서 멈췄을 때 (처음 한 번만 안내)</summary>
        public void NotifyBlocking()
        {
            if (hinted || broken) return;
            hinted = true;
            HintDisplay.Show("Something is blocking the rail!\nSwing the HAMMER: LEFT TRIGGER (or swing your left hand)", 5f);
        }

        public void Break(Vector3 hitFrom)
        {
            if (broken) return;
            broken = true;
            if (visual) visual.SetActive(false);
            var col = GetComponent<Collider>();
            if (col) col.enabled = false;
            if (dust) dust.Play();
            if (breakSound) breakSound.Play();
            SpawnDebris(hitFrom);
        }

        void SpawnDebris(Vector3 hitFrom)
        {
            Vector3 center = transform.position + Vector3.up * (debrisArea.y * 0.5f);
            for (int i = 0; i < debrisCount; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "Debris";
                g.layer = 2; // Ignore Raycast: 레이저/시선 판정을 가리지 않게
                g.transform.position = center + new Vector3(
                    Random.Range(-0.5f, 0.5f) * debrisArea.x,
                    Random.Range(-0.5f, 0.5f) * debrisArea.y,
                    Random.Range(-0.5f, 0.5f) * debrisArea.z);
                g.transform.rotation = Random.rotation;
                g.transform.localScale = new Vector3(Random.Range(0.06f, 0.14f), Random.Range(0.03f, 0.06f), Random.Range(0.2f, 0.45f));
                if (debrisMaterial) g.GetComponent<Renderer>().sharedMaterial = debrisMaterial;

                var rb = g.AddComponent<Rigidbody>();
                rb.mass = 0.4f;
                Vector3 away = g.transform.position - hitFrom;
                away.y = 0f;
                away = away.sqrMagnitude > 0.0001f ? away.normalized : Random.onUnitSphere;
                rb.AddForce(away * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(1.5f, 3.5f), ForceMode.VelocityChange);
                rb.AddTorque(Random.onUnitSphere * Random.Range(3f, 8f), ForceMode.VelocityChange);
                Destroy(g, 4f);
            }
        }
    }
}
