using System;
using UnityEngine;

/// <summary>
/// この端末のプレイヤー ID（uuid）と名前。
/// ・ID は初めて起動したときに作って PlayerPrefs に保存し、そのあとはずっと同じものを使う
/// ・「登録済みか」はサーバごとに覚える（接続先を変えたら、そのサーバにはもう一度登録する）
/// </summary>
public static class PlayerId
{
    const string IdKey = "player_id";
    const string NameKey = "player_name";
    const string RegisteredKeyPrefix = "player_registered:";   // うしろにサーバの URL をつける

    // プレイヤー ID。まだなければ作って保存する
    public static string Get()
    {
        string id = PlayerPrefs.GetString(IdKey, "");
        if (id == "")
        {
            id = Guid.NewGuid().ToString();   // 例: 3f2b8c1e-5d7a-4e0b-9c61-2a8f4d7e1b90
            PlayerPrefs.SetString(IdKey, id);
            PlayerPrefs.Save();
        }
        return id;
    }

    // 登録した名前（まだなら空）
    public static string GetName()
    {
        return PlayerPrefs.GetString(NameKey, "");
    }

    // そのサーバへの登録が済んでいるか
    public static bool IsRegistered(string serverUrl)
    {
        return PlayerPrefs.GetInt(RegisteredKeyPrefix + serverUrl, 0) == 1;
    }

    // 登録できたら呼ぶ。名前はサーバが返してきたものを保存する
    public static void MarkRegistered(string serverUrl, string playerName)
    {
        PlayerPrefs.SetInt(RegisteredKeyPrefix + serverUrl, 1);
        PlayerPrefs.SetString(NameKey, playerName);
        PlayerPrefs.Save();
    }
}
