using System;
using System.Collections.Generic;
using UnityEngine;

namespace CanyonRun
{
    // 選べる機体の一覧。モデルはすべて Jet の子に置き、選んだ 1 機だけを表示する。
    // 機体ごとの性能はインスペクターの「Aircraft」リストで編集する（プレイ中に変えてもすぐ反映される）
    public class AircraftRoster : MonoBehaviour
    {
        [Serializable]
        public class Stats
        {
            [Header("速度 (m/s)")]
            [Tooltip("ブレーキ時の最低速度")] public float minSpeed = 75f;
            [Tooltip("何もしないときの巡航速度")] public float cruiseSpeed = 118f;
            [Tooltip("ブースト時の最高速度")] public float boostSpeed = 175f;
            [Tooltip("加速の強さ (m/s²)")] public float accel = 28f;
            [Tooltip("減速の強さ (m/s²)")] public float decel = 34f;

            [Header("旋回 (度/秒)")]
            [Tooltip("機首の上げ下げの速さ")] public float pitchRate = 78f;
            [Tooltip("横転の速さ")] public float rollRate = 200f;
            [Tooltip("左右に機首を振る速さ")] public float yawRate = 26f;
            [Tooltip("機体を傾けたときに自然に曲がる強さ")] public float bankTurnAssist = 32f;
            [Tooltip("操作への反応の速さ（大きいほどキビキビ）")] public float response = 7f;

            [Header("当たり判定")]
            [Tooltip("地形との衝突判定の半径 (m)")] public float collisionRadius = 2.4f;

            public void ApplyTo(JetController j)
            {
                j.minSpeed = minSpeed; j.cruiseSpeed = cruiseSpeed; j.boostSpeed = boostSpeed;
                j.accel = accel; j.decel = decel;
                j.pitchRate = pitchRate; j.rollRate = rollRate; j.yawRate = yawRate;
                j.bankTurnAssist = bankTurnAssist; j.response = response;
                j.collisionRadius = collisionRadius;
            }
        }

        [Serializable]
        public class Entry
        {
            public string displayName;
            public string description;
            public Transform model;
            [Tooltip("追従カメラ・タイトルカメラの距離の倍率（1 = 機体の大きさに合わせた自動）")]
            public float cameraDistance = 1f;
            public Stats stats = new();
        }

        public JetController jet;
        public JetFX fx;
        public List<Entry> aircraft = new();

        // 機体を選んだとき（プレイ中に性能を編集したときも）に呼ばれる
        public event Action<Entry> Selected;

        const string SaveKey = "CanyonRun.Aircraft";

        public int Index { get; private set; }
        public int Count => aircraft.Count;
        public Entry Current => aircraft.Count > 0 ? aircraft[Index] : null;

        void Awake()
        {
            if (!jet) jet = GetComponent<JetController>();
            if (!fx) fx = GetComponent<JetFX>();
            Select(PlayerPrefs.GetInt(SaveKey, 0), save: false);
        }

        void OnValidate()
        {
            // プレイ中にインスペクターで数値を変えたら、その場で反映する
            if (Application.isPlaying && jet != null && Current != null) Apply();
        }

        public void Cycle(int dir) => Select(Index + dir);

        public void Select(int index, bool save = true)
        {
            int n = aircraft.Count;
            if (n == 0) return;
            Index = ((index % n) + n) % n;
            for (int i = 0; i < n; i++)
                if (aircraft[i].model) aircraft[i].model.gameObject.SetActive(i == Index);
            if (fx) fx.SetModel(Current.model);
            Apply();
            if (save) { PlayerPrefs.SetInt(SaveKey, Index); PlayerPrefs.Save(); }
        }

        void Apply()
        {
            if (jet) Current.stats.ApplyTo(jet);
            Selected?.Invoke(Current);
        }
    }
}
