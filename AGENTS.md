# Unity 프로젝트 개발 규칙 (Scotoma)

## 1. 기본 불변 규칙 (Core Golden Rules)
- 유니티 프로젝트 경로는 `./Unity/Scotoma_Project/`이다.
- 작업 전 관련 C# 파일과 유니티 에디터 상태를 먼저 확인한다.
- 한 번에 하나의 기능 단위로 작게 수정한다 (Karpathy Guidelines).
- Packages, ProjectSettings, Scene, Prefab을 승인 없이 임의로 삭제하거나 변경하지 않는다.
- 변경 후 유니티 컴파일 확인 -> 콘솔 오류 점검 -> 플레이 모드 검증 순서를 거친다.
- 씬에 새 키패드를 설치할 때는 벽면에 고정하고, 버튼 면을 플레이어가 접근하는 쪽으로 향하게 한다.

---

## 2. 프로젝트 개요 및 기술 스택
- **프로젝트명**: 스코토마: 사각지대 (`SCOTOMA: Blind Angle`)
- **장르**: 3D 1인칭 시선 사각지대(Scotoma) 심리 공포 탈출 게임
- **엔진 및 버전**: Unity `6000.6.0f1` (Universal Render Pipeline `17.6.0`, Linear Color Space)
- **개발 언어 및 런타임**: C# (.NET Standard 2.1 / Unity 6 C#, Windows Standalone IL2CPP)
- **핵심 패키지**: `com.unity.render-pipelines.universal 17.6.0`, `com.unity.inputsystem 1.19.0` (Input System Only), `com.unity.ugui 2.6.0` (UGUI + TextMeshPro), `com.unity.test-framework 1.8.0`
- **핵심 목표**: 6개 스토리 씬(`Main` → `1F 로비/B1 전기실` → `2F 연구실` → `3F 실험실` → `4F 병동` → `RF 옥상 헬기장`)을 돌파하며, 양옆 측면 초광각 시야와 정면 중앙 맹점(`±18°~±28°`)을 지닌 선행 변이체를 피해 2차 정전 이후 3F 약물 준비실의 NC-7 괴사 주사기를 확보·처치하고 옥상 구조 헬기로 탈출한다.

---

## 3. 디렉터리 아키텍처 및 역할 분리
모든 자체 제작 에셋은 서드파티 패키지와의 충돌 방지를 위해 `Assets/_Project/` 산하에 격리 관리합니다.

```
Unity/Scotoma_Project/
├── Assets/
│   └── _Project/
│       ├── Materials/      # 영구 URP Lit 머티리얼 및 코어 프리팹 재질
│       ├── Prefabs/        # Player, Keycard, Door, Lobby, MedicalTrolley 등 정규 프리팹
│       ├── Resources/      # 런타임 로드 전용 (Audio 52종 + AudioMixer, Fonts 5종 + TMP SDF, Input, Localization 4개 언어, Materials/ScotomaShaderRegistry, Prefabs/ScotomaMonster, UI/Scotoma_HorrorCursor)
│       ├── Scenes/         # 정식 빌드 6개 스토리 씬 (Main, Entrance_Lobby, Floor2_ResearchLab, Floor3_ExperimentLab, Floor4_PatientWard, Rooftop_Helipad)
│       ├── Scripts/        # .asmdef 분리 모듈 (Scotoma.Runtime / Scotoma.Editor)
│       │   ├── Audio/      # ScotomaAudioManager (5버스 AudioMixer, 방향성 이명), SurfaceAudioTag
│       │   ├── Core/       # FloorTransitionManager, FloorScenarioController, LobbyPowerAndPuzzleController, RooftopEscapeController, FloorSceneMarkerRegistry, ScotomaSaveSystem(v2/3슬롯/커리어), ScotomaRunRanking, ScotomaDifficulty, ScotomaLocalization(KO/EN/JA/ZH), ScotomaInput, ScotomaUserSettings, ScotomaShaderRegistry, ScotomaSteamManager, ScotomaAssetStreamingManager, ScotomaPhysicsLayers, ScotomaCrashDiagnostics
│       │   ├── Gaze/       # GazeDetector (괴물 정면 맹점·측면 시야·차폐 LOS·방향성 이명 CrossY SSOT)
│       │   ├── Interaction/# IInteractable, PlayerInteractor, Keycard, ClueDocument, NecrosisSyringePickup, ScotomaPropFactory
│       │   ├── Monster/    # MonsterAI (정면 맹점/측면 시야/A* 길찾기/주사기 즉발 처치), RuntimeFloorNavGrid, ScotomaMonsterRigBuilder
│       │   ├── Player/     # PlayerController (CharacterController, 층별 변이 0~2단계, 바닥 재질 발소리), PlayerFlashlightController, PlayerViewmodelController, BasementMapTraversal, NextAreaElevator
│       │   ├── UI/         # HUDController (No-HUD 조준점·자막 큐·CC·온보딩·스피드런 타이머), PauseAndOptionsUI, TitleMenuController, InventoryUI, DocumentReaderUI, BreakerPuzzleUI, ScotomaUiTheme, ScotomaCreditsCatalog
│       │   └── Editor/     # 씬/빌드 검증 가드(ExternalAssetIntegrityGuard, ReleaseBuildHygieneGuard, BuildSceneValidationGuard), ScotomaBuildPipeline, Phase2/3 설정 도구
│       ├── Settings/       # ScotomaControls.inputactions, URP 6단계 품질 자산, UniversalRendererData (SSAO/Decal), ScotomaPreloadVariants.shadervariants
│       ├── Tests/          # Scotoma.Tests.EditMode / Scotoma.Tests.PlayMode 자동화 회귀 테스트
│       └── link.xml        # IL2CPP Managed Stripping 보존 선언
├── Packages/               # Unity 패키지 매니페스트
└── ProjectSettings/        # TagManager(레이어 6~12), GraphicsSettings, ProjectSettings(IL2CPP/Linear/Cursor)
```

