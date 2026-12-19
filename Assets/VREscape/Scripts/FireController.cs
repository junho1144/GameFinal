using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>화재 파티클 + 조명 (조명은 천천히 부드럽게만 변화: 깜빡임 주의사항 준수)</summary>
    public class FireController : MonoBehaviour
    {
        public ParticleSystem[] fires;
        public Light[] fireLights;
        public float lightIntensity = 3.2f;
        public AudioSource fireSound;

        bool burning;

        void Start()
        {
            foreach (var p in fires) if (p) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var l in fireLights) if (l) { l.intensity = 0f; l.enabled = false; }
        }

        public void Ignite()
        {
            burning = true;
            foreach (var p in fires) if (p) p.Play();
            foreach (var l in fireLights) if (l) l.enabled = true;
            if (fireSound) fireSound.Play();
        }

        public void Extinguish()
        {
            burning = false;
            foreach (var p in fires) if (p) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (fireSound) fireSound.Stop();
        }

        void Update()
        {
            for (int i = 0; i < fireLights.Length; i++)
            {
                var l = fireLights[i];
                if (!l || !l.enabled) continue;
                float target = burning ? lightIntensity * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 1.2f, i * 10f)) : 0f;
                l.intensity = Mathf.MoveTowards(l.intensity, target, Time.deltaTime * 2f);
                if (!burning && l.intensity <= 0.001f) l.enabled = false;
            }
        }
    }
}
