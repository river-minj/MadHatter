# MadHatter — 포트폴리오 상세 설명

> Unity 6 (Unity 2022.3에서 업그레이드) / C# / 1인 개발 / 개발 중

---

## 개발 배경

아웃게임 UI, 콘텐츠 및 피처 개발 8년차 클라이언트 개발자입니다. 실무에서는 주로 주어진 프레임워크 위에 콘텐츠를 구현하는 역할을 담당했습니다.

이 프로젝트는 실무에서 쌓지 못했던 설계 경험을 직접 채우기 위한 시도입니다.  
**프레임워크 자체를 직접 설계하고**, 그 위에 아웃게임(인벤토리, 퀘스트, 상점, 대화)과 인게임(전투, AI, 맵)을 모두 올려보는 것이 목표였습니다.

---

## 개발 방식

이 프로젝트는 설계와 구현을 분리하는 방식으로 진행됐습니다.

**설계 — Claude와 대화 기반**  
씬 구조, 매니저 레이어, FSM 분리 구조, 데이터 파이프라인 방향(Excel → JSON → Database 싱글턴 → GameDatabase 파사드) 등 전체 아키텍처를 Claude와 주고받으며 결정했습니다. "왜 이 구조인가"에 대한 판단은 이 단계에서 이루어졌습니다.

**구현 — Claude Code 활용**  
설계 방향이 결정된 이후의 구현은 Claude Code에 컨텍스트와 요구사항을 전달하는 방식으로 진행했습니다. 데이터 파이프라인 전반(에디터 툴, JSON 변환, DataManager, GameDatabase 파사드), 상점·치트 콘솔·인벤토리 고도화·버그 수정 등 개별 기능이 해당됩니다. Unity MCP를 통한 플레이 모드 테스트까지 위임했으며, 초기 싱글턴 매니저 일부는 직접 작성했습니다.

**직접 구현 — 리소스 관리와 성능 개선**  
실무에서 경험이 적었던 리소스 관리와 성능 분석은 직접 설계하고 측정했습니다. UI 팝업의 Addressables 전환, 드롭 아이템 오브젝트 풀링, 타일맵 드로우콜 개선이 해당되며, 구현 코드를 직접 검토하고 Profiler와 Frame Debugger로 결과를 확인했습니다.

어떤 구조가 적합한지, 결과물이 의도에 맞는지는 직접 검토하고 결정했습니다.

---

## 구조 개요

```
Start 씬 → (비동기 로드) → Main 씬

SceneLoader (DontDestroyOnLoad)
  └─ DataManager: JSON → Database 싱글턴 적재
  └─ GameManager.LoadGame(): SaveData → 각 Manager에 주입

Manager Layer (싱글턴, DontDestroyOnLoad)
  GameManager / UIManager / InventoryManager / QuestManager
  PlayerInfoManager / CompanionManager / ShopManager / DataManager / DroppedItemManager

Game Logic Layer
  PlayerController / EnemyController / MapController
  NPCController / CompanionController / CameraController

Database Layer (일반 C# 싱글턴, GameDatabase 파사드)
  ItemDatabase / QuestDatabase / NpcDatabase / DialogueDatabase
  DropDatabase / CompanionDatabase / ShopDatabase

Data Layer
  *TableData (엑셀 행 1:1 매핑) / *Data (게임용 불변 데이터)
  *State (런타임 상태) / SaveData (직렬화 전용)
```

---

## 설계 결정과 선택 이유

### 1. 싱글톤 매니저 구조

**선택한 이유**  
1인 개발에서는 기능을 빠르게 만들고 바로 테스트해보는 것이 우선이었습니다. 매니저 간 의존성을 추상화하는 구조보다, 직접 참조하며 빠르게 구현하고 검증하는 방식이 이 규모에 더 적합하다고 판단했습니다.

**실제로 발생한 문제**

- `InventoryManager.UseItem()` → `PlayerInfoManager.AddHp()` 호출
- `PlayerInfoManager.Atk` → `InventoryManager.GetEquippedWeapon()` 호출

