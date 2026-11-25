using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 今開いているシーンに、スコア送信の画面（入力欄・送信ボタン・結果の表示）を作る。
/// メニュー「Tools > ハイスコア > 画面を作る」から実行する。
/// </summary>
public static class HighScoreSceneSetup
{
    [MenuItem("Tools/ハイスコア/画面を作る")]
    static void CreateScreen()
    {
        if (Object.FindAnyObjectByType<ScoreSender>() != null)
        {
            EditorUtility.DisplayDialog("ハイスコア", "このシーンにはもう画面があります。", "OK");
            return;
        }

        // UI の部品の見た目（Unity に入っている標準の画像）
        DefaultControls.Resources resources = new DefaultControls.Resources();
        resources.standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        resources.inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // 1. Canvas（画面の大きさに合わせて拡大・縮小する）
        GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        // 2. EventSystem（New Input System 用）
        if (Object.FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        // 3. スコアの入力欄（数字だけ入る）
        GameObject inputObject = DefaultControls.CreateInputField(resources);
        inputObject.name = "ScoreInput";
        inputObject.transform.SetParent(canvasObject.transform, false);
        InputField input = inputObject.GetComponent<InputField>();
        input.contentType = InputField.ContentType.IntegerNumber;
        input.textComponent.font = font;
        input.textComponent.fontSize = 48;
        Text placeholder = input.placeholder as Text;
        placeholder.font = font;
        placeholder.fontSize = 48;
        placeholder.text = "スコアを入力";
        Place(inputObject, new Vector2(0, 500), new Vector2(700, 110));

        // 4. 送信ボタン
        GameObject buttonObject = DefaultControls.CreateButton(resources);
        buttonObject.name = "SendButton";
        buttonObject.transform.SetParent(canvasObject.transform, false);
        Text buttonText = buttonObject.GetComponentInChildren<Text>();
        buttonText.font = font;
        buttonText.fontSize = 48;
        buttonText.text = "送信";
        Place(buttonObject, new Vector2(0, 340), new Vector2(400, 110));

        // 5. 結果の表示
        GameObject textObject = DefaultControls.CreateText(resources);
        textObject.name = "ResultText";
        textObject.transform.SetParent(canvasObject.transform, false);
        Text resultText = textObject.GetComponent<Text>();
        resultText.font = font;
        resultText.fontSize = 40;
        resultText.lineSpacing = 1.3f;
        resultText.color = Color.white;
        resultText.alignment = TextAnchor.UpperLeft;
        resultText.text = "";
        Place(textObject, new Vector2(0, -150), new Vector2(950, 800));

        // 6. サーバとやりとりする部品と、画面の操作をする部品
        GameObject manager = new GameObject("HighScore", typeof(HighScoreClient), typeof(ScoreSender));
        ScoreSender sender = manager.GetComponent<ScoreSender>();
        sender.client = manager.GetComponent<HighScoreClient>();
        sender.scoreInput = input;
        sender.sendButton = buttonObject.GetComponent<Button>();
        sender.resultText = resultText;

        Undo.RegisterCreatedObjectUndo(canvasObject, "ハイスコアの画面を作る");
        Undo.RegisterCreatedObjectUndo(manager, "ハイスコアの画面を作る");
        EditorSceneManager.MarkSceneDirty(manager.scene);
        Selection.activeGameObject = manager;

        EditorUtility.DisplayDialog("ハイスコア",
            "画面を作りました。\nHighScore の Inspector で、サーバの URL とゲームの番号を確かめてから再生してください。", "OK");
    }

    // 画面の真ん中を基準に、位置と大きさを決める
    static void Place(GameObject target, Vector2 position, Vector2 size)
    {
        RectTransform rect = target.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
