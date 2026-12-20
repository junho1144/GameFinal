using System.Collections;
using UnityEngine;

namespace VREscape
{
    public enum GamePhase { Intro, Fire, Flooding, Escape, Ended }

    /// <summary>
    /// 게임 전체 흐름
    /// Intro(외부 방화벽 열림) → Fire(화재, 방화벽 닫힘) → 수도관 사격 → Flooding(물 차오름)
    /// → 초록 버튼 3개 사격 → Escape(방화벽 전부 열림, SCP-173 활성화) → 레일 끝 도착 = 성공
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        public static GameFlowManager Instance { get; private set; }

        [Header("Timing")]
        [Tooltip("게임 시작 후 화재가 날 때까지 시간(초)")]
        public float introDuration = 10f;
        public float loseDelay = 0.4f;

        [Header("Scene References")]
        public RailMover rail;
        public Firewall[] outerFirewalls;
        public Firewall[] innerFirewalls;
        public FireController fire;
        public WaterRiser water;
        public BreakablePipe pipe;
        public TargetButton[] buttons;
        public SCP173Controller scp;

        [Header("Rules")]
        [Tooltip("물이 끝까지 차면 실패 처리")]
        public bool waterCanKill = true;

        [Header("Lighting")]
        [Tooltip("시작할 때 켜져 있다가 화재가 나면 꺼지는 조명 (정전 연출)")]
        public Light[] roomLights;
        [Tooltip("방화벽이 열릴 때 켜지는 비상등")]
        public Light[] emergencyLights;

        [Header("Audio (optional)")]
        public AudioSource alarmSound;
        public AudioSource doorSound;
        public AudioSource powerDownSound;

        [Header("Siren")]
        [Tooltip("물이 차오를 때 켜지는 천장 회전 경광등")]
        public SirenBeacon siren;

        public GamePhase Phase { get; private set; } = GamePhase.Intro;

        int buttonsHit;

        void Awake() { Instance = this; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        IEnumerator Start()
        {
            // 눈에서 8cm보다 가까운 물체는 그리지 않음 → 총/망치를 얼굴 가까이 대도 시야가 덮이지 않음
            var mainCam = Camera.main;
            if (mainCam != null && mainCam.nearClipPlane < 0.08f) mainCam.nearClipPlane = 0.08f;

            foreach (var f in outerFirewalls) if (f) f.SetOpenInstant(true);
            foreach (var f in innerFirewalls) if (f) f.SetOpenInstant(false);
            foreach (var b in buttons) if (b) b.SetArmed(false);
            SetLights(roomLights, true);
            SetLights(emergencyLights, false);

            if (rail) rail.PathCompleted += Win;

            // 총을 집을 때까지 대기 → 집으면 레일 이동 시작
            // 망치(왼손)와 총(오른손)을 둘 다 집을 때까지 대기
            var gun = FindFirstObjectByType<GunController>();
            var hammer = FindFirstObjectByType<Hammer>();
            if (gun != null || hammer != null)
            {
                HintDisplay.Show("[GRIP] 왼손 망치 / 오른손 총", 9999f);
                while ((gun != null && !gun.IsHeld) || (hammer != null && !hammer.IsHeld)) yield return null;
            }
            HintDisplay.Show("", 0f);
            if (rail) rail.StartMoving();

            yield return new WaitForSeconds(introDuration);
            StartFire();
        }

        void StartFire()
        {
            if (Phase != GamePhase.Intro) return;
            Phase = GamePhase.Fire;
            if (fire) fire.Ignite();
            SetLights(roomLights, false); // 정전
            if (powerDownSound) powerDownSound.Play();
            foreach (var f in outerFirewalls) if (f) f.Close();
            if (doorSound) doorSound.Play();
            HintDisplay.Show("[오른손 TRIGGER] 총 발사하여 배수관 파괴", 10f);
        }

        public void OnPipeShot()
        {
            if (Phase != GamePhase.Fire) return;
            Phase = GamePhase.Flooding;
            if (fire) fire.Extinguish();
            if (water) water.StartRising();
            foreach (var b in buttons) if (b) b.SetArmed(true);
            if (alarmSound) alarmSound.Play();   // 사이렌
            if (siren) siren.SetOn(true);        // 붉은 회전 경광등
            HintDisplay.Show("[오른손 TRIGGER] 초록 버튼 3개 총으로 발사", 7f);
        }

        public void OnButtonHit()
        {
            if (Phase != GamePhase.Flooding) return;
            buttonsHit++;
            int total = 0;
            foreach (var b in buttons) if (b) total++;
            total = Mathf.Max(total, 1);

            if (buttonsHit >= total) StartEscape();
            else HintDisplay.Show($"초록 버튼 {buttonsHit} / {total}", 3f);
        }

        void StartEscape()
        {
            Phase = GamePhase.Escape;
            if (water) water.Drain();
            foreach (var p in FindObjectsByType<BreakablePipe>(FindObjectsSortMode.None)) p.StopSpray(); // 배수관 2개 모두
            foreach (var f in outerFirewalls) if (f) f.Open();
            foreach (var f in innerFirewalls) if (f) f.Open();
            if (doorSound) doorSound.Play();
            SetLights(emergencyLights, true);
            if (scp) scp.Activate();
            if (rail) rail.RequestExit();
            HintDisplay.Show("방화벽이 열렸습니다. 안에 무언가가 있습니다...\n절대 눈을 떼지 마세요!", 8f);
        }

        static void SetLights(Light[] lights, bool on)
        {
            if (lights == null) return;
            foreach (var l in lights) if (l) l.enabled = on;
        }

        void Update()
        {
            if (Phase == GamePhase.Flooding && water)
            {
                if (water.InFinalStage)
                {
                    int total = 0;
                    foreach (var b in buttons) if (b) total++;
                    HintDisplay.Show($"초록 버튼 {buttonsHit} / {total}\n남은 시간 {Mathf.CeilToInt(water.SecondsLeft)}초", 1.2f);
                }
                if (waterCanKill && water.IsFull) Lose();
            }
        }

        public void Win()
        {
            if (Phase == GamePhase.Ended) return;
            Phase = GamePhase.Ended;
            StartCoroutine(LoadAfter(SceneLoader.Success, 0.5f));
        }

        public void Lose()
        {
            if (Phase == GamePhase.Ended) return;
            Phase = GamePhase.Ended;
            StartCoroutine(LoadAfter(SceneLoader.Fail, loseDelay));
        }

        IEnumerator LoadAfter(string scene, float delay)
        {
            yield return new WaitForSeconds(delay);
            SceneLoader.Load(scene);
        }
    }
}
