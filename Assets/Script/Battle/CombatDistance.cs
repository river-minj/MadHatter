using UnityEngine;

/// <summary>
/// 근접 공격 판정용 거리 계산 유틸.
/// 루트(발) 사이 거리 대신 콜라이더 가장자리 기준 간격을 사용해
/// 접근 방향 / 피벗 위치 / 콜라이더 모양 / 맵별 스케일에 따른 판정 차이를 없앤다.
/// 적(EnemyFSM)과 플레이어·동료(AutoAttack)가 같은 기준을 쓰도록 한 곳에 모아둠.
/// </summary>
public static class CombatDistance
{
	/// <summary>
	/// self 콜라이더가 있으면 콜라이더 ↔ 콜라이더 간격,
	/// 없으면(콜라이더가 없는 동료 등) selfPosition ↔ target 콜라이더의 가장 가까운 점 거리.
	/// 서로 겹쳐 있으면 0 이하, target 콜라이더가 없으면 float.MaxValue.
	/// </summary>
	public static float GetGap(Collider2D self, Vector2 selfPosition, Collider2D target)
	{
		if (target == null || !target.enabled)
			return float.MaxValue;

		if (self != null && self.enabled)
		{
			ColliderDistance2D distance = Physics2D.Distance(self, target);
			if (distance.isValid)
				return distance.distance;
		}

		Vector2 closest = target.ClosestPoint(selfPosition);
		return Vector2.Distance(selfPosition, closest);
	}
}
