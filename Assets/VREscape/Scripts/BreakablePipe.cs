using System.Collections;
using UnityEngine;

namespace VREscape
{
    /// <summary>구석 수도관의 빨간 밸브. 화재 중에 맞추면 물이 터져 불이 꺼짐</summary>
    public class BreakablePipe : MonoBehaviour, IShootable
    {
        public ParticleSystem spray;
        public Renderer valveRenderer;
        public Material brokenMaterial;
        public AudioSource burstSound;
        public AudioSource sprayLoop;

        bool broken;
        public bool Broken => broken;

        public void OnShot(Vector3 hitPoint)
        {
            if (broken) return;
            var gf = GameFlowManager.Instance;
            if (gf != null && gf.Phase != GamePhase.Fire) return; // 화재 전에는 반응 없음
            broken = true;
            if (spray) { spray.gameObject.SetActive(true); spray.Play(); }
            if (valveRenderer && brokenMaterial) valveRenderer.sharedMaterial = brokenMaterial;
            if (burstSound) burstSound.Play();
            if (sprayLoop) sprayLoop.Play();
            if (gf != null) gf.OnPipeShot();
        }

        public void StopSpray()
        {
            if (spray) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (sprayLoop) sprayLoop.Stop();
        }
    }
}
