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

        public GamePhase Phase { get; private set; } = GamePhase.Intro;

        int buttonsHit;

        void Awake() { Instance = this; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        IEnumerator Start()
        {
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
                HintDisplay.Show("Pick up the HAMMER with your LEFT hand\nand the LASER GUN with your RIGHT hand (GRIP)", 9999f);
                while ((gun != null && !gun.IsHeld) || (hammer != null && !hammer.IsHeld)) yield return null;
            }
            HintDisplay.Show("RIGHT TRIGGER: fire laser\nLEFT TRIGGER: swing hammer", 5f);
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
            foreach (var f in outerFirewalls) if (f) f.Close();
            if (alarmSound) alarmSound.Play();
            if (doorSound) doorSound.Play();
            HintDisplay.Show("FIRE! The power is out and the firewalls are sealing.\nShoot the glowing valve on the corner pipe! (follow the orange arrow)", 10f);
        }

        public void OnPipeShot()
        {
            if (Phase != GamePhase.Fire) return;
            Phase = GamePhase.Flooding;
            if (fire) fire.Extinguish();
            if (water) water.StartRising();
            if (alarmSound) alarmSound.Stop();
            foreach (var b in buttons) if (b) b.SetArmed(true);
            HintDisplay.Show("The fire is out... but the room is flooding!\nShoot the 3 glowing GREEN buttons. (follow the green arrow)", 10f);
        }

        public void OnButtonHit()
        {
            if (Phase != GamePhase.Flooding) return;
            buttonsHit++;
            int total = 0;
            foreach (var b in buttons) if (b) total++;
            total = Mathf.Max(total, 1);

            if (buttonsHit >= total) StartEscape();
            else HintDisplay.Show($"Button {buttonsHit} / {total}", 3f);
        }

        void StartEscape()
        {
            Phase = GamePhase.Escape;
            if (water) water.Drain();
            if (pipe) pipe.StopSpray();
            foreach (var f in outerFirewalls) if (f) f.Open();
            foreach (var f in innerFirewalls) if (f) f.Open();
            if (doorSound) doorSound.Play();
            SetLights(emergencyLights, true);
            if (scp) scp.Activate();
            if (rail) rail.RequestExit();
            HintDisplay.Show("The firewalls are open. Something is inside...\nDO NOT take your eyes off it!", 8f);
        }

        static void SetLights(Light[] lights, bool on)
        {
            if (lights == null) return;
            foreach (var l in lights) if (l) l.enabled = on;
        }

        void Update()
        {
            if (Phase == GamePhase.Flooding && waterCanKill && water && water.IsFull)
                Lose();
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