두 매니저가 서로를 직접 참조하는 순환 구조가 생겼습니다.  
아이템 사용 효과를 이벤트로 발행하고 PlayerInfoManager가 구독하는 형태로 분리했어야 한다고 판단하고 있습니다.

---

### 2. 데이터 파이프라인

```
Excel → ExcelToJsonConverter (에디터 툴) → JSON
  → DataManager.LoadAllDataAsync() → Database 싱글턴
  → Manager/Controller에서 GameDatabase.Instance.XXX 패턴으로 접근
```

ScriptableObject 대신 JSON + 에디터 변환 툴을 선택한 이유는 **코드 수정 없이 Excel 데이터만 바꿔도 게임에 반영되는 구조**를 위해서입니다.  
TableData 클래스가 Excel 행과 1:1 매핑되어 필드명이 양방향으로 검증됩니다.  
엑셀 파일이 저장될 때 `ExcelPostprocessor`가 자동으로 JSON 변환을 실행하므로 수동 변환을 잊을 염려가 없습니다.

Database는 순수 C# 클래스(non-MonoBehaviour)로 DataManager가 `CreateInstance()`로 생성합니다.  
Unity 생명주기에 묶이지 않기 위해서입니다.

**GameDatabase 파사드**  
7개 Database 싱글턴에 대한 단일 진입점을 추가했습니다.  
`GameDatabase.Instance.Items.GetItemById(...)` 패턴으로 신규 코드를 작성하면 Database 종류가 늘어도 접근 방식이 통일됩니다.

다만 파사드 도입 이전에 작성된 코드는 여전히 개별 Database 싱글턴(`ItemDatabase.Instance` 등)에 직접 접근하는 방식이 남아있어, 현재 두 접근 방식이 공존합니다. 신규 기능은 GameDatabase를 통해 접근하도록 정리해 나가는 중입니다.

---

### 3. 전투 — AutoAttack 컴포넌트

전투 로직을 컴포넌트로 분리했습니다.  
플레이어와 동료 모두 동일한 `AutoAttack` 컴포넌트를 사용하며, 전투 주체가 추가되어도 `PlayerController`·`CompanionController` 코드를 수정할 필요가 없습니다.

공격력(`ATK`)의 단일 소유자는 `PlayerInfoManager`입니다.  
`AutoAttack.GetFinalDamage()`에서 플레이어이면 `PlayerInfoManager.Atk`(기본 공격력 + 장착 장비 보정)를, 동료이면 Inspector에 설정한 `_attackDamage`를 사용합니다.

**근접 판정 — 콜라이더 간격 기준**  
처음에는 루트(발밑) 사이 거리로 공격 범위를 판정했습니다. 플레이어 콜라이더가 세로로 길어서, 위에서 접근하면 몸은 닿아 있는데 루트 거리는 멀어 공격이 나가지 않는 문제가 있었습니다.  
콜라이더 가장자리 사이 간격(`Physics2D.Distance`)으로 판정하는 `CombatDistance.GetGap`을 만들고, 적(`EnemyAttackState`)과 플레이어·동료(`AutoAttack`)가 같은 함수를 쓰도록 통일했습니다. 동료는 펫 컨셉이라 콜라이더가 없어서, 발 위치에서 적 콜라이더의 가장 가까운 점까지의 거리로 계산합니다. 8방향 자동 테스트로 검증했습니다.

---

### 4. 적 AI — FSM 분리 구조

```
EnemyController  — 데이터 보유 + 실행 메서드 제공
EnemyFSM         — 상태 전환 판단, 공유 데이터 보유
EnemyState       — 각 상태별 행동 (순수 C# 클래스, new로 생성)
```

State가 Controller를 직접 참조하는 것을 허용했습니다.  
FSM → Controller 단방향으로 제한하고, Controller는 FSM을 모릅니다.  
State는 Unity에 종속될 필요가 없다고 판단해 순수 C# 클래스로 구현했습니다.

**상태 흐름**

```
Idle ──감지──→ Chase ──공격 범위──→ Attack
    ↑                  ↓                     ↓
    └─── Return ←── 감지 이탈 ─────────────┘
              ↑
        Hit (어떤 상태에서든 피격 시) → 경직 해제 후 Chase 또는 Return
        Die (HP 0) → 종착
```

