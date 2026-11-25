using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 画面の操作。数字を入れて「送信」を押すと、スコアをサーバに送って結果を表示する。
/// はじめて送るときは、名前入力ダイアログ（NameInputView）で名前を聞いて、プレイヤー登録をしてから送る。
/// </summary>
public class ScoreSender : MonoBehaviour
{
    const int NameMaxLength = 32;   // サーバの players.name と同じ

    public HighScoreClient client;
    public InputField scoreInput;
    public Button sendButton;
    public Text resultText;

    void Start()
    {
        sendButton.onClick.AddListener(OnClickSend);

        if (client.IsRegistered())
            resultText.text = "プレイヤー: " + PlayerId.GetName() + "\nID: " + PlayerId.Get();
        else
            resultText.text = "はじめてスコアを送るときに、名前を登録します";
    }

    void OnClickSend()
    {
        int score;
        if (!int.TryParse(scoreInput.text, out score))
        {
            resultText.text = "スコアに数字を入れてください";
            return;
        }

        sendButton.interactable = false;   // 送っている間は押せないようにする

        if (client.IsRegistered())
            Send(score);
        else
            AskName(score);
    }

    // ===== はじめてのとき：名前を聞いて登録してから送る =====

    void AskName(int score)
    {
        resultText.text = "名前を入れてください";

        NameInputView.Show(new NameInputViewOptions
        {
            titleCopyString = "名前の登録",
            bodyCopyString  = "ランキングに出す名前を入れてください。\n（" + NameMaxLength + "文字まで・あとから変えられません）",
            placeholder     = "名前",
            defaultText     = PlayerId.GetName(),   // 前に別のサーバで登録した名前があれば入れておく
            characterLimit  = NameMaxLength,

            okButtonTitle    = "登録して送信",
            okButtonDelegate = (playerName) => Register(playerName, score),

            cancelButtonTitle    = "やめる",
            cancelButtonDelegate = () =>
            {
                sendButton.interactable = true;
                resultText.text = "スコアは送っていません";
            },
        });
    }

    void Register(string playerName, int score)
    {
        resultText.text = "プレイヤーを登録しています…";
        StartCoroutine(client.RegisterPlayer(playerName, (success, message) =>
        {
            if (!success)
            {
                sendButton.interactable = true;
                resultText.text = "スコアは送っていません";
                AlertView.Show(new AlertViewOptions
                {
                    titleCopyString = "登録できませんでした",
                    bodyCopyString  = message,
                    okButtonTitle   = "OK",
                });
                return;
            }

            Debug.Log("[HighScore] " + message);
            Send(score);
        }));
    }

    // ===== スコアを送る =====

    void Send(int score)
    {
        resultText.text = "送信中…";
        StartCoroutine(client.SendScore(score, OnScoreSent));
    }

    void OnScoreSent(ScoreResponse response, string error)
    {
        sendButton.interactable = true;

        if (error != null)
        {
            resultText.text = "送信できませんでした: " + error;
            return;
        }

        string text = PlayerId.GetName() + " のスコアを登録しました（" + response.game.name + "）\n";
        text += "スコア: " + response.score.score + "　→ " + response.rank + " 位 / " + response.player_count + " 人中\n";

        if (response.is_new_best)
        {
            if (response.has_previous_best)
                text += "自己ベスト更新！（前回 " + response.previous_best + "）\n";
            else
                text += "はじめてのスコアです\n";
        }
        else
        {
            text += "自己ベスト: " + response.best + "（" + response.best_rank + " 位）\n";
        }

        text += "登録日時: " + ToLocalTime(response.score.created);
        resultText.text = text;
    }

    // サーバの日時（世界標準時）を、この端末の時刻に直して表示用の文字にする
    string ToLocalTime(string serverTime)
    {
        DateTimeOffset time = DateTimeOffset.Parse(serverTime, CultureInfo.InvariantCulture);
        return time.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss");
    }
}
