using System;
using UnityEngine;
using UnityEngine.UI;

// 名前入力ダイアログの表示オプション（AlertViewOptions の「入力欄つき」版）
public class NameInputViewOptions
{
	public string titleCopyString;                 // タイトル
	public string bodyCopyString;                  // ボディコピー
	public string placeholder;                     // 入力欄が空のときに薄く出す文字
	public string defaultText;                     // 入力欄に最初から入れておく文字
	public int characterLimit = 32;                // 入れられる文字数（サーバの players.name と同じ）
	public string okButtonTitle = "決定";          // OKボタンのタイトル（空にすると押せなくなるので注意）
	public Action<string> okButtonDelegate;        // 〃を押したときに、入れた名前を渡して実行される
	public string cancelButtonTitle = "やめる";    // キャンセルボタンのタイトル（null なら出さない）
	public Action cancelButtonDelegate;            // 〃を押したときに実行される
}

// 名前を入れてもらうダイアログ。AlertView と同じく Resources から呼び出して使う。
//
//   NameInputView.Show(new NameInputViewOptions
//   {
//       titleCopyString  = "名前の登録",
//       okButtonDelegate = (name) => Debug.Log(name + " が入力された"),
//   });
//
// ・見た目・タップ音・Cancel ボタン・閉じ方は AlertView にまかせる（同じ GameObject に付いている）
// ・OK ボタンだけはこのスクリプトが受け取り、名前が空なら閉じずに注意を出す
// ・プレハブはメニュー「Tools/ハイスコア/名前入力ダイアログを作る」で AlertView から作る
[RequireComponent(typeof(AlertView))]
public class NameInputView : MonoBehaviour
{
	[SerializeField] InputField nameInput;    // 名前の入力欄
	[SerializeField] Text errorLabel;         // 「名前を入れてください」などの注意

	const float DismissDelay = 0.1f;          // ボタン押下後に閉じるまでの待ち時間（AlertView と同じ）

	private static GameObject prefab;         // 名前入力ダイアログのプレハブを保持

	private AlertView alertView;
	private AudioSource audioSrc;
	private Action<string> okButtonDelegate;
	private bool decided;                     // OK を押したあと（二重に押されないように）

	// 名前入力ダイアログを表示する static メソッド
	public static NameInputView Show(NameInputViewOptions options)
	{
		if (prefab == null)
		{
			prefab = Resources.Load("NameInputView") as GameObject;
		}

		GameObject obj = Instantiate(prefab);
		NameInputView view = obj.GetComponent<NameInputView>();
		view.UpdateContent(options);

		return view;
	}

	// ダイアログの内容を更新する
	public void UpdateContent(NameInputViewOptions options)
	{
		alertView = GetComponent<AlertView>();
		audioSrc = GetComponent<AudioSource>();

		// タイトル・本文・ボタンの文字と Cancel の処理は AlertView に渡す
		alertView.UpdateContent(new AlertViewOptions
		{
			titleCopyString      = options.titleCopyString,
			bodyCopyString       = options.bodyCopyString,
			okButtonTitle        = options.okButtonTitle,
			cancelButtonTitle    = options.cancelButtonTitle,
			cancelButtonDelegate = options.cancelButtonDelegate,
		});
		okButtonDelegate = options.okButtonDelegate;

		nameInput.characterLimit = options.characterLimit;
		nameInput.text = options.defaultText ?? "";
		Text placeholderText = nameInput.placeholder as Text;
		if (placeholderText != null)
		{
			placeholderText.text = options.placeholder ?? "";
		}

		// 打ち直したら注意は消す
		nameInput.onValueChanged.RemoveListener(OnNameChanged);
		nameInput.onValueChanged.AddListener(OnNameChanged);
		HideError();

		nameInput.ActivateInputField();   // すぐ打てるように入力欄を選んでおく
	}

	// OKボタンが押されたときに呼ばれるメソッド（プレハブの Button_OK の On Click につないである）
	public void OnPressOKButton()
	{
		if (decided)
			return;

		string playerName = nameInput.text.Trim();   // 前後の空白は取る
		if (playerName == "")
		{
			ShowError("名前を入れてください");
			return;
		}

		decided = true;
		audioSrc.Play();
		okButtonDelegate?.Invoke(playerName);
		alertView.Invoke(nameof(AlertView.Dismiss), DismissDelay);
	}

	private void OnNameChanged(string text)
	{
		HideError();
	}

	private void ShowError(string message)
	{
		errorLabel.text = message;
		errorLabel.gameObject.SetActive(true);
	}

	private void HideError()
	{
		errorLabel.gameObject.SetActive(false);
	}
}
