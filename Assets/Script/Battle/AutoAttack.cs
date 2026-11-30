using UnityEngine;

public class AutoAttack : MonoBehaviour
{
	[SerializeField] private float _attackRange = 1.5f;
	[Tooltip("실제로 공격이 발동되는 간격. 콜라이더가 있으면 몸↔적 몸 간격, 없으면(동료) 발 위치↔적 몸 거리. 접근 방향과 무관")]
	[SerializeField] private float _meleeGap = 0.15f;
	[SerializeField] private int _attackDamage = 3;
	[SerializeField] private float _attackCooldown = 1.0f;
	[SerializeField] private LayerMask _enemyLayer;

	[Header("Debug")]
	[SerializeField, ReadOnly] private int _finalAttackDamage;

	private float _lastAttackTime; //마지막 공격 시간 - 쿨타임 계산용
	private IAnimator _spineAnimator;
	private PlayerController _playerController; // Player 태그일 때만 존재, 공격 방향이 이동 입력에 덮어써지지 않도록 처리
	private Collider2D _selfCollider; // 플레이어는 있음, 동료는 없음(펫 컨셉) → CombatDistance가 발 위치 기준으로 대체


	private void Awake()
	{
		_spineAnimator = GetComponent<IAnimator>();
		_playerController = GetComponent<PlayerController>();
		_selfCollider = GetComponent<Collider2D>();
	}

	private void Update()
	{
		//움직임이 잠겨있으면 공격 불가
		if (GameManager.Instance != null && GameManager.Instance.IsInputLock)
			return;

		//쿨타임 체크
		if (Time.time < _lastAttackTime + _attackCooldown)
			return;

		EnemyController target = FindClosestEnemy(out float gap);
		if (target == null)
			return;

		// 몸이 아직 붙지 않았으면 공격하지 않음 (허공에 헛스윙 방지)
		if (gap > _meleeGap)
			return;

		Attack(target);
	}

	/// <summary>
	/// 탐색 범위 안에서 콜라이더 간격이 가장 작은 적을 반환 (gap: 그 적과의 간격)
	/// </summary>
	private EnemyController FindClosestEnemy(out float gap)
	{
		//자신 위치 중심으로 반경 원형 탐색 + 마스크로 enemy 레이어만 탐색 + 범위 내의 모든 적 collider을 반환
		Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _attackRange, _enemyLayer);

		EnemyController closest = null;
		gap = float.MaxValue;

		foreach (var hit in hits)
		{
			var enemy = hit.GetComponent<EnemyController>();
			if (enemy == null || enemy.IsDead)
				continue;

			float g = CombatDistance.GetGap(_selfCollider, transform.position, hit);
			if (g < gap)
			{
				gap = g;
				closest = enemy;
			}
		}

		return closest;
	}

	private void Attack(EnemyController target)
	{
		_lastAttackTime = Time.time;

		int finalDamage = GetFinalDamage();
		_finalAttackDamage = finalDamage;
		target.TakeDamage(finalDamage);

		//Debug.Log($"[AutoAttack] {gameObject.name} → {target.EnemyId} 공격 ({_attackDamage} dmg)");

		if (_spineAnimator != null)
		{
			// 공격 발동 직전 타겟 방향으로 시선 갱신
			Vector2 facingDirection = (target.transform.position - transform.position).normalized;

			if (_playerController != null)
				_playerController.FaceDirection(facingDirection); // PlayerController의 이동 기반 facing에 덮어써지지 않도록 _lastDir까지 갱신
			else
				_spineAnimator.SetFacing(facingDirection);

			_spineAnimator.PlayAnimation("attack", false);
		}
	}

	private int GetFinalDamage()
	{
		if(CompareTag("Player"))
		{
			//플레이엉의	공력은 레벨과 장비에 따라 달라질 수 있으므로 PlayerInfoManager에서 가져옴
			return PlayerInfoManager.Instance.Atk;
		}

		//기타 다른 모든 공격가능 객체의 기본 공격력
		return _attackDamage;
	}

#if UNITY_EDITOR
	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere(transform.position, _attackRange);
	}
#endif
}