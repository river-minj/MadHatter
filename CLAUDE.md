# CLAUDE.md

이 파일은 이 저장소에서 작업할 때 Claude Code(claude.ai/code)에게 제공되는 가이드입니다.

## 프로젝트 개요

**MadHatter**는 Unity 6 (6000.3.22f1)로 제작된 2D 탑다운 RPG입니다. 4방향 이동, 적 AI 전투, 동료 추종 시스템, 퀘스트, 인벤토리, 대화 기능을 갖추고 있으며 세이브/로드 및 모바일(조이스틱) 지원도 포함합니다.

## 빌드 및 개발

Unity Hub에서 Unity 6 (6000.3.22f1)로 프로젝트를 열어야 합니다. CLI 빌드 명령은 없으며 Unity 에디터를 사용합니다. 스크립트는 `Assets/Script/`에 위치합니다.

WebGL 빌드: Unity 에디터의 **File > Build Settings** 에서 WebGL 플랫폼으로 직접 빌드. GitHub Pages 호환을 위해 Player Settings에서 Gzip 압축 + Decompression Fallback 설정 필요.

데이터 테이블을 수정한 후 JSON으로 변환하려면: Unity 에디터 내 **Tools > Excel To Json Converter** 도구를 사용합니다.

## 아키텍처

### 씬 흐름

```
Start 씬 → (비동기 로드) → Main 씬
```

`SceneLoader`(DontDestroyOnLoad)가 비동기 로딩을 주도하며 `LoadingUI`를 표시한 후:
1. `DataManager`가 모든 JSON 테이블을 Database 싱글턴에 로드
2. 이어하기 시: `GameSystem.Load()`로 `saveData.json`을 읽고 `GameManager.LoadGame()`으로 적용
3. 첫 번째 맵 프리팹 인스턴스화

### 매니저 레이어 (싱글턴, DontDestroyOnLoad)

모든 매니저는 `public static Instance` 싱글턴 패턴을 따릅니다:

| 매니저 | 역할 |
|---|---|
| `GameManager` | 전역 총괄: 입력 잠금, 맵 전환, 대화 흐름, 세이브 트리거 |
| `UIManager` | 모든 UI의 허브: 페이드 전환, NPC 프롬프트, 대화, 팝업 |
| `DataManager` | JSON 비동기 로드 → Database 싱글턴에 저장 |
| `GameSystem` | 파일 I/O — `Application.persistentDataPath/saveData.json`에 JSON 직렬화 |
| `PlayerInfoManager` | 플레이어 스탯: HP, EXP, 레벨, 골드, ATK(기본값 + 장착 무기 보너스) |
| `InventoryManager` | 아이템 수집, 장착/사용, `OnInventoryChanged` / `OnEquipChanged` 이벤트 발행 |
| `QuestManager` | 퀘스트 상태 머신: 시작 → 수락 → 진행 → 완료 → 보상 |
| `CompanionManager` | 보유 동료 목록, 소환, 2열 대형, 스케일 전파 |
| `ShopManager` | 상점 재고 상태(`_stockMap`) 관리, 구매 트랜잭션 처리, 유한 재고 Save/Load |
| `DroppedItemManager` | 드롭 아이템 `ObjectPool` 관리: 스폰/반환, 맵 전환 시 활성 드롭 일괄 회수 |

### 데이터 파이프라인

```
Excel (외부) → ExcelToJsonConverter (에디터 도구)
  → Assets/Resources/Json/*.json
  → DataManager.LoadAllDataAsync()
  → Database 싱글턴 (non-MonoBehaviour, CreateInstance 패턴)
  → 매니저/컨트롤러에서 public 메서드로 접근
```

Database 싱글턴 목록: `DialogueDatabase`, `QuestDatabase`, `NpcDatabase`, `ItemDatabase`, `CompanionDatabase`, `DropDatabase`, `ShopDatabase`

`GameDatabase`는 위 7개 Database의 단일 진입점 파사드(Facade)입니다. 기존 싱글턴에 위임하며 동작은 동일합니다. 신규 코드에서는 `GameDatabase.Instance.Items.GetItem(...)` 패턴을 사용합니다. `DataManager.LoadAllDataAsync()` 완료 직후 `GameDatabase.Initialize()`가 호출되어 인스턴스가 생성됩니다.

### 맵 시스템

맵은 전환 시 프리팹을 인스턴스화/파괴하는 방식입니다. `MapController`(기반 클래스)가 정의하는 것:
- 스폰 포인트 (Default, Left, Right, Up, Down)
- 맵별 플레이어 스케일 및 이동 속도
- `CameraController` 클램핑을 위한 카메라 경계
- 서브클래스 커스터마이징용 가상 메서드 `OnMapEnter()` / `OnMapExit()`

