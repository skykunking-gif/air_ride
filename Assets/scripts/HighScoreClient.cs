using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// ハイスコアのサーバ（CakePHP）とやりとりする。
/// ・RegisterPlayer … 名前を決めてプレイヤーを登録する（uuid は PlayerId が作る）
/// ・SendScore      … スコアを送って、順位や自己ベストを受け取る（先に登録しておくこと）
/// 名前を聞く画面は ScoreSender が出す。このクラスは通信だけをする。
/// </summary>
public class HighScoreClient : MonoBehaviour
{
    [Tooltip("サーバの URL（最後の / はつけない）")]
    public string serverUrl = "https://okmt.cake.kda-games.site";

    [Tooltip("ゲームの番号（サーバの games テーブルの id）")]
    public int gameId = 1;

    // このサーバに、もうプレイヤー登録をしたか
    public bool IsRegistered()
    {
        return PlayerId.IsRegistered(serverUrl);
    }

    // プレイヤーを登録する。終わったら onDone(成功したか, メッセージ) を呼ぶ
    // すでに同じ ID で登録されていたら、サーバは登録済みの名前を返してくる（名前は変わらない）
    public IEnumerator RegisterPlayer(string playerName, Action<bool, string> onDone)
    {
        PlayerRequest request = new PlayerRequest();
        request.id = PlayerId.Get();
        request.name = playerName;

        string json = null;
        string error = null;
        yield return Post("/api/players.json", JsonUtility.ToJson(request), (body, err) => { json = body; error = err; });

        if (error != null)
        {
            onDone(false, error);
            yield break;
        }

        PlayerResponse response = JsonUtility.FromJson<PlayerResponse>(json);
        PlayerId.MarkRegistered(serverUrl, response.player.name);

        if (response.is_new)
            onDone(true, response.player.name + " で登録しました");
        else
            onDone(true, "登録済みのプレイヤーです（" + response.player.name + "）");
    }

    // スコアを送る。終わったら onDone(返事, エラー) を呼ぶ（成功したらエラーは null）
    public IEnumerator SendScore(int score, Action<ScoreResponse, string> onDone)
    {
        if (!IsRegistered())
        {
            onDone(null, "先にプレイヤーの登録をしてください");
            yield break;
        }

        ScoreRequest request = new ScoreRequest();
        request.player_id = PlayerId.Get();
        request.game_id = gameId;
        request.score = score;

        string json = null;
        string error = null;
        yield return Post("/api/scores.json", JsonUtility.ToJson(request), (body, err) => { json = body; error = err; });

        if (error != null)
        {
            onDone(null, error);
            yield break;
        }

        onDone(JsonUtility.FromJson<ScoreResponse>(json), null);
    }

    // JSON を POST する。終わったら onDone(返ってきた JSON, エラー) を呼ぶ
    IEnumerator Post(string path, string json, Action<string, string> onDone)
    {
        using (UnityWebRequest www = UnityWebRequest.Post(serverUrl + path, json, "application/json"))
        {
            yield return www.SendWebRequest();

            string body = www.downloadHandler.text;
            Debug.Log($"[HighScore] {path} → {www.responseCode}\n{body}");

            if (www.result == UnityWebRequest.Result.Success)
            {
                onDone(body, null);
            }
            else if (www.result == UnityWebRequest.Result.ProtocolError && body.StartsWith("{"))
            {
                // サーバが理由を JSON で返してきた（422 / 404 など）
                ErrorResponse error = JsonUtility.FromJson<ErrorResponse>(body);
                onDone(null, error.message);
            }
            else
            {
                // つながらなかった・サーバの中でエラーになった など
                onDone(null, "通信エラー: " + www.error);
            }
        }
    }
}
