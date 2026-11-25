using UnityEngine;
using UnityEngine.UI;

// アラートビューの表示オプションを指定するためのクラス
public class AlertViewOptions
{
	public string titleCopyString;              // タイトル
	public string bodyCopyString;               // ボディコピー
	public string cancelButtonTitle;            // キャンセルボタンのタイトル
	public System.Action cancelButtonDelegate;  // 〃を押したときに実行されるデリゲート
	public string okButtonTitle;                // OKボタンのタイトル
	public System.Action okButtonDelegate;      // 〃を押したときに実行されるデリゲート
}

[RequireComponent(typeof(AudioSource))]
public class AlertView : MonoBehaviour
{
	[SerializeField] Text titleLabel;         // タイトルを表示するテキスト
	[SerializeField] Text messageLabel;       // メッセージを表示するテキスト
	[SerializeField] Button cancelButton;     // キャンセルボタン
	[SerializeField] Text cancelButtonLabel;  // 〃のタイトルを表示するテキスト
	[SerializeField] Button okButton;         // OKボタン
	[SerializeField] Text okButtonLabel;      // 〃のタイトルを表示するテキスト

	[Tooltip("ダイアログの中身の最大の幅。横向きでも、これより広げない")]
	[SerializeField] float maxContentWidth = 670f;

	const float DismissDelay = 0.1f;          // ボタン押下後に閉じるまでの待ち時間

	private static GameObject prefab;         // アラートビューのプレハブを保持

	private AudioSource audioSrc;
	private System.Action cancelButtonDelegate;  // キャンセルボタンを押したときに実行されるデリゲート
	private System.Action okButtonDelegate;      // OKボタンを押したときに実行されるデリゲート

	// 縦横どちらでも同じ大きさで出すための部品
	private CanvasScaler scaler;
	private Vector2 portraitResolution;          // プレハブに設定された縦向きの基準解像度（750 × 1334）
	private VerticalLayoutGroup contentsLayout;  // ダイアログの中身を並べている Contents
	private int sidePadding;                     // Contents の左右の余白（プレハブの値）

	private void Awake()
	{
		audioSrc = GetComponent<AudioSource>();

		scaler = GetComponent<CanvasScaler>();
		portraitResolution = scaler.referenceResolution;
		Transform contents = transform.Find("Contents");
		if (contents != null)
		{
			contentsLayout = contents.GetComponent<VerticalLayoutGroup>();
			sidePadding = contentsLayout.padding.left;
		}
		FitToScreen();
	}

	private void Update()
	{
		// 表示中にスマホの向きが変わっても合わせる
		FitToScreen();
	}

	// 縦向きでも横向きでも、「画面の短い辺 = 750」として拡大する（どちらの向きでも同じ大きさに見える）。
	// 横向きのときは画面が横に広いので、中身の幅を maxContentWidth までにして、真ん中に置く
	private void FitToScreen()
	{
		bool landscape = Screen.width > Screen.height;
		float shortSide = portraitResolution.x;  // 750

		if (landscape)
		{
			scaler.referenceResolution = new Vector2(portraitResolution.y, portraitResolution.x);
			scaler.matchWidthOrHeight = 1f;      // 高さ（短い辺）に合わせる
		}
		else
		{
			scaler.referenceResolution = portraitResolution;
			scaler.matchWidthOrHeight = 0f;      // 幅（短い辺）に合わせる
		}

		if (contentsLayout == null)
			return;

		// Canvas の幅（単位は UI の座標）。縦なら 750、横なら画面の比率に合わせて広くなる
		float canvasWidth = landscape ? shortSide * Screen.width / Screen.height : shortSide;
		int padding = Mathf.Max(sidePadding, Mathf.RoundToInt((canvasWidth - maxContentWidth) / 2f));

		if (contentsLayout.padding.left != padding)
		{
			contentsLayout.padding.left = padding;
			contentsLayout.padding.right = padding;
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)contentsLayout.transform);
		}
	}

	// アラートビューを表示するstaticメソッド
	public static AlertView Show(AlertViewOptions options = null)
	{
		if(prefab == null)
		{
			prefab = Resources.Load("AlertView") as GameObject;
		}

		// プレハブをインスタンス化してアラートビューを表示する
		GameObject obj = Instantiate(prefab);
		AlertView alertView = obj.GetComponent<AlertView>();
		alertView.UpdateContent(options);

		return alertView;
	}

	// アラートビューの内容を更新するメソッド
	public void UpdateContent(AlertViewOptions options = null)
	{
		// 表示オプションが指定されていない場合、デフォルトのボタン表示にする
		if(options == null)
		{
			cancelButton.gameObject.SetActive(false);
			okButton.gameObject.SetActive(true);
			okButtonLabel.text = "OK";
			return;
		}

		// タイトルとメッセージを設定する
		titleLabel.gameObject.SetActive(!string.IsNullOrEmpty(options.titleCopyString));
		titleLabel.text = options.titleCopyString;
		messageLabel.text = options.bodyCopyString;

		// オプションの内容に合わせてボタンを表示/非表示する
		bool hasAnyButton = options.cancelButtonTitle != null || options.okButtonTitle != null;
		cancelButton.transform.parent.gameObject.SetActive(hasAnyButton);

		cancelButton.gameObject.SetActive(!string.IsNullOrEmpty(options.cancelButtonTitle));
		cancelButtonLabel.text = options.cancelButtonTitle ?? "";
		cancelButtonDelegate = options.cancelButtonDelegate;

		okButton.gameObject.SetActive(!string.IsNullOrEmpty(options.okButtonTitle));
		okButtonLabel.text = options.okButtonTitle ?? "";
		okButtonDelegate = options.okButtonDelegate;
	}

	// アラートビューを閉じるメソッド
	public void Dismiss()
	{
		Destroy(gameObject);
	}

	// キャンセルボタンが押されたときに呼ばれるメソッド
	public void OnPressCancelButton()
	{
		audioSrc.Play();
		cancelButtonDelegate?.Invoke();
		Invoke(nameof(Dismiss), DismissDelay);
	}

	// OKボタンが押されたときに呼ばれるメソッド
	public void OnPressOKButton()
	{
		audioSrc.Play();
		okButtonDelegate?.Invoke();
		Invoke(nameof(Dismiss), DismissDelay);
	}
}
