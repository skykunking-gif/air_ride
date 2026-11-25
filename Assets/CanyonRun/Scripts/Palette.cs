using UnityEngine;

namespace CanyonRun
{
    // アートバイブル（全色の唯一の出どころ）
    // スタイル: 夕方の砂漠峡谷を描くファセット調ローポリ。地層の縞が入った岩壁、パレットテクスチャのジェット、長い暖色の影。
    // ムード  : 西に傾いた低い太陽。谷底は青紫の影、遠景は砂色のもやに溶ける。
    public static class Palette
    {
        static Color H(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        // 地形
        public static readonly Color Sand        = H("#D9A066"); // 谷底・砂漠
        public static readonly Color SandPale    = H("#E8C08A"); // 台地の上面
        public static readonly Color StrataLight = H("#C97B4A"); // 地層（明）
        public static readonly Color StrataMid   = H("#A65A3A"); // 地層（中）
        public static readonly Color StrataDark  = H("#7A3F2E"); // 地層（暗）
        public static readonly Color Scrub       = H("#9A8A5A"); // 低木の緑褐色
        public static readonly Color RockShadow  = H("#4A2E3A"); // 影（青紫寄り）

        // 空・光
        public static readonly Color SkyTop      = H("#4F7DB3");
        public static readonly Color Haze        = H("#E6C29C"); // フォグ・地平線
        public static readonly Color SunLight    = H("#FFD7A3");
        public static readonly Color AmbientSky  = H("#8FB0D6");
        public static readonly Color AmbientEq   = H("#C99A7E");
        public static readonly Color AmbientGnd  = H("#5A3A34");

        // UI / アクセント
        public static readonly Color Accent      = H("#5CFFC8"); // ゲート・HUD（岩の橙と補色）
        public static readonly Color AccentDim   = H("#2E8C72");
        public static readonly Color Warn        = H("#FF4D3A"); // レーダー警告・ターゲット
        public static readonly Color Flame       = H("#FF9A3C"); // アフターバーナー
        public static readonly Color UiDark      = H("#1E1A24");
        public static readonly Color UiLight     = H("#F4E9DA");
        public static readonly Color Vapor       = H("#F4EEE6");

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
