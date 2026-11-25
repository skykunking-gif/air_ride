using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// unityroom に上げるための WebGL ビルドを作る。
// メニュー「CanyonRun > unityroom 用にビルド」で、設定を unityroom 向けにしてから
// Builds/unityroom にビルドする。アップロードするのは Builds/unityroom/Build の中の 4 つのファイル:
//   *.loader.js / *.data.gz / *.framework.js.gz / *.wasm.gz
public static class UnityroomBuild
{
    const string OutputDir = "Builds/unityroom";
    const string ScenePath = "Assets/CanyonRun/Scenes/CanyonRun.unity";

    [MenuItem("CanyonRun/unityroom 用にビルド")]
    public static void BuildMenu()
    {
        Build();
    }

    [MenuItem("CanyonRun/unityroom 用の設定だけ適用")]
    public static void ApplySettings()
    {
        // unityroom はサーバ側で gzip のファイルをそのまま配信するので、
        // 圧縮は Gzip・Decompression Fallback はオフにする
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = false;
        // ファイル名をハッシュにすると、アップロードのたびに名前が変わってわかりにくいのでオフ
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.template = "APPLICATION:Default";
        // unityroom の標準の画面サイズ（管理画面の設定と合わせる）
        PlayerSettings.defaultWebScreenWidth = 960;
        PlayerSettings.defaultWebScreenHeight = 600;

        AssetDatabase.SaveAssets();
        Debug.Log("[unityroom] WebGL の設定を unityroom 向けにしました（Gzip / Decompression Fallback オフ / 960x600）");
    }

    public static bool Build()
    {
        ApplySettings();

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                Debug.LogError("[unityroom] WebGL に切り替えられませんでした。Unity Hub で WebGL Build Support を入れてください");
                return false;
            }
        }

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },   // ゲーム本体のシーンだけ入れる
            locationPathName = OutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        if (summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[unityroom] ビルド失敗: {summary.result}（エラー {summary.totalErrors} 件）");
            return false;
        }

        string buildDir = Path.Combine(OutputDir, "Build");
        var files = Directory.GetFiles(buildDir)
            .Select(f => $"  {Path.GetFileName(f)}  ({new FileInfo(f).Length / 1024f / 1024f:0.0} MB)");
        Debug.Log($"[unityroom] ビルド成功（{summary.totalSize / 1024f / 1024f:0.0} MB, {summary.totalTime.TotalSeconds:0} 秒）\n" +
                  $"unityroom にアップロードするファイル（{Path.GetFullPath(buildDir)}）:\n" + string.Join("\n", files));
        EditorUtility.RevealInFinder(buildDir);
        return true;
    }
}
