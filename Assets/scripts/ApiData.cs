using System;

// サーバとやりとりする JSON の形。
// JsonUtility は「変数の名前」と「JSON のキーの名前」が同じものを結びつけるので、
// サーバに合わせて player_id のような名前にしている。

// ---------- 送るデータ ----------

[Serializable]
public class PlayerRequest
{
    public string id;
    public string name;
}

[Serializable]
public class ScoreRequest
{
    public string player_id;
    public int game_id;
    public int score;
}

// ---------- 返ってくるデータ ----------

// POST /api/players.json の返事
[Serializable]
public class PlayerResponse
{
    public bool success;
    public bool is_new;          // 今回はじめて登録したか（false なら登録済みだった）
    public PlayerData player;
}

[Serializable]
public class PlayerData
{
    public string id;
    public string name;
    public string created;       // 登録日時（例: 2026-11-17T04:39:05+00:00）
}

// POST /api/scores.json の返事
[Serializable]
public class ScoreResponse
{
    public bool success;
    public ScoreData score;
    public GameData game;
    public int rank;             // 今回のスコアは、ユーザーごとの自己ベストの中で何位か（同点は上の順位）
    public int best;             // 自己ベスト（今回のスコアを含む）
    public int best_rank;        // 自己ベストの順位
    public bool is_new_best;     // 自己ベストを更新したか（初めてのスコアも true）
    public bool has_previous_best; // 前の自己ベストがあったか
    public int previous_best;    // 前の自己ベスト（なかったときは 0）
    public int player_count;     // このゲームにスコアを登録したことのある人数
}

[Serializable]
public class ScoreData
{
    public int id;
    public int score;
    public string created;       // 登録日時（例: 2026-11-17T04:39:06+00:00）
}

[Serializable]
public class GameData
{
    public int id;
    public string name;
}

// 失敗したときの返事（422 / 404 など）
[Serializable]
public class ErrorResponse
{
    public bool success;
    public string message;       // 人が読む説明。細かい理由（errors）は形が決まっていないので受け取らない
}
