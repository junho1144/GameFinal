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
        [Tooltip("불마다 붙은 타는 소리 (3D)")]
        public AudioSource[] fireLoops;
        float loopVolume = -1f;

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
            if (fireLoops != null)
            {
                foreach (var a in fireLoops)
                {
                    if (!a || !a.clip) continue;
                    if (loopVolume < 0f) loopVolume = a.volume;
                    a.volume = loopVolume;
                    a.time = Random.Range(0f, a.clip.length * 0.9f); // 불마다 소리가 겹치지 않게
                    a.Play();
                }
            }
        }

        public void Extinguish()
        {
            burning = false;
            foreach (var p in fires) if (p) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (fireSound) fireSound.Stop();
        }

        void Update()
        {
            // 불이 꺼지면 타는 소리를 서서히 줄임
            if (!burning && fireLoops != null)
            {
                foreach (var a in fireLoops)
                {
                    if (!a || !a.isPlaying) continue;
                    a.volume = Mathf.MoveTowards(a.volume, 0f, Time.deltaTime * 0.4f);
                    if (a.volume <= 0.001f) a.Stop();
                }
            }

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
