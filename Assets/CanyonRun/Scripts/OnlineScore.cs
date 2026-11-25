using UnityEngine;
using UnityEngine.InputSystem;

namespace CanyonRun
{
    // タイムアタックをクリアしたら、先生のハイスコアサーバ（HighScoreClient）にスコアを送る。
    // ・はじめての人は名前入力ダイアログ（NameInputView）で名前を聞いて、プレイヤー登録してから送る
    // ・サーバは「スコアが大きいほど上位」なので、タイムを点数に直して送る（速いほど高い点）
    // ・結果（順位・自己ベスト）はリザルト画面の下に出す。送れなかったら U キー / Y ボタンで送り直せる
    public class OnlineScore : MonoBehaviour
    {
        public HighScoreClient client;
        public HUD hud;

        [Tooltip("スコア = (この秒数 − クリアタイム) × 1000。この秒数より遅いと 1 点になる")]
        public float baseSeconds = 600f;

        const int NameMaxLength = 32;   // サーバの players.name と同じ

        // 名前入力中・送信中は true（その間はリザルト画面のキー操作を止める）
        public bool Busy { get; private set; }

        int pendingScore = -1;   // まだ送れていないスコア（なければ -1）
        bool canRetry;

        public static int ToScore(float seconds, float baseSeconds)
            => Mathf.Max(1, Mathf.RoundToInt((baseSeconds - seconds) * 1000f));

        // クリアしたときに GameManager から呼ぶ（totalTime はミス加算込みのタイム）
        public void Submit(float totalTime)
        {
            if (client == null) return;
            pendingScore = ToScore(totalTime, baseSeconds);
            Begin();
        }

        // リトライ・タイトルに戻るとき
        public void Clear()
        {
            pendingScore = -1;
            canRetry = false;
        }

        void Begin()
        {
            if (pendingScore < 0 || Busy) return;
            Busy = true;
            canRetry = false;
            if (client.IsRegistered()) Send();
            else AskName();
        }

        void Update()
        {
            if (!canRetry || Busy || !hud.EndVisible) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            if ((kb != null && kb.uKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame)) Begin();
        }

        // ===== はじめてのとき：名前を聞いて登録してから送る =====
        void AskName()
        {
            hud.SetOnlineStatus("ランキングに出す名前を入れてください");
            NameInputView.Show(new NameInputViewOptions
            {
                titleCopyString = "名前の登録",
                bodyCopyString = "ランキングに出す名前を入れてください。\n（" + NameMaxLength + "文字まで・あとから変えられません）",
                placeholder = "名前",
                defaultText = PlayerId.GetName(),
                characterLimit = NameMaxLength,
                okButtonTitle = "登録して送信",
                okButtonDelegate = Register,
                cancelButtonTitle = "やめる",
                cancelButtonDelegate = () => Fail("スコアは送っていません"),
            });
        }

        void Register(string playerName)
        {
            hud.SetOnlineStatus("プレイヤーを登録しています…");
            StartCoroutine(client.RegisterPlayer(playerName, (success, message) =>
            {
                if (!success) { Fail("登録できませんでした: " + message); return; }
                Debug.Log("[CanyonRun] " + message);
                Send();
            }));
        }

        // ===== スコアを送る =====
        void Send()
        {
            hud.SetOnlineStatus($"スコア {pendingScore} を送信中…");
            StartCoroutine(client.SendScore(pendingScore, OnSent));
        }

        void OnSent(ScoreResponse r, string error)
        {
            if (error != null) { Fail("送信できませんでした: " + error); return; }

            Busy = false;
            pendingScore = -1;
            string best = r.is_new_best
                ? (r.has_previous_best ? $"自己ベスト更新！（前回 {r.previous_best}）" : "はじめてのスコア！")
                : $"自己ベスト {r.best}（{r.best_rank} 位）";
            hud.SetOnlineStatus($"{PlayerId.GetName()}   SCORE {r.score.score}   →   {r.rank} 位 / {r.player_count} 人中\n{best}", ok: true);
        }

        void Fail(string message)
        {
            Busy = false;
            canRetry = true;
            hud.SetOnlineStatus(message + "\n[U / Y] で送り直す");
        }
    }
}
