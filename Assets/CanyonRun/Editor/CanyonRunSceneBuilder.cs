using System.IO;
using CanyonRun;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Tools > Canyon Run > Build Scene で、ゲームのシーン一式を生成する
public static class CanyonRunSceneBuilder
{
    const string Root = "Assets/CanyonRun";
    const string ScenePath = Root + "/Scenes/CanyonRun.unity";
    const string DefaultJet = "Assets/LowPolyMiliteryVehicles/Prefabs/F35.prefab";

    // タイトルで選べる機体（SampleScene に置いてある機体と同じもの）。並び順 = 選択順
    static readonly (string path, string name, string desc)[] Aircraft =
    {
        ("Assets/LowPolyMiliteryVehicles/Prefabs/F35.prefab", "F-35", "ステルス戦闘機"),
        ("Assets/LowPolyMiliteryVehicles/Prefabs/Su57.prefab", "Su-57", "ステルス戦闘機"),
        ("Assets/Raptor3D/FA_N26/0_Prefabs/FA_N26_Color_3_Prefab.prefab", "FA-N26", "戦闘攻撃機"),
        ("Assets/LowPolyMiliteryVehicles/Prefabs/A10.prefab", "A-10", "対地攻撃機"),
        ("Assets/LowPolyMiliteryVehicles/Prefabs/Sr71.prefab", "SR-71", "高高度偵察機"),
        ("Assets/LowPolyMiliteryVehicles/Prefabs/B2.prefab", "B-2", "ステルス爆撃機"),
    };

    // 機体ごとの初期性能（あとは AircraftRoster のインスペクターで自由に調整する）
    static AircraftRoster.Stats DefaultStats(string name)
    {
        var s = new AircraftRoster.Stats();   // F-35 = 基準値
        switch (name)
        {
            case "Su-57":   // 速くて機敏
                s.minSpeed = 80f; s.cruiseSpeed = 125f; s.boostSpeed = 190f; s.accel = 30f;
                s.pitchRate = 84f; s.rollRate = 220f; s.yawRate = 28f;
                break;
            case "FA-N26":  // 小柄で横転が速い
                s.minSpeed = 78f; s.cruiseSpeed = 120f; s.boostSpeed = 180f;
                s.pitchRate = 82f; s.rollRate = 235f; s.response = 8f;
                break;
            case "A-10":    // 遅いが低速でよく曲がる
                s.minSpeed = 55f; s.cruiseSpeed = 95f; s.boostSpeed = 135f; s.accel = 22f; s.decel = 30f;
                s.pitchRate = 80f; s.rollRate = 160f; s.yawRate = 32f; s.bankTurnAssist = 38f;
                break;
            case "SR-71":   // とにかく速いが曲がりにくい
                s.minSpeed = 95f; s.cruiseSpeed = 150f; s.boostSpeed = 230f; s.accel = 34f; s.decel = 26f;
                s.pitchRate = 52f; s.rollRate = 120f; s.yawRate = 18f; s.bankTurnAssist = 26f; s.response = 5f;
                break;
            case "B-2":     // 重くて鈍い
                s.minSpeed = 70f; s.cruiseSpeed = 108f; s.boostSpeed = 150f; s.accel = 18f; s.decel = 24f;
                s.pitchRate = 50f; s.rollRate = 90f; s.yawRate = 20f; s.bankTurnAssist = 28f; s.response = 4.5f;
                break;
        }
        return s;
    }

    [MenuItem("Tools/Canyon Run/Build Scene")]
    public static void BuildMenu() => Build(DefaultJet);

    // シーン全体は作り直さず、開いている CanyonRun シーンの機体一覧だけを更新する
    [MenuItem("Tools/Canyon Run/Update Aircraft In Open Scene")]
    public static void UpdateAircraftMenu()
    {
        var jet = Object.FindAnyObjectByType<JetController>();
        if (jet == null) { Debug.LogError("[CanyonRun] JetController が見つかりません。CanyonRun シーンを開いてください。"); return; }
        var roster = SetupAircraft(jet.gameObject, jet.GetComponent<JetFX>(), DefaultJet);
        var gm = Object.FindAnyObjectByType<GameManager>();
        if (gm != null) { gm.roster = roster; EditorUtility.SetDirty(gm); }
        EditorSceneManager.MarkSceneDirty(jet.gameObject.scene);
        EditorSceneManager.SaveScene(jet.gameObject.scene);
        Debug.Log($"[CanyonRun] 機体 {roster.Count} 機を設定しました");
    }

