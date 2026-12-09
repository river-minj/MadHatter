using UnityEngine;
using System.Collections.Generic;

public class EnemyFSM : MonoBehaviour
{
	[Header("감지/공격 범위")]
	[SerializeField] private float _detectRange = 7f;
	[SerializeField] private float _attackRange = 1.5f;
	[Tooltip("실제로 공격이 발동되는 콜라이더 간격(가장자리 사이 거리). 이 값 이하로 몸이 가까워지면 공격함. 접근 방향과 무관")]
	[SerializeField] private float _meleeGap = 0.15f;

	[Header("이동")]
	[SerializeField] private float _moveSpeed = 2f;

	[Header("공격")]
	[SerializeField] private int _attackDamage = 3;
	[SerializeField] private float _attackCooldown = 1.0f;

	[Header("넉백/경직")]
	[SerializeField] private float _knockbackForce = 3f;
	[SerializeField] private float _hitStunDuration = 0.3f;

	[Header("순찰 (선택)")]
	[SerializeField] private List<Transform> _patrolPoints;

	// 공유 데이터 (State에서 읽기용)
	public float DetectRange => _detectRange;
	public float AttackRange => _attackRange;
	public float MeleeGap => _meleeGap;
	public float MoveSpeed => _moveSpeed;
	public int AttackDamage => _attackDamage;
	public float AttackCooldown => _attackCooldown;
	public float KnockbackForce => _knockbackForce;
	public float HitStunDuration => _hitStunDuration;
	public IReadOnlyList<Transform> PatrolPoints => _patrolPoints;
	public Vector3 OriginPosition { get; private set; }
	public Transform Target { get; private set; }

	// 상태 인스턴스 (State에서 전환용)
	public IEnemyState IdleState { get; private set; }
	public IEnemyState ChaseState { get; private set; }
	public IEnemyState AttackState { get; private set; }
	public IEnemyState HitState { get; private set; }
	public IEnemyState ReturnState { get; private set; }

	public IEnemyState DieState { get; private set; }

	private IEnemyState _currentState;
	public IDamageable TargetDamageable { get; private set; }

	// 근접 판정용 콜라이더 (CombatDistance.GetGap)
	private Collider2D _selfCollider;
	private Collider2D _targetCollider;

	private void Awake()
	{
		OriginPosition = transform.position;
		_selfCollider = GetComponent<Collider2D>();

		if (_patrolPoints != null)
		{
			foreach (var point in _patrolPoints)
			{
				if (point != null)
					point.SetParent(null);
			}
		}

	}

	/// <summary>
	/// EnemyController에서 호출. State 생성 시 Controller 참조가 필요하므로 외부 초기화.
	/// </summary>
	public void Init(EnemyController controller)
	{
		IdleState = new EnemyIdleState(this, controller);
		ChaseState = new EnemyChaseState(this, controller);
		AttackState = new EnemyAttackState(this, controller);
		HitState = new EnemyHitState(this, controller);
		ReturnState = new EnemyReturnState(this, controller);
		DieState = new EnemyDieState(this, controller);

		// 플레이어를 타겟으로 설정
		GameObject player = GameObject.FindGameObjectWithTag("Player");
		if (player != null)
		{
			Target = player.transform;
			TargetDamageable = player.GetComponent<IDamageable>();
			_targetCollider = player.GetComponent<Collider2D>();
		}
		Debug.Log($"[FSM] Init 완료, PatrolPoints: {_patrolPoints?.Count}");

		ChangeState(IdleState);
	}

	private void Update()
	{
		_currentState?.Update();
	}

	public void ChangeState(IEnemyState newState)
	{
		_currentState?.Exit();
		_currentState = newState;
		_currentState?.Enter();
	}

	/// <summary>
	/// EnemyController.TakeDamage에서 호출.
	/// HP 정보를 받아 사망/피격 상태를 결정.
	/// </summary>
	public void OnDamaged(int currentHp)
	{
		if (currentHp <= 0)
		{
			// 사망은 FSM 상태 전환 없이 Controller가 직접 처리
			return;
		}

		ChangeState(HitState);
	}

	/// <summary>
	/// 사망 시 호출. Awake에서 부모 분리된 순찰 포인트는 더 이상 이 인스턴스의 자식이 아니라
	/// Destroy(gameObject)만으로는 정리되지 않으므로 별도로 파괴해 씬에 남는 것을 방지.
	/// </summary>
	public void CleanupPatrolPoints()
	{
		if (_patrolPoints == null) return;

		foreach (var point in _patrolPoints)
		{
			if (point != null)
				Destroy(point.gameObject);
		}
	}

	/// <summary>
	/// 타겟과의 거리 반환 (State에서 공용 사용)
	/// </summary>
	public float GetDistanceToTarget()
	{
		if (Target == null) return float.MaxValue;
		return Vector2.Distance(transform.position, Target.position);
	}

	/// <summary>
	/// 타겟과의 콜라이더 간격 (근접 공격 판정용). 타겟 콜라이더가 없으면 루트 거리로 대체
	/// </summary>
	public float GetGapToTarget()
	{
		if (Target == null) return float.MaxValue;
		if (_targetCollider == null) return GetDistanceToTarget();
		return CombatDistance.GetGap(_selfCollider, transform.position, _targetCollider);
	}

#if UNITY_EDITOR
	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(transform.position, _detectRange);

		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere(transform.position, _attackRange);
	}
#endif
}