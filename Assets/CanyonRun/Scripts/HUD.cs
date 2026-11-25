using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CanyonRun
{
    // uGUI をコードで構築。色はすべて Palette から
    public class HUD : MonoBehaviour
    {
        public JetController jet;
        public CanyonWorld world;

        Font font;
        RectTransform canvasRect;
        GameObject hudRoot, titleRoot, pauseRoot, endRoot;
        Text timeText, gatesText, speedText, altText, aglText, gText, warnText, toastText, gateDistText, promptText;
        Text endTitle, endReason, endStats, endOnline, endUnityroom;
        Text modeText, modeDescText, helpText, aircraftText, aircraftDescText, aircraftStatsText;
        GameObject aircraftRow;
        RectTransform boostFill, altMarker, gateMarker, reticle, endBanner;
        Image flash, fade, gateMarkerImg, altMarkerImg;
        CanvasGroup toastGroup, hudGroup;
        Coroutine toastCo, flashCo, popCo;
        float ceilingBarMax = 320f;
        const float BarH = 300f;

        GameObject pauseFirst;

        public bool EndVisible => endRoot.activeSelf;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = cgo.GetComponent<RectTransform>();

            BuildHUD(canvasRect);
            BuildTitle(canvasRect);
            BuildPause(canvasRect);
            BuildEnd(canvasRect);

            flash = Img(canvasRect, "Flash", Color.clear);
            Stretch(flash.rectTransform);
            fade = Img(canvasRect, "Fade", Palette.WithAlpha(Palette.UiDark, 0f));
            Stretch(fade.rectTransform);
        }

        // ---------- 部品 ----------
        static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Image Img(Transform parent, string name, Color c)
        {
            var r = Rect(parent, name);
            var img = r.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Text Label(Transform parent, string name, string text, int size, Color c, TextAnchor align, bool shadow = true)
        {
            var r = Rect(parent, name);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                var o = r.gameObject.AddComponent<Outline>();
                o.effectColor = Palette.WithAlpha(Palette.UiDark, 0.75f);
                o.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        Button MakeButton(Transform parent, string text, Vector2 pos, System.Action onClick)
        {
            var bg = Img(parent, "Btn_" + text, Palette.WithAlpha(Palette.UiDark, 0.9f));
            bg.raycastTarget = true;
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(360, 64));
            var b = bg.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Palette.WithAlpha(Palette.UiDark, 0.9f);
            cb.highlightedColor = Palette.AccentDim;
            cb.selectedColor = Palette.AccentDim;
            cb.pressedColor = Palette.Accent;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.onClick.AddListener(() => onClick());
            var edge = Img(bg.transform, "Edge", Palette.Accent);
            Place(edge.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6, 64), new Vector2(0f, 0.5f));
            var t = Label(bg.transform, "Text", text, 28, Palette.UiLight, TextAnchor.MiddleCenter, false);
            Stretch(t.rectTransform);
            return b;
        }

        Slider MakeSlider(Transform parent, string label, Vector2 pos, float value, System.Action<float> onChange)
        {
            var row = Rect(parent, "Slider_" + label);
            Place(row, new Vector2(0.5f, 0.5f), pos, new Vector2(520, 44));
            var l = Label(row, "Label", label, 24, Palette.UiLight, TextAnchor.MiddleLeft, false);
            Place(l.rectTransform, new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(160, 44), new Vector2(0f, 0.5f));

            var area = Rect(row, "Area");
            Place(area, new Vector2(0f, 0.5f), new Vector2(170, 0), new Vector2(340, 14), new Vector2(0f, 0.5f));
            var bg = Img(area, "Bg", Palette.WithAlpha(Palette.UiDark, 0.9f));
            Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            var fillArea = Rect(area, "FillArea"); Stretch(fillArea);
            var fill = Img(fillArea, "Fill", Palette.Accent); Stretch(fill.rectTransform);
            var handleArea = Rect(area, "HandleArea"); Stretch(handleArea);
            var handle = Img(handleArea, "Handle", Palette.UiLight);
            handle.rectTransform.sizeDelta = new Vector2(18, 30);
            handle.raycastTarget = true;

            var s = row.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f; s.maxValue = 1f; s.value = value;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        // ---------- 画面 ----------
        void BuildHUD(RectTransform root)
        {
            var r = Rect(root, "HUD"); Stretch(r);
            hudRoot = r.gameObject;
            hudGroup = hudRoot.AddComponent<CanvasGroup>();
            hudGroup.interactable = false; hudGroup.blocksRaycasts = false;
            hudGroup.alpha = 0f;
            Color a = Palette.Accent;

            timeText = Label(r, "Time", "00:00.00", 46, a, TextAnchor.MiddleCenter);
            Place(timeText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(400, 60));
            gatesText = Label(r, "Gates", "GATE 0/0", 24, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(gatesText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -92), new Vector2(400, 30));

            // 左：速度
            var spdLbl = Label(r, "SpdLbl", "SPD", 20, Palette.AccentDim, TextAnchor.MiddleLeft);
            Place(spdLbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(90, 60), new Vector2(200, 30), new Vector2(0f, 0.5f));
            speedText = Label(r, "Speed", "0", 44, a, TextAnchor.MiddleLeft);
            Place(speedText.rectTransform, new Vector2(0f, 0.5f), new Vector2(90, 20), new Vector2(260, 50), new Vector2(0f, 0.5f));
            var boostBg = Img(r, "BoostBg", Palette.WithAlpha(Palette.UiDark, 0.6f));
            Place(boostBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(90, -18), new Vector2(200, 10), new Vector2(0f, 0.5f));
            var bf = Img(boostBg.transform, "BoostFill", Palette.Flame);
            boostFill = bf.rectTransform;
            Place(boostFill, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0, 10), new Vector2(0f, 0.5f));
            gText = Label(r, "G", "1.0 G", 26, Palette.UiLight, TextAnchor.MiddleLeft);
            Place(gText.rectTransform, new Vector2(0f, 0.5f), new Vector2(90, -50), new Vector2(200, 30), new Vector2(0f, 0.5f));

            // 右：高度とレーダー天井バー
            var altLbl = Label(r, "AltLbl", "ALT", 20, Palette.AccentDim, TextAnchor.MiddleRight);
            Place(altLbl.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130, 60), new Vector2(200, 30), new Vector2(1f, 0.5f));
            altText = Label(r, "Alt", "0", 44, a, TextAnchor.MiddleRight);
            Place(altText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130, 20), new Vector2(260, 50), new Vector2(1f, 0.5f));
            aglText = Label(r, "Agl", "AGL 0", 22, Palette.UiLight, TextAnchor.MiddleRight);
            Place(aglText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130, -18), new Vector2(260, 30), new Vector2(1f, 0.5f));

            var bar = Img(r, "AltBar", Palette.WithAlpha(Palette.UiDark, 0.55f));
            Place(bar.rectTransform, new Vector2(1f, 0.5f), new Vector2(-80, 0), new Vector2(12, BarH), new Vector2(0.5f, 0.5f));
            float ceilY = world.radarCeiling / ceilingBarMax * BarH;
            var red = Img(bar.transform, "RadarZone", Palette.WithAlpha(Palette.Warn, 0.6f));
            Place(red.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, ceilY), new Vector2(12, BarH - ceilY), new Vector2(0.5f, 0f));
            var ceilLbl = Label(bar.transform, "RadarLbl", "RADAR", 16, Palette.Warn, TextAnchor.MiddleLeft);
            Place(ceilLbl.rectTransform, new Vector2(0.5f, 0f), new Vector2(14, ceilY), new Vector2(80, 20), new Vector2(0f, 0.5f));
            altMarkerImg = Img(bar.transform, "Marker", a);
            altMarker = altMarkerImg.rectTransform;
            Place(altMarker, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(30, 5));

            // 照準とゲートマーカー
            reticle = Rect(r, "Reticle");
            Place(reticle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            foreach (var (p, s) in new[] { (new Vector2(-14, 0), new Vector2(12, 2)), (new Vector2(14, 0), new Vector2(12, 2)), (new Vector2(0, -14), new Vector2(2, 12)) })
            {
                var t = Img(reticle, "Tick", Palette.WithAlpha(a, 0.85f));
                Place(t.rectTransform, new Vector2(0.5f, 0.5f), p, s);
            }
            gateMarkerImg = Img(r, "GateMarker", a);
            gateMarker = gateMarkerImg.rectTransform;
            Place(gateMarker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
            gateMarker.localRotation = Quaternion.Euler(0, 0, 45);
            gateDistText = Label(r, "GateDist", "", 20, a, TextAnchor.MiddleCenter);
            Place(gateDistText.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 26));

            warnText = Label(r, "Warn", "", 40, Palette.Warn, TextAnchor.MiddleCenter);
            Place(warnText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(900, 60));

            var tr = Rect(r, "Toast");
            Place(tr, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(1000, 50));
            toastGroup = tr.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastText = Label(tr, "Text", "", 32, Palette.UiLight, TextAnchor.MiddleCenter);
            Stretch(toastText.rectTransform);
        }

        void BuildTitle(RectTransform root)
        {
            var r = Rect(root, "Title"); Stretch(r);
            titleRoot = r.gameObject;
            var scrim = Img(r, "Scrim", Palette.WithAlpha(Palette.UiDark, 0.6f));
            Place(scrim.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(3000, 230));
            var name = Label(r, "Name", "CANYON RUN", 120, Palette.Accent, TextAnchor.MiddleCenter);
            Place(name.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0, 22), new Vector2(1400, 140));
            name.GetComponent<Outline>().effectDistance = new Vector2(4, -4);
            var sub = Label(r, "Sub", "L O W  -  A L T I T U D E    S T R I K E", 26, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(sub.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0, -70), new Vector2(1400, 40));
            promptText = Label(r, "Prompt", "P R E S S   A N Y   K E Y   /   A   B U T T O N", 30, Palette.WithAlpha(Palette.UiLight, 0.7f), TextAnchor.MiddleCenter);
            Place(promptText.rectTransform, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(1400, 50));

            // モード選択
            var modeBg = Img(r, "ModeBg", Palette.WithAlpha(Palette.UiDark, 0.55f));
            Place(modeBg.rectTransform, new Vector2(0.5f, 0.4f), new Vector2(0, -10), new Vector2(900, 120));
            modeText = Label(r, "Mode", "", 44, Palette.Accent, TextAnchor.MiddleCenter);
            Place(modeText.rectTransform, new Vector2(0.5f, 0.4f), new Vector2(0, 18), new Vector2(900, 56));
            modeDescText = Label(r, "ModeDesc", "", 22, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(modeDescText.rectTransform, new Vector2(0.5f, 0.4f), new Vector2(0, -38), new Vector2(900, 56));

            // 機体選択（中央は機体が見えるよう空けて、右側に置く）
            var acBg = Img(r, "AircraftBg", Palette.WithAlpha(Palette.UiDark, 0.55f));
            Place(acBg.rectTransform, new Vector2(1f, 0.32f), new Vector2(-60, 0), new Vector2(400, 176), new Vector2(1f, 0.5f));
            aircraftRow = acBg.gameObject;
            var acEdge = Img(acBg.transform, "Edge", Palette.Accent);
            Place(acEdge.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6, 176), new Vector2(0f, 0.5f));
            var acLbl = Label(acBg.transform, "AircraftLbl", "AIRCRAFT", 18, Palette.AccentDim, TextAnchor.MiddleCenter, false);
            Place(acLbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 64), new Vector2(400, 26));
            aircraftText = Label(acBg.transform, "Aircraft", "", 40, Palette.Accent, TextAnchor.MiddleCenter);
            Place(aircraftText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(400, 50));
            aircraftDescText = Label(acBg.transform, "AircraftDesc", "", 20, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(aircraftDescText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(400, 30));
            aircraftStatsText = Label(acBg.transform, "AircraftStats", "", 18, Palette.WithAlpha(Palette.UiLight, 0.85f), TextAnchor.MiddleCenter, false);
            Place(aircraftStatsText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -56), new Vector2(400, 28));

            helpText = Label(r, "Help", "", 20, Palette.WithAlpha(Palette.UiLight, 0.8f), TextAnchor.MiddleCenter);
            Place(helpText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 90), new Vector2(1800, 125));
        }

        // タイトルのモード表示を更新する
        public void SetTitleMode(GameMode mode, float bestTime, float bestDistance)
        {
            bool endless = mode == GameMode.Endless;
            modeText.text = endless ? "◀   ENDLESS   ▶" : "◀   TIME ATTACK   ▶";
            string best = endless
                ? (bestDistance > 0f ? FmtDist(bestDistance) : "---")
                : (bestTime > 0f ? Fmt(bestTime) : "--:--.--");
            modeDescText.text = (endless ? "終わりのない峡谷を、落ちずにどこまで飛べるか" : "決められたコースを最速で駆け抜けろ")
                                + $"\n<color=#{ColorUtility.ToHtmlStringRGB(Palette.SandPale)}>BEST  {best}</color>";
            string rule = endless
                ? "峡谷はどこまでも続き、進むほど狭くなる。墜落かレーダー探知（高度 " + world.radarCeiling.ToString("0") + "m 超え）で終了。"
                : "ゲートをくぐって峡谷を抜けろ。高度 " + world.radarCeiling.ToString("0") + "m を超えるとレーダーに探知される。最後は急上昇で尾根を越えろ。";
            helpText.text =
                "モード切替:  ←→・A/D  /  十字キー・左スティック左右      機体切替:  ↑↓・W/S  /  十字キー・左スティック上下\n" +
                "キーボード:  W/S・↑↓ ピッチ（S=機首上げ）   A/D・←→ ロール   Q/E ヨー   Shift/Space ブースト   Ctrl 減速   Esc ポーズ\n" +
                "コントローラー:  左スティック/十字キー ピッチ・ロール   LB/RB・右スティック ヨー   RT/A ブースト   LT/X 減速   Start ポーズ\n" +
                rule;
        }

        // タイトルの機体表示を更新する
        public void SetTitleAircraft(AircraftRoster roster)
        {
            bool show = roster != null && roster.Count > 0;
            aircraftRow.SetActive(show);
            if (!show) return;
            var a = roster.Current;
            aircraftText.text = roster.Count > 1 ? $"▲   {a.displayName}   ▼" : a.displayName;
            aircraftDescText.text = $"{a.description}    <color=#{ColorUtility.ToHtmlStringRGB(Palette.SandPale)}>{roster.Index + 1} / {roster.Count}</color>";
            var s = a.stats;
            aircraftStatsText.text = $"最高速 {s.boostSpeed * 1.944f:0}KT  ピッチ {s.pitchRate:0}  ロール {s.rollRate:0}";
        }

        public static string FmtDist(float m) => m >= 1000f ? $"{m / 1000f:0.00} KM" : $"{m:0} M";

        void BuildPause(RectTransform root)
        {
            var r = Rect(root, "Pause"); Stretch(r);
            pauseRoot = r.gameObject;
            var scrim = Img(r, "Scrim", Palette.WithAlpha(Palette.UiDark, 0.72f));
            scrim.raycastTarget = true;
            Stretch(scrim.rectTransform);
            var t = Label(r, "Title", "PAUSED", 80, Palette.Accent, TextAnchor.MiddleCenter);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(800, 100));
            pauseFirst = MakeButton(r, "RESUME", new Vector2(0, 120), () => GameManager.Instance.Pause(false)).gameObject;
            MakeButton(r, "RESTART", new Vector2(0, 40), () => GameManager.Instance.Retry());
            MakeButton(r, "TITLE", new Vector2(0, -40), () => GameManager.Instance.BackToTitle());
            MakeSlider(r, "SFX", new Vector2(0, -150), GameAudio.SfxGain, v => GameAudio.SfxGain = v);
            MakeSlider(r, "AMBIENT", new Vector2(0, -205), GameAudio.MusicGain, v => GameAudio.MusicGain = v);
            pauseRoot.SetActive(false);
        }

        void BuildEnd(RectTransform root)
        {
            var r = Rect(root, "End"); Stretch(r);
            endRoot = r.gameObject;
            var scrim = Img(r, "Scrim", Palette.WithAlpha(Palette.UiDark, 0.65f));
            scrim.raycastTarget = true;
            Stretch(scrim.rectTransform);
            endBanner = Rect(r, "Banner");
            Place(endBanner, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1400, 120));
            endTitle = Label(endBanner, "Title", "", 96, Palette.Accent, TextAnchor.MiddleCenter);
            Stretch(endTitle.rectTransform);
            endTitle.GetComponent<Outline>().effectDistance = new Vector2(4, -4);
            endReason = Label(r, "Reason", "", 30, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(endReason.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1400, 40));
            endStats = Label(r, "Stats", "", 30, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(endStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1400, 130));
            MakeButton(r, "RETRY  [R / A]", new Vector2(-200, -120), () => GameManager.Instance.Retry());
            MakeButton(r, "TITLE  [T / B]", new Vector2(200, -120), () => GameManager.Instance.BackToTitle());
            // ハイスコアサーバへの送信状況（OnlineScore が書く）
            endOnline = Label(r, "Online", "", 26, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(endOnline.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -225), new Vector2(1400, 80));
            // unityroom ランキングへの送信状況（UnityroomScore が書く）
            endUnityroom = Label(r, "Unityroom", "", 24, Palette.UiLight, TextAnchor.MiddleCenter);
            Place(endUnityroom.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -290), new Vector2(1400, 40));
            endRoot.SetActive(false);
        }

        // ---------- 公開API ----------
        public void ShowTitle(bool on) => titleRoot.SetActive(on);
        public void ShowPause(bool on)
        {
            pauseRoot.SetActive(on);
            // ゲームパッドでメニュー操作できるよう、先頭のボタンを選択状態にする
            var es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(on ? pauseFirst : null);
        }
        public void HideEnd()
        {
            endRoot.SetActive(false);
            endOnline.text = "";
            endUnityroom.text = "";
        }

        public void SetUnityroomStatus(string text, bool ok = false)
        {
            endUnityroom.text = text;
            endUnityroom.color = ok ? Palette.Accent : Palette.UiLight;
        }

        public void SetOnlineStatus(string text, bool ok = false)
        {
            endOnline.text = text;
            endOnline.color = ok ? Palette.Accent : Palette.UiLight;
        }

        public void ShowHUD(bool on)
        {
            hudRoot.SetActive(true);
            StartCoroutine(Ease.Tween(0.3f, t => hudGroup.alpha = on ? t : 1f - t, Ease.OutCubic));
            if (!on) toastGroup.alpha = 0f;
        }

        public void ShowEnd(Outcome o, float total, float best, bool newBest, int passed, int gates, int missed, float penalty)
        {
            endRoot.SetActive(true);
            bool ok = o == Outcome.Success;
            endTitle.text = ok ? "MISSION COMPLETE" : "MISSION FAILED";
            endTitle.color = ok ? Palette.Accent : Palette.Warn;
            endReason.text = o switch
            {
                Outcome.Success => "尾根を越えて離脱成功",
                Outcome.Crashed => "墜落 — 地形に接触した",
                Outcome.Detected => "レーダーに探知された — 高度を下げろ",
                _ => ""
            };
            string bestStr = best > 0f ? Fmt(best) : "--:--.--";
            endStats.text = ok
                ? $"TIME  {Fmt(total)}{(newBest ? "   NEW BEST!" : "")}\nGATES  {passed}/{gates}   MISSED  {missed} (+{missed * penalty:0}s)\nBEST  {bestStr}"
                : $"GATES  {passed}/{gates}\nBEST  {bestStr}";
            // マイルストーン演出：フラッシュ → バナーが跳ねて出る
            Flash(ok ? Palette.Accent : Palette.Warn, 0.4f);
            endBanner.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.35f, t => endBanner.localScale = Vector3.one * t, Ease.OutBack));
        }

        public void ShowEndEndless(Outcome o, float distance, float bestDistance, bool newBest, float time, int passed)
        {
            endRoot.SetActive(true);
            endTitle.text = newBest ? "NEW RECORD!" : "RUN OVER";
            endTitle.color = newBest ? Palette.Accent : Palette.Warn;
            endReason.text = o switch
            {
                Outcome.Crashed => "墜落 — 地形に接触した",
                Outcome.Detected => "レーダーに探知された — 高度を下げろ",
                _ => ""
            };
            endStats.text = $"DISTANCE  {FmtDist(distance)}{(newBest ? "   NEW BEST!" : "")}\n" +
                            $"TIME  {Fmt(time)}   GATES  {passed}\n" +
                            $"BEST  {(bestDistance > 0f ? FmtDist(bestDistance) : "---")}";
            Flash(newBest ? Palette.Accent : Palette.Warn, 0.4f);
            endBanner.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.35f, t => endBanner.localScale = Vector3.one * t, Ease.OutBack));
        }

        public static string Fmt(float t)
        {
            int m = (int)(t / 60f);
            return $"{m:00}:{t - m * 60f:00.00}";
        }

        public void Toast(string msg, Color c, float hold)
        {
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastCo(msg, c, hold));
        }

        IEnumerator ToastCo(string msg, Color c, float hold)
        {
            toastText.text = msg; toastText.color = c;
            var rt = (RectTransform)toastGroup.transform;
            yield return Ease.Tween(0.2f, t => { toastGroup.alpha = t; rt.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, t); }, Ease.OutBack, unscaled: false);
            yield return new WaitForSeconds(hold);
            yield return Ease.Tween(0.4f, t => toastGroup.alpha = 1f - t, Ease.OutCubic, unscaled: false);
        }

        public void Flash(Color c, float alpha)
        {
            if (flashCo != null) StopCoroutine(flashCo);
            flashCo = StartCoroutine(Ease.Tween(0.25f, t => flash.color = Palette.WithAlpha(c, alpha * (1f - t)), Ease.OutCubic));
        }

        public void GatePop()
        {
            if (popCo != null) StopCoroutine(popCo);
            var rt = gatesText.rectTransform;
            popCo = StartCoroutine(Ease.Tween(0.25f, t => rt.localScale = Vector3.one * (1f + 0.35f * (1f - t)), Ease.OutBack, unscaled: false));
        }

        public IEnumerator Fade(float to, float dur)
        {
            float from = fade.color.a;
            fade.raycastTarget = to > 0.5f;
            yield return Ease.Tween(dur, t => fade.color = Palette.WithAlpha(Palette.UiDark, Mathf.Lerp(from, to, t)), Ease.OutCubic);
        }

        // ---------- 毎フレーム ----------
        void Update()
        {
            if (titleRoot.activeSelf)
                promptText.color = Palette.WithAlpha(Palette.UiLight, 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f)));

            var gm = GameManager.Instance;
            if (gm == null || !hudRoot.activeSelf || hudGroup.alpha <= 0f) return;

            if (gm.Mode == GameMode.Endless)
            {
                timeText.text = $"{gm.Distance:0}<size=26> M</size>";
                gatesText.text = $"{Fmt(gm.RunTime)}    GATES {gm.GatesPassed}";
            }
            else
            {
                timeText.text = Fmt(gm.TotalTime);
                gatesText.text = $"GATE {Mathf.Min(gm.NextGate, world.Gates.Count)}/{world.Gates.Count}";
            }
            speedText.text = $"{jet.Speed * 1.944f:0}<size=22> KT</size>";
            altText.text = $"{jet.transform.position.y:0}<size=22> M</size>";
            aglText.text = jet.AGL < 30f ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.SandPale)}>LOW  AGL {jet.AGL:0}</color>" : $"AGL {jet.AGL:0}";
            gText.text = $"{jet.GForce:0.0} G";
            gText.color = jet.GForce > 6f ? Palette.Warn : Palette.UiLight;
            boostFill.sizeDelta = new Vector2(200f * jet.Throttle01, 10f);

            float y = Mathf.Clamp(jet.transform.position.y, 0f, ceilingBarMax) / ceilingBarMax * BarH;
            altMarker.anchoredPosition = new Vector2(0f, y);
            bool over = !gm.Finale && jet.transform.position.y > world.radarCeiling;
            altMarkerImg.color = over ? Palette.Warn : Palette.Accent;

            // 警告
            if (gm.State == GameState.Playing && over)
            {
                float left = Mathf.Max(0f, gm.radarGrace - gm.RadarExposure);
                warnText.text = $"RADAR WARNING  {left:0.0}";
                warnText.color = Palette.WithAlpha(Palette.Warn, Mathf.PingPong(Time.time * 6f, 1f) > 0.5f ? 1f : 0.35f);
            }
            else if (gm.State == GameState.Playing && gm.Finale)
            {
                warnText.text = $"PULL UP!  CLEAR {world.ClearAltitude:0} M";
                warnText.color = Palette.WithAlpha(Palette.Warn, Mathf.PingPong(Time.time * 4f, 1f) > 0.5f ? 1f : 0.5f);
            }
            else warnText.text = "";

            var cam = Camera.main;
            if (cam == null) return;
            Place2D(reticle, cam, jet.transform.position + jet.transform.forward * 600f, false);

            if (gm.NextGate < world.Gates.Count && gm.State == GameState.Playing)
            {
                var g = world.Gates[gm.NextGate];
                gateMarker.gameObject.SetActive(true);
                gateDistText.gameObject.SetActive(true);
                Vector2 p = Place2D(gateMarker, cam, g.transform.position, true);
                gateDistText.rectTransform.anchoredPosition = p + new Vector2(0, -30);
                float dist = Vector3.Distance(jet.transform.position, g.transform.position);
                gateDistText.text = g.IsTarget ? $"TARGET {dist:0}m" : $"{dist:0}m";
                gateMarkerImg.color = g.IsTarget ? Palette.Warn : Palette.Accent;
                gateDistText.color = gateMarkerImg.color;
            }
            else
            {
                gateMarker.gameObject.SetActive(false);
                gateDistText.gameObject.SetActive(false);
            }
        }

        // ワールド座標を画面上に置く。clamp=true なら画面外は端に寄せる
        Vector2 Place2D(RectTransform rt, Camera cam, Vector3 world, bool clamp)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var local);
            Vector2 half = canvasRect.rect.size * 0.5f - new Vector2(60f, 60f);
            if (clamp)
            {
                if (behind || Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y)
                {
                    float k = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(local.x), 0.01f), half.y / Mathf.Max(Mathf.Abs(local.y), 0.01f));
                    local *= Mathf.Min(k, 1f);
                    if (behind && local.sqrMagnitude < 1f) local = new Vector2(0f, -half.y);
                }
            }
            rt.anchoredPosition = local;
            return local;
        }
    }
}
