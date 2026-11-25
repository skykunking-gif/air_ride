using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

// Built-in の Standard シェーダーのマテリアルを URP/Lit に一括変換する
public static class ConvertStandardToURP
{
    [MenuItem("Tools/Convert Standard Materials to URP")]
    public static void Convert()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogError("URP Lit shader が見つかりません");
            return;
        }

        int count = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null) continue;

            var name = mat.shader.name;
            if (name != "Standard" && name != "Standard (Specular setup)" && !name.StartsWith("Legacy Shaders/"))
                continue;

            Undo.RecordObject(mat, "Convert to URP");

            // 変換前の値を退避
            var mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            var mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
            var mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
            var color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            var smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.5f;
            var mode = mat.HasProperty("_Mode") ? (int)mat.GetFloat("_Mode") : 0;
            var emissionOn = mat.IsKeywordEnabled("_EMISSION");
            var emissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

            mat.shader = lit; // 同名プロパティ(_BumpMap, _Metallic, _OcclusionMap, _EmissionMap 等)は引き継がれる

            mat.SetTexture("_BaseMap", mainTex);
            mat.SetTextureScale("_BaseMap", mainScale);
            mat.SetTextureOffset("_BaseMap", mainOffset);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);

            // Standard の Rendering Mode: 0=Opaque 1=Cutout 2=Fade 3=Transparent
            mat.SetFloat("_AlphaClip", mode == 1 ? 1 : 0);
            mat.SetFloat("_Surface", mode >= 2 ? 1 : 0);
            mat.SetFloat("_Blend", mode == 3 ? 1 : 0); // Fade=Alpha, Transparent=Premultiply

            if (emissionOn)
            {
                mat.SetColor("_EmissionColor", emissionColor);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }

            BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords);
            if (emissionOn) mat.EnableKeyword("_EMISSION");

            EditorUtility.SetDirty(mat);
            count++;
            Debug.Log($"URP Lit に変換: {path}", mat);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"変換完了: {count} 個のマテリアル");
    }
}