**리스폰 컴포지션**  
`EnemyRespawner`(요청) + `MapController`(코루틴 소유)로 책임을 분리했습니다.  
맵 프리팹이 파괴될 때 MonoBehaviour 코루틴이 자동으로 취소되므로 맵 전환 후 오염된 리스폰이 발생하지 않습니다.  
`_linkedQuestId`로 퀘스트 완료 후 리스폰을 중단하며, `Start()`에서 이미 완료된 퀘스트라면 초기 배치 몬스터 자체를 제거합니다.

---

### 5. 애니메이션 추상화 — IAnimator

```csharp
interface IAnimator {
    void PlayAnimation(string name, bool loop = true, Action onComplete = null);
    void SetFacing(Vector2 direction);
    void DisableAutoIdle();
}
```

`SpineAnimator`(Spine-Unity)와 `SpriteAnimator`(스프라이트 시트 + Animator)가 동일한 인터페이스를 구현합니다.  
FSM State는 `_controller.Anim.PlayAnimation("attack", false)`처럼 표준 이름으로만 요청합니다.  
애니메이션 방식이 바뀌어도 Controller·FSM 코드는 수정할 필요가 없습니다.

---

### 6. UI 설계 원칙

- **UI는 데이터와 매니저를 직접 모릅니다.** 리스트 슬롯의 클릭 이벤트는 Action 콜백으로 상위 UI에 위임하고, `InfiniteScrollView`는 `InfiniteScrollData`/`InfiniteScrollItem` 제네릭으로 데이터 타입을 모른 채 동작합니다.
- **InfiniteScrollView와 탭 시스템(TabController/Tab/TabPage)은 콘텐츠와 무관한 범용 컴포넌트입니다.** 오픈소스 무한 스크롤 구현체를 참고해 프로젝트에 맞게 재작성한 InfiniteScrollView는 인벤토리·퀘스트·상점에서 재사용되고, 탭 시스템도 상점 UI 추가 시 기존 구조를 그대로 가져다 썼습니다.
- **팝업은 UIManager가 프리팹을 로드해 Instantiate합니다.** InfoPopup은 Addressables 비동기 로드, 나머지 팝업은 Resources를 사용합니다. `_currentPopup`으로 중복을 막고, `ClosePopup`에서 `ClearCurrentPopup`을 호출해 정리합니다.

---

### 7. 퀘스트 시스템

4종 목표 유형(Kill/Collect/Talk/Explore)과 `_nextQuestId` 체인을 지원합니다.

**보상 수령 흐름**  
목표 달성 후 즉시 보상을 받는 구조가 아니라, 퀘스트를 준 NPC에게 직접 방문해야 완료 대사와 보상이 지급됩니다. `ClaimReward`는 보상 지급만 담당하고, 완료 대사 재생은 NPCController가 맡습니다. 이 역할 분리로 `ClaimReward`가 대화 흐름을 알 필요가 없어졌습니다.

**체인 제약**  
NPCController는 체인 탐색 시 `questGiverNpcId != _npcId`이면 즉시 중단합니다. 다른 NPC의 퀘스트를 자동으로 시작하는 것을 방지합니다.

---

### 8. 맵 시스템

맵은 전환 시 프리팹을 인스턴스화/파괴하는 방식입니다.  
타일맵 방식(Ground/Road/Walls/Decoration 4레이어)과 배경 이미지+콜라이더 방식이 공존하며 맵 특성에 따라 선택합니다.

**카메라 서브픽셀 스냅**  
WebGL 빌드에서 Lerp 후 카메라 좌표가 소수점 위치에 놓이면 타일 경계에 검은 틈이 발생했습니다.  
`pixelSize = orthographicSize * 2 / Screen.height` 단위로 좌표를 반올림 스냅하여 해결했습니다. 화면 해상도에 무관하게 동작하는 공식입니다.

---

### 9. 저장/로드 설계

```
진입점: GameManager.SaveGame() / LoadGame()
파일 I/O: GameSystem (static 유틸)
```