---

## 4. 코어 메커니즘 및 수학적 불변 규칙
### 4.1. 괴물 측면 시야 및 정면 중앙 맹점(Scotoma) 판정 (`GazeDetector` SSOT)
괴물 정면 벡터($\vec{M}_F$)와 괴물에서 플레이어를 향하는 수평 방향 벡터($\vec{P}$)의 각도($\theta$) 및 물리 차폐(LOS)를 매 틱 판정합니다:
- **정면 중앙 맹점 (`FrontBlindSpot`)**: 난이도 프리셋(`ScotomaDifficulty`)에 따라 `±28°`(탐색) / `±22°`(표준) / `±18°`(악몽) 이내 — 괴물이 정면을 보지 못하는 생존·주사 기습 구역.
- **좌우 측면 초광각 시야 (`SideVision`)**: 정면 맹점 외곽~후방 시작각(`155°~164°`) — `[F]` 손전등 점등 시 감지 거리 확장(`1.38×`)·지연 단축(`0.78×`), 2차 정전 소등 시 은신 보너스(`0.72×`).
- **후방 사각지대 (`RearBlindSpot`)** 및 **근접 접촉 반경 (`ProximityContactRadius`)**: 4F 주사기 소지 정면 접근 시 근접 유예 반경(`0.75~1.00m`) 적용.
- **방향성 청각 외적 (`ListenerStereoCrossY`)**: 플레이어 카메라 전방과 괴물 방향의 외적 $Y$성분으로 이명 루프의 좌/우 스테레오 패닝(`±0.8`)을 실시간 보간.

### 4.2. 층별 신체 변이 및 게임오버 층 롤백
- **1F/B1/2F**: 정상 이동 (`Stage0_Normal`) / **3F**: 1차 변이 점프 불가 (`Stage1_NoJump`) / **4F/RF**: 2차 변이 점프 불가 + 단거리 달리기 후 현기증·호흡곤란 (`Stage2_ShortSprintFatigue`).
- 게임오버 재도전 시 `FloorTransitionManager.RollbackCurrentFloorItemsAndIncompleteFragments()`로 현재 층 진입 스냅샷(`FloorEntrySnapshot`) 기준 아이템·미완성 단서 조각만 롤백하며 완성 단서는 보존합니다.
- 4F 옥상 탈출 시 `ScotomaRunRanking.Evaluate()`가 멀티 엔딩(일반/진엔딩/악몽)·타임어택 랭크(`S/A/B/C`)를 판정해 커리어 기록 및 도전과제를 갱신합니다.

### 4.3. UI 조작 간섭 차단 및 입력 규약
- 모든 런타임 입력은 `ScotomaInput`(New Input System `ScotomaControls.inputactions`, KB+M + Gamepad 지원)을 단일 진입점으로 사용하며 레거시 `UnityEngine.Input` 직접 호출을 금지합니다.
- 인게임 상호작용 및 클릭 로직 실행 전 `EventSystem.current.IsPointerOverGameObject()`와 모달 상태(`PauseAndOptionsUI.IsOpen`, `DocumentReaderUI.IsReading`, `InventoryUI.IsOpen`, `BreakerPuzzleUI.IsOpen`)를 반드시 확인합니다.

---

## 5. C# 코딩 컨벤션 및 최적화 수칙
- **변수 및 접근 제한자**: 인스펙터 노출 변수는 `[SerializeField] private`를 사용하며 `public` 필드 노출은 지양합니다.
- **가비지 컬렉션(GC) 최소화**: `Update()` / `FixedUpdate()` 루프 내 `new`, 문자열 연결(`+`), LINQ 쿼리 호출을 금지합니다.
- **셰이더 웜업 불변 규칙**: 런타임 스크립트에서 `Shader.Find(...)` 호출을 금지하며, 반드시 `ScotomaShaderRegistry` 직렬화 레지스트리 및 템플릿 머티리얼을 사용합니다.
- **외부 에셋 무결성**: `.gitignore` 제외 외부 라이선스 에셋 5종은 `Tools/external_assets_manifest.json`으로 SHA-256 검증되므로 임의 수정하지 않습니다.
- **Gizmos 디버깅 지원**: 괴물 정면 맹점/측면 시야/A* 경로 및 상호작용 범위는 `OnDrawGizmosSelected()`로 Scene 뷰에서 확인할 수 있도록 유지합니다.

---

## 6. Unity CLI / MCP 명령 확인
- 명령 이름을 추측하지 말고 연결된 에디터의 명령 목록·도구 스키마를 먼저 확인한다.
- 열린 씬 목록의 현재 명령은 `scene list_open`이다. `scene list`는 지원하지 않으며 호출하면 콘솔 오류가 기록된다.
- 셸에서는 `unity command scene list_open --project-path "C:/Scotoma/Unity/Scotoma_Project" --caller plugin --skill unity-cli --format json`을 사용한다.
- MCP에서는 노출된 실제 도구 이름·그룹 스키마를 따른다. 개별 도구 모드의 `scene_list_open`과 그룹 모드의 호출 형식을 혼동하지 않는다.
- 연결 확인·명령 변경·오류 처리 방법은 `Docs/UnityConnection.md`를 참고한다. 연결 명령 오류를 해결하기 위해 게임 코드나 Pipeline 패키지에 임의의 별칭을 추가하지 않는다.