맵 전환 흐름: `MapController.RequestMapTransition()` → `GameManager`가 입력 잠금 → 페이드 → 기존 맵 파괴 → 새 맵 인스턴스화 → 플레이어/동료 재배치 → 자동 세이브

### 렌더링 정렬 (Y-Sort)

엔진 축 정렬로 통일: **Transparency Sort Axis + SortingGroup**. 스크립트로 `sortingOrder`를 계산하지 않음.

Unity 정렬 우선순위: ① Sorting Layer → ② Order in Layer → ③ Transparency Sort Axis (①②가 **완전히 같을 때만** 위치 비교). 따라서 서로 앞뒤가 바뀌어야 하는 대상은 모두 같은 Layer + 같은 Order(0)에 둔다.

Sorting Layer (위 → 아래 = 먼저 → 나중에 그려짐):

| 레이어 | 용도 | 대상 |
|---|---|---|
| `Default` | 미사용 (없는 레이어 참조 시 폴백) | — |
| `Background` | 바닥 | Ground, Road 타일맵, 배경 이미지(맵 2) |
| `Character` | Y-Sort 대상 (전부 Order 0) | 플레이어, 동료, NPC, 적, 드롭 아이템, Deco 타일맵(나무 등) |
| `Overlay` | 항상 캐릭터 위를 덮는 월드 장식 | 지붕, 구름 등 |
| `WorldUI` | 월드 공간 UI | 적 HP바(`HealthBarCanvas`), 이름표 등 |

설정 규칙:
- **Project Settings > Graphics**: Transparency Sort Mode `Custom Axis`, Axis `(0, 1, 0)` (Built-in 파이프라인)
- **Deco 타일맵**: Tilemap Renderer Mode `Individual` (Chunk는 타일맵 전체가 한 덩어리로 정렬됨), Layer `Character`, Order 0
- **Individual 타일의 정렬 기준점 = 칸 위치 + Tile Anchor** (스프라이트 피벗은 정렬에 안 쓰이고, 기준점에 그림의 어느 지점을 붙일지만 정함 — 2026-12-09 실험으로 확인). 그래서 Deco 타일맵은 Tile Anchor `(0.5, 0)` + Deco용 스프라이트 피벗 `(0.5, 0)` → 그림 위치는 그대로, 정렬 기준은 칸 바닥(밑동). 앵커가 중앙이면 그림 바닥보다 0.5칸 위에서 앞뒤가 바뀌어 1칸짜리 사과나무는 아래 절반에서 캐릭터가 앞에 그려졌음
  - 적용: Map01 Deco, 스프라이트 `roguelikeSheet_transparent_519`(사과나무)·`_578`(덤불), `1775563734620-3_6`(꽃)·`_400`(표지판), `Trees_Merged_0/_2`(침엽수). Deco에 새 스프라이트를 쓰면 피벗을 바닥으로 맞출 것
- **여러 칸짜리 오브젝트(나무 등)**: 스프라이트 하나로 합치고 Pivot을 밑동(땅에 닿는 지점)에 Custom 지정 → 타일로 배치
- **캐릭터/NPC**: 루트에 `SortingGroup`(Layer `Character`, Order 0), 루트 transform 위치 = 발밑. Spine(MeshRenderer)은 SortingGroup 없이는 bounds 중심(몸통) 기준으로 정렬되므로 필수
- **단일 SpriteRenderer**: SortingGroup 대신 Sprite Sort Point `Pivot` + 피벗을 발밑에 두는 것도 허용
- 바닥(Ground/Road)을 `Character`와 같은 레이어에 두지 말 것 — 캐릭터와 Y-Sort되어 바닥 아래로 들어감
- Sorting Layer는 이름이 같아도 재생성 시 uniqueID가 바뀜 → 레이어 삭제/재생성 후 참조하던 렌더러·Canvas 재지정 필요

현재 적용 상태 (정렬 작업 완료, 2026-11-30): 모든 캐릭터의 **루트 = 발밑**, 루트에 `SortingGroup`(Character, 0)
- 플레이어 `Player_new`, 동료 `Companion001/002`: Spine, 루트가 원래 발밑
- 적 `Enemy`, `Enemy_Slime`, `Enemy_Goblin`: 스프라이트 피벗을 발 위치로 변경 — 슬라임 `slime_blue_front/side` (0.5, 0), 고블린 `spr_idle/attack/hurt_strip*` (0.5, 0.390625)
- NPC (Map01 `NPC_1`·`NPC_2`, Map03 `NPC_1`): `char_19`/`char_10`/`char_30` 피벗 (0.5, 0)
- 모든 맵 렌더러가 규칙대로 배치됨 (바닥 Background, 장식·캐릭터 Character). `Default`는 렌더러가 꺼진 `Walls`만 남음, `Overlay`는 현재 사용처 없음

