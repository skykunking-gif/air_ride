using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// AlertView のプレハブをもとに、名前入力ダイアログのプレハブ（NameInputView）を作る。
/// メニュー「Tools > ハイスコア > 名前入力ダイアログを作る」から実行する。
///
/// やっていること：
///   1. AlertView.prefab を複製する
///   2. 本文（Text_BODY）の下に、名前の入力欄と注意の文字を足す
///   3. NameInputView を付けて、OK ボタンの行き先を NameInputView.OnPressOKButton に変える
///   4. Resources/NameInputView.prefab として保存する
/// </summary>
public static class NameInputViewBuilder
{
    const string OutputPath = "Assets/Scripts/Dialog/Resources/NameInputView.prefab";

    [MenuItem("Tools/ハイスコア/名前入力ダイアログを作る")]
    public static void Build()
    {
        string sourcePath = FindAlertViewPrefab();
        if (sourcePath == null)
        {
            Report("AlertView.prefab（Resources フォルダの中）が見つかりません。\nAlertDlog フォルダ一式を入れてください。");
            return;
        }

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(source);
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        root.name = "NameInputView";

        try
        {
            Transform box = FindDeep(root.transform, "AleartBox");
            Text body = FindDeep(root.transform, "Text_BODY").GetComponent<Text>();
            Button okButton = FindDeep(root.transform, "Button_OK").GetComponent<Button>();

            // 2-1. 名前の入力欄（本文のすぐ下）
            DefaultControls.Resources resources = new DefaultControls.Resources();
            resources.inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");
            GameObject inputObject = DefaultControls.CreateInputField(resources);
            inputObject.name = "NameInput";
            inputObject.transform.SetParent(box, false);
            inputObject.transform.SetSiblingIndex(body.transform.GetSiblingIndex() + 1);

            LayoutElement inputLayout = inputObject.AddComponent<LayoutElement>();
            inputLayout.minHeight = 90;
            inputLayout.preferredHeight = 90;

            InputField input = inputObject.GetComponent<InputField>();
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 32;
            Text placeholder = (Text)input.placeholder;
            foreach (Text text in new[] { input.textComponent, placeholder })
            {
                text.font = body.font;
                text.fontSize = 36;
                text.alignment = TextAnchor.MiddleLeft;
            }
            input.textComponent.color = new Color(0.1f, 0.1f, 0.1f);
            placeholder.color = new Color(0.5f, 0.5f, 0.5f);
            placeholder.fontStyle = FontStyle.Normal;
            placeholder.text = "名前";

            // 2-2. 注意の文字（入力欄のすぐ下。ふだんは隠しておく）
            GameObject errorObject = new GameObject("Text_ERROR", typeof(RectTransform), typeof(Text));
            errorObject.transform.SetParent(box, false);
            errorObject.transform.SetSiblingIndex(inputObject.transform.GetSiblingIndex() + 1);
            Text error = errorObject.GetComponent<Text>();
            error.font = body.font;
            error.fontSize = 26;
            error.color = new Color(1f, 0.5f, 0.5f);
            error.alignment = TextAnchor.UpperLeft;
            error.raycastTarget = false;
            error.text = "名前を入れてください";
            errorObject.SetActive(false);

            // 3-1. NameInputView を付けて、入力欄と注意の文字をつなぐ
            NameInputView view = root.AddComponent<NameInputView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("nameInput").objectReferenceValue = input;
            serialized.FindProperty("errorLabel").objectReferenceValue = error;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 3-2. OK ボタンは AlertView ではなく NameInputView が受け取る（空なら閉じないため）
            for (int i = okButton.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                UnityEventTools.RemovePersistentListener(okButton.onClick, i);
            }
            UnityEventTools.AddPersistentListener(okButton.onClick, view.OnPressOKButton);

            // 4. 保存する
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            PrefabUtility.SaveAsPrefabAsset(root, OutputPath, out bool success);
            if (!success)
            {
                Report("プレハブを保存できませんでした: " + OutputPath);
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.Refresh();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(OutputPath);
        Report("名前入力ダイアログを作りました。\n" + OutputPath);
    }

    // Resources フォルダの中にある AlertView.prefab の場所
    static string FindAlertViewPrefab()
    {
        foreach (string guid in AssetDatabase.FindAssets("AlertView t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("/Resources/AlertView.prefab"))
                return path;
        }
        return null;
    }

    // 子・孫の中から名前で探す
    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
                return child;
        }
        throw new System.Exception("AlertView.prefab の中に「" + name + "」が見つかりません");
    }

    static void Report(string message)
    {
        Debug.Log("[NameInputViewBuilder] " + message);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("名前入力ダイアログ", message, "OK");
    }
}
