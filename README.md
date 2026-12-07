# MadHatter — Unity 2D RPG 포트폴리오

> Unity 6 (Unity 2022.3에서 업그레이드) / C# / 1인 개발

아웃게임 UI, 콘텐츠 및 피처 개발 8년차 클라이언트 개발자입니다. 실무에서 주로 주어진 프레임워크 위에 콘텐츠를 구현하는 역할을 담당했습니다. 이 프로젝트는 프레임워크 자체의 설계부터 인게임 구조까지 직접 구현해보는 것을 목적으로 진행했습니다.

**[🖼 실무에서 진행한 프로젝트 화면 보기](https://github.com/river-minj/MadHatter/blob/main/Commercial_Project.md)**

---

## ▶ 플레이하기

**[🎮 WebGL 빌드 실행](https://river-minj.github.io/MadHatter_Build/)**

PC 브라우저 환경에서 플레이 가능합니다. (모바일 가상 조이스틱 지원)

---

## ▶ 개발 방식

이 프로젝트는 설계와 구현을 분리하는 방식으로 진행됐습니다.

**설계 — Claude와 대화 기반**  
씬 구조, 매니저 레이어, FSM 분리 구조, 데이터 파이프라인 방향(Excel → JSON → Database 싱글턴 → GameDatabase 파사드) 등 전체 아키텍처를 Claude와 주고받으며 결정했습니다. "왜 이 구조인가"에 대한 판단은 이 단계에서 이루어졌습니다.

**구현 — Claude Code 활용**  
설계 방향이 결정된 이후의 구현은 Claude Code에 컨텍스트와 요구사항을 전달하는 방식으로 진행했습니다. 데이터 파이프라인 전반(에디터 툴, JSON 변환, DataManager, GameDatabase 파사드), 상점·치트 콘솔·인벤토리 고도화·버그 수정 등 개별 기능이 해당됩니다. Unity MCP를 통한 플레이 모드 테스트까지 위임했으며, 초기 싱글턴 매니저 일부는 직접 작성했습니다.

**직접 구현 — 리소스 관리와 성능 개선**  
실무에서 경험이 적었던 리소스 관리와 성능 분석은 직접 설계하고 측정했습니다. UI 팝업의 Addressables 전환, 드롭 아이템 오브젝트 풀링, 타일맵 드로우콜 개선이 해당되며, 구현 코드를 직접 검토하고 Profiler와 Frame Debugger로 결과를 확인했습니다.

어떤 구조가 적합한지, 결과물이 의도에 맞는지는 직접 검토하고 결정했습니다.

---

## ▶ 구현된 시스템

| 시스템 | 내용 |
| --- | --- |
| 씬 전환 | SceneLoader 비동기 로딩 + LoadingUI 오버레이 |
| 데이터 파이프라인 | Excel → JSON → Database 싱글턴, GameDatabase 파사드 패턴 |
| 세이브 / 로드 | JSON 직렬화, 이벤트 기반 자동 저장 |
| 리소스 로드 방식 |	UI 팝업 Resources → Addressables 전환 |
| 퀘스트 시스템 | Kill / Collect / Talk / Explore 4종 목표, 체인 퀘스트, NPC 보상 수령 |
| 인벤토리 | 아이템 획득 / 장착 / 사용 |
| 상점 | 유한 / 무한 재고, 탭·스크롤뷰 재사용 |
| 동료 시스템 | 경로 추종 (PlayerTrailRecorder + CompanionController), 2열 대형 |
| 적 AI | FSM (Idle / Chase / Attack / Hit / Return / Die), 리스폰, 퀘스트 연동 중단 |
| 전투 | AutoAttack 컴포넌트 (범위 자동 공격), IDamageable 인터페이스, 콜라이더 간격 기반 근접 판정 |
| 드롭 아이템 | 가중치 기반 드롭 테이블, ObjectPool 재사용 |
| 렌더링 정렬 | 엔진 축 정렬(Transparency Sort Axis + SortingGroup)로 Y-Sort 통일 |
| 렌더링 최적화 | 머티리얼 통일 + Sprite Atlas + 사본 텍스처 정리로 타일맵 드로우 5회 → 1회 |
| NPC 상호작용 | IInteractable 다형성, 퀘스트 / 상점 / 대화 우선순위 처리 |
| UI | 범용 탭 시스템 + InfiniteScrollView 셀 재사용, 이벤트 기반 갱신 |
| 입력 | PC 키보드 + 모바일 / WebGL 가상 조이스틱 |
| WebGL 빌드 | 커스텀 템플릿 (9:16 반응형), Gzip + GitHub Pages 배포 |

---

## ▶ 설계 키워드

- **FSM 3분할** — Controller(데이터, 실행) / FSM(상태 전환) / State(행동 판단)로 역할을 분리했습니다. State는 Unity에 종속될 필요가 없다고 판단해 순수 C# 클래스로 구현했습니다.
- **IAnimator 추상화** — Spine과 스프라이트 시트를 동일한 인터페이스로 구동합니다. 애니메이션 방식이 바뀌어도 Controller 코드는 그대로 유지됩니다.
- **데이터 파이프라인** — Excel을 저장하면 에디터 툴이 자동으로 JSON으로 변환하고 데이터 클래스와 컬럼 간 유효성을 검사합니다. 코드 수정 없이 Excel 데이터만 바꿔도 게임에 반영됩니다.
- **이벤트 기반 UI 갱신** — UI가 Manager 상태를 매번 확인(폴링)하는 대신 OnInventoryChanged 같은 이벤트를 구독해 변경이 일어날 때만 갱신됩니다.
- **Addressables 전환** — Resources 기반 UI 팝업 1종을 Addressables로 전환했습니다. 비동기 로드 중 중복 요청을 막고 handle 기반으로 Load와 Release를 짝지어 관리하며 Addressables Profiler로 핸들 해제와 번들 언로드를 검증했습니다.
- **드롭 아이템 오브젝트 풀링** — 적 처치 시 생성되고 파괴되던 드롭 아이템을 ObjectPool<T>로 전환하고 줍기와 맵 전환 시 반납을 한 메서드로 통일해 중복 반납을 막았습니다. Profiler 에디터 기준으로 생성 시 GC 할당 320B → 0B, 처리 시간 0.13ms → 0.03ms를 확인했습니다.
- **정렬 규칙 단일화** — 캐릭터는 스크립트로 sortingOrder를 매 프레임 계산하고 타일맵 나무는 고정값을 쓰는 이중 규칙 때문에 앞뒤가 맞지 않았습니다. 엔진 축 정렬 하나로 통일해 타일·스프라이트·Spine이 같은 기준으로 정렬되고, 정렬 대상이 늘어나도 스크립트를 붙일 필요가 없게 했습니다.
- **컴포지션 우선** — AutoAttack을 독립 컴포넌트로 분리해 재사용성을 높였고 EnemyRespawner는 MapController에 코루틴 실행을 맡겨 책임을 나눴습니다. 동료가 플레이어를 따라가는 기능은 경로 기록(PlayerTrailRecorder)과 경로 추적(CompanionController)으로 역할을 분리했습니다.

---

## ▶ 기술 스택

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

---

## ▶ 설계 의도 · 트레이드오프 분석

개발 과정에서 어떤 이유로 이런 구조를 선택했는지, 그리고 어떤 문제를 만났는지를 정리했습니다.

**[📄 About_Project.md 읽기](./About_Project.md)**