피벗을 바꿀 때 절차 (적/NPC 작업에서 사용):
1. **재슬라이스 없이 피벗만 변경** (`ISpriteEditorDataProvider`로 SpriteRect의 pivot/alignment만 수정) → spriteID 유지, 애니메이션 클립 참조 보존. Slice를 다시 하면 Missing 프레임 위험
2. 피벗 Y = 투명하지 않은 가장 아래 픽셀 줄(발). 프레임마다 발 높이가 다르면(점프 등) 땅에 닿은 프레임 기준으로 **전 프레임 동일 값** — 프레임별로 다르게 주면 점프 동작이 사라짐. X는 0.5 유지 (`flipX`가 피벗 기준으로 뒤집으므로 중앙이 아니면 방향 전환 시 그림이 튐)
3. 그림이 위로 `d`만큼 올라가므로 루트 기준 데이터를 보정: 콜라이더 offset +d, 머리 위 UI(`HealthBarCanvas` 등) +d, 맵 배치 루트 −d (화면상 위치 유지). 순찰 포인트 등 자식은 루트와 함께 이동하므로 보정 불필요
4. 상호작용 말풍선은 루트가 아니라 `InteractionTrigger._promptAnchor`(머리 쪽 자식 `PromptAnchor`)를 기준으로 표시 — 비우면 자기 위치 사용 (드롭 아이템 등)

**스크립트 정렬 → 엔진 정렬로 바꾼 이유** (2026-11-24):
- 기존: `ObjectSortingOrder`가 `LateUpdate`에서 `sortingOrder = -(y × 100)`을 매 프레임 계산 (캐릭터/NPC에 부착)
- 문제: 타일맵에 그린 나무는 스크립트를 붙일 수 없어 Order가 상수로 고정됨 → 캐릭터는 ②Order로, 나무는 고정값으로 정렬되는 **이중 규칙** 상태. 실제 비교는 "캐릭터 y×100 vs 나무의 고정 Order"가 되어 나무 위치는 무시되고, 맵 위치에 따라 캐릭터가 항상 나무 앞 또는 항상 뒤로 고정됨. Deco를 Overlay 레이어로 올리는 우회는 캐릭터가 나무 앞에 있을 때도 가려지는 문제를 만듦
- 결정: 정렬 규칙을 엔진 축 정렬 하나로 통일 → 타일·스프라이트·Spine 등 렌더러 종류와 무관하게 같은 기준으로 비교, 정렬 대상 추가 시 스크립트 부착 규칙 불필요, 매 프레임 `sortingOrder` 갱신 비용 제거
- 검토한 대안: 나무를 SpriteRenderer 오브젝트로 배치 + 스크립트 유지 → 타일 팔레트 배치 불가, 정렬 대상마다 스크립트 부착 필요하여 기각
- `ObjectSortingOrder.cs`는 `[Obsolete]` 레거시로 보존 (학습 기록용, 사용처 없음 — 다시 부착 금지)

**드로우콜 (아틀라스)** (2026-12-11): Y-Sort로 섞이는 Sprite 캐릭터(고블린·슬라임·NPC 텍스처 9개)를 기존 `Atlas_Tiles`에 추가. 같은 텍스처여야 나무(Tilemap Individual)와 캐릭터(SpriteRenderer)가 한 Draw Dynamic으로 묶임 — 별도 캐릭터 아틀라스는 나무↔캐릭터 사이가 끊겨 기각. Spine(플레이어·동료)은 머티리얼이 달라 대상 아님. 측정(Map01, Batches/SetPass): 시작 위치 11/10 → 10/9, 고블린 구역 12/11 → 8/7. 새 Y-Sort 스프라이트 추가 시 `Atlas_Tiles` Packables에 파일 단위로 넣고 페이지 1장 유지 확인

### 동료 추종 시스템

`PlayerTrailRecorder`가 플레이어 이동 위치를 0.15 유닛 간격으로 원형 버퍼(최대 1000개)에 기록합니다. `CompanionController`는 이 버퍼를 설정된 간격으로 읽어 동일한 경로를 따라 이동합니다. 동료는 A/B 두 열로 나뉘며 맵 전환 시 `CompanionManager`를 통해 플레이어 기준 상대 스케일이 업데이트됩니다.

### 적 FSM

`EnemyFSM`은 `IEnemyState` 객체를 사용합니다: `Idle → Chase → Attack → Hit → Return → Die`. 상태 전환은 탐지 범위, 공격 범위, 넉백에 의해 결정됩니다. `EnemyController`는 사망 시 `QuestManager.ReportKill()`을 호출하고 `DropDatabase`로 드롭 아이템을 결정한 뒤 `DroppedItemManager.SpawnDrop()`으로 풀에서 꺼내 배치합니다.

### 적 리스폰 시스템

