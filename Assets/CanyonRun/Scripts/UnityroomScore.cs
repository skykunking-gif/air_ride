using System;
using UnityEngine;
using Unityroom.Client;

namespace CanyonRun
{
    // unityroom のランキングにスコアを送る（unityroom-sdk の UnityroomClient を使う）
    // ・タイムアタック: クリアタイム（秒, ミス加算込み）をボード timeAttackBoardId に送る
    //     → unityroom の管理画面でこのボードは「小さい方が上位（昇順）」にしておく
    // ・エンドレス: 飛んだ距離（m）をボード endlessBoardId に送る（大きい方が上位）
    // ・unityroom 上で動いているときだけ送る（エディタや他のサイトでは API に届かないので送らない）
    public class UnityroomScore : MonoBehaviour
    {
        public HUD hud;

        [Tooltip("unityroom の「API キー」画面にある HMAC 認証用キー")]
        public string hmacKey = "";

        [Tooltip("タイムアタックのスコアボード番号（0 なら送らない）")]
        public int timeAttackBoardId = 1;

        [Tooltip("エンドレスのスコアボード番号（0 なら送らない）")]
        public int endlessBoardId = 2;

        UnityroomClient client;
        int serial;   // リトライなどで画面が変わったら、古い送信結果は表示しない

        void Awake()
        {
            if (string.IsNullOrWhiteSpace(hmacKey)) return;
            try
            {
                client = new UnityroomClient
                {
                    HmacKey = hmacKey.Trim(),
                    Timeout = TimeSpan.FromSeconds(15),
                };
            }
            catch (FormatException)
            {
                Debug.LogError("[unityroom] HMAC キーの形式が正しくありません。API キー画面からそのままコピーしてください");
                client = null;
            }
        }

        void OnDestroy()
        {
            client?.Dispose();
            client = null;
        }

        // タイムアタックをクリアしたとき（seconds はミス加算込みのタイム）
        public void SubmitTime(float seconds)
            => Submit(timeAttackBoardId, Mathf.Round(seconds * 1000f) / 1000f, $"{seconds:0.00} 秒");

        // エンドレスが終わったとき
        public void SubmitDistance(float meters)
            => Submit(endlessBoardId, Mathf.Floor(meters), $"{Mathf.Floor(meters):0} m");

        // リトライ・タイトルに戻るとき
        public void Clear() => serial++;

        async void Submit(int boardId, float score, string label)
        {
            if (boardId <= 0) return;
            int mine = ++serial;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (client == null)
            {
                Debug.LogWarning("[unityroom] HMAC キーが設定されていないので送信しません");
                return;
            }

            Show(mine, $"unityroom ランキングに {label} を送信中…");
            try
            {
                var res = await client.Scoreboards.SendAsync(new SendScoreRequest
                {
                    ScoreboardId = boardId,
                    Score = score,
                });
                Show(mine, res.ScoreUpdated
                    ? $"unityroom ランキング：{label} で記録を更新しました！"
                    : $"unityroom ランキングに送信しました（自己ベストは更新ならず）", ok: true);
            }
            catch (OperationCanceledException)
            {
                // シーン終了などで破棄されたとき
            }
            catch (UnityroomApiException ex)
            {
                Debug.LogWarning($"[unityroom] 送信失敗 code={ex.Code} type={ex.Type} {ex.Message}");
                Show(mine, $"unityroom ランキングに送れませんでした（{ex.Type}）");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[unityroom] 送信失敗: " + ex);
                Show(mine, "unityroom ランキングに送れませんでした");
            }
#else
            Debug.Log($"[unityroom] ボード {boardId} にスコア {score} を送る（unityroom 上の WebGL でだけ実際に送信します）");
            await System.Threading.Tasks.Task.CompletedTask;
#endif
        }

        void Show(int mine, string text, bool ok = false)
        {
            if (this == null || hud == null || mine != serial) return;
            hud.SetUnityroomStatus(text, ok);
        }
    }
}