    // ハイスコアサーバへの送信を、開いている CanyonRun シーンに追加する
    [MenuItem("Tools/Canyon Run/Setup Online Score In Open Scene")]
    public static void SetupOnlineMenu()
    {
        var gm = Object.FindAnyObjectByType<GameManager>();
        if (gm == null) { Debug.LogError("[CanyonRun] GameManager が見つかりません。CanyonRun シーンを開いてください。"); return; }
        SetupOnline(gm.gameObject, gm, gm.hud);
        EditorSceneManager.MarkSceneDirty(gm.gameObject.scene);
        EditorSceneManager.SaveScene(gm.gameObject.scene);
        Debug.Log("[CanyonRun] ハイスコア送信を設定しました（サーバと gameId は Game の HighScoreClient で変えられます）");
    }

    // HighScoreClient（通信）と OnlineScore（クリア時に送る）を Game に付ける。すでにあれば設定はそのまま
    public static OnlineScore SetupOnline(GameObject gameGo, GameManager gm, HUD hud)
    {
        var client = gameGo.GetComponent<HighScoreClient>();
        if (client == null)
        {
            client = gameGo.AddComponent<HighScoreClient>();
            client.gameId = 1;
        }
        var online = gameGo.GetComponent<OnlineScore>();
        if (online == null) online = gameGo.AddComponent<OnlineScore>();
        online.client = client;
        online.hud = hud;
        gm.online = online;
        // unityroom ランキング（HMAC キーは Game の UnityroomScore に貼る）
        var ur = gameGo.GetComponent<UnityroomScore>();
        if (ur == null) ur = gameGo.AddComponent<UnityroomScore>();
        ur.hud = hud;
        gm.unityroom = ur;
        EditorUtility.SetDirty(ur);
        EditorUtility.SetDirty(client);
        EditorUtility.SetDirty(online);
        EditorUtility.SetDirty(gm);
        return online;
    }

    // Jet の子に全機体を並べ、AircraftRoster に登録する（既存のモデルは置き換え）
    public static AircraftRoster SetupAircraft(GameObject jetGo, JetFX fx, string defaultPrefabPath)
    {
        var roster = jetGo.GetComponent<AircraftRoster>();
        if (roster == null) roster = jetGo.AddComponent<AircraftRoster>();

        // 古いモデルを外す（エフェクト類は実行時に作られるので、ここにあるのはモデルだけ）
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in jetGo.transform)
            if (PrefabUtility.IsAnyPrefabInstanceRoot(c.gameObject)) old.Add(c.gameObject);
        foreach (var o in old) Object.DestroyImmediate(o);

