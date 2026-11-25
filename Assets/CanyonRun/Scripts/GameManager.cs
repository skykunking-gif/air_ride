using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace CanyonRun
{
    public enum GameState { Title, Playing, Paused, Ended }
    public enum Outcome { None, Success, Crashed, Detected }
    // TimeAttack: 決まった距離を最速で抜ける / Endless: 終わりのない峡谷をどこまで飛べるか
    public enum GameMode { TimeAttack, Endless }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public CanyonWorld world;
        public JetController jet;
        public JetFX fx;
        public CameraDirector cams;
        public GameAudio sound;
        public HUD hud;
        public AircraftRoster roster;
        public OnlineScore online;   // タイムアタックのクリアをハイスコアサーバへ送る（なければ送らない）
        public UnityroomScore unityroom;   // unityroom のランキングへ送る（なければ送らない）

        [Header("Rules")]
        public float radarGrace = 3f;      // 天井を超えてから探知されるまでの秒数
        public float missPenalty = 5f;     // ゲートを外したときの加算秒
        public float shadowDistance = 700f;

        public GameState State { get; private set; }
        public Outcome Result { get; private set; }
        public float RunTime { get; private set; }
        public float TotalTime => Mode == GameMode.Endless ? RunTime : RunTime + GatesMissed * missPenalty;
        public GameMode Mode => world.Mode;
        public float Distance { get; private set; }           // エンドレス：峡谷に沿って進んだ距離 (m)
        public float BestDistance => PlayerPrefs.GetFloat(BestDistKey, 0f);
        public int GatesPassed { get; private set; }
        public int GatesMissed { get; private set; }
        public int NextGate { get; private set; }
        public float RadarExposure { get; private set; }
        public bool Finale { get; private set; }
        public float BestTime => PlayerPrefs.GetFloat(BestKey, 0f);
        public bool NewBest { get; private set; }

        const string BestKey = "CanyonRun.BestTime";
        const string BestDistKey = "CanyonRun.BestDistance";
        const string ModeKey = "CanyonRun.Mode";
        public const float MilestoneStep = 1000f;

        // 前回選んだモード（起動時に CanyonWorld がこのモードで地形を作る）
        public static GameMode SavedMode
        {
            get => PlayerPrefs.GetInt(ModeKey, 0) == 1 ? GameMode.Endless : GameMode.TimeAttack;
            set { PlayerPrefs.SetInt(ModeKey, value == GameMode.Endless ? 1 : 0); PlayerPrefs.Save(); }
        }

        Vector3 prevPos;
        int nextMilestone;
        bool recordToastShown;
        float beepTimer;
        float origShadowDistance = -1f;
        bool transitioning;
        float lowPassCooldown;

        void Awake()
        {
            Instance = this;
            world.focus = jet.transform;
            if (!roster) roster = jet.GetComponent<AircraftRoster>();
            if (!unityroom) unityroom = GetComponent<UnityroomScore>();
            if (unityroom && !unityroom.hud) unityroom.hud = hud;
            // 峡谷全体に影を落とすため、プレイ中だけ影の距離を伸ばす（終了時に戻す）
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                origShadowDistance = urp.shadowDistance;
                urp.shadowDistance = shadowDistance;
            }
        }

        void OnDestroy()
        {
            if (origShadowDistance >= 0f && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.shadowDistance = origShadowDistance;
            Time.timeScale = 1f;
        }

        void Start()
        {
            jet.OnCrash += HandleCrash;
            if (roster != null)
            {
                roster.Selected += OnAircraftSelected;
                if (roster.Current != null) OnAircraftSelected(roster.Current);
            }
            ResetRun();
            EnterTitle();
        }

        // ---------- 状態遷移 ----------
        void EnterTitle()
        {
            State = GameState.Title;
            jet.Frozen = true;
            jet.ControlsEnabled = false;
            cams.ShowTitle(true);
            hud.ShowTitle(true);
            hud.ShowHUD(false);
            hud.ShowPause(false);
            hud.HideEnd();
            hud.SetTitleMode(Mode, BestTime, BestDistance);
            hud.SetTitleAircraft(roster);
            sound.SetEngine(true, 0.1f, 0f);
            SetCursor(true);
        }

        // タイトルでモードを切り替える（地形を作り直すので暗転中に行う）
        void SwitchMode(int dir)
        {
            if (transitioning) return;
            StartCoroutine(SwitchModeCo(Mode == GameMode.TimeAttack ? GameMode.Endless : GameMode.TimeAttack));
        }

        // タイトルで機体を切り替える（性能は AircraftRoster のインスペクターで機体ごとに設定）
        void SwitchAircraft(int dir)
        {
            if (transitioning || roster == null || roster.Count < 2) return;
            roster.Cycle(dir);
            jet.ResetTo(jet.transform.position, jet.transform.rotation);   // 新しい機体の巡航速度から始める
            fx.ResetFX();
            sound.PlayClick();
        }

        // 機体を選んだとき・プレイ中に性能を編集したとき
        void OnAircraftSelected(AircraftRoster.Entry a)
        {
            cams.FitToAircraft(fx.SizeFactor * a.cameraDistance);
            if (State == GameState.Title) hud.SetTitleAircraft(roster);
        }

        IEnumerator SwitchModeCo(GameMode mode)
        {
            transitioning = true;
            sound.PlayClick();
            hud.SetTitleMode(mode, BestTime, BestDistance);
            yield return hud.Fade(1f, 0.25f);
            SavedMode = mode;
            world.Build(mode);
            yield return null;   // 古い地形の破棄を待つ
            ResetRun();
            EnterTitle();
            yield return hud.Fade(0f, 0.35f);
            transitioning = false;
        }

        public void StartRun()
        {
            if (State != GameState.Title) return;
            State = GameState.Playing;
            jet.Frozen = false;
            jet.ControlsEnabled = true;
            cams.ShowTitle(false);
            hud.ShowTitle(false);
            hud.ShowHUD(true);
            hud.Toast(Mode == GameMode.Endless ? "ENDLESS CANYON — HOW FAR CAN YOU GO?" : "ENTER THE CANYON — STAY UNDER THE RADAR", Palette.Accent, 3f);
            sound.PlayClick();
            sound.PlayWhoosh();
            SetCursor(false);
        }

        void ResetRun()
        {
            Time.timeScale = 1f;
            jet.AutopilotTarget = null;
            world.PrepareStart();
            jet.ResetTo(world.StartPosition, world.StartRotation);
            Distance = 0f; nextMilestone = 1; recordToastShown = false;
            fx.ResetFX();
            cams.SnapChase();
            prevPos = jet.transform.position;
            RunTime = 0f; GatesPassed = GatesMissed = 0; NextGate = 0;
            RadarExposure = 0f; Finale = false; Result = Outcome.None; NewBest = false;
            for (int i = 0; i < world.Gates.Count; i++)
                world.Gates[i].SetState(i == 0 ? GateState.Next : GateState.Waiting);
        }

        public void Pause(bool on)
        {
            if (on && State == GameState.Playing)
            {
                State = GameState.Paused; Time.timeScale = 0f;
                hud.ShowPause(true); SetCursor(true); sound.PlayClick();
            }
            else if (!on && State == GameState.Paused)
            {
                State = GameState.Playing; Time.timeScale = 1f;
                hud.ShowPause(false); SetCursor(false); sound.PlayClick();
            }
        }

        bool OnlineBusy => online != null && online.Busy;   // 名前入力中・送信中
        public void Retry() { if (!transitioning && !OnlineBusy) StartCoroutine(TransitionTo(true)); }
        public void BackToTitle() { if (!transitioning && !OnlineBusy) StartCoroutine(TransitionTo(false)); }

        IEnumerator TransitionTo(bool play)
        {
            transitioning = true;
            sound.PlayClick();
            yield return hud.Fade(1f, 0.3f);
            Time.timeScale = 1f;
            hud.ShowPause(false);
            hud.HideEnd();
            if (online != null) online.Clear();
            if (unityroom != null) unityroom.Clear();
            ResetRun();
            EnterTitle();
            if (play) { StartRun(); cams.ShowTitle(false); }
            yield return hud.Fade(0f, 0.3f);
            transitioning = false;
        }

        void End(Outcome outcome)
        {
            if (State == GameState.Ended) return;
            State = GameState.Ended;
            Result = outcome;
            jet.ControlsEnabled = false;
            if (outcome == Outcome.Success)
            {
                // 尾根を越えたら水平に戻して離脱
                Vector3 fwd = Vector3.ProjectOnPlane(jet.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(jet.transform.up, Vector3.up);
                fwd.Normalize();
                jet.AutopilotTarget = () => jet.transform.position + fwd * 800f + Vector3.up * 20f;
            }
            if (Mode == GameMode.Endless)
            {
                float bestD = BestDistance;
                if (Distance > bestD) { PlayerPrefs.SetFloat(BestDistKey, Distance); PlayerPrefs.Save(); NewBest = true; }
                if (NewBest) sound.PlaySting();
            }
            else if (outcome == Outcome.Success)
            {
                float best = BestTime;
                if (best <= 0f || TotalTime < best) { PlayerPrefs.SetFloat(BestKey, TotalTime); PlayerPrefs.Save(); NewBest = true; }
                sound.PlaySting();
            }
            StartCoroutine(ShowEndAfter(outcome == Outcome.Crashed ? 2.2f : 0.6f));
        }

        IEnumerator ShowEndAfter(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            hud.ShowHUD(false);
            if (Mode == GameMode.Endless)
            {
                hud.ShowEndEndless(Result, Distance, BestDistance, NewBest, RunTime, GatesPassed);
                if (unityroom != null) unityroom.SubmitDistance(Distance);
            }
            else
            {
                hud.ShowEnd(Result, TotalTime, BestTime, NewBest, GatesPassed, world.Gates.Count, GatesMissed, missPenalty);
                if (Result == Outcome.Success && online != null) online.Submit(TotalTime);
                if (Result == Outcome.Success && unityroom != null) unityroom.SubmitTime(TotalTime);
            }
            SetCursor(true);
        }

        void HandleCrash(Vector3 point, Vector3 normal)
        {
            fx.Explode(point + normal * 6f);
            Vector3 back = point + normal * 55f - jet.transform.forward * 25f + Vector3.up * 18f;
            cams.ShowCrash(point, back);
            cams.Crash(point);
            sound.PlayCrash();
            hud.Flash(Palette.Flame, 0.5f);
            End(Outcome.Crashed);
            StartCoroutine(CrashSlowMo());
        }

        // 墜落の瞬間をスローで見せる（実時間で戻す）
        IEnumerator CrashSlowMo()
        {
            Time.timeScale = 0.3f;
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Ease.Tween(0.5f, t => { if (State != GameState.Paused) Time.timeScale = Mathf.Lerp(0.3f, 1f, t); }, Ease.OutCubic);
        }

        // ---------- ループ ----------
        void Update()
        {
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame);

            switch (State)
            {
                case GameState.Title:
                    // ←→ / A・D / 十字キー / 左スティック左右でモード切替、↑↓ / W・S / 上下で機体切替、それ以外のキー / A / Start で開始
                    bool kbLeft = kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame);
                    bool kbRight = kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame);
                    bool gpLeft = gp != null && (gp.dpad.left.wasPressedThisFrame || gp.leftStick.left.wasPressedThisFrame);
                    bool gpRight = gp != null && (gp.dpad.right.wasPressedThisFrame || gp.leftStick.right.wasPressedThisFrame);
                    if (kbLeft || gpLeft) { SwitchMode(-1); break; }
                    if (kbRight || gpRight) { SwitchMode(1); break; }
                    bool kbUp = kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame);
                    bool kbDown = kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame);
                    bool gpUp = gp != null && (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame);
                    bool gpDown = gp != null && (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame);
                    if (kbUp || gpUp) { SwitchAircraft(-1); break; }
                    if (kbDown || gpDown) { SwitchAircraft(1); break; }
                    bool modeKeyHeld = kb != null && (kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed || kb.aKey.isPressed || kb.dKey.isPressed
                                                      || kb.upArrowKey.isPressed || kb.downArrowKey.isPressed || kb.wKey.isPressed || kb.sKey.isPressed);
                    bool any = (kb != null && kb.anyKey.wasPressedThisFrame && !kb.escapeKey.wasPressedThisFrame && !modeKeyHeld)
                               || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame));
                    if (any && !transitioning) StartRun();
                    break;
                case GameState.Playing:
                    if (pausePressed) { Pause(true); break; }
                    Tick(Time.deltaTime);
                    break;
                case GameState.Paused:
                    // Esc / Start / B で再開（メニューは十字キー・スティック + A で選択）
                    if (pausePressed || (gp != null && gp.buttonEast.wasPressedThisFrame)) Pause(false);
                    break;
                case GameState.Ended:
                    if (hud.EndVisible && !transitioning && !OnlineBusy)
                    {
                        if ((kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame)) Retry();
                        else if ((kb != null && kb.tKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame)) BackToTitle();
                    }
                    break;
            }

            float speed01 = Mathf.InverseLerp(jet.minSpeed, jet.boostSpeed, jet.Speed);
            bool engineOn = !jet.Crashed;
            sound.SetEngine(engineOn, State == GameState.Title ? 0.1f : speed01, jet.Boost01);
            sound.SetWind(State == GameState.Title ? 0.7f : 0.35f + speed01 * 0.4f);
        }

        void Tick(float dt)
        {
            if (jet.Crashed) return;
            RunTime += dt;
            Vector3 pos = jet.transform.position;
            CheckGates(prevPos, pos);
            prevPos = pos;
            if (Mode == GameMode.Endless) TrackDistance(pos);

            // レーダー天井
            if (!Finale && pos.y > world.radarCeiling)
            {
                RadarExposure += dt;
                beepTimer -= dt;
                if (beepTimer <= 0f)
                {
                    sound.PlayBeep();
                    beepTimer = Mathf.Lerp(0.45f, 0.1f, RadarExposure / radarGrace);
                }
                if (RadarExposure >= radarGrace)
                {
                    hud.Flash(Palette.Warn, 0.5f);
                    End(Outcome.Detected);
                }
            }
            else
            {
                RadarExposure = Mathf.Max(0f, RadarExposure - dt * 1.5f);
                beepTimer = 0f;
            }

            // 最後：尾根を越えたら成功
            if (Finale && pos.y > world.ClearAltitude) End(Outcome.Success);

            // 超低空の通過を褒める
            lowPassCooldown -= dt;
            if (jet.AGL < 15f && lowPassCooldown <= 0f && RunTime > 2f)
            {
                lowPassCooldown = 6f;
                hud.Toast("LOW PASS!", Palette.SandPale, 1.2f);
                cams.Bump(0.4f);
            }
        }

        // 峡谷の中心線に沿った到達距離（後戻りしても減らない）
        void TrackDistance(Vector3 pos)
        {
            world.Path.Nearest(pos.x, pos.z, out _, out float s, out _);
            Distance = Mathf.Max(Distance, s);

            if (Distance >= nextMilestone * MilestoneStep)
            {
                hud.Toast($"{nextMilestone} KM", Palette.Accent, 1.2f);
                hud.GatePop();
                sound.PlayBlip();
                nextMilestone++;
            }
            float best = BestDistance;
            if (!recordToastShown && best > 0f && Distance > best)
            {
                recordToastShown = true;
                hud.Toast("NEW RECORD!", Palette.Warn, 2f);
                hud.Flash(Palette.Accent, 0.3f);
                sound.PlaySting();
            }
        }

        void CheckGates(Vector3 a, Vector3 b)
        {
            if (NextGate >= world.Gates.Count) return;
            var g = world.Gates[NextGate];
            Vector3 c = g.transform.position, n = g.transform.forward;
            float da = Vector3.Dot(a - c, n), db = Vector3.Dot(b - c, n);
            if (da >= 0f || db < 0f) return;

            Vector3 cross = Vector3.Lerp(a, b, da / (da - db));
            float lateral = (cross - c).magnitude;
            if (lateral > 350f) return; // 曲がりくねった谷で無関係な場所の平面通過は無視

            bool passed = lateral <= g.Radius * 1.05f;
            if (passed)
            {
                g.Pass();
                GatesPassed++;
                sound.PlayBlip();
                fx.GateBurst(c, g.transform.rotation, g.Radius, g.IsTarget ? Palette.Warn : Palette.Accent);
                cams.Bump(0.25f);
                hud.GatePop();
            }
            else
            {
                g.Miss();
                GatesMissed++;
                sound.PlayMiss();
                hud.Flash(Palette.Warn, 0.25f);
                hud.Toast(Mode == GameMode.Endless ? "MISSED GATE" : $"MISSED GATE  +{missPenalty:0}s", Palette.Warn, 1.5f);
            }

            if (g.IsTarget)
            {
                Finale = true;
                hud.Toast(passed ? "TARGET HIT — PULL UP!" : "PULL UP!", Palette.Warn, 3f);
            }
            NextGate++;
            if (NextGate < world.Gates.Count) world.Gates[NextGate].SetState(GateState.Next);
        }

        static void SetCursor(bool visible)
        {
            Cursor.visible = visible;
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        }

        // ---------- 検証用フック ----------
        // 自動操縦で次のゲート（最後は尾根の上）へ向かう
        public void SetAutopilot(bool on)
        {
            jet.AutopilotTarget = on ? AutopilotTarget : null;
        }

        Vector3 AutopilotTarget()
        {
            if (Finale) return jet.transform.position + jet.transform.forward * 200f + Vector3.up * 400f;
            if (NextGate < world.Gates.Count)
            {
                var g = world.Gates[NextGate].transform;
                Vector3 to = g.position - jet.transform.position;
                // ゲートの少し手前の軸線上を狙う
                float d = Vector3.Dot(to, g.forward);
                return g.position - g.forward * Mathf.Clamp(d * 0.35f, 0f, 120f);
            }
            return jet.transform.position + jet.transform.forward * 300f;
        }
    }
}
