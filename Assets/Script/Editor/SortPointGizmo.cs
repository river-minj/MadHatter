using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

/// <summary>
/// 정렬 기준점(Sort Point) 시각화 — 에디터 전용.
/// Transparency Sort Axis (0,1,0) 기준으로 같은 Layer/Order끼리는 기준점 y가 낮을수록 앞에 그려짐.
/// - 노란 선: Individual 타일맵의 타일 기준점 (칸 위치 + Tile Anchor, 스프라이트 피벗은 무관)
/// - 하늘색 선: SortingGroup 기준점 (루트 transform 위치)
/// - 주황 선: SortingGroup 밖 SpriteRenderer 기준점 (Sort Point가 Pivot이면 transform 위치, Center면 bounds 중심)
/// 메뉴 Tools > Sort Point Gizmo로 켜고 끔 (EditorPrefs에 저장).
/// </summary>
public static class SortPointGizmo
{
	private const string MenuPath = "Tools/Sort Point Gizmo";
	private const string PrefKey = "MadHatter.SortPointGizmo";

	private static readonly Color TileColor = new Color(1f, 0.9f, 0.1f, 0.9f);
	private static readonly Color GroupColor = new Color(0.2f, 0.9f, 1f, 1f);
	private static readonly Color SpriteColor = new Color(1f, 0.55f, 0.1f, 1f);

	private const float TileLineHalf = 0.4f;
	private const float CharLineHalf = 0.5f;
	private const float DotRadius = 0.05f;

	private static bool Enabled => EditorPrefs.GetBool(PrefKey, false);

	[MenuItem(MenuPath)]
	private static void Toggle()
	{
		EditorPrefs.SetBool(PrefKey, !Enabled);
		SceneView.RepaintAll();
	}

	[MenuItem(MenuPath, true)]
	private static bool ToggleValidate()
	{
		Menu.SetChecked(MenuPath, Enabled);
		return true;
	}

	[DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
	private static void DrawTilemap(TilemapRenderer renderer, GizmoType gizmoType)
	{
		if (!Enabled || !renderer.enabled || renderer.mode != TilemapRenderer.Mode.Individual)
		{
			return;
		}

		var tilemap = renderer.GetComponent<Tilemap>();
		if (tilemap == null)
		{
			return;
		}

		Gizmos.color = TileColor;
		foreach (var cell in tilemap.cellBounds.allPositionsWithin)
		{
			if (!tilemap.HasTile(cell))
			{
				continue;
			}

			// 정렬 기준점 = 칸 위치 + Tile Anchor (2026-12-09 실험으로 확인)
			Vector3 local = tilemap.CellToLocalInterpolated(cell + tilemap.tileAnchor);
			Vector3 point = tilemap.transform.TransformPoint(local);
			DrawMarker(point, TileLineHalf);
		}
	}

	[DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
	private static void DrawSortingGroup(SortingGroup group, GizmoType gizmoType)
	{
		if (!Enabled || !group.enabled)
		{
			return;
		}

		Vector3 point = group.transform.position;
		Gizmos.color = GroupColor;
		DrawMarker(point, CharLineHalf);
		DrawLabel(point, GroupColor);
	}

	[DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
	private static void DrawSprite(SpriteRenderer renderer, GizmoType gizmoType)
	{
		// SortingGroup 안의 렌더러는 그룹 기준점으로 정렬되므로 개별 표시하지 않음
		if (!Enabled || !renderer.enabled || renderer.sprite == null || renderer.GetComponentInParent<SortingGroup>() != null)
		{
			return;
		}

		Vector3 point = renderer.spriteSortPoint == SpriteSortPoint.Pivot
			? renderer.transform.position
			: renderer.bounds.center;
		Gizmos.color = SpriteColor;
		DrawMarker(point, CharLineHalf);
		DrawLabel(point, SpriteColor);
	}

	private static void DrawMarker(Vector3 point, float halfWidth)
	{
		Gizmos.DrawLine(point + Vector3.left * halfWidth, point + Vector3.right * halfWidth);
		Gizmos.DrawSphere(point, DotRadius);
	}

	private static void DrawLabel(Vector3 point, Color color)
	{
		var style = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = color } };
		Handles.Label(point + Vector3.right * CharLineHalf, $"y {point.y:F2}", style);
	}
}