        var list = new System.Collections.Generic.List<(string path, string name, string desc)>(Aircraft);
        if (!list.Exists(a => a.path == defaultPrefabPath))
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(defaultPrefabPath);
            if (p != null) list.Insert(0, (defaultPrefabPath, p.name, ""));
        }

        // インスペクターで調整済みの性能・説明は、同じ名前の機体なら引き継ぐ
        var kept = new System.Collections.Generic.Dictionary<string, AircraftRoster.Entry>();
        foreach (var e in roster.aircraft)
            if (!string.IsNullOrEmpty(e.displayName) && e.stats != null) kept[e.displayName] = e;

        roster.jet = jetGo.GetComponent<JetController>();
        roster.fx = fx;
        roster.aircraft.Clear();
        foreach (var a in list)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(a.path);
            if (prefab == null) { Debug.LogWarning($"[CanyonRun] 機体が見つかりません: {a.path}"); continue; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Model_" + a.name;
            model.transform.SetParent(jetGo.transform, false);
            // 大きさはプレハブのまま（スケール 1）。中心だけ Jet の原点に合わせる
            var b = WorldBounds(model);
            model.transform.localPosition = -b.center;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            model.SetActive(a.path == defaultPrefabPath);

            AircraftRoster.Entry entry;
            if (kept.TryGetValue(a.name, out var prev))
                entry = new AircraftRoster.Entry { displayName = a.name, description = prev.description, cameraDistance = prev.cameraDistance, stats = prev.stats };
            else
            {
                entry = new AircraftRoster.Entry { displayName = a.name, description = a.desc, stats = DefaultStats(a.name) };
                // 当たり判定は機体の大きさから（全長と翼幅の短いほうの 15%）
                entry.stats.collisionRadius = Mathf.Round(Mathf.Min(b.size.z, b.size.x) * 0.15f * 10f) / 10f;
            }
            entry.model = model.transform;
            roster.aircraft.Add(entry);
        }

        var first = roster.aircraft.Find(e => e.model.gameObject.activeSelf) ?? roster.aircraft[0];
        first.model.gameObject.SetActive(true);
        if (fx != null) { fx.model = first.model; EditorUtility.SetDirty(fx); }
        EditorUtility.SetDirty(roster);
        return roster;
    }

    public static string Build(string jetPrefabPath)
    {
        foreach (var d in new[] { "Materials", "Scenes", "Settings", "Textures" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{d}")) AssetDatabase.CreateFolder(Root, d);

        // ---- アセット ----
        var soft = SoftTexture();
        var rock = LitMaterial("CanyonRock", Color.white, 0.06f, false, Color.black);
        var gate = LitMaterial("Gate", Palette.Accent, 0.4f, true, Palette.Accent * 2f);
        var pAlpha = ParticleMaterial("ParticleAlpha", soft, false, Color.white);
        var pAdd = ParticleMaterial("ParticleAdditive", soft, true, new Color(2f, 2f, 2f, 1f));
        var sky = SkyboxMaterial();
        var profile = VolumeProfileAsset();
        var shake = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/6D Shake.asset");

        // ---- シーン ----
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 光：西に傾いた低い太陽（南北に走る谷を横から照らす）
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.SunLight;
        sun.intensity = 1.5f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        sunGo.transform.rotation = Quaternion.Euler(26f, 72f, 0f);

        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.AmbientSky;
        RenderSettings.ambientEquatorColor = Palette.AmbientEq;
        RenderSettings.ambientGroundColor = Palette.AmbientGnd;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Palette.Haze;
        RenderSettings.fogStartDistance = 700f;
        RenderSettings.fogEndDistance = 7000f;

        var volGo = new GameObject("Global Volume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = 9000f;
        cam.nearClipPlane = 0.5f;
        cam.fieldOfView = 60f;
        camGo.AddComponent<AudioListener>();
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camGo.AddComponent<CinemachineBrain>();

        // 機体
        var jetGo = new GameObject("Jet");
        var jet = jetGo.AddComponent<JetController>();
        var fx = jetGo.AddComponent<JetFX>();
        var roster = SetupAircraft(jetGo, fx, jetPrefabPath);
        fx.particleAlpha = pAlpha;
        fx.particleAdditive = pAdd;
        fx.trailMaterial = pAlpha;

        // ゲーム
        var gameGo = new GameObject("Game");
        var world = gameGo.AddComponent<CanyonWorld>();
        world.rockMaterial = rock;
        world.gateMaterial = gate;
        var audio = gameGo.AddComponent<GameAudio>();
        var hud = gameGo.AddComponent<HUD>();
        hud.jet = jet; hud.world = world;
        var cams = gameGo.AddComponent<CameraDirector>();
        cams.jet = jet; cams.shakeProfile = shake;
        var gm = gameGo.AddComponent<GameManager>();
        gm.world = world; gm.jet = jet; gm.fx = fx; gm.cams = cams; gm.sound = audio; gm.hud = hud; gm.roster = roster;
        SetupOnline(gameGo, gm, hud);

        EditorSceneManager.SaveScene(scene, ScenePath);

        // ビルド設定の先頭に追加
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path == ScenePath);
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();

        AssetDatabase.SaveAssets();
        Debug.Log($"[CanyonRun] シーンを生成: {ScenePath}（機体 {roster.Count} 機）");
        return ScenePath;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        b.center -= go.transform.parent ? go.transform.parent.position : Vector3.zero;
        return b;
    }

    static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a != null) return a;
        a = create();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    static Material LitMaterial(string name, Color baseColor, float smooth, bool emissive, Color emission)
    {
        var m = LoadOrCreate($"{Root}/Materials/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", smooth);
        if (emissive)
        {
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            m.EnableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ParticleMaterial(string name, Texture2D tex, bool additive, Color tint)
    {
        var m = LoadOrCreate($"{Root}/Materials/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Surface", 1f);            // Transparent
        m.SetFloat("_Blend", additive ? 2f : 0f); // Additive / Alpha
        BaseShaderGUI.SetMaterialKeywords(m, null, ParticleGUI.SetMaterialKeywords);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material SkyboxMaterial()
    {
        var m = LoadOrCreate($"{Root}/Materials/Sky.mat", () => new Material(Shader.Find("Skybox/Procedural")));
        m.SetColor("_SkyTint", Palette.SkyTop);
        m.SetColor("_GroundColor", Palette.Haze);
        m.SetFloat("_AtmosphereThickness", 1.25f);
        m.SetFloat("_Exposure", 1.15f);
        m.SetFloat("_SunSize", 0.05f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D SoftTexture()
    {
        string path = $"{Root}/Textures/SoftParticle.png";
        if (!File.Exists(path))
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static VolumeProfile VolumeProfileAsset()
    {
        string path = $"{Root}/Settings/CanyonVolume.asset";
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);

        var tone = p.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        var bloom = p.Add<Bloom>(true);
        bloom.intensity.Override(0.4f);
        bloom.threshold.Override(1.1f);
        bloom.scatter.Override(0.6f);
        var vig = p.Add<Vignette>(true);
        vig.intensity.Override(0.22f);
        vig.color.Override(Palette.RockShadow);
        var ca = p.Add<ColorAdjustments>(true);
        ca.saturation.Override(10f);
        ca.contrast.Override(8f);
        ca.postExposure.Override(0.15f);
        var wb = p.Add<WhiteBalance>(true);
        wb.temperature.Override(8f);

        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        EditorUtility.SetDirty(p);
        return p;
    }
}