컴포지션 패턴으로 책임 분리: `EnemyRespawner`(요청) + `MapController`(실행).

- `EnemyRespawner`: `EnemyController.OnDeath` 구독 → `MapController.RequestRespawn` 위임. 코루틴을 직접 소유하지 않음.
- `MapController`: `RequestRespawn(prefabPath, position, delay)` + `RespawnCoroutine`. 맵 파괴 시 MonoBehaviour 코루틴 자동 취소.
- `_linkedQuestId`: `QuestManager.IsQuestCompleted()` true이면 리스폰 중단 (퀘스트 완료 후 적 재등장 방지).
- 타입별 적 프리팹(`Enemy_Slime`, `Enemy_Goblin`)에 `EnemyId` + `EnemyRespawner` 설정을 내장 → 리스폰으로 생성된 인스턴스도 동일 설정 유지.

현재 배치 (`Map01_Grid`, 위치 = 루트 = 발밑):

| 오브젝트 | 프리팹 | EnemyId | 연결 퀘스트 | 위치 |
|---|---|---|---|---|
| `Enemy_Slime` | `Enemy_Slime.prefab` | E_001 | QST_002 | (5.49, 4.74) |
| `Enemy_Goblin` | `Enemy_Goblin.prefab` | E_002 | QST_004 | (7.91, -5.78) |
| `Enemy_Goblin (1)` | `Enemy_Goblin.prefab` | E_002 | QST_004 | (4.04, -2.73) |

`Enemy.prefab`은 어디에서도 사용하지 않음 (슬라임 스프라이트를 쓰는 초기 베이스).

### 퀘스트 시스템

퀘스트 목표 유형: Kill, Collect, Talk, Explore. 진행 보고 경로:
- `EnemyController.OnDeath()` → `QuestManager.ReportKill(enemyId)`
- `NPCController.OnInteract()` → `QuestManager.ReportTalkToNPC(npcId)`
- `InventoryManager.AddItem()` → `QuestManager.ReportCollect(itemId, count)` (로드 복원 시 _isLoading 플래그로 차단)
- `QuestLocationTrigger.OnTriggerEnter2D()` → `QuestManager.ReportReach(locationId)`

`_nextQuestId`를 통해 퀘스트를 연쇄 구성할 수 있습니다. 보상으로 골드, EXP, 아이템, 동료 해금이 지급됩니다.

퀘스트 완료 보상 수령 흐름: 목표 달성(`_isCompleted=true`) 후 퀘스트를 준 NPC에게 직접 방문 → `TryQuestStart`에서 completedDialogue 재생 → `ClaimReward` 호출 순으로 처리. UI에서 즉시 보상 수령하는 버튼은 제공하지 않음.

`_nextQuestId` 체인은 동일 giver NPC 내에서만 유효. NPCController 체인 탐색 시 `questGiverNpcId != _npcId`이면 즉시 중단되므로 다른 NPC가 주는 퀘스트 ID를 nextQuestId로 설정하면 체인이 끊어짐.

### UI 아키텍처

`TabController`가 탭 상태(Normal/Selected/Locked)와 연결된 `TabPage` GameObject를 관리합니다. `InfiniteScrollView`는 인벤토리와 퀘스트 UI에서 리스트를 가상화합니다. 팝업(`CommonConfirmPopup`, `ItemDetailPopup`)은 sort order로 다른 UI 레이어 위에 쌓입니다.

### 입력

Legacy Input Manager 사용. 키보드: WASD/방향키(이동), E(상호작용/대화 진행), I(인벤토리), Q(퀘스트 UI). `JoystickUI`는 모바일/WebGL용 가상 조이스틱을 제공하며 데스크탑에서는 자동 비활성화됩니다.

### 자동 세이브 트리거

다음 시점에 자동 저장이 실행됩니다: 맵 전환 완료, 퀘스트 진행도 갱신(`OnQuestProgressUpdate`), 퀘스트 보상 수령, 인벤토리 변경, 장비 변경, 상점 재고 변경

- 퀘스트 진행도 저장은 Kill/Talk 유형 유실 방지용 — Collect는 인벤토리 저장과 함께 2회 저장됨(허용)
- 퀘스트 수락/포기/초기화는 아직 `QuestManager`가 `SaveGame()`을 직접 호출 (이벤트 방식 통일은 미정)

## SaveData 스키마

`Application.persistentDataPath/saveData.json`에 `JsonUtility`로 직렬화. 필드 추가 시 이 목록을 함께 갱신.

