
using System.Collections;
using UnityEngine;

/// <summary>
/// 1.tracing target
/// 2.map boundary 
/// 3.smooth movement
/// </summary>
public class CameraController : MonoBehaviour
{
    //추적
    [SerializeField] private Transform _target;
    [SerializeField] private float _smoothSpeed = 5f;
    [SerializeField] private Vector3 _offset = new Vector3(0f, 0f, -10f);

    private Camera _cam;
    private Bounds? _currentBounds;
    private Vector3 _uiOffset = Vector3.zero;
    private Vector3 _shakeOffset = Vector3.zero;
    private Vector3 _followCamPosition = Vector3.zero; // 카메라의 현재 추적 위치
    private Coroutine _shakeCoroutine;

	private void Awake()
	{
        _cam = Camera.main;
	}

	void Start()
    {
        if (_target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _target = player.transform;
            }
            else
            {
                Debug.LogError("Player object with tag 'Player' not found in the scene.");
            }

        }

        _followCamPosition = transform.position; // 초기 위치 설정
	}

    void LateUpdate()
    {
        if (_target == null)
            return;

        //목표 위치
        Vector3 targetPosition = _target.position + _offset;

		//카메라 경계 처리 및 맵이 카메라보다 작은 경우 중심 고정
		if (_currentBounds.HasValue)
		{
			targetPosition = ClampPositionToBounds(targetPosition, _currentBounds.Value);
		}

		// UI 오프셋은 경계 클램핑 이후 적용 (맵 경계에 막히지 않도록)
		targetPosition += _uiOffset;

		//부드럽게 이동
		_followCamPosition = Vector3.Lerp(_followCamPosition, targetPosition, _smoothSpeed * Time.deltaTime);

        // 서브픽셀 아티팩트 방지: 카메라 위치를 픽셀 그리드에 스냅
        float pixelSize = _cam.orthographicSize * 2f / Screen.height;
		_followCamPosition.x = Mathf.Round(_followCamPosition.x / pixelSize) * pixelSize;
		_followCamPosition.y = Mathf.Round(_followCamPosition.y / pixelSize) * pixelSize;

        transform.position = _followCamPosition + _shakeOffset;
    }

    public void Shake(float duration, float magnitude)
    {
        if (_shakeCoroutine != null)
            StopCoroutine(_shakeCoroutine);
        _shakeCoroutine = StartCoroutine(ShakeCoroutine(duration, magnitude));
    }

    private IEnumerator ShakeCoroutine(float duration, float magnitude)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float damper = 1f - (elapsed / duration);
            _shakeOffset = (Vector3)(Random.insideUnitCircle * magnitude * damper);
            elapsed += Time.deltaTime;
            yield return null;
        }

        _shakeOffset = Vector3.zero;
        _shakeCoroutine = null;
    }

	private Vector3 ClampPositionToBounds(Vector3 targetPosition, Bounds bounds)
	{
		float camHalfHeight = _cam.orthographicSize;
		float camHalfWidth = camHalfHeight * _cam.aspect;

		float minX = bounds.min.x + camHalfWidth;
		float maxX = bounds.max.x - camHalfWidth;
		float minY = bounds.min.y + camHalfHeight;
		float maxY = bounds.max.y - camHalfHeight;

		// 맵이 카메라보다 작은 경우 → 중심 고정
		if (minX > maxX)
			targetPosition.x = bounds.center.x;
		else
			targetPosition.x = Mathf.Clamp(targetPosition.x, minX, maxX);

		if (minY > maxY)
			targetPosition.y = bounds.center.y;
		else
			targetPosition.y = Mathf.Clamp(targetPosition.y, minY, maxY);

		return targetPosition;
	}


	public float GetClampedTargetY()
	{
		if (_target == null) return transform.position.y;
		Vector3 targetPos = _target.position + _offset;
		if (_currentBounds.HasValue)
			targetPos = ClampPositionToBounds(targetPos, _currentBounds.Value);
		return targetPos.y;
	}

	public void SetBounds(Bounds bounds)
    {
        _currentBounds = bounds;
    }

    public void SetUIOffset(Vector3 offset)
    {
        _uiOffset = offset;
    }

    public void ClearUIOffset()
    {
        _uiOffset = Vector3.zero;
    }

	public void SnapToTarget()
	{
		if (_target == null) return;

		Vector3 targetPosition = _target.position + _offset;

		if (_currentBounds.HasValue)
		{
			targetPosition = ClampPositionToBounds(targetPosition, _currentBounds.Value);
		}

		float pixelSize = _cam.orthographicSize * 2f / Screen.height;
		targetPosition.x = Mathf.Round(targetPosition.x / pixelSize) * pixelSize;
		targetPosition.y = Mathf.Round(targetPosition.y / pixelSize) * pixelSize;

		transform.position = targetPosition;
        _followCamPosition = targetPosition;
	}
}