각 매니저가 `GetSaveData()` / `ApplyData()`를 구현하고, GameManager가 수집·주입합니다.  
`ApplyData` 호출 순서가 중요합니다: PlayerInfo → Quest → Companion → **Inventory**.  
InventoryManager는 `OnInventoryChanged` 이벤트에 자동 저장이 연결되어 있어, 다른 매니저 복원이 끝나기 전에 호출하면 복원 도중 불필요한 저장이 발생합니다.

자동 저장은 이벤트 구독으로 처리됩니다.

- `OnQuestProgressUpdate`, `OnQuestRewardClaimed`, `OnShopStockChanged`, `OnInventoryChanged`, `OnEquipChanged` 발행 시 GameManager가 자동 저장합니다.
- `OnQuestProgressUpdate`는 Kill·Talk 목표가 진행 중에 저장되지 않아 게임을 끄면 진행도가 유실되던 문제를 수정하며 추가했습니다.
- 맵 전환 완료 시에도 자동 저장됩니다.

---

### 10. 렌더링 정렬 — 엔진 축 정렬로 단일화

**문제**  
캐릭터는 `ObjectSortingOrder` 스크립트가 매 프레임 `sortingOrder = -(y × 100)`을 계산했는데, 타일맵에 그린 나무는 스크립트를 붙일 수 없어 Order가 고정값이었습니다. 두 가지 규칙이 섞여서 나무 위치는 무시되고, 캐릭터가 맵 위치에 따라 항상 나무 앞이나 항상 뒤에 그려졌습니다.

**결정**  
Transparency Sort Axis(0, 1, 0) + SortingGroup으로 통일했습니다. 앞뒤가 바뀌어야 하는 대상은 모두 같은 Sorting Layer, 같은 Order(0)에 두고 위치로만 비교합니다. 이제 타일·스프라이트·Spine이 같은 기준으로 정렬되고, 정렬 대상이 늘어도 스크립트를 붙일 필요가 없습니다.

**검토한 대안**  
나무를 SpriteRenderer 오브젝트로 배치하고 스크립트를 유지하는 방법도 검토했습니다. 타일 팔레트로 배치할 수 없고 대상마다 스크립트가 필요해서 제외했습니다.

**피벗 정리**  
정렬 기준이 루트 위치라서 모든 캐릭터의 루트를 발밑으로 맞췄습니다. 적과 NPC 스프라이트는 다시 슬라이스하지 않고 `ISpriteEditorDataProvider`로 피벗 값만 바꿨습니다. 스프라이트 ID가 유지돼서 애니메이션 참조가 깨지지 않습니다. 그림이 올라간 만큼(d) 콜라이더와 HP바는 +d, 맵 배치는 −d로 보정해 화면상 위치를 유지했습니다.

---

### 11. 리소스 관리와 성능 (직접 설계와 측정)

**Addressables**  
UI 팝업 1종(InfoPopup)을 전환했습니다. 비동기로 바뀌면서 로딩 중에는 `_currentPopup`이 비어 있어 기존 중복 방지가 뚫리기 때문에 로딩 상태 플래그를 추가했습니다. 생성된 인스턴스가 번들의 에셋을 참조하므로, 핸들은 생성 직후가 아니라 팝업이 닫힐 때 Release합니다. 로드에 실패하면 즉시 Release합니다. Addressables Profiler에서 팝업을 열면 에셋과 번들이 1, 닫으면 0이 되는 것을 확인했습니다.

**드롭 아이템 오브젝트 풀링**  
생성하고 파괴하던 드롭 아이템을 `ObjectPool<T>`로 전환했습니다. 줍기와 맵 전환 회수가 모두 `ReleaseDropItem` 하나를 거치고, 활성 목록(HashSet)의 `Remove` 결과로 중복 반납을 막습니다. 풀의 부모는 맵 프리팹이 아니라 DontDestroyOnLoad 매니저 아래에 둬서, 맵이 파괴될 때 풀 오브젝트가 함께 사라지지 않습니다.  
Profiler 에디터 기준 생성 시 GC 할당 320B → 0B, 처리 시간 0.13ms → 0.03ms를 확인했습니다.