```
SaveData
├── playerInfo: PlayerInfoSaveData
│     name(string), level(int), exp(int), gold(int), hp(int)
├── questInfo: QuestSaveData
│     startedQuests: List<string>          // 시작된 questId 목록
│     completedQuests: List<string>        // 보상까지 완료된 questId 목록
│     activeQuests: List<ActiveQuestEntry>
│       └── questID(string), currentProgress(int), isCompleted(bool)
├── inventoryData: InventorySaveData
│     items: List<InventoryItemEntry>
│       └── itemId(string), count(int)
│     equippedWeaponId: string
├── companionData: CompanionSaveData
│     ownedCompanionIds: List<string>
├── shopInfo: ShopSaveData
│     stocks: List<ShopStockEntry>         // 유한 재고(-1 제외)만 저장
│       └── uniqueId(string), remaining(int)
└── currentMapId: string                  // MapController._mapId (Resources 경로), 복원용
```

## 주요 패턴

- **싱글턴 매니저** — `Awake()`에서 `public static Instance` 설정, `OnDestroy()`에서 `if (Instance == this) Instance = null;`로 해제 (중복 인스턴스 파괴 시 원본을 지우지 않도록 `Instance == this` 조건 필수)
- **이벤트 델리게이트** — `OnInventoryChanged`, `OnEquipChanged`로 UI 업데이트 및 세이브 연동
- **설정 기반 구조** — Inspector의 직렬화 필드 + JSON 데이터 테이블 사용, 하드코딩 지양
- **템플릿 메서드** — `MapController`, `InteractionController`가 서브클래스용 가상 훅 제공
- **IAnimator 인터페이스** — Spine(`SpineAnimator`)과 스프라이트 시트(`SpriteAnimator`) 애니메이션 추상화

## 설계 원칙

- 이벤트는 매니저에 선언, UI가 구독
- UI 슬롯은 매니저 직접 참조 안 함 → 콜백(Action)으로 중개
- UI 슬롯은 부모 UI(InventoryUI 등)도 직접 참조 안 함 → Action 콜백으로 클릭 전달
- DontDestroyOnLoad 매니저는 현재 Main 씬의 `Manager` 오브젝트 하나에 컴포넌트로 함께 배치 (UIManager, GameManager, QuestManager, CompanionManager, PlayerInfoManager, DataManager, InventoryManager, ShopManager, DroppedItemManager) — 나중에 Boot 씬 분리 가능
- `Manager` 오브젝트의 DontDestroyOnLoad는 GameManager.Awake가 호출 → 같은 오브젝트의 DataManager 등도 함께 유지됨 (DataManager는 자체적으로 DDOL을 호출하지 않음). 컴포넌트를 다른 오브젝트로 옮기면 DDOL이 풀리므로 주의
- 데이터 계층에서 Hierarchy에 배치되는 것은 DataManager뿐 (MonoBehaviour, 코루틴 사용)
- Database는 일반 C# 클래스 싱글톤 — DataManager가 CreateInstance로 생성, Hierarchy 배치 불필요
- MonoBehaviour 사용 기준: Unity 엔진 기능(렌더링, 물리, 코루틴, Inspector)이 필요한 경우만
- static 유틸은 기능별 파일로 분리, 단일 `Utils.cs`에 모으지 않음 (응집도 유지, 잡동사니 클래스 방지)
  - 특정 기능 전용 → 해당 기능 폴더 (예: `Battle/CombatDistance.cs`)
  - 여러 기능이 쓰는 범용 → `Util/` 폴더에 주제 하나당 파일 하나 (예: `Util/KoreanParticle.cs`)
  - 확장 메서드 → 대상 타입별로 묶음 (예: `Util/VectorExtensions.cs`)
  - 판단 기준: "이 함수가 없어지면 어느 기능이 영향받나?" — 한 기능이면 그 기능 폴더, 여러 기능이면 `Util/`
