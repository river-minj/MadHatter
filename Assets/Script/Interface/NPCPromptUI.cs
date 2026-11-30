using TMPro;
using UnityEngine;

public class NPCPromptUI : MonoBehaviour
{
    [SerializeField] private GameObject promptPanel;
    [SerializeField] private TextMeshProUGUI promptText;
	[SerializeField] private RectTransform promptRect;

	[SerializeField] private Vector2 offset = new Vector2(0, 80); // NPC 위치로부터의 오프셋

	private Camera mainCamera;
	private Transform currentTarget;
	private Canvas _canvas;


	// Start is called before the first frame update
	void Start()
    {
		mainCamera = Camera.main;

		if(mainCamera == null)
		{
			Debug.LogError("Do not find Main Camera");
		}

		if(promptRect == null && promptPanel  != null)
		{
			promptRect = promptPanel.GetComponent<RectTransform>();
		}



        Hide();
    }

	private void Update()
	{

		if(promptPanel != null && promptPanel.activeSelf && currentTarget != null)
		{
			UpdatePosition();
		}
	}

	public void Hide()
    {
		currentTarget = null;

        if(promptPanel != null)
        {
            promptPanel.SetActive(false);
		}
    }

	public void Show(string message, Transform npcTransform)
	{
		if (promptPanel == null)
		{
			Debug.LogWarning("Prompt panel is not assigned in the inspector.");
			return;
		}

		if (npcTransform == null)
		{
			Debug.LogWarning("Target Transform is null");
			return;
		}

		currentTarget = npcTransform;

		if (promptText != null)
		{
			promptText.text = message;
		}

		UpdatePosition();
		promptPanel.SetActive(true);
	}

	void UpdatePosition()
	{
		if (mainCamera == null || promptRect == null || currentTarget == null)
			return;

		Vector3 worldPosition = currentTarget.position;
		Vector2 screenPosition = mainCamera.WorldToScreenPoint(worldPosition);
		Vector2 finalPosition = screenPosition + offset;

		// rect.height는 캔버스 단위라 화면 픽셀과 비교하려면 캔버스 스케일을 곱해야 함 (CanvasScaler 해상도 대응)
		if (_canvas == null)
			_canvas = promptRect.GetComponentInParent<Canvas>();
		float scale = _canvas != null ? _canvas.scaleFactor : 1f;
		float panelHeight = promptRect.rect.height * scale;
		Vector2 pivot = promptRect.pivot;

		// 상단 체크: 화면 위로 넘친 만큼만 내림
		// (기존: NPC 아래로 뒤집기 → 카메라가 플레이어를 늦게 따라오는 동안 NPC가 화면 위쪽에 있다가 내려오면서
		//  말풍선이 아래 → 위로 튀는 문제. 특히 상호작용 범위가 길어 NPC에서 먼 곳에서 진입하는 상점 NPC에서 발생)
		float topEdge = finalPosition.y + (panelHeight * (1 - pivot.y));
		if (topEdge > Screen.height)
		{
			finalPosition.y -= topEdge - Screen.height;
		}

		// 하단 체크
		float bottomEdge = finalPosition.y - (panelHeight * pivot.y);
		if (bottomEdge < 0)
		{
			finalPosition.y = panelHeight * pivot.y + 10;
		}

		promptRect.position = finalPosition;
	}
}