**타일맵 드로우콜**  
Frame Debugger로 타일맵이 5번에 나눠 그려지는 것을 확인했습니다. 머티리얼을 통일하고 Sprite Atlas로 묶어 5회 → 3회, 같은 이미지의 사본 텍스처를 정리해서 3개 타일맵이 하나로 묶이며 1회가 됐습니다.

---

### 12. 안정성 점검 — 코드 리뷰로 찾은 문제

| 문제 | 원인 | 수정 |
| --- | --- | --- |
| 퀘스트 진행도 유실 | Kill·Talk는 진행 중에 저장하지 않음 | 진행도 갱신 이벤트에 자동 저장 연결 |
| 맵 전환 시 NRE와 입력 잠김 | 요청한 스폰 포인트가 없을 때 처리 없음 | Default 스폰으로 대체, 없으면 에러 로그 후 현재 위치 유지 |
| 파괴된 싱글턴 참조 | `OnDestroy`에서 Instance를 비우지 않음 | `if (Instance == this) Instance = null;` (11개 매니저) |
| 내부 컬렉션 외부 수정 가능 | Dictionary·List를 그대로 노출 | `IReadOnlyDictionary`·`IReadOnlyList`로 노출 |

---

## 보완이 필요한 부분

| 문제 | 원인 | 개선 방향 |
| --- | --- | --- |
| 매니저 간 순환 참조 | 직접 싱글톤 호출 | 이벤트 발행으로 분리 |
| 게임 로직이 매니저에 직접 의존 | 인터페이스 없음 | 매니저 구조 개선 검토 |
| LoadGame 호출 순서가 암묵적 | 순서 강제 메커니즘 없음 | 복원 단계 명시화 |
| 단위 테스트 코드 미작성 | 1인 개발에서 낮은 우선순위 | 핵심 로직의 Unity 의존성 분리 검토 |
| 꺾인 길에서 적이 추적하지 못함 | 직선 추적만 함 | Walls 타일맵 기반 A* 경로 탐색 |
| Addressables 전환이 1종뿐 | 패턴 검증 단계 | 아이템 아이콘부터 전환 |

---

## 설계 의도가 잘 반영된 부분

**데이터와 로직의 분리**  
불변 기획 데이터(Database)와 런타임 상태(Manager)가 명확히 나뉩니다.  
새 테이블 추가 흐름(TableData → Converter 등록 → DataManager 로드 → Database 구현 → GameDatabase 프로퍼티 추가)이 일관성 있게 정해져 있습니다.

**이벤트 기반 UI 갱신**  
UI가 Manager를 폴링하지 않습니다. `OnInventoryChanged`, `OnEquipChanged`, `OnQuestListChanged` 등 이벤트를 구독하고, 변경이 발생할 때만 갱신합니다.

**AutoAttack 컴포넌트 기반 전투**  
플레이어와 동료가 동일한 AutoAttack 컴포넌트를 사용합니다. 전투 주체가 추가되어도 PlayerController·CompanionController 수정 없이 컴포넌트만 붙이면 됩니다.

**IAnimator 추상화**  
Spine(`SpineAnimator`)과 스프라이트 시트(`SpriteAnimator`)를 동일한 인터페이스로 구동합니다.  
애니메이션 방식이 바뀌어도 Controller 코드는 변경 없습니다.

**컴포지션 패턴 활용**  
`AutoAttack`을 독립 컴포넌트로 분리해 재사용성을 높이고, `EnemyRespawner`는 `MapController`에 코루틴 실행을 맡겨 책임을 나눴습니다. 동료가 플레이어를 따라가는 기능 구현을 위해 경로 기록(`PlayerTrailRecorder`)과 경로 추적(`CompanionController`)의 역할을 분리했습니다.

---

## 기술 스택

| 항목 | 내용 |
| --- | --- |
| 엔진 | Unity 6 (6000.3.22f1), Unity 2022.3.55f1에서 업그레이드 |
| 리소스 관리 | Addressables (UI 팝업 1종 전환), ObjectPool, Sprite Atlas |
| 성능 분석 | Profiler, Frame Debugger |
| 언어 | C# |
| 애니메이션 | Spine-Unity |
| 데이터 | Excel → JSON (자체 에디터 툴) |
| 저장 | JSON 직렬화 |
| 버전 관리 | Git / GitHub |