- Save/Load 진입점은 GameManager, 실제 파일 I/O는 GameSystem(static 유틸)에 위임
- LoadGame은 반드시 DataManager 로드 완료 후 호출 (Database 인스턴스 필요, InventorySlot 등에서 참조)
- LoadGame 시 ApplyData 호출 순서 주의: 이벤트 기반 자동저장 구독이 있는 매니저(Inventory 등)는 다른 매니저 복원 이후에 호출, 현재 순서: - PlayerInfo → Quest → Companion → Inventory
- GameManager.Start() SceneLoader 분기: SceneLoader 존재 → 정상 흐름, 미존재 → DevModeInit 코루틴 (개발 모드)
- 저장 대상 클래스는 필드명과 타입을 MD에 기록 (파일 재요청 방지)
- 런타임 클래스(QuestState 등)는 직렬화 전용 클래스로 분리 (QuestData 등 참조 타입 제거)
- 게임 데이터(불변)는 엑셀 → JSON → Database 경로로 관리, ScriptableObject 미사용
TableData 클래스는 엑셀 행과 1:1 매핑 (원본), 게임용 데이터 클래스는 Database가 가공하여 생성
- 새 테이블 추가 시: TableData.cs에 클래스 추가 → ExcelToJsonConverter.TableTypeMap에 등록 → DataManager.LoadAllDataAsync에 로드 코드 추가 → Database 구현 → GameDatabase에 프로퍼티 추가
- Database 접근은 GameDatabase.Instance.XXX 패턴을 신규 코드 기준으로 사용 — 기존 Database.Instance 직접 참조는 점진적으로 교체, 과도기 중 혼재 허용
- 플랫폼 분기는 #if 전처리기 사용, 조이스틱은 PC에서 자동 비활성화
- 매니저 간 단순 메서드 호출은 허용, 내부 데이터 직접 조작은 금지
- NPC는 맵 프리팹에 직접 배치, Inspector에서 _npcId만 입력, 데이터는 NpcDatabase에서 지연 초기화로 조회
- NPC 상호작용 우선순위: Talk 퀘스트 타겟 → 퀘스트 제공자 → 상점(_shopId) → 기본 대화
- NPC 상호작용 범위는 트리거 콜라이더(통과 차단 아님). 상점 NPC처럼 카운터 너머까지 닿아야 하면 콜라이더를 아래로 길게 설정
- 상호작용 말풍선(`NPCPromptUI`)은 화면 위로 넘치면 넘친 만큼만 내림 (NPC 아래로 뒤집지 않음 — 카메라 Lerp 지연 중 위/아래로 튀는 문제 방지). 패널 높이는 캔버스 스케일을 곱해 픽셀로 비교
- 상점 NPC는 NpcTableData._shopId에 shopId 입력, ShopDatabase에서 상품 목록 조회
- ShopManager는 유한 재고(_stockMap)만 저장 — 무한 재고(-1)는 저장 불필요, 엑셀 값 그대로 사용
- ShopManager 저장 트리거는 OnShopStockChanged 이벤트로 통일 (GameManager가 구독) — 다른 매니저와 동일한 패턴
- ReadOnlyAttribute는 PropertyAttribute 상속이므로 #if UNITY_EDITOR 없이 정의, DrawerOnly가 에디터 전용
- 프리팹 참조가 필요한 경우 Resources 경로 문자열로 관리 (CompanionData._companionPrefabPath)
- 팝업은 프리팹 로드 방식 — UIManager가 Instantiate, 사용처가 SetPopup으로 데이터 세팅
- Addressables 도입 (`com.unity.addressables` 2.9.1): Resources → Addressables 점진적 전환 중, 과도기 중 혼재 허용. 현재 전환 완료: `InfoPopup` (주소 `Prefab/Popup/InfoPopup`, Default Local Group). Addressable 에셋은 `Assets/Addressable/` 하위에 Resources와 동일한 폴더 구조로 배치 (폴더명에 `Resources` 금지 — 빌드 중복 포함 방지)
- Addressable 주소는 기존 Resources 경로 문자열과 동일하게 부여 — 호출부 경로 문자열 변경 최소화
- `UIManager.ShowInfoPopup`은 `Addressables.LoadAssetAsync`로 비동기 로드: 로드 중 중복 요청은 `isLoadingPopup`으로 차단, 로드 핸들(`popupLoadHandle`)은 `ClearCurrentPopup`에서 Release (로드 실패 시 즉시 Release)
- Addressables 빌드 산출물(`ServerData/`, `AddressableAssetsData/*/*.bin`)은 .gitignore로 제외
- 전투는 AutoAttack 컴포넌트 기반 — 플레이어/동료 코드 수정 없이 Inspector에서 추가
- ATK의 단일 소유자는 PlayerInfoManager (기본 _baseAtk + 장비 보정 합산)
- AutoAttack.GetFinalDamage(): Player → PlayerInfoManager.Atk 참조, 동료 → Inspector _attackDamage 사용
- 근접 공격 판정은 `CombatDistance.GetGap`(콜라이더 가장자리 간격) ≤ `_meleeGap`(기본 0.15)으로 통일 — `EnemyFSM`/`EnemyAttackState`와 `AutoAttack`이 같은 함수 사용. 루트 거리로 판정하면 세로로 긴 플레이어 콜라이더 때문에 위쪽 접근 시 공격이 안 나감. 감지/추적 전환/범위 이탈은 루트 거리 유지
- 동료는 펫 컨셉이라 콜라이더/Rigidbody 없음 (충돌·피격 없음, 플레이어 사망 = 동료 사망). `CombatDistance`가 동료는 발 위치 ↔ 적 콜라이더 최근접점으로 계산
- 꺾인 길에서 적이 추적하지 못함 (직선 추적만 함) — `MapPathfinder`(A*, 미연결·미커밋) 연결 예정. 연결 시 `_wallsTilemap`을 Walls로 직접 지정 필수 (비우면 첫 Tilemap=Ground를 잡음)
- HudUI는 독립 동작 (UIManager 미등록, 항시 표시, Start/OnDestroy에서 이벤트 구독/해제)
- 퀘스트 목표 대상 매칭은 _targetId 필드로 통일 (Talk=NPC ID, Kill=Enemy ID, Explore=Location ID)
- 적은 맵 프리팹에 직접 배치, "Enemy" 레이어 필수
- 적 AI는 FSM 패턴 사용 — EnemyController(데이터+실행) + EnemyFSM(상태 관리) + EnemyStates(행동 판단) 분리
- FSM → Controller 직접 참조 금지, State가 Controller 실행 메서드를 호출하는 구조
- State는 일반 C# 클래스 (MonoBehaviour 아님), FSM이 new로 생성
- 애니메이션 재생/방향전환은 SpineAnimator 공용 컴포넌트에 위임 — 개별 Controller에 Spine 코드 직접 작성 금지
- 애니메이션 이름은 범용으로 통일 (idle, run, attack, hit, die) — 향후 Spine→Sprite 교체 대비
- SpineAnimator.Skeleton 프로퍼티로 스킨 변경 등 특수 접근 허용 (CompanionController 등)
- SpriteAnimator 사용 시 `_animationMappings` Inspector 리스트에서 standardName → Animator state name 매핑 필수. FSM은 표준 이름(idle/attack/hit/die)으로만 요청, 실제 state 이름은 매핑에서 해결
- 스프라이트 스트립 슬라이싱은 정수 좌표 기반으로 설정: `xStart = RoundToInt(i * texW / n)`, `xEnd = (마지막 프레임은 texW로 고정)` — float 경계 오류 시 마지막 프레임 누락 발생
- 적 스프라이트 에셋 위치: `Assets/Resources/Sprite/{EnemyType}/` — 클립(.anim) + 컨트롤러(.controller) 동일 폴더 보관
- 슬라이싱 재설정 후 애니메이션 클립의 스프라이트 참조(fileID)가 끊겨 Missing 프레임이 발생할 수 있음 — 재슬라이싱 시 해당 클립도 반드시 재생성
- 탭 시스템은 범용 컴포넌트(TabController/Tab/TabPage)로 분리, 데이터 로직은 사용처(InventoryUI 등)가 담당
- 드롭 테이블은 엑셀 데이터로 관리, 가중치 기반 랜덤 선택
- 드롭 아이템은 `DroppedItemManager`의 `UnityEngine.Pool.ObjectPool`로 재사용 — `Instantiate`/`Destroy` 금지, `EnemyController`는 `SpawnDrop(position, itemId)`만 호출
- 드롭 아이템 반환은 콜백 중개: 생성 시 `SetReleaseCallback`으로 매니저의 `ReleaseDropItem` 주입, `DroppedItemController`는 획득 시 `_onRelease`만 호출 (매니저 직접 참조 안 함)
- 풀링 대상은 `Init`에서 이전 상태(아이콘, 메시지)를 반드시 초기화 — 재사용 시 잔존 데이터 방지
- 활성 드롭은 `_activeItems`(HashSet)로 추적, 중복 반환은 `Remove` 결과로 차단. 맵 전환 시 `GameManager.ChangeMap`이 맵 파괴 전에 `ClearDropItems()` 호출
- 풀 오브젝트 부모(`DroppedItemRoot`)는 DontDestroyOnLoad 매니저 하위 — 맵 프리팹 하위에 두면 맵 파괴 시 풀 오브젝트가 함께 파괴됨
- 모든 키보드 입력은 PlayerController에서 통합 관리 — InteractionTrigger 등 개별 컴포넌트에서 키 입력 감지 금지
- 인터랙션 감지와 실행의 분리: InteractionTrigger는 범위 감지만 담당 (SetInteractable/ClearInteractable), 실행(Interact 호출)은 PlayerController가 E키로 처리
- IInteractable 인터페이스로 다형적 인터랙션: PlayerController는 상대가 NPC/DroppedItem/상자 등 무엇인지 모르고 Interact()만 호출, 새 인터랙션 대상 추가 시 PlayerController 수정 불필요
- 팝업 중복 방지: UIManager._currentPopup으로 1개만 허용, CommonConfirmPopup.ClosePopup에서 ClearCurrentPopup 호출
- 대화~팝업 InputLock 세션 관리: StartDialogue의 onComplete 유무로 분기 — onComplete 없으면 자동 EndDialogue, 있으면 호출측(QuestManager 등)이 EndDialogue 책임
- 퀘스트 대화 역할 분리: startDialogueId/progressDialogueId/completedDialogueId는 giver NPC 전용, targetDialogueId는 target NPC 전용
- ClaimReward는 보상만 지급: completedDialogue 재생과 nextQuest 자동 시작을 하지 않음, NPC에게 직접 가야 완료 대사와 다음 퀘스트 진행
- 체인 퀘스트 giver 제한: NPCController 체인 탐색 시 questGiverNpcId != _npcId이면 체인 중단, 다른 NPC의 퀘스트를 주지 않음
- 렌더링 정렬은 엔진 축 정렬(Transparency Sort Axis + SortingGroup)로 단일화 — 스크립트로 sortingOrder 계산 금지, 상세 규칙은 "렌더링 정렬 (Y-Sort)" 섹션 참조
- 디자인 패턴 적용 기준: 런타임 교체가 필요 없으면 전략 패턴을 쓰지 않음, 인터페이스 기반 컴포넌트 조합으로 충분
- 맵 제작은 다중 Tilemap 레이어 구조: Ground(시각) + Road(시각) + Walls(충돌 전용, 렌더러 비활성) + Decoration(나무 등 장식, `Character` 레이어에서 캐릭터와 Y-Sort — 항상 위에 덮는 장식은 `Overlay` 레이어 별도 타일맵), MapBounds는 카메라 제한 전용이며 이동 제한은 Walls가 담당
- 맵별 캐릭터 스케일: MapController._playerScale로 관리, ChangeMap에서 플레이어 + 동료에 일괄 적용
- 동료 스케일은 비율 기반: CompanionController._scaleRatio로 프리팹 원본 스케일과 플레이어 스케일의 비율을 저장, 맵 전환 시 비율 유지 (동료마다 개별 비율)
- 맵 제작 방식은 2가지 공존: 타일맵 방식(맵 1)과 배경 이미지+콜라이더 방식(맵 2), 맵 특성에 따라 선택
- 카메라 고정 맵: MapBounds 크기를 카메라 뷰보다 작게 설정하면 카메라 이동 없이 고정
- 타일맵 세로줄 아티팩트: CameraController.LateUpdate()에서 Lerp 후 카메라 위치가 서브픽셀(소수점) 좌표에 놓이면 타일 경계에 검은 틈이 생김 → Lerp 결과를 `pixelSize = orthographicSize * 2 / Screen.height` 단위로 반올림 스냅하여 해결 (SnapToTarget에도 동일 적용)
- 인벤토리 UI 디자인 방향: 판타지 RPG풍, 하단 절반 패널, 장비/소비 탭은 그리드형(보유 아이템만 표시), 동료 탭은 컬렉션/도감 스타일(획득/미발견/잠금 3상태)
- InfiniteScrollView 풀링 정책: 매 SetData마다 풀 사이즈를 Min(theoretical_pool, dataCount)로 동기화 (Instantiate/Destroy 양방향). theoretical_pool은 뷰포트 크기 기반 상한 ((visibleRows + 2 buffer) × columns)이라 데이터가 아무리 많아도 일정 크기 이상 늘지 않음. "풀은 줄지 않는다(레이지 풀)" 안도 검토했으나 다음 이유로 현재 방식 채택:
- 
- invariant가 단순함 ("풀 사이즈 = Min(theoretical, dataCount)")
- theoretical_pool이 작아서 (~20) Instantiate/Destroy 비용이 hitch로 체감될 정도가 아님
- 인벤토리 슬롯 프리팹이 가벼움 (Image + TMP + Button)
- 탭 전환이 빈번한 작업이 아님
- 조기 최적화 회피 — hitch가 실제 체감되면 그때 레이지 풀로 전환
- 디버그/치트 기능은 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`로 조건부 컴파일, `GameManager.Awake()`에서 `AddComponent`로 자동 주입 — 별도 GameObject 배치 불필요
- 적 리스폰은 EnemyRespawner(요청) + MapController(코루틴 소유) 컴포지션으로 분리 — 맵 파괴 시 코루틴 자동 취소됨
- 적 타입별 프리팹에 EnemyId + EnemyRespawner 설정을 내장 — 리스폰 후에도 설정 유지, 퀘스트 완료 후 리스폰 중단은 _linkedQuestId로 제어
- 프리팹은 독립(Regular) 타입으로 유지: MCP 등으로 Variant가 생성된 경우 `PrefabUtility.UnpackPrefabInstance(Completely)`로 베이스 연결 해제 후 저장
- 현재 맵 복원: MapController._mapId(Resources 경로 문자열, 예: Prefab/Map/Map01_Grid)를 맵 프리팹마다 부여, SaveData.currentMapId로 저장 — GameManager._pendingMapId에 보관했다가 LoadFirstMap에서 Resources.Load로 복원, 못 찾으면 _firstMapMc로 폴백. SceneLoader 정상 흐름에서는 GameManager.Start()가 맵을 미리 로드하지 않고 OnMainSceneReady(LoadGame 이후 호출)에서만 로드 — LoadGame이 currentMapId를 채우기 전에 맵이 먼저 로드되면 복원이 깨짐