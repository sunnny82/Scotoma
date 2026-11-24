# 스코토마: 사각지대 (`SCOTOMA: Blind Angle`) — 정식 상용 출시(PC/Steam) 준비도 점검 및 P0/P1/P2 갭 리포트

---

## 1. 문서 개요 및 점검 기준 (Metadata & Scope)

| 항목 | 내용 |
| :--- | :--- |
| **점검 대상 저장소** | `c:\Scotoma` (Unity 프로젝트: `Unity/Scotoma_Project/`, 문서: `Docs/` 기존 25개[본 리포트 포함 총 26개], 설치 도구: `Tools/` 10개) |
| **실측 엔진 및 파이프라인** | Unity `6000.6.0f1 (f7f8ed4d1e24)` (`ProjectSettings/ProjectVersion.txt:1–2`), Universal Render Pipeline `17.6.0` (`Packages/manifest.json:7`), UGUI `2.6.0`, Input System `1.19.0` |
| **목표 플랫폼 및 출시 기준** | PC(Windows) / Steam 정식 상용 출시 (유료 풀프라이스 또는 상업 인디 호러 패키지 기준) |
| **점검 방법론** | `commercial-grade-project-advisor` **5대 프린시펄 전문가 관점**(① 제품 기획·UX/게임성, ② 시스템 아키텍트·테크 리드, ③ 성능·QA/안정성, ④ 보안·컴플라이언스·운영, ⑤ 상용화·비즈니스 전략) 기반 **6대 상용화 필수 영역** 전수 대조 검증 |
| **검증 방식** | 저장소 내 모든 런타임 C# 스크립트(25개), 주요 에디터 스크립트, `ProjectSettings/*.asset`, `Packages/manifest.json`, `.unity` 씬 YAML(6개), 프리팹(47개), `Docs/` 및 서드파티 라이선스 파일 직접 정적 전수 확인 |

> **참고**: 본 문서는 정적 코드·씬·에셋·설정 대조 결과를 기반으로 작성되었으며, 미제작 씬(`Floor2_ResearchLab.unity`, `Rooftop_Helipad.unity`) 및 `.gitignore`로 제외된 외부 에셋의 로컬 설치 여부에 따라 런타임 동작 세부 사항은 달라질 수 있습니다.

---

## 2. 현재 프로젝트 현황 요약 (Implemented vs. Drift)

### 2.1. 실측 코드·에셋 현황 요약
- **스크립트 구성 (`Assets/_Project/Scripts/`)**:
  - 런타임 C# 스크립트 **25개** (`Core` 6, `Player` 4, `UI` 5, `Interaction` 6, `Gaze` 1, `Monster` 1, `Audio` 1, `Utils` 1), 에디터 C# 스크립트 **46개**, 서드파티 C# 스크립트 **2개**(`GasStationCarAlarm.cs`, `GasStationCarryable.cs`).
  - **모듈 경계 / 테스트 / 입력 / 오디오 인프라**: `.asmdef`/`.asmref` **0개**, EditMode/PlayMode 테스트 **0개**, `.inputactions` **0개**, `Assets/_Project/Audio/` 내 오디오 파일 **0개**(`.gitkeep` 1개만 존재), 프로젝트 전체 `.mixer`(`AudioMixer`) **0개**.
- **씬 및 에셋 구성 (`Assets/`)**:
  - 총 비메타(`.meta` 제외) 파일 **2,768개**, 약 **1,999.56 MB** (`_Project` 2,028개 / 269.81 MB, `ThirdParty` 508개 / 1,030.21 MB, `RetroStyleGames` 150개 / 330.24 MB, `Dnk_Dev` 76개 / 369.27 MB, 루트 에셋·플레이스홀더 6개).
  - `_Project/Scenes/*.unity` **6개**: `Main.unity`, `Entrance_Lobby.unity`, `Floor3_ExperimentLab.unity`, `Floor4_PatientWard.unity` (4개 빌드 등록), `Map_Blockout_A.unity`, `Map_Work.unity` (2개 미등록 개발용 씬). 이 외 서드파티 데모 씬 5개(`Dnk_Dev/HospitalHorrorPack/Map_Hosp1.unity`, `GasStation` 데모 3종, `ElectricalShield/Scene/Scene.unity`) 존재.
  - `_Project/Prefabs/*.prefab` **47개**: 소품·탈출 덕트·사다리 프리팹 위주이며, `Player`/`Monster`/`Keycard`/`Door` 핵심 게임플레이 프리팹은 부재.

### 2.2. 이미 구현된 핵심 기능 (오진 방지용 기준선)
현재 프로젝트는 단순 빈 프로토타입이 아니라, **런타임 부트스트랩(`[RuntimeInitializeOnLoadMethod]`) 아키텍처**를 중심으로 상당 수준의 수직 슬라이스(Vertical Slice) 코어 루프가 구현되어 있습니다.

1. **시선 역학 및 괴물 사각지대 코어 (`GazeDetector.cs`, `MonsterAI.cs`)**:
   - 괴물의 양옆 돌출 안구 기반 **정면 중앙 맹점(`±20°`, `FrontBlindSpot`)**, **좌우 측면 초광각 시야(`±20°~±160°`, `SideVision`)**, **후방 사각지대(`>160°`, `RearBlindSpot`)**, **근접 접촉 감지(`1.5m`)** 및 청각 비반응(`reactsToSound = false`) 로직이 구현되어 있습니다.
   - `MonsterAI`는 `IInteractable`을 구현하여 4F 클라이맥스에서 정면 사각지대(`2.65m` 이내) 접근 후 `[E]` 홀드(`0.25초`)로 괴사 약물 주사 처치(`TryInjectNecrosisSyringe`) 및 옥상 열쇠 드롭을 지원합니다.
2. **1F 로비 & B1 발전기실 퍼즐 루프 (`LobbyPowerAndPuzzleController.cs`, `BreakerPuzzleUI.cs`, `BasementMapTraversal.cs`, `NextAreaElevator.cs`)**:
   - 1차 정전 → 지하 철계단 진입 시 계단 붕괴(`TriggerStairCollapse`) → 5스위치 `60 kW` 정격 부하 밸런싱 분전반 퍼즐(`BreakerPuzzleUI`, 과부하 트립·스파크 연출 포함) → 전력 복구 및 직원 게이트 자동 잠금 → 승강기 뒤편 수동 사다리 등반 및 천장 환풍구 2회 강타 파손 복귀 → 1F 키카드 인증 및 승강기 탑승이 구현되어 있습니다.
   - 후반부 4F 정문 출입증 확보 후 1F 정문 인증 시 **2차 정전 및 비상 대피 프로토콜**(`TriggerSecondBlackoutAndEmergencyProtocol`) 발동까지 구현되어 있습니다.
3. **3F/4F 시나리오 및 단계적 유전자 변이 (`FloorScenarioController.cs`, `PlayerController.cs`)**:
   - `PlayerController.SetMutationStageByFloor`를 통해 1F~2F 정상(`Stage0_Normal`) → 3F 점프 불가(`Stage1_NoJump`) → 4F 이후 단거리 달리기 후 현기증·호흡곤란(`Stage2_ShortSprintFatigue`) 및 런타임 Global `Volume` 포스트프로세싱(비네트·색수차·색조 보정·렌즈 왜곡), 절뚝거림 카메라 모션이 구현되어 있습니다.
4. **단서 문서·아카이브·사용자 설정·빌드 가드·객체 풀링**:
   - `ClueDocumentBinder.cs`와 `DocumentReaderUI.cs`가 1F/B1(3종)·2F(2종)·3F(3종)·4F(3종) 총 11종의 단서 데이터, 절차적 시야각 도식(`CreateScotomaDiagramTexture`), 열람 중 시간 정지(`Time.timeScale = 0`), 아카이브 저장을 제공합니다.
   - `ScotomaUserSettings.cs` + `PauseAndOptionsUI.cs`가 음량 3종·마우스 감도·FOV·Y축 반전의 `PlayerPrefs` 저장 및 ESC 일시정지를 제공합니다.
   - `BuildSceneValidationGuard.cs`(`IPreprocessBuildWithReport`) + `FloorSceneRegistryTools.cs`가 빌드 전 스토리 씬 누락 차단을 지원하며, `BrokenLiftFaultEffect.cs` 및 `ScotomaAudioManager.cs`에 `UnityEngine.Pool.ObjectPool<T>`가 적용되어 있습니다.

### 2.3. 기획·문서와 실제 구현 간 주요 드리프트 (Documentation & Design Drift)

| 구분 | 문서 명세 (`AGENTS.md`, 기획서, 가이드) | 실제 프로젝트 구현 상태 |
| :--- | :--- | :--- |
| **엔진/렌더러** | `AGENTS.md:15` — `Unity 6000.3.5f2 (3D Core 템플릿)` | `ProjectVersion.txt:1` = `6000.6.0f1`, `Packages/manifest.json:7` = `URP 17.6.0` |
| **씬 구성** | `AGENTS.md:31` — `Main` 단일 씬 / `Docs/Floor2IntegrationGuide.md` — 6개 스토리 씬 (`Main`→`1F`→`2F`→`3F`→`4F`→`RF`) | `Main.unity`는 타이틀 메뉴로 전환되었고 `1F`, `3F`, `4F`만 실존. `Floor2_ResearchLab.unity`·`Rooftop_Helipad.unity` **미제작** |
| **핵심 메커니즘** | `AGENTS.md:48–60` — 플레이어 시선 억제(`28°~72°`) + `Space` 눈 깜빡임 / `BlastHatch` 3키카드 탈출 | `Docs/GameConcept_Template.md:4,46–69` 기준으로 **괴물 정면 사각지대(`±20°`)** 모델로 전면 개편되었으나 `PlayerController.UpdateEyeStrain()`·`GameManager.cs`·`BlastHatch.cs` 레거시 코드가 잔존 |
| **코어 프리팹/UI** | `AGENTS.md:30,66` — `Player`/`Monster`/`Keycard`/`Door` 프리팹, No-HUD 방향 | 해당 4종 프리팹 부재(`FloorScenarioController`가 런타임 프리미티브 생성), `GameManager`는 모든 씬에서 0회 배치 |

---

## 3. P0 / P1 / P2 분류 기준 정의 (Tier Definitions & Gate Rules)

상용 출시 점검의 모든 미구현·결함 항목은 중복 없이 아래 3단계 중 정확히 하나에 배정됩니다.

| 등급 | 정의 (Classification Criteria) | 출시 게이트 규칙 (Release Gate) | 해당 유형 예시 |
| :--- | :--- | :--- | :--- |
| **P0 — 출시 차단 필수 (Release Blocker)** | ① 캠페인 완결성 훼손(미제작 스토리 씬·엔딩 부재), ② 에셋/프리팹 파손(GUID 누락), ③ 소프트락·AI 길찾기 붕괴·오작동 핫키·포커스 이탈 사망 등 치명적 게임플레이 결함, ④ 상용 출시 불가 수준의 임시 프로토타입(프리미티브 괴물, 합성음 전용 오디오), ⑤ 크로스 OS 폰트 깨짐·세이브/로드 부재·리바인딩/게임패드 불가·디스플레이/품질 설정 결함, ⑥ 재현 불가 빌드(`.gitignore` 누락)·테스트 전무·저작권/라이선스 위반(미기재 팩·CC BY/OFL 고지 누락)·출시 메타데이터 미설정 | **Hard Stop (출시 절대 불가)**: 단 1건이라도 미해결 시 RC 빌드 승인, Steam 스토어 심사 통과 및 정식 유료 판매가 불가능하며 환불·법적 분쟁·진행 불가를 초래 | 미제작 2F/옥상 씬, `MedicalTrolley` 파손, NavMesh 부재, `R` 리셋 핫키, 세이브/로드 부재, `Malgun Gothic` 폴백, `Dnk_Dev` 라이선스 누락, `DefaultCompany` 설정 |
| **P1 — 상용 품질·플랫폼 필수 (Commercial Quality & Platform Essential)** | 게임의 엔드투엔드 완주 자체는 가능하나, PC/Steam 상용 패키지 구매자가 기본 기대하는 **조작감·시청각 완성도·플랫폼 연동·현지화·접근성·유지보수성** 요건. 미구현 시 부정 리뷰 급증, 높은 환불률, Steam 기능 미비로 경쟁력이 심각하게 저하됨 | **Quality Gate (상용 출시 권장 필수)**: P0 해결 후 정식 출시 전(또는 Early Access→1.0 전환 전) 반드시 확보해야 하는 품질 기준 | Steamworks(Cloud/도전과제/오버레이), 다국어 로컬라이제이션, 접근성(자막/색각/멀미), 온보딩 튜토리얼, 방향성 사운드, URP SSAO/Decal, `.asmdef`·IL2CPP·크래시 수집 |
| **P2 — 고도화·확장·운영 (Polish, Expansion & Ops)** | 제품의 차별화, 리플레이성, 다권역 확장, 장기 운영 자동화를 강화하는 부가 가치 요소. 코어 경험과 플랫폼 기본 요건이 안정화된 이후 우선순위에 따라 선택·단계적으로 투입 | **Scale / Ops Gate (확장 단계)**: P0·P1 확정 전 무리한 범위 확장(Scope Creep)을 피하기 위해 후속 마일스톤으로 분리 | 리플레이/난이도 모드, 멀티 엔딩, 1인칭 뷰모델/컷신, Addressables 스트리밍, CI/CD SteamPipe 자동 배포, Steam Deck 공식 검증, GRAC 심의·마케팅 자산 |

---

## 4. 종합 요약표 (Executive Gap Dashboard)

### 4.1. 영역별 P0 / P1 / P2 집계

| 상용화 점검 영역 | 전문가 주 관점 | P0 (출시 차단) | P1 (상용 품질) | P2 (고도화·운영) | 합계 |
| :--- | :--- | :---: | :---: | :---: | :---: |
| **영역 1. 게임플레이·콘텐츠·AI·레벨 완결성** | 제품 기획·UX/게임성 | 5 | 2 | 1 | **8** |
| **영역 2. 시청각 연출·게임 필·에셋 품질** | 제품 기획·아트/오디오 | 3 | 5 | 1 | **9** |
| **영역 3. UI/UX·설정·접근성·로컬라이제이션** | 제품 기획·플랫폼 UX | 3 | 3 | 1 | **7** |
| **영역 4. 기술 아키텍처·입력·저장·성능 최적화** | 시스템 아키텍트·성능 | 3 | 3 | 1 | **7** |
| **영역 5. QA·안정성·자동화 테스트·빌드/CI 파이프라인** | 성능·QA/안정성·운영 | 2 | 2 | 1 | **5** |
| **영역 6. 플랫폼(Steam)·법무/라이선스·스토어 출시 준비** | 보안/컴플라이언스·비즈니스 | 3 | 2 | 1 | **6** |
| **총계** | — | **19** | **17** | **6** | **42** |

### 4.2. 전체 식별 항목 인덱스

| ID | 영역 | 등급 | 항목명 | 핵심 근거 파일 |
| :--- | :---: | :---: | :--- | :--- |
| `G1-01` | 1 | **P0** | 2층(`Floor2_ResearchLab`)·옥상(`Rooftop_Helipad`) 씬 미제작 및 강제 스킵 | `EditorBuildSettings.asset`, `FloorTransitionManager.cs` |
| `G1-02` | 1 | **P0** | 괴물 AI NavMesh 길찾기 부재 및 장애물 끼임 리스크 | `MonsterAI.cs`, `Packages/manifest.json`, 전체 `.unity` |
| `G1-03` | 1 | **P0** | `GazeDetector` vs `MonsterAI` 이원화 LOS로 웅크리기 엄폐 붕괴 | `GazeDetector.cs`, `MonsterAI.cs`, `PlayerController.cs` |
| `G1-04` | 1 | **P0** | 인게임 무방비 `R` 리셋 핫키 5곳 잔존 (진행도 초기화 위험) | `LobbyPowerAndPuzzleController.cs`, `FloorScenarioController.cs` 외 3개 |
| `G1-05` | 1 | **P0** | 사망/`GameOver` 상태 머신 충돌 및 실패 연출·UI 미구현 | `GameManager.cs`, `MonsterAI.cs`, `FloorScenarioController.cs` |
| `G1-06` | 1 | **P1** | 초반 3분 온보딩·튜토리얼 부족 및 No-HUD 프롬프트 비노출 | `HUDController.cs`, `FloorScenarioController.cs` |
| `G1-07` | 1 | **P1** | 활성 48–55 Hz `Focus` 카메라 흔들림·`MapWalkthroughControls` 자동 주입·레거시 코드 정리 | `PlayerController.cs`, `FloorScenarioController.cs`, `BlastHatch.cs` |
| `G1-08` | 1 | **P2** | 난이도 모드·멀티 엔딩·수집 보상 등 리플레이성 확장 | `PauseAndOptionsUI.cs`, `FloorTransitionManager.cs` |
| `G2-01` | 2 | **P0** | `MedicalTrolley.prefab` 파손 참조 (3F·4F 각 3개 인스턴스 및 `M_MedicalTrolley.mat` 텍스처 누락) | `MedicalTrolley.prefab`, `M_MedicalTrolley.mat`, `Floor3_ExperimentLab.unity`, `Floor4_PatientWard.unity` |
| `G2-02` | 2 | **P0** | 괴물 3D 모델·리깅·애니메이터 부재 (17개 프리미티브 조합) | `FloorScenarioController.cs`, `Floor3_ExperimentLab.unity` |
| `G2-03` | 2 | **P0** | 자체 오디오 클립 0개(22kHz 모노 합성음 의존) 및 `AudioMixer` 부재 | `Assets/_Project/Audio/`, `ScotomaAudioManager.cs`, `AudioManager.asset` |
| `G2-04` | 2 | **P1** | 좌/우 방향성(`CrossY`) 스테레오 괴물 청각 피드백 미연동 | `GazeDetector.cs`, `ScotomaAudioManager.cs` |
| `G2-05` | 2 | **P1** | 키카드·주사기 프리미티브 대체 및 핵심 게임플레이 프리팹 부재 | `FloorScenarioController.cs`, `LobbyPowerAndPuzzleController.cs`, `Prefabs/` |
| `G2-06` | 2 | **P1** | URP RendererFeatures(SSAO/Decal) 공백, 4F 프로브 0개 및 Gamma 색공간 | `UniversalRendererData.asset`, `Floor4_PatientWard.unity`, `ProjectSettings.asset` |
| `G2-07` | 2 | **P1** | 발소리 재질 분류의 씬 이름·하드코딩 좌표 박스 의존 | `PlayerController.cs` |
| `G2-08` | 2 | **P2** | 1인칭 팔/아이템 뷰모델 및 시네마틱 컷신 연출 | `PlayerController.cs`, `NecrosisSyringePickup.cs` |
| `G2-09` | 2 | **P1** | 일시정지·문서 열람·포커스 이탈 시 `AudioListener.pause` 미연동 (이명·앰비언스 상시 재생) | `ScotomaAudioManager.cs`, `PauseAndOptionsUI.cs`, `DocumentReaderUI.cs` |
| `G3-01` | 3 | **P0** | OS 동적 폰트(`Malgun Gothic`→`LegacyRuntime.ttf`) 및 28KB 서브셋 글리프 깨짐 위험 | `HUDController.cs`, `PauseAndOptionsUI.cs`, `ScotomaTerminal.ttf` |
| `G3-02` | 3 | **P0** | PC 디스플레이/품질 설정·창 크기 조절(`resizableWindow: 0`)·다중 모니터 선택 부재 및 URP null | `PauseAndOptionsUI.cs`, `QualitySettings.asset`, `ProjectSettings.asset`, `TitleMenuController.cs` |
| `G3-03` | 3 | **P0** | UI 클리핑·Raycast 관통·`Main.unity` 포함 `StandaloneInputModule` 충돌·Submit 차단·아카이브 절단/소실 | `Main.unity`, `DocumentReaderUI.cs`, `HUDController.cs`, `PauseAndOptionsUI.cs`, `TitleMenuController.cs` |
| `G3-04` | 3 | **P1** | 다국어 로컬라이제이션 시스템 부재 (`com.unity.localization` 없음, 한국어 하드코딩) | `Packages/manifest.json`, UI/Core 스크립트 전반 |
| `G3-05` | 3 | **P1** | 인게임 종료 확인 팝업 부재 및 단서 총량 표기 불일치(`10` vs `11`) | `PauseAndOptionsUI.cs`, `TitleMenuController.cs`, `ClueDocumentBinder.cs` |
| `G3-06` | 3 | **P1** | 접근성 옵션(자막 CC, 색각 보정, 광과민성·멀미·색수차 완화 토글) 부재 | `PlayerController.cs`, `ScotomaUserSettings.cs`, `PauseAndOptionsUI.cs` |
| `G3-07` | 3 | **P2** | 다국어 확장(JP/ZH), TMP SDF 통합 및 커스텀 공포 커서 | `ProjectSettings.asset`, `Assets/_Project/UI/` |
| `G4-01` | 4 | **P0** | 진행 상태 세이브/로드·타이틀 이어하기 부재 및 `PlayerPrefs` 방어 검증 미비 | `FloorTransitionManager.cs`, `Main.unity`, `ScotomaAudioManager.cs` |
| `G4-02` | 4 | **P0** | `.inputactions` 0개 및 레거시 `UnityEngine.Input.*` 12개 스크립트 전면 의존 | `Packages/manifest.json`, `ProjectSettings.asset`, 12개 런타임 `.cs` |
| `G4-03` | 4 | **P0** | Alt-Tab/포커스 이탈 시 자동 일시정지 미구현으로 비활성 중 피격 위험 | `ProjectSettings.asset`, `MapWalkthroughControls.cs`, `PauseAndOptionsUI.cs` |
| `G4-04` | 4 | **P1** | `GameManager.Instance` 매 프레임 씬 스캔 및 `SyncTransforms`/미추적 코루틴 | `GameManager.cs`, `MonsterAI.cs`, `NextAreaElevator.cs`, `FloorScenarioController.cs` |
| `G4-05` | 4 | **P1** | `.asmdef` 모듈 경계 부재 및 `ProjectSettings` IL2CPP/코드 스트리핑 미설정 | `Assets/_Project/Scripts/`, `ProjectSettings.asset` |
| `G4-06` | 4 | **P2** | Addressables 스트리밍·텍스처/메모리 예산 최적화 및 `TagManager` 정리 | `Assets/`, `TagManager.asset`, `Packages/manifest.json` |
| `G4-07` | 4 | **P1** | 셰이더/PSO 사전 웜업 부재 및 런타임 `Shader.Find`·`_EMISSION` 배리언트 스트리핑 리스크 | `GraphicsSettings.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `FloorScenarioController.cs` 외 2개 |
| `G5-01` | 5 | **P0** | `.gitignore` 외부 에셋 6종 제외로 클린 클론·CI 빌드 재현 불가 | `.gitignore`, `Tools/*.py`, `Assets/ThirdParty/` |
| `G5-02` | 5 | **P0** | `com.unity.test-framework` 미등록 및 EditMode/PlayMode 자동화 테스트 0개 | `Packages/manifest.json`, `ProjectSettings.asset`, `Assets/_Project/Scripts/` |
| `G5-03` | 5 | **P1** | 크래시 리포팅 비활성·예외 원격 수집 부재 및 디버그 경로 분리 미비 | `ProjectSettings.asset`, `MapWalkthroughControls.cs`, `FloorTransitionManager.cs` |
| `G5-04` | 5 | **P1** | 미출시 데모 씬·블록아웃·대용량 외부 팩·학사 양식 문서 격리 및 정리 | `Assets/Dnk_Dev/`, `Assets/RetroStyleGames/`, `Map_Blockout_A.unity`, `Docs/03_중간보고서_양식.docx` |
| `G5-05` | 5 | **P2** | CI/CD 자동 빌드·테스트·SteamPipe 업로드 파이프라인 구축 | 저장소 루트(`.github/` 부재) |
| `G6-01` | 6 | **P0** | `Dnk_Dev/HospitalHorrorPack` 라이선스 증빙 및 `ThirdParty/AmbientCG` `AssetCredits.md` 누락 | `Floor4_PatientWard.unity`, `Assets/Dnk_Dev/`, `Assets/ThirdParty/AmbientCG/`, `Docs/AssetCredits.md` |
| `G6-02` | 6 | **P0** | CC BY 4.0(10종) & SIL OFL 1.1 인게임 Credits UI 및 `THIRD_PARTY_NOTICES.txt` 미탑재 | `Docs/AssetCredits.md`, `FontLicense.txt`, `Main.unity` |
| `G6-03` | 6 | **P0** | `ProjectSettings.asset` 출시 기본 메타데이터(`DefaultCompany`, 스플래시, 아이콘) 미설정 | `ProjectSettings/ProjectSettings.asset` |
| `G6-04` | 6 | **P1** | Steamworks SDK 미연동 (Steam Cloud, 도전과제, 오버레이 일시정지, Rich Presence) | `Packages/manifest.json`, `Assets/` (`Plugins/` 부재) |
| `G6-05` | 6 | **P1** | 활성 텔레메트리(`submitAnalytics: 1`)·Steam AI 고지/`NoAI` 심사·미사용 AI 패키지 및 EULA/개인정보방침 | `manifest.json`, `ProjectSettings.asset`, `EditorPipelineConfig.json`, `FreeStreetLitterSampler`, `GasStation` |
| `G6-06` | 6 | **P2** | Steam Deck 검증(1280×800), 연령등급(GRAC), 루트 문서(`AGENTS.md`/`README.md`) 현행화 | `AGENTS.md`, `c:\Scotoma\` 루트 |

---

## 5. 상용화 필수 체크리스트 영역별 상세 점검

### 영역 1. 게임플레이·콘텐츠·AI·레벨 완결성 *(렌즈: 제품 기획 & UX/게임성 디렉터)*

#### [G1-01] `P0` — 2층 연구원 업무실(`Floor2_ResearchLab.unity`) 및 옥상 헬기장(`Rooftop_Helipad.unity`) 씬 미제작 및 강제 브리지 스킵
- **현황 및 검증 근거**:
  - `Docs/GameConcept_Template.md:31–41, 73–104` 및 `Docs/Floor2IntegrationGuide.md:11–21`, `FloorSceneRegistryTools.cs:25–33`는 6개 정규 스토리 씬(`Main` → `Entrance_Lobby` → `Floor2_ResearchLab` → `Floor3_ExperimentLab` → `Floor4_PatientWard` → `Rooftop_Helipad`)을 정의합니다.
  - 실제 `Unity/Scotoma_Project/Assets/_Project/Scenes/`에는 `Floor2_ResearchLab.unity`와 `Rooftop_Helipad.unity`가 존재하지 않으며, `ProjectSettings/EditorBuildSettings.asset:7–19`에도 4개 씬(`Main`, `Entrance_Lobby`, `Floor3_ExperimentLab`, `Floor4_PatientWard`)만 등록되어 있습니다.
  - 미제작 구간을 우회하기 위해 `FloorTransitionManager.cs:589–594`가 1F 승강기 탑승 시 `progress.HasFloor2To3FKeycard = true`를 강제 부여하고 `1F → 3F`로 건너뛰며, `FloorScenarioController.cs:788–803` 및 `FloorTransitionManager.cs:254–285`는 4F 비상계단 방화문 상호작용 시 옥상 씬 진입 없이 `TriggerDirectRooftopEscapeFromStairwell()`로 즉시 엔딩 팝업(`ShowEscapeEnding()`)을 띄웁니다.
- **분류 사유 (P0)**: 전체 6개 스토리 구역 중 2개 구역(약 33%)이 부재하여 괴물 첫 조우 전 2F 서사·사각지대 학습 구간과 최종 헬기장 탈출 클라이맥스가 생략됩니다. 상용 캠페인이 미완성 상태이므로 출시 차단 사유입니다.
- **권장 조치**:
  1. `Map_Blockout_A.unity` 기반(`Docs/Floor3LayoutOptions.md:3`) 또는 신규 레벨 제작으로 `Floor2_ResearchLab.unity`를 완성하고 `Scotoma/Scenes/Create Floor2 Gameplay Marker Stubs` 및 `Validate Floor2 Integration` 통과.
  2. `Rooftop_Helipad.unity` 제작 및 `FloorTransitionManager.TryOpenRooftopHelipadDoor()`(`FloorTransitionManager.cs:444–469`)가 실제 옥상 문·헬기 착륙장 탈출 시퀀스를 타도록 연결.
  3. 두 씬 완성 후 `FloorTransitionManager.cs:589–594`의 강제 브리지 스킵 및 `TriggerDirectRooftopEscapeFromStairwell()` 폴백 제거, `Scotoma/Scenes/Sync Build Settings`로 6개 씬 등록.

#### [G1-02] `P0` — 괴물 AI NavMesh 길찾기 부재 및 장애물 끼임·벽 관통 리스크
- **현황 및 검증 근거**:
  - `Packages/manifest.json:1–11`에 `com.unity.ai.navigation`(및 `com.unity.modules.ai`) 패키지가 미설치되어 있습니다.
  - `_Project/Scenes/*.unity` 6개 씬 YAML 전체에서 `m_NavMeshData: {fileID: 0}`이며 `NavMeshAgent` 컴포넌트는 `0`개입니다.
  - `MonsterAI.cs:499–549, 602–632`는 `transform.position` 직접 보간 이동과 `Physics.SphereCast(..., 0.35f/0.36f)` 단일 전방 충돌 슬라이딩(`GetNavigationTarget`)만 수행합니다.
- **분류 사유 (P0)**: 3F 실험실과 4F 병동의 좁은 문틀·책상·병상·코너에서 추격(`Chasing`) 중 U자형 장애물이나 모서리에 걸려 괴물이 영구 정지하거나, 웨이포인트 사이 벽면에 끼여 공포 게임의 핵심 긴장 루프가 붕괴할 치명적 AI 결함입니다.
- **권장 조치**: `com.unity.ai.navigation` 패키지를 도입해 `Floor3_ExperimentLab.unity` 및 `Floor4_PatientWard.unity`에 정적 `NavMeshSurface`를 베이크하고, `MonsterAI` 이동 로직(`ExecutePatrol`, `ExecuteChase`)을 `NavMeshAgent` 기반 경로 탐색으로 교체합니다.

#### [G1-03] `P0` — `GazeDetector` vs `MonsterAI` 이원화 시선 차폐(LOS) 판정으로 웅크리기 엄폐 붕괴
- **현황 및 검증 근거**:
  - `GazeDetector.cs:50, 155–156, 184–200`은 `playerCamera.transform.position`에서 `monsterTarget.position + Vector3.up * 1.45f`로 Raycast를 쏘아 플레이어가 `Ctrl`로 웅크려 카메라 높이가 `0.66m`(`PlayerController.cs:830`, `BasementMapTraversal.cs:181`)로 낮아지면 약 `1.0m` 높이의 책상/카운터 뒤 엄폐 시 `isOccluded = true`로 판정합니다.
  - 반면 실제 AI 발각 상태를 결정하는 `MonsterAI.cs:317–318`은 `GazeDetector.IsDetectedByMonster`를 참조하지 않고 자체 메서드 `EvaluateLateralVisionAndProximity()`에서 `targetEye = playerTarget.position + Vector3.up * 1.25f`로 고정 Raycast를 쏩니다.
- **분류 사유 (P0)**: 플레이어가 웅크려 엄폐해 화면 위험 피드백(`GazeDetector.SideExposureDanger`)상 안전해 보이는데도 `MonsterAI`는 `1.25m` 높이(서 있는 가슴/목 높이)를 쏘아 엄폐물을 넘어 발각·추격·사망 처리합니다. 규칙 신뢰성과 공정성을 정면으로 훼손하는 치명적 로직 불일치입니다.
- **권장 조치**: 시선 차폐 및 사각지대 각도 판정의 **단일 진실 공급원(Single Source of Truth)**을 `GazeDetector`로 일원화하거나, `MonsterAI`의 `targetEye`가 실제 플레이어 카메라(`playerController`의 눈 Transform) 위치 및 피격 부위(머리/상체 다중 레이)를 참조하도록 통합하고 양쪽 판정을 동기화합니다.

#### [G1-04] `P0` — 인게임 무방비 `R` 키 즉시 리셋 핫키 5곳 잔존
- **현황 및 검증 근거**:
  - 개발·테스트 편의용 `KeyCode.R` 즉시 초기화 입력이 별도 확인 팝업이나 디버그 가드 없이 인게임 루프 5곳에서 상시 활성화되어 있습니다:
    1. `LobbyPowerAndPuzzleController.cs:315–319`: `Input.GetKeyDown(KeyCode.R)` → `ResetPuzzleState()` (`LobbyPowerAndPuzzleController.cs:1457`에서 `FloorTransitionManager.Instance?.ResetFullRun()` 호출)로 **전체 진행도·인벤토리·단서 이력 즉시 삭제**.
    2. `FloorScenarioController.cs:567–571`: `Input.GetKeyDown(KeyCode.R)` → `RestartCurrentFloorCheckpoint()` 즉시 실행.
    3. `MapWalkthroughControls.cs:56–57`: `Input.GetKeyDown(KeyCode.R)` → `player.ResetPlayer(spawnPosition, spawnRotation)` 즉시 순간이동 (게다가 `FloorScenarioController.cs:211–214`가 2F/3F/4F에서도 자동 부착).
    4. `BasementMapTraversal.cs:136–140`: `Input.GetKeyDown(KeyCode.R)` → `ResetTraversal()`로 사다리·리프트·환풍구 파손 상태 초기화.
    5. `NextAreaElevator.cs:84–87`: `Input.GetKeyDown(KeyCode.R)` → `ResetDoors()`로 승강기 문 강제 초기화.
  - *(비교: `GameManager.cs:121`은 `GameOver/Clear` 상태 한정, `BreakerPuzzleUI.cs:291`은 퍼즐 UI 열림 상태 한정으로 의도된 동작)*
- **분류 사유 (P0)**: 플레이어가 `E`(상호작용)나 `W`/`T`를 누르다 실수로 인접한 `R` 키를 한 번만 눌러도 확인 창 없이 진행 상황이 통째로 리셋되거나 환풍구·문이 초기화되어 치명적인 사용자 경험 손실 및 소프트락을 유발합니다.
- **권장 조치**: 위 5곳의 `KeyCode.R` 즉시 리셋을 제거(또는 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` + `Shift+Ctrl+R` 등 개발자 단축키로 격리)하고, 체크포인트 재시작은 반드시 ESC 일시정지 메뉴 내 확인 절차를 거치도록 일원화합니다.

#### [G1-05] `P0` — 사망/`GameOver` 상태 머신 충돌 및 실패 연출·UI 미구현
- **현황 및 검증 근거**:
  - `MonsterAI.cs:650–654`는 피격 시 `OnPlayerCaught?.Invoke()`와 `GameManager.Instance.TriggerGameOver()`를 호출합니다.
  - 그러나 1F/3F/4F 스토리 씬에는 `GameManager`가 `0`회 배치되어 있고(`GameManager.Instance`는 항상 `null`), `FloorScenarioController.cs:920–972`가 `OnPlayerCaught`를 받아 0.32초 암전 후 현재 층 체크포인트에 자동 리스폰(`FloorCheckpointRespawnRoutine`)할 뿐입니다.
  - `PauseAndOptionsUI.cs:21–28`의 `OverlayMode`에도 `VictoryEnding`만 존재하고 `GameOver` 모드가 없습니다. 만약 `GameManager`가 있는 씬에서 피격되면 `GameManager.TriggerGameOver()`(`Time.timeScale = 0`)와 `FloorCheckpointRespawnRoutine()`이 충돌할 수 있습니다.
- **분류 사유 (P0)**: 호러 게임에서 괴물에게 잡혔을 때 전용 피격/사망 연출, 사망 사유 안내, 체크포인트 재도전/타이틀 복귀 선택지(`GameOver` UI) 없이 단순히 화면만 깜빡이고 제자리에 복귀하는 것은 상용 호러 타이틀로서 핵심 패배 루프 미구현에 해당합니다.
- **권장 조치**: 스토리 흐름에 맞는 사망 연출 + `GameOver` 오버레이 패널(체크포인트 재시도 / 타이틀 복귀 선택)을 `PauseAndOptionsUI` 또는 전용 상태 매니저에 구현하고, 레거시 `GameManager`와의 이중 상태 머신 충돌을 제거합니다.

#### [G1-06] `P1` — 초반 3분 온보딩·조작 튜토리얼 부족 및 No-HUD 프롬프트 비노출
- **현황 및 검증 근거**:
  - `HUDController.cs:35–36, 327–330`에서 `useImmersiveNoHud = true`, `showTextPromptsInNoHud = false`가 기본값입니다. 이로 인해 `ClueDocument.GetInteractPrompt()`, `Keycard.GetInteractPrompt()`, `MonsterAI.GetInteractPrompt()`(`"[E] 정면 사각지대 기습: 변이 세포 괴사 약물 주사"`) 등 구현된 상호작용 안내 텍스트가 화면에 **전혀 표시되지 않고** 조준점 색상 변화(청록/주황 링)만 나타납니다.
  - 또한 이동(`WASD`), 달리기(`Shift`), 웅크리기(`Ctrl`), 상호작용(`E`), 일시정지(`ESC`)에 대한 초반 키 가이드가 없고, 3F 첫 조우(`FloorScenarioController.cs:440–447, 608`)도 1.05초 대기 후 독백 1줄에 의존합니다.
- **분류 사유 (P1)**: 첫 실행 유저가 어떤 키로 상호작용·웅크리기·주사기 기습을 하는지 파악하지 못해 초반 이탈이 발생하기 쉽습니다.
- **권장 조치**: 최소한의 컨텍스트 키 힌트(`[E]` 아이콘/텍스트 토글 옵션 또는 최초 1회 페이드 힌트)를 노출하고, 1F 로비 시작 30초 내 이동·웅크리기·`[E]` 상호작용을 자연스럽게 학습하는 비침습적 온보딩 가이드를 추가합니다.

#### [G1-07] `P1` — 활성 48–55 Hz `Focus` 카메라 흔들림·`MapWalkthroughControls` 자동 주입·레거시 코드 정리
- **현황 및 검증 근거**:
  - **핵심 루프 저해 48–55 Hz 레거시 흔들림**: `PlayerController.cs:973–978`(`UpdateCameraAndImmersionFeedback()`)에서 `gazeDetector != null && gazeDetector.CurrentState == GazeState.Focus && !isBlinking` 조건일 때 `maxFocusShakeAngle = 1.6f`(`PlayerController.cs:72`) 기반으로 **`±1.6°` Pitch / `±1.04°` Roll 48–55 Hz 연속 카메라 흔들림**(`Mathf.Sin(Time.time * 48.0f) * maxFocusShakeAngle`, `Mathf.Cos(Time.time * 55.0f) * (maxFocusShakeAngle * 0.65f)`)이 **매 프레임 실제로 실행**됩니다. 현 기획(`GameConcept_Template.md:51–52, 69`)에서는 괴물의 **정면 맹점(`±20°`, `dot > 0.88` → `GazeDetector.cs:33, 247–249`의 `GazeState.Focus`)**에 정면으로 들어가 4F 괴사 약물 주사를 꽂아야 하므로, 플레이어가 정상 코어 루프를 수행할 때마다 화면이 격렬하게 흔들리며 조준·주사 조작과 멀미/접근성(`G3-06`)을 정면으로 훼손합니다.
  - `FloorScenarioController.cs:211–214`가 2F/3F/4F 런타임 진입 시 개발/맵 탐색용 `MapWalkthroughControls`를 자동 부착합니다.
  - `PlayerController.cs:290, 848–860`의 `UpdateEyeStrain()`은 레거시 기획(`AGENTS.md:57–60`) 잔재로, `gazeDetector.CurrentState == GazeState.Peripheral`일 때 `currentEyeStrain`을 누적해 100% 도달 시 `TriggerBlink(true)`를 강제 호출합니다(3F/4F에서 `blinkOverlay`가 null이라 암전 UI는 안 뜨지만, `postBlinkStaggerTimer` 카메라 흔들림은 실제로 발동됨 — `PlayerController.cs:979–984, 1142`).
  - `GameManager.cs`와 `BlastHatch.cs`는 6개 `_Project` 씬 어디에서도 사용되지 않는 레거시 프로토타입 코드입니다.
- **분류 사유 (P1)**: 현 기획(`GameConcept_Template.md`)의 정면 맹점 주사 루프를 직접 방해하는 활성 48–55 Hz `Focus` 흔들림과 `UpdateEyeStrain` 강제 흔들림 버그가 남아 있으며, 미사용 코드 혼재로 유지보수 복잡도가 증가합니다.
- **권장 조치**: `PlayerController.cs:973–978`의 레거시 `GazeState.Focus` 48–55 Hz 카메라 흔들림과 `UpdateEyeStrain()`(`lines 290, 848–860`)을 즉시 제거/비활성화하고, `MapWalkthroughControls`의 커서 제어 역할을 정식 플레이어/일시정지 컨트롤러로 흡수하며, 레거시 `GameManager`/`BlastHatch`를 정리(또는 아카이브/삭제)합니다.

#### [G1-08] `P2` — 리플레이성·난이도 모드·멀티 엔딩 및 수집 보상
- **현황 및 검증 근거**: `PauseAndOptionsUI.cs:798–813`은 단일 탈출 엔딩 패널(`VictoryCard`)만 제공하며, 단서 수집 완료 보상이나 난이도 선택, 타임어택/스피드런 HUD, 클리어 후 특전 모드가 없습니다.
- **분류 사유 (P2)**: 단일 플레이타임 이후 Steam 리텐션 및 2회차 도전 동기를 높이는 확장 요소입니다.
- **권장 조치**: 단서 100% 수집 기반 진엔딩/에필로그 분기, 나이트메어 난이도(체크포인트 제한/괴물 속도 상향), 클리어 타임 랭크 및 도전과제 연동을 P2 마일스톤으로 추가합니다.

---

### 영역 2. 시청각 연출·게임 필·에셋 품질 *(렌즈: 제품 기획 & 아트/오디오 디렉터)*

#### [G2-01] `P0` — `MedicalTrolley.prefab` 파손 참조 (3F·4F 각 3개 인스턴스, `M_MedicalTrolley.mat`·원본 FBX 누락)
- **현황 및 검증 근거**:
  - `Assets/_Project/Prefabs/Floor3/MedicalTrolley.prefab:43, 119`는 `guid: 636dad17fa67a6648800a2ac55c6222b`(`MedicalTrolley_LODS` FBX)를 참조하며, `Assets/_Project/Materials/Floor3/M_MedicalTrolley.mat:32, 36, 56, 60, 64` 역시 누락된 텍스처 GUID 4종(`72a0c5131ca1ef84a849804718820c13`, `79a8bea73345a6a4c9b0d2f8ced27278`, `1b185d0dfbc4b284d802abaa7bb9ecdb`, `68882c4d5c84d634e9b3fbcea1956eb7`, 5개 텍스처 슬롯 `_BaseMap`/`_MainTex`/`_BumpMap`/`_MetallicGlossMap`/`_OcclusionMap`)을 참조해 머티리얼까지 함께 파손되어 있습니다.
  - `.gitignore:150–153`이 `Assets/ThirdParty/CGTrader/MedicalTrolley/**`를 제외하고 있으며, 현재 디스크의 `Assets/ThirdParty/CGTrader/`에는 `.meta` 파일 3개만 남아 있고 원본 FBX·텍스처가 **0개**입니다(`git status`상 10개 `.meta` 삭제 상태 포함).
  - `Floor3_ExperimentLab.unity`에는 `MedicalTrolley.prefab`(`guid: 5dc416f62ea0c794f8c4f7551bf8686b`) **`PrefabInstance` 3개**(YAML 내 원시 `guid:`/`m_Modifications` 참조 **51회**)가 배치되어 있으며, **`Floor4_PatientWard.unity`에도 동일한 `MedicalTrolley.prefab` 파손 `PrefabInstance` 3개**(원시 YAML `guid:` 참조 **60회**)가 존재합니다.
- **분류 사유 (P0)**: 에디터 및 빌드 시 3F 실험실(3개 인스턴스)과 4F 병동(3개 인스턴스)의 총 **6개 `MedicalTrolley` 프리팹 인스턴스**가 `Missing Prefab` / 투명 메쉬·누락 머티리얼로 깨지며 콘솔 오류와 물리 충돌 누락을 일으키는 직접적인 에셋 파손입니다.
- **권장 조치**: `MedicalTrolley`를 자체 제작 에셋 또는 저장소 포함 가능한 CC0/허용 에셋으로 교체해 3F·4F의 총 6개 `PrefabInstance`와 `M_MedicalTrolley.mat` 텍스처 참조를 복구하거나, 라이선스 확인 후 팀 내 빌드 패키징 파이프라인에서 원본 누락이 발생하지 않도록 고정합니다.

#### [G2-02] `P0` — 괴물 3D 모델·리깅·애니메이터 부재 (17개 프리미티브 조합)
- **현황 및 검증 근거**:
  - `FloorScenarioController.cs:1010–1032`의 `SpawnRuntimeMonster()`는 `GameObject.CreatePrimitive`(`Capsule`, `Cube`, `Sphere`) **17개**(`CreateVisualPart` 17회) + 측면 적색 `Point Light` 1개(`CreateDiegeticLed` at L1035)와 런타임 단색 URP Lit 머티리얼 4개로 괴물(`Runtime_Scotoma_Monster`)을 조립합니다.
  - `Floor3_ExperimentLab.unity` 및 `Floor4_PatientWard.unity`의 `Animator` 컴포넌트 수는 **`0`개**이며, 이동 시에는 `MonsterAI.cs:537–541`에서 루트 오브젝트를 좌우로 흔드는(`gaitRoll`/`gaitPitch`) 절차적 기울기만 적용됩니다.
- **분류 사유 (P0)**: 공포 게임의 핵심 셀링 포인트(USP)인 괴물("눈이 양옆으로 벌어진 변이체")이 도형 조합 마네킹 수준이면 스토어 트레일러·스크린샷 단계부터 상용 제품으로 인식되지 않으며, 4F 주사 처치 클라이맥스의 몰입감도 성립하지 않습니다.
- **권장 조치**: 양옆 돌출 안구 컨셉이 반영된 정식 스킨드 메쉬(`SkinnedMeshRenderer`) 괴물 모델, 리깅, 상태별 애니메이션(순찰/추격/수색/주사 피격·사망/첫 조우 포즈) 및 `Animator` 컨트롤러를 제작·연동합니다.

#### [G2-03] `P0` — 자체 제작 오디오 클립 0개(22kHz 모노 합성음 의존) 및 `AudioMixer` 부재
- **현황 및 검증 근거**:
  - `Assets/_Project/Audio/` 폴더에는 `.gitkeep` 1개만 존재하며 오디오 클립이 **0개**입니다. 프로젝트 전체에서도 외부 데모 팩(`RetroStyleGames/GasStation/.../Kenney`)의 미사용 `.wav` 2개 외 음원 파일이 없으며 `.mixer`(`AudioMixer`) 에셋은 **0개**입니다.
  - `ScotomaAudioManager.cs:62–89`의 모든 `AudioClip` 직렬화 슬롯이 런타임 자동 부트스트랩 시 `null`이므로, `ResolveOrSynthesizeAllClips()`(`lines 496–528`)가 4종 루프와 24종 `ScotomaSfxId` 전부를 `SynthSampleRate = 22050`의 **단일 채널(모노) 절차적 파형/노이즈**로 합성 재생합니다.
  - `ProjectSettings/AudioManager.asset:16`의 `m_SpatializerPlugin`도 비어 있습니다.
- **분류 사유 (P0)**: 호러 게임에서 사운드는 공포감의 50% 이상을 담당합니다. 22kHz 비프/노이즈 합성음과 괴물 발소리·호흡음·문/기계음 실사 오디오 부재 상태로는 Steam 유료 출시가 불가능하며, `AudioMixer` 부재로 버스가 분리된 리버브/덕킹/공간음향 제어 역시 불가능합니다.
- **권장 조치**: 48kHz 스테레오/3D 마스터링된 실제 SFX(24종 이상 + 괴물 발소리·측면 호흡·포효·주사 SFX) 및 앰비언스 음원을 `Assets/_Project/Audio/`에 수록하고, `AudioMixer`(Master / BGM·Ambience / SFX / UI / Bio) 및 공간 음향(HRTF/Spatializer + 구역별 AudioReverbZone)을 구축합니다.

#### [G2-04] `P1` — 좌/우 방향성(`CrossY`) 스테레오 괴물 청각 피드백 미연동
- **현황 및 검증 근거**:
  - `GazeDetector.cs:56, 64, 217`은 `monsterCrossY`와 `crossY`를 계산해두었으나, `ScotomaAudioManager.cs:360–364`의 `SetPlayerBioAudioIntensity(dizzinessIntensity, sideExposureDanger)`는 스칼라 강도만 받아 2D 모노 `heartbeatSource`와 `tinnitusSource` 볼륨만 조절합니다.
  - 괴물 본체(`MonsterAI`)에 부착된 3D 발소리·숨소리·측면 경고음 `AudioSource`도 존재하지 않습니다.
- **분류 사유 (P1)**: 괴물의 위치(좌/우)와 측면 시야 경계 접근을 플레이어가 시야를 돌리지 않고도 청각으로 인지하게 해주는 핵심 게임 필 요소가 누락되어 있습니다.
- **권장 조치**: 괴물 본체에 3D 공간 `AudioSource`(호흡/발소리/측면 경계 저주파 펄스)를 부착하고, `CrossY` 기반 좌/우 스테레오 패닝 또는 3D 이명/신경음 피드백을 연동합니다.

#### [G2-05] `P1` — 키카드·주사기 프리미티브 대체 및 핵심 게임플레이 프리팹 부재
- **현황 및 검증 근거**:
  - `FloorScenarioController.cs:1049, 1076` 및 `LobbyPowerAndPuzzleController.cs:534`가 키카드와 괴사 약물 주사기를 `CreatePrimitive(PrimitiveType.Cube/Capsule)`로 생성합니다. 특히 `Assets/_Project/Prefabs/Floor3/Syringe.prefab`이 이미 프로젝트에 존재함에도 `BindOrSpawnNecrosisSyringe()`에서 연동하지 않고 녹색 캡슐 프리미티브를 스폰합니다.
  - `AGENTS.md:30`에 명시된 `Player.prefab`, `Monster.prefab`, `Keycard.prefab`, `Door.prefab` 모두 `Assets/_Project/Prefabs/`에 존재하지 않습니다.
- **분류 사유 (P1)**: 핵심 수집품이 원시 도형으로 노출되어 시각적 완성도를 떨어뜨리며, 프리팹 미사용과 런타임 생성 의존은 씬 간 일관성·에디터 디버깅 효율을 저해합니다.
- **권장 조치**: `Syringe.prefab`을 괴사 주사기 픽업에 즉시 연동하고, 전용 `Keycard.prefab`(등급별 머티리얼)·`Player.prefab`·`Monster.prefab`·`Door.prefab`을 `Assets/_Project/Prefabs/`에 구축합니다.

#### [G2-06] `P1` — URP RendererFeatures(SSAO/Decal) 공백, 4F ReflectionProbe 0개 및 Gamma 색공간
- **현황 및 검증 근거**:
  - `Assets/_Project/Settings/UniversalRendererData.asset:27`의 `m_RendererFeatures: []`로 SSAO나 URP Decal Renderer Feature가 하나도 활성화되지 않았습니다(`Taproot/FreeSurfaceDecals5Pack` 데칼 정상 작동 불가, 접촉 그림자 부재).
  - `Floor4_PatientWard.unity`는 `ReflectionProbe`가 **0개**(`Entrance_Lobby` 16개, `Floor3` 1개)이며, `UniversalRenderPipelineAsset.asset:49, 66`은 `m_AdditionalLightShadowsSupported: 0`, `m_SoftShadowsSupported: 0`으로 설정되어 있습니다.
  - `ProjectSettings.asset:49`의 `m_ActiveColorSpace: 0`(Gamma) 상태이며, 이는 Unity 6 URP 기본값이자 서드파티 `GasStation_FreeStore_Documentation.md:111`이 요구하는 `Linear`와 불일치합니다.
- **분류 사유 (P1)**: 호러 환경의 깊이감(SSAO, 바닥/벽 얼룩 데칼, 금속 반사 프로브, 추가 광원 그림자)이 상용 URP 수준에 미치지 못합니다. *(단, Gamma→Linear 전환은 기존 씬 라이팅·노출 재조정이 수반되므로 신중한 룩뎁 패스가 필요합니다.)*
- **권장 조치**: `UniversalRendererData`에 SSAO와 URP Decal Renderer Feature를 추가하고, 4F 병동에 ReflectionProbe를 배치하며, 선형 색공간(Linear) 전환 여부와 보조 광원 그림자/소프트 섀도우 예산을 프로파일링 후 결정합니다.

#### [G2-07] `P1` — 발소리 재질 분류의 씬 이름·하드코딩 좌표 박스 의존
- **현황 및 검증 근거**: `PlayerController.cs:569–581`의 `ResolveFloorFootstepSfx()`가 `gameObject.scene.name == "Entrance_Lobby"`일 때 특정 X/Y/Z 좌표 범위를 하드코딩해 금속/매트 발소리를 분기하며, 나머지 구역은 콜라이더 이름 문자열 키워드 매칭(`lines 665–733`)에 의존합니다.
- **분류 사유 (P1)**: 2F/옥상 신규 씬 추가 또는 기존 맵 좌표 수정 시 발소리 재질 오탐이 발생합니다.
- **권장 조치**: PhysicMaterial 또는 전용 `SurfaceAudioTag` 컴포넌트/머티리얼 매핑 테이블 기반으로 전환합니다.

#### [G2-08] `P2` — 1인칭 팔/아이템 뷰모델 및 시네마틱 컷신 연출
- **현황 및 검증 근거**: 4F 주사기 처치, 키카드 인증, 환풍구 파손(`BasementMapTraversal.cs:591–731`) 등 모든 액션이 1인칭 팔·아이템 메쉬 없이 카메라 흔들림으로만 표현됩니다.
- **분류 사유 (P2)**: 몰입감과 상업 트레일러 비주얼 퀄리티를 한 단계 끌어올리는 폴라싱 과제입니다.
- **권장 조치**: 주요 상호작용 아이템(주사기, 키카드) 1인칭 핸드 리그 또는 클라이맥스 처치 컷신 애니메이션을 추가합니다.

#### [G2-09] `P1` — 일시정지·문서 열람·포커스 이탈 시 `AudioListener.pause` 미연동 (이명·앰비언스 상시 재생)
- **현황 및 검증 근거**:
  - `Assets/_Project/Scripts/` 내 런타임 스크립트 25개 전체에서 `AudioListener.pause` 및 `ignoreListenerPause` 호출이 **`0`건**입니다.
  - `PauseAndOptionsUI.OpenPauseMenu()`(`PauseAndOptionsUI.cs:255`)와 `DocumentReaderUI.OpenDocument()`(`DocumentReaderUI.cs:254`)는 `Time.timeScale = 0.0f`만 설정할 뿐 오디오 리스너를 정지하지 않습니다.
  - 동시에 `ScotomaAudioManager.Update()`(`ScotomaAudioManager.cs:208–230`)가 `Time.unscaledDeltaTime`과 `Time.unscaledTime`으로 동작하여, 일시정지 메뉴 열람·단서 정독·Alt-Tab 포커스 이탈 중에도 `tinnitusSource`(`3,650 Hz` 사인파 — `ScotomaAudioManager.cs:596`), `heartbeatSource`, `blackoutAmbienceSource`, `poweredAmbienceSource` 및 3D 공간 `AudioSource`들이 정지하지 않고 계속 재생됩니다.
- **분류 사유 (P1)**: 일시정지나 단서 읽기, 창 전환 중에도 고주파 `3,650 Hz` 이명음과 심장박동·환경음이 지속되어 극심한 청각 피로와 상용 UX 결함을 유발합니다.
- **권장 조치**: 일시정지·문서 열람·`OnApplicationFocus(false)` 진입 시 `AudioListener.pause = true`를 적용하고, 메뉴 클릭·종이 넘김 등 UI 전용 `AudioSource`에만 `ignoreListenerPause = true`를 설정해 인게임 오디오와 UI 오디오를 분리 제어합니다.

---

### 영역 3. UI/UX·설정·접근성·로컬라이제이션 *(렌즈: 제품 기획 & 플랫폼 UX 디렉터)*

#### [G3-01] `P0` — OS 동적 폰트(`Malgun Gothic`→`LegacyRuntime.ttf` 폴백) 및 28KB 서브셋(`ScotomaTerminal.ttf`) 글리프 깨짐 위험
- **현황 및 검증 근거**:
  - `HUDController.cs:480–490`, `PauseAndOptionsUI.cs:651–656`, `DocumentReaderUI.cs:327–333`, `BreakerPuzzleUI.cs:842–847` 모두 `Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "AppleGothic", "NanumGothic", "Arial" }, ...)`를 호출하고 실패 시 `LegacyRuntime.ttf`로 폴백합니다. `LegacyRuntime.ttf`에는 한글 글리프가 없어 영문 Windows·Linux·Steam Deck(Proton) 환경에서 인게임 모든 자막·메뉴·단서·분전반 UI 텍스트가 `□□□` 또는 공백으로 깨집니다.
  - `Main.unity`의 22개 `Text` 컴포넌트는 `ScotomaTerminal.ttf`(`guid: de656dce63f7eb443b32ae44ed782c64`, **27,980 bytes** Noto Sans KR 서브셋)에 고정되어 있습니다. 그런데 `TitleMenuController.cs:73–78`이 런타임에 수집된 단서 제목(`ClueDocumentBinder` 등)을 `dialogBody`에 동적 삽입하므로, 28KB 서브셋에 포함되지 않은 한글·특수문자 글리프가 누락될 위험이 큽니다.
- **분류 사유 (P0)**: 비한국어 OS/Steam Deck 유저에게 게임 UI 전체가 판독 불가 상태가 되며, 타이틀 기록 열람에서도 글자가 누락될 수 있는 치명적 크로스 환경 결함입니다.
- **권장 조치**: 프로젝트 내장 번들 폰트(Noto Sans KR 전체/상용 완성형 2,350자+ 또는 Noto Sans CJK)를 TextMeshPro(`TMP_FontAsset` Multi-Atlas/Dynamic fallback)로 임포트해 OS 폰트 의존을 완전히 제거합니다.

#### [G3-02] `P0` — 필수 PC 디스플레이/그래픽 설정 UI 부재, `QualitySettings` URP Asset null, 창 크기·다중 모니터 미지원
- **현황 및 검증 근거**:
  - `PauseAndOptionsUI.cs:699–766`의 `OptionsCard`는 음량 3종·마우스 감도·FOV·Y축 반전만 제공합니다. PC 게임 필수 항목인 **해상도, 화면 모드(전체화면/창모드/테두리 없는 창), VSync, 최대 FPS 제한, 그래픽 품질 프리셋, 감마/밝기 조절, 다중 모니터 타겟 디스플레이(`Display.displays`) 선택**이 전혀 없습니다.
  - `ProjectSettings.asset:104`가 `resizableWindow: 0`으로 설정되어 있어 창모드 전환 시에도 사용자가 창 크기를 조절할 수 없습니다.
  - `ProjectSettings/QualitySettings.asset`에서 `0(Very Low)`~`4(Very High)` 5개 등급의 `customRenderPipeline`이 모두 `{fileID: 0}`(null)이고(lines 51, 104, 157, 210, 263), 오직 `5(Ultra)`(line 316)에만 `UniversalRenderPipelineAsset.asset`이 연결되어 있어 `GraphicsSettings.asset:49` 기본 URP Asset만 일괄 적용됩니다.
  - `TitleMenuController.cs:85–89`의 타이틀 "환경 설정"은 마스터 음량 +/- 조절만 제공해 게임 시작 전 감도·그래픽·디스플레이를 설정할 수 없습니다.
- **분류 사유 (P0)**: 다양한 PC 모니터(다중 모니터, QHD, 4K, 울트라와이드)와 GPU 사양에서 해상도·창모드/크기 조절·모니터 지정·품질·밝기를 조정할 수 없으면 Steam 호러 게임 유저가 정상 플레이 환경을 세팅할 수 없어 즉시 환불 요인이 됩니다.
- **권장 조치**: `QualitySettings` 전 등급에 사양별 URP Asset을 할당하고, `ProjectSettings.asset:104`의 `resizableWindow` 재검토와 함께 `ScotomaUserSettings` 및 공통 옵션 UI(타이틀·인게임 공용)에 해상도/화면 모드/다중 모니터(`Display.displays`)/VSync/FPS/품질 프리셋/밝기 슬라이더를 구현합니다.

#### [G3-03] `P0` — UI 레이아웃 클리핑·Raycast 관통·`Main.unity` 포함 `StandaloneInputModule` 충돌·Submit 차단·아카이브 절단/소실·Null 참조
- **현황 및 검증 근거**:
  - **InputModule 충돌 (`Main.unity` + 런타임 UI)**: `PauseAndOptionsUI.cs:385`와 `BreakerPuzzleUI.cs:826`의 런타임 EventSystem 생성뿐 아니라, **`Main.unity:4260–4262` 자체에 레거시 `StandaloneInputModule`(`guid: 4f231c4fb786f3946a6b90b886c48677`)이 직접 직렬화**되어 있으며 `_Project/Scenes/*.unity` 6개 씬 전체에서 `InputSystemUIInputModule`은 **`0`개**입니다. 따라서 `Main.unity`를 함께 교체하지 않고 `activeInputHandler: 1`(`G4-02`)로 전환하면 타이틀 메뉴 UI 입력이 즉시 마비됩니다.
  - **타이틀 `OpenArchive()` 기록 초기화 데드엔드 & 텍스트 절단**: `TitleMenuController.OpenArchive()`(`TitleMenuController.cs:67–80`)는 `DocumentReaderUI.Instance.CollectedClues`를 읽어 `Main.unity:1616`의 `Sheet`(`m_SizeDelta: {x: 650, y: 360}`) 내부 `Body`(`Main.unity:2950`, `m_SizeDelta: {x: 585, y: 121}`)에 최대 11줄을 출력하지만, `Main.unity`의 모든 `Text`(22개 전부)가 `m_VerticalOverflow: 0`(`Truncate`, 예: `Main.unity:2991`)이고 씬 내 `ScrollRect`가 **`0`개**여서 목록이 잘립니다. 게다가 인게임에서 타이틀로 복귀할 때 `FloorTransitionManager.cs:323`(`LoadCleanSceneRoutine`)이 `DocumentReaderUI.Instance?.ResetReadHistory()`를 호출해 수집 이력을 초기화하므로 복귀 후 아카이브 열람이 실질적으로 데드엔드(항상 예시 문구 출력)가 됩니다.
  - **키보드/게임패드 Submit 차단**: `HUDController.cs:1085, 1091, 1098`의 `OnClickStart/Restart/Resume`이 `!EventSystem.current.IsPointerOverGameObject()`일 때 조기 리턴하여, 마우스 커서가 버튼 위에 없는 상태로 키보드(`Enter`/`Space`)나 게임패드 `A`로 버튼을 누르면 클릭이 무시됩니다.
  - **문서 뷰어 32:9 클리핑 및 Raycast 관통**: `DocumentReaderUI.cs:224–225, 325`는 `matchWidthOrHeight = 0.5f`에서 도식 문서 카드 높이를 `900.0f`로 고정해, 32:9 울트라와이드(예: 3840×1080 → 유효 캔버스 높이 `≈763.7px`)에서 카드 상하단이 화면 밖으로 잘립니다 *(참고: `Main.unity:3960`은 `m_ScreenMatchMode: 1` `Expand`를 사용해 32:9 캔버스 자체는 잘리지 않으나, 다이얼로그 내부 고정 높이 절단 문제는 존재)*. 또한 `DocumentReaderUI.cs:345`에서 `rootCanvasGroup.blocksRaycasts = false`, `interactable = false`로 설정되어 있어 열람 중 배후 UI 클릭 차단이 불완전합니다.
  - **NullReferenceException 위험**: `TitleMenuController.cs:41–42`에서 `recordLamp`와 `dialog`에 대한 null 체크 없이 `.canvasRenderer`와 `.activeSelf`에 접근합니다.
- **분류 사유 (P0)**: Input System 전환 시 타이틀·인게임 UI 동시 마비, 울트라와이드·아카이브 UI 잘림 및 기록 소실, 키보드/컨트롤러 UI 조작 불가, 잠재적 NullRef 크래시가 결합된 UI/입력 안정성 결함입니다.
- **권장 조치**: `Main.unity:4260–4262` 및 런타임 UI의 `StandaloneInputModule`을 `InputSystemUIInputModule`로 일원화하고, `HUDController` UI 버튼의 `!IsPointerOverGameObject()` 오용을 제거하며, `Main.unity` 아카이브 다이얼로그 및 `DocumentReaderUI` 카드에 `ScrollRect`/동적 높이 클램핑·`blocksRaycasts = isReading`을 적용하고(`ResetReadHistory`와 아카이브 저장 분리), `TitleMenuController` null 가드를 추가합니다.

#### [G3-04] `P1` — 다국어 로컬라이제이션 미구축 (한국어 문자열 전면 하드코딩)
- **현황 및 검증 근거**:
  - `Packages/manifest.json`에 `com.unity.localization` 패키지가 없으며, `ClueDocumentBinder.cs`(단서 11종), `FloorScenarioController.cs`(독백), `LobbyPowerAndPuzzleController.cs`, `PauseAndOptionsUI.cs`, `BreakerPuzzleUI.cs`, `Main.unity` 텍스트 전체가 한국어로 하드코딩되어 있습니다.
- **분류 사유 (P1)**: Steam 글로벌 시장 출시를 위한 최소 기준인 영어(`en-US`) 지원이 불가능합니다.
- **권장 조치**: `com.unity.localization`을 도입해 UI·단서·독백·프롬프트를 String Table 키 기반으로 분리하고, 최소 `한국어(ko)` + `영어(en)` 로케일 및 타이틀/옵션 언어 선택 UI를 구축합니다.

#### [G3-05] `P1` — 인게임 종료 확인 팝업 부재 및 단서 총량 표기 불일치(`10` vs `11`)
- **현황 및 검증 근거**:
  - `TitleMenuController.cs:91–94`에는 종료 확인 다이얼로그가 있으나, 인게임 일시정지/엔딩(`PauseAndOptionsUI.cs:529–537, 694, 810`)의 `"게임 종료"` 및 `"타이틀 메뉴로 돌아가기"` 버튼은 확인 팝업 없이 즉시 종료/이탈합니다.
  - `PauseAndOptionsUI.cs:30`은 `TotalClueCount = 11`(`ClueDocumentBinder.cs` 실제 단서 11종과 일치)이지만 `PauseAndOptionsUI.cs:688` 초기 라벨과 `TitleMenuController.cs:73`은 `"/ 10"`으로 하드코딩되어 있으며, 현재 2F 미구현으로 실제 도달 가능 단서는 9종입니다.
- **분류 사유 (P1)**: 플레이 중 실수 클릭으로 진행 중이던 세션을 즉시 잃는 UX 사고와 플레이어 혼란을 야기합니다.
- **권장 조치**: 일시정지 메뉴의 `타이틀 복귀`/`재시작`/`게임 종료`에 확인 모달을 추가하고, 총 단서 개수를 `ClueDocumentBinder`의 단일 상수(`TotalClueCount`)로 통합합니다.

#### [G3-06] `P1` — 접근성(Accessibility) 옵션 부재 및 `Focus` 고주파 카메라 흔들림
- **현황 및 검증 근거**:
  - `PlayerController.cs:973–978`(`G1-07` 연계)에서 `GazeState.Focus`(`dot > 0.88`) 및 `!isBlinking` 상태에서 `maxFocusShakeAngle = 1.6f` 기반 **48–55 Hz 고주파 카메라 흔들림(`±1.6°` Pitch / `±1.04°` Roll)**이 상시 발생해, 정면 맹점 접근 플레이 시 심한 시각 피로·멀미를 유발합니다.
  - 또한 `PlayerController.cs:1035–1091`의 현기증 색수차(`ChromaticAberration`)·렌즈 왜곡(`LensDistortion`)·카메라 롤/피치 흔들림(`maxDizzyRollAngle`, `maxDizzyPitchSway`)을 끄거나 줄이는 멀미/광과민성 완화 옵션이 없습니다.
  - 효과음/환경음(발전기 가동, 정전, 괴물 접근 등)에 대한 **Closed Captions(환경음 자막)**가 없고, 적/녹 LED 피드백(`LobbyPowerAndPuzzleController`, `FloorScenarioController`, `HUDController` 조준점)에 대한 **색각 이상(적녹색맹) 대안 기호·패턴·컬러 프리셋**이 없습니다.
- **분류 사유 (P1)**: 48–55 Hz 레거시 흔들림 및 카메라 왜곡에 민감한 플레이어의 멀미·광과민성 이탈을 방지하고 색각/청각 장애 유저 접근성을 보장하기 위한 상용 PC 게임 필수 요소입니다.
- **권장 조치**: `PlayerController.cs:973–978`의 48–55 Hz `Focus` 흔들림을 제거하고, 옵션 메뉴에 `카메라 흔들림/렌즈 왜곡·색수차 감소`, `색각 보정(조준점/LED 아이콘 또는 팔레트)`, `주요 사운드 자막(CC)` 토글을 추가합니다.

#### [G3-07] `P2` — 추가 언어 확장(JP/ZH) 및 커스텀 공포 커서 적용
- **현황 및 검증 근거**: `ProjectSettings.asset:17`의 `defaultCursor: {fileID: 0}`으로 기본 OS 화살표가 사용되며, `ko`/`en` 외 일본어·중국어 폰트 아틀라스 및 번역 테이블이 없습니다.
- **분류 사유 (P2)**: 아시아권 Steam 매출 확대와 메뉴 UI 톤앤매너 일관성을 높이는 확장 항목입니다.
- **권장 조치**: Noto Sans CJK 기반 `ja`/`zh-Hans` 테이블 추가 및 톤에 맞는 커스텀 커서 텍스처 지정.

---

### 영역 4. 기술 아키텍처·입력·저장·성능 최적화 *(렌즈: 시스템 아키텍트 & 성능 엔지니어)*

#### [G4-01] `P0` — 진행 상태 세이브/로드·타이틀 '이어하기' 부재 및 `PlayerPrefs` 방어 검증 미비
- **현황 및 검증 근거**:
  - `FloorTransitionManager.cs:34–77, 89`의 `RunProgressState`는 `DontDestroyOnLoad` RAM에만 유지되며 디스크 직렬화가 전혀 없습니다. 게임 종료 후 재실행하면 모든 진행도·수집 단서가 소실됩니다.
  - `Main.unity` 및 `TitleMenuController.cs`에도 `'이어하기(Continue)'` 버튼이나 저장 슬롯 상태 확인 로직이 없습니다.
  - `ScotomaUserSettings.cs`와 `ScotomaAudioManager.cs:233–238`은 `PlayerPrefs`만 사용하며, 특히 `ScotomaAudioManager.LoadSavedVolumes()`는 `Mathf.Clamp01` 검증 없이 값을 그대로 로드합니다(`ScotomaUserSettings` 손상 값/NaN 방어 부재).
- **분류 사유 (P0)**: 약 30~60분 이상 탐색이 필요한 멀티플로어 공포 게임에서 체크포인트 저장·이어하기가 없으면 플레이어가 세션을 중단하고 이어서 플레이할 수 없어 치명적입니다.
- **권장 조치**: `Application.persistentDataPath` 기반 JSON 체크포인트 세이브(층 전환/주요 키카드·발전기 이벤트 시 자동 저장 + `ClueDocumentBinder` 열람 이력 포함, 원자적 쓰기 `tmp → replace` 및 백업/체크섬)와 타이틀 `'이어하기'`를 구현하고, 설정값 `NaN`/범위 검증을 추가합니다.

#### [G4-02] `P0` — `.inputactions` 0개 및 레거시 `UnityEngine.Input.*` 12개 스크립트 전면 의존
- **현황 및 검증 근거**:
  - `Packages/manifest.json:5`에 `"com.unity.inputsystem": "1.19.0"`이 설치되어 있고 `ProjectSettings.asset:690`이 `activeInputHandler: 2`(Both)로 설정되어 있으나, `Assets/` 내 `.inputactions` 에셋은 **0개**입니다.
  - 실제로는 런타임 스크립트 **12개**(`FloorScenarioController.cs`, `GameManager.cs`, `LobbyPowerAndPuzzleController.cs`, `PlayerInteractor.cs`, `BasementMapTraversal.cs`, `MapWalkthroughControls.cs`, `NextAreaElevator.cs`, `PlayerController.cs`, `BreakerPuzzleUI.cs`, `DocumentReaderUI.cs`, `PauseAndOptionsUI.cs`, `TitleMenuController.cs`)가 레거시 `Input.GetKeyDown`/`GetAxisRaw`/`GetMouseButtonDown`을 직접 호출합니다.
- **분류 사유 (P0)**: 키 리바인딩(예: `WASD`/AZERTY/좌수 마우스/`Ctrl` 웅크리기→`C` 변경), 게임패드(Xbox/DualSense) 조작, Steam Input/Steam Deck 호환이 전부 불가능해 PC 상용 게임 기본 요건을 충족하지 못합니다.
- **권장 조치**: `Assets/_Project/Settings/ScotomaControls.inputactions`를 생성해 Player/UI 액션 맵을 구성하고, 12개 스크립트를 Input System 액션 기반으로 통합 마이그레이션한 뒤 런타임 키 리바인딩 UI 및 `activeInputHandler: 1`(Input System Only) 전환을 완료합니다.

#### [G4-03] `P0` — Alt-Tab·포커스 이탈 시 자동 일시정지 미구현으로 비활성 중 피격 위험
- **현황 및 검증 근거**:
  - `ProjectSettings.asset:90`이 최근 `runInBackground: 1` → `0`으로 변경되었으나(워킹트리 미커밋 수정 상태), 백그라운드 실행이 꺼지더라도 창 포커스 전환 직전 프레임이나 Borderless/Overlay 환경, 혹은 `runInBackground` 설정 변동 시 게임 내 보호 장치가 필요합니다.
  - 현재 런타임 스크립트 25개 중 `OnApplicationFocus`를 처리하는 곳은 `MapWalkthroughControls.cs:60–63`뿐이며, 이마저도 커서만 풀고(`SetCaptured(false)`) `PauseAndOptionsUI.OpenPauseMenu()`를 호출하지 않아 `Time.timeScale`이 `1.0f`로 유지됩니다. 결과적으로 포커스를 잃었거나 오버레이가 뜬 사이 `MonsterAI`가 계속 이동해 플레이어를 잡을 수 있습니다.
- **분류 사유 (P0)**: 게임 외부 요인(Windows 알림, Alt-Tab, Steam 오버레이)으로 제어권을 잃은 동안 플레이어가 불공정하게 피격당하는 심각한 안정성·UX 결함입니다.
- **권장 조치**: `PauseAndOptionsUI`에서 `OnApplicationFocus(false)` / `OnApplicationPause(true)` 시 게임플레이 중이라면 자동으로 일시정지 메뉴(`OpenPauseMenu()`)를 열도록 통합 구현합니다.

#### [G4-04] `P1` — `GameManager.Instance` 매 프레임 씬 스캔 및 `SyncTransforms`/미추적 코루틴 부채
- **현황 및 검증 근거**:
  - `GameManager.cs:28–38`의 `Instance` 프로퍼티는 `instance == null`일 때마다 `FindAnyObjectByType<GameManager>()`를 호출합니다. 1F/3F/4F 씬에는 `GameManager`가 존재하지 않으므로 `MonsterAI.cs:274`와 `PlayerInteractor.cs:88`이 **`Update()` 매 프레임** 전체 씬을 스캔하고, `FloorScenarioController.cs:211`도 초기화 시(`EnsureCoreManagersAndPlayer()`) 동일 탐색을 수행합니다.
  - `NextAreaElevator.cs:197`의 `ApplyDoors()`는 문이 여닫히는 매 프레임 `Physics.SyncTransforms()`를 호출합니다.
  - `FloorScenarioController.cs:357, 446, 450, 549, 553, 923`과 `BasementMapTraversal.cs:192, 209, 235, 353, 358, 369, 421, 427`은 반환된 `Coroutine` 핸들을 추적·중단하지 않고 `StartCoroutine`을 호출합니다.
  - 부트스트랩 시 `ClueDocumentBinder.cs:363, 401, 421`, `LobbyPowerAndPuzzleController.cs:334, 365, 373, 399, 418`, `FloorScenarioController.cs:1073, 1166, 1176`이 다수의 `GameObject.Find`를 수행해 이름 변경에 취약합니다.
- **분류 사유 (P1)**: 프레임당 불필요한 씬 탐색 CPU 오버헤드와 비동기 코루틴 상태 경합, 씬 오브젝트 이름 변경 시 침묵 실패 위험을 유발합니다.
- **권장 조치**: `GameManager.Instance` 자동 탐색을 제거(또는 씬당 1회 캐싱)하고, `Coroutine` 핸들 단일 추적/정리 및 씬 마커 레지스트리(명시적 컴포넌트 참조) 구조로 리팩터링합니다.

#### [G4-05] `P1` — `.asmdef` 모듈 경계 부재 및 `ProjectSettings` IL2CPP/코드 스트리핑 미설정
- **현황 및 검증 근거**:
  - `Assets/_Project/Scripts/`에 `.asmdef`/`.asmref` 파일이 **0개**로 모든 71개 자체 스크립트(런타임 25 + 에디터 46)와 서드파티 2개가 단일 `Assembly-CSharp`에 컴파일됩니다.
  - `ProjectSettings.asset:595–601`에서 `scriptingBackend: {}`(Windows Standalone 기본값 Mono), `il2cppCompilerConfiguration: {}`, `managedStrippingLevel: {}`, `platformArchitecture: {}`가 모두 미설정 상태입니다.
- **분류 사유 (P1)**: Mono 배포는 C# IL 디컴파일이 매우 쉬워 상용 게임 보안 및 성능(Burst/네이티브 컴파일)에 불리하며, `.asmdef` 부재는 컴파일 속도와 테스트 어셈블리(`com.unity.test-framework`) 분리를 가로막습니다.
- **권장 조치**: `Scotoma.Runtime.asmdef`, `Scotoma.Editor.asmdef`, `Scotoma.Tests.EditMode.asmdef`, `Scotoma.Tests.PlayMode.asmdef`로 어셈블리를 분리하고, Windows Standalone `scriptingBackend`를 **IL2CPP**(`Master`/`Release` + `ManagedStrippingLevel` 검증 및 `link.xml` 준비)로 전환합니다.

#### [G4-06] `P2` — Addressables 비동기 스트리밍·텍스처/메모리 예산 최적화 및 `TagManager` 정리
- **현황 및 검증 근거**:
  - `Assets/` 비메타 총 용량이 **1,999.56 MB**이며 `com.unity.addressables`가 미설치되어 있고, `ProjectSettings/TagManager.asset:6`은 `tags: []`, 기본 레이어만 존재합니다.
- **분류 사유 (P2)**: 향후 콘텐츠 확장 시 로딩 스파이크·VRAM 사용량을 제어하기 위한 최적화 단계입니다.
- **권장 조치**: 층별 텍스처/메모리 프로파일링(VRAM 예산 수립), `TagManager` 물리/레이어 마스크 분리(`Player`, `Monster`, `Interactable`, `Occlusion`), 필요 시 Addressables 도입.

#### [G4-07] `P1` — 셰이더/PSO 사전 웜업 부재 및 런타임 `Shader.Find`·`_EMISSION` 배리언트 스트리핑 리스크
- **현황 및 검증 근거**:
  - `ProjectSettings/GraphicsSettings.asset:37–47`에서 `m_PreloadedShaders: []`, `m_GraphicsStateCollection: {fileID: 0}`이며, `m_AlwaysIncludedShaders`(lines 29–36)에도 `Universal Render Pipeline/Lit`이 포함되어 있지 않습니다. `Assets/` 전체에 `.shadervariants` 또는 `.graphicsstate` 에셋은 **`0`개**입니다.
  - 동시에 `Assets/UniversalRenderPipelineGlobalSettings.asset:23, 30`은 `m_StripUnusedVariants: 1`로 설정되어 있습니다.
  - 그럼에도 런타임 스크립트 3곳(`FloorScenarioController.cs:1132, 1142`, `LobbyPowerAndPuzzleController.cs:482, 490, 543, 551`, `ClueDocumentBinder.cs:499, 516`)이 `Shader.Find("Universal Render Pipeline/Lit")`와 `mat.EnableKeyword("_EMISSION")`을 동적으로 호출해 런타임 머티리얼을 생성합니다.
- **분류 사유 (P1)**: 빌드 시 씬·머티리얼 에셋에 직접 참조되지 않은 `_EMISSION` 등 URP Lit 셰이더 배리언트가 스트리핑되어 릴리즈(특히 IL2CPP) 빌드에서 핑크/무발광 렌더링 결함이 발생하거나, 최초 오브젝트 스폰·조우 시 런타임 PSO(Pipeline State Object) 컴파일 히치(프레임 드랍)를 유발합니다.
- **권장 조치**: 런타임 `Shader.Find` 호출을 프리팹·머티리얼 에셋 직렬화 참조로 교체하고, 실제 PlayMode 트레이스로 `ShaderVariantCollection` 및 Unity 6 `GraphicsStateCollection`을 수집해 `GraphicsSettings.asset`에 등록·웜업합니다.

---

### 영역 5. QA·안정성·자동화 테스트·빌드/CI 파이프라인 *(렌즈: 성능 & 품질/운영 엔지니어)*

#### [G5-01] `P0` — `.gitignore` 외부 에셋 6종 제외로 클린 클론·CI 빌드 재현 불가
- **현황 및 검증 근거**:
  - `.gitignore:130–158`은 `FreeStreetLitterSampler`, `FreeSurfaceDecals5Pack`, `RetroStyleGames/StaffGate`, `FactoryProps/ElectricalShield`, `CGTrader/MedicalTrolley`, `Assets/RetroStyleGames`의 실제 FBX·텍스처를 Git에서 제외하고 `.meta`만 커밋하도록 구성되어 있습니다.
  - 클린 클론 후 개발자/CI가 `Tools/*.py` 10개 스크립트와 Unity 에디터 메뉴를 수동 실행하지 않으면 씬이 깨지며, 실제로 현재 워킹트리에서도 `MedicalTrolley` 3D 파일이 누락되어 10개 `.meta` 삭제가 발생한 상태입니다.
- **분류 사유 (P0)**: 저장소 체크아웃만으로 정상 플레이·빌드가 불가능하며, CI/CD 자동 빌드와 팀 협업·핫픽스 검증이 원천 차단됩니다.
- **권장 조치**: 상용 프로젝트 전용 비공개 저장소/Git LFS(또는 사내 아티팩트 스토리지/Unity Package 캐시)로 외부 에셋 바이너리를 일관되게 버전 관리하거나, 자동 복원 부트스트랩을 구축해 단일 커맨드로 재현 가능한 빌드를 보장합니다.

#### [G5-02] `P0` — `com.unity.test-framework` 미등록 및 EditMode/PlayMode 자동화 테스트 0개
- **현황 및 검증 근거**:
  - `Packages/manifest.json`에 `com.unity.test-framework`가 직접 의존성으로 등록되어 있지 않습니다(`packages-lock.json`에 전이 의존성 `1.8.0`만 존재).
  - 프로젝트 내 `Tests/` 디렉터리, EditMode/PlayMode 테스트 스크립트, 테스트 `.asmdef`가 모두 **0개**이며 `ProjectSettings.asset:324`의 `playModeTestRunnerEnabled`도 `0`입니다.
  - 핵심 수학/상태 로직(`GazeDetector` 각도/차폐, `MonsterAI` 상태 전이, `FloorTransitionManager` 층·열쇠 플래그·`ResetFullRun`, `BreakerPuzzleUI` 60kW 솔버)에 대한 회귀 테스트가 전무합니다.
- **분류 사유 (P0)**: 리팩터링(Input System 전환, NavMesh 도입, 세이브/로드 추가) 시 시선 사각지대 판정이나 층 진행 플래그가 망가져도 즉시 감지할 안전망이 없습니다.
- **권장 조치**: `manifest.json`에 `com.unity.test-framework`를 명시 등록하고, EditMode 단위 테스트(`GazeDetector` 각도 경계 `19.9°/20.1°/159.9°/160.1°`, `BreakerPuzzleConfig`, `RunProgressState` 직렬화) 및 PlayMode 통합 테스트(`1F→B1→3F→4F` 진행·`ResetFullRun` 회귀)를 구축합니다.

#### [G5-03] `P1` — 크래시 리포팅 비활성·원격 예외 로깅 부재 및 디버그 코드 분리 미비
- **현황 및 검증 근거**:
  - `ProjectSettings.asset:330`이 `enableCrashReportAPI: 0`이며, Sentry / Backtrace / Unity Cloud Diagnostics 등 런타임 크래시·예외 수집 SDK가 없습니다.
  - `FloorTransitionManager.cs:224–243`(`SyncCurrentFloorFromDirectSceneLaunch`)과 `MapWalkthroughControls.cs` 같은 에디터/테스트 편의 로직이 Release 빌드 가드(`#if UNITY_EDITOR || DEVELOPMENT_BUILD`) 없이 상용 런타임 코드에 혼재합니다.
- **분류 사유 (P1)**: 출시 후 유저 PC 환경(GPU 드라이버, OS 로케일)에서 발생하는 크래시·예외를 추적해 핫픽스할 수 없으며, 의도치 않은 치트/백도어 경로가 노출될 수 있습니다.
- **권장 조치**: `enableCrashReportAPI` 활성화 및 경량 크래시/로그 수집기(또는 로컬 진단 번들 + 옵트인 크래시 리포터)를 연동하고, 디버그/테스트 전용 코드를 전처리 심볼로 엄격히 분리합니다.

#### [G5-04] `P1` — 미출시 데모 씬·블록아웃·대용량 외부 팩·학사 양식 문서 격리 및 정리
- **현황 및 검증 근거**:
  - 빌드 미포함 개발용 씬 `Map_Blockout_A.unity`(`9,333,290 bytes`, `9.33 MB` / `8.90 MiB`), `Map_Work.unity`, 서드파티 데모 씬 5종(`Dnk_Dev/HospitalHorrorPack/Map_Hosp1.unity` [팩 전체 369.27 MB], `GasStation_FreeStore_Demo_BiRP/HDRP/URP.unity` [팩 전체 330.24 MB], `ElectricalShield/Scene/Scene.unity`), 미사용 2D/3D 데모 스크립트(`GasStationCarAlarm.cs`, `GasStationCarryable.cs`)가 `Assets/`에 그대로 혼재합니다.
  - 저장소 `Docs/` 폴더 내에도 상용 릴리즈와 무관한 학사/과제용 양식 파일 `Docs/03_중간보고서_양식.docx`(36,149 bytes)가 함께 보관되어 있습니다.
- **분류 사유 (P1)**: 불필요한 셰이더 배리언트 컴파일 시간 증가, 쉐이더/에셋 참조 누수, 라이선스 범위 혼선 및 상용 저장소 위생(Hygiene) 저하를 초래합니다.
- **권장 조치**: 실제 사용하는 메쉬/머티리얼만 선별 추출(또는 불필요 데모 씬·스크립트·`Docs/03_중간보고서_양식.docx` 제거/아카이브 분리)하고, `BuildSceneValidationGuard` 경고(`NonCanonicalEnabledScenes`)를 상시 0건으로 유지합니다.

#### [G5-05] `P2` — CI/CD 자동 빌드·테스트·SteamPipe 업로드 파이프라인 구축
- **현황 및 검증 근거**: `.github/workflows/` 디렉터리가 부재하며 headless Unity CLI 빌드(`-batchmode -quit -executeMethod`) 및 SteamPipe 업로드 스크립트가 없습니다.
- **분류 사유 (P2)**: 반복 배포 품질과 릴리즈 자동화를 위한 운영 성숙도 과제입니다.
- **권장 조치**: `BuildScript.cs` + GitHub Actions/로컬 빌드 러너 기반 자동 테스트 → Windows x64 IL2CPP 빌드 → 아티팩트 아카이빙 파이프라인을 구축합니다.

---

### 영역 6. 플랫폼(Steam)·법무/라이선스·스토어 출시 준비 *(렌즈: 보안·컴플라이언스·상용화 전략가)*

#### [G6-01] `P0` — `Dnk_Dev/HospitalHorrorPack` 라이선스 증빙 및 `ThirdParty/AmbientCG` `AssetCredits.md` 누락
- **현황 및 검증 근거**:
  - `Floor4_PatientWard.unity`가 `Assets/Dnk_Dev/HospitalHorrorPack/`의 `P_BedBedding.prefab`(`guid: 73dd7a893b9f3b547a73fc800af96e4f`, 원시 YAML `guid:` **266회** 참조 / **`14`개 `PrefabInstance`**)과 `P_Med_box_01.prefab`(`guid: eeefdd9044a28504abd5e39c9e8fe5d0`, 원시 YAML `guid:` **18회** 참조 / **`1`개 `PrefabInstance`**)을 직접 사용 중입니다. 그럼에도 `Assets/Dnk_Dev/` 폴더 내 라이선스/README 파일이 **0개**이며, `Docs/AssetCredits.md`에서도 `Dnk_Dev` 및 `HospitalHorrorPack`이 **0건(완전 누락)**입니다.
  - 또한 `Assets/ThirdParty/AmbientCG/`(`Metal032`, `PaintedPlaster017` — 비메타 **14개** 파일, `.meta` **16개** 파일, 약 **24.49 MB**)는 로비 장식 재질에 사용되며 내부 `Assets/ThirdParty/AmbientCG/SOURCES.md:8`에 CC0 1.0으로 표기되어 있으나, 통합 크레딧 문서인 `Docs/AssetCredits.md`에는 `AmbientCG`/`Metal032`/`PaintedPlaster017` 기재가 **`0`건**으로 누락되어 있습니다.
- **분류 사유 (P0)**: 상용 게임 빌드에 포함되는 에셋(특히 라이선스 출처 자체가 불명확한 `Dnk_Dev/HospitalHorrorPack`)의 배포 라이선스(상업적 이용 가능 여부, 크레딧 의무 여부, 구매/다운로드 증빙)가 확인·문서화되지 않은 상태로 출시할 경우 저작권 침해 및 스토어 테이크다운 리스크가 발생합니다.
- **권장 조치**: `Dnk_Dev/HospitalHorrorPack`의 원본 스토어 URL·라이선스 유형(Standard Unity Asset Store EULA 등)·구매/계정 증빙을 즉시 확인해 `Docs/AssetCredits.md`에 기록하고(라이선스 불명확 또는 비상업 NC인 경우 교체), `Assets/ThirdParty/AmbientCG/`(`Metal032`, `PaintedPlaster017` CC0 1.0) 역시 `Docs/AssetCredits.md` 통합 목록에 누락 없이 편입합니다.

#### [G6-02] `P0` — Sketchfab CC BY 4.0 (10종) 및 SIL OFL 1.1 (`ScotomaTerminal.ttf`) 게임 내 크레딧·배포 고지 미탑재
- **현황 및 검증 근거**:
  - `Docs/AssetCredits.md`에는 **10종**의 Sketchfab CC BY 4.0 에셋(`Microscope`, `Laboratory Cabinet`, `Syringe`, `Hospital Stretcher`, `Kitchen Sink`, `Desktop Computer`, `Old Filing Cabinet`, `Simple Elevator`, `Free modular air duct kit`, `Ladder, Railing and Flood Light`)이 수록되어 있으며, 문서 스스로 `"게임 배포용 크레딧에 제작자·모델 링크·라이선스·변경 사항을 반영한다"`(lines 12, 26, 43)고 명시합니다.
  - `Assets/_Project/UI/Title/FontLicense.txt:48–56`의 **SIL OFL 1.1**은 폰트를 소프트웨어와 번들·판매할 때 저작권 고지와 OFL 전문을 동봉할 것을 법적으로 요구합니다.
  - 그러나 현재 `Main.unity` 타이틀 메뉴와 `PauseAndOptionsUI` 어느 곳에도 **Credits(제작진/오픈소스·에셋 크레딧) 화면**이 없으며, 빌드 동봉용 `THIRD_PARTY_NOTICES.txt` 파일도 존재하지 않습니다.
- **분류 사유 (P0)**: CC BY 4.0 및 SIL OFL 1.1의 명시적 의무 조항(저작자·원본 링크·라이선스·변경 사항 표기 및 전문 동봉)을 이행하지 않은 채 상용 배포하는 것은 직접적인 **라이선스 위반**입니다.
- **권장 조치**: 타이틀 메뉴 및 엔딩/옵션에서 열람 가능한 `Credits` 화면을 구현하고, 빌드 루트에 `THIRD_PARTY_NOTICES.txt`(CC BY 4.0 10종 + SIL OFL 1.1 전문 + Poly Haven/AmbientCG CC0 + Fab/Asset Store EULA 고지)를 자동 포함합니다.

#### [G6-03] `P0` — `ProjectSettings.asset` 출시 기본 메타데이터/브랜딩 미설정
- **현황 및 검증 근거**: `Unity/Scotoma_Project/ProjectSettings/ProjectSettings.asset`에 프로토타입 기본값이 그대로 남아 있습니다:
  - `companyName: DefaultCompany` (line 15)
  - `productName: Scotoma_Project` (line 16 — 실행 파일명·레지스트리/`PlayerPrefs`·`persistentDataPath` 경로에 직접 사용)
  - `m_ShowUnitySplashScreen: 1` (line 20, `m_SplashScreenLogos: []` line 42)
  - `m_BuildTargetIcons: []` / `m_BuildTargetPlatformIcons: []` (lines 300–301 — Windows `.exe` 및 작업표시줄 앱 아이콘 없음)
  - `buildNumber.Standalone: 0` (line 174), `bundleVersion: 1.0` (line 152)
- **분류 사유 (P0)**: `DefaultCompany` 폴더에 세이브/설정이 저장되고 `Scotoma_Project.exe`에 기본 Unity 아이콘으로 출시되는 것은 Steam 스토어 빌드 검수 및 최소한의 상용 제품 신뢰성을 충족하지 못합니다.
- **권장 조치**: 공식 개발사명(`companyName`), 정식 게임명(`productName: SCOTOMA` 등 — 단 `PlayerPrefs`/세이브 경로 변경 영향 함께 반영), 고해상도 멀티 사이즈 앱 아이콘, 커스텀 스플래시/Unity 스플래시 제거(Unity 6 Personal/Pro 정책에 맞춰 처리), 버전/빌드 번호 체계를 설정합니다.

#### [G6-04] `P1` — Steamworks SDK 미연동 (Steam Cloud, 도전과제, 오버레이, 리치 프레즌스)
- **현황 및 검증 근거**:
  - `Packages/manifest.json` 및 `Assets/`(`Assets/Plugins/` 미존재)에 `Steamworks.NET` 또는 `Facepunch.Steamworks` 연동이 전혀 없습니다.
  - Steam Cloud 세이브 동기화, Steam 도전과제(Achievements), Steam Overlay 활성화 시 자동 일시정지(`GameOverlayActivated_t`), Steam Input 연동이 부재합니다.
- **분류 사유 (P1)**: Steam 정식 출시 타이틀에서 도전과제와 클라우드 세이브 부재는 유저 구매 결정 및 평가에 직접 영향을 미치는 핵심 플랫폼 요건입니다.
- **권장 조치**: Steamworks SDK(`Steamworks.NET` 또는 `Facepunch.Steamworks`)를 통합하고 AppID 초기화, Cloud 세이브 연동, 스토리·처치·무사망/전수집 도전과제, 오버레이 일시정지 콜백을 구현합니다.

#### [G6-05] `P1` — 활성 텔레메트리(`submitAnalytics: 1`)·Steam AI 고지/`NoAI` 심사·미사용 AI 패키지 및 EULA/개인정보방침
- **현황 및 검증 근거**:
  - **활성 런타임·에디터 텔레메트리 및 식별자 커밋**: `Unity/Scotoma_Project/ProjectSettings/ProjectSettings.asset:98`에 **`submitAnalytics: 1`**이 이미 활성화되어 있어 Standalone 빌드에서 Unity 런타임 분석 데이터 전송이 현재도 활성 상태이며, `ProjectSettings.asset:693, 697`에 `cloudProjectId: 0987c5bc-04f2-4447-9078-aef4734e12f3`와 `organizationId: taeyang03`이 커밋되어 있습니다. 또한 `ProjectSettings/Packages/com.unity.pipeline/EditorPipelineConfig.json:7`에도 `"m_EvalTelemetryEnabled": true`가 켜져 있습니다.
  - **AI 생성 에셋 고지 의무**: `Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler/LICENSE.txt:10`은 스크립트 생성 시 AI 코딩 어시스턴트 사용을 명시하고, `Assets/RetroStyleGames/GasStation/GasStation_FreeStore_Documentation.md:124–129`는 **AI 이미지/3D 생성 보조 워크플로 사용**을 공식 고지합니다. 반면 `Docs/AssetCredits.md:9, 29`의 `LaboratoryCabinet`과 `MedicalTrolley`는 **`NoAI` 제한**이 걸려 있습니다.
  - **미사용 AI 패키지·디파인 잔존**: `Packages/manifest.json:3–4, 6`에 `com.unity.ai.assistant: 2.21.0-pre.2`(프리릴리즈), `com.unity.ai.inference: 2.6.1`(Sentis), `com.unity.pipeline: 0.9.1-exp.1`(실험적 패키지)이 포함되어 있으며, `ProjectSettings.asset:593`에 `SENTIS_ANALYTICS_ENABLED;APP_UI_EDITOR_ONLY` 심볼이 등록되어 있습니다. *(런타임 `.cs` 25개 내 `Sentis`/`InferenceEngine` 참조 0건 확인)*
  - **법무 문서 부재**: 저장소 루트에 `LICENSE`, `EULA`, `PRIVACY_POLICY.md`가 없습니다.
- **분류 사유 (P1)**: `submitAnalytics: 1`이 이미 켜져 있으므로 개인정보처리방침(Privacy Policy)과 텔레메트리 옵트아웃/비활성 결정은 향후 크래시 리포팅 도입 시의 미래 과제가 아니라 **현재 즉시 적용해야 할 활성 컴플라이언스 갭**입니다. 아울러 Steam 스토어 제출 시 **AI 생성 콘텐츠 설문(Steam AI Disclosure)**을 사실과 다르게 기재하거나 `NoAI` 에셋을 AI 파이프라인에 혼합하면 심사 거절 및 라이선스 위반 위험이 발생합니다.
- **권장 조치**: (1) `ProjectSettings.asset:98` `submitAnalytics` 및 `EditorPipelineConfig.json` 텔레메트리 감사·비활성(또는 명시적 옵트인 동의 구현), (2) 개인정보처리방침(`PRIVACY_POLICY.md`)·`EULA` 즉시 작성, (3) `GasStation` 사용분을 기준으로 Steam AI Disclosure 문구를 정확히 작성하거나 자체/비AI 에셋으로 대체 검토 및 `NoAI` 에셋 분리 관리, (4) 미사용 `com.unity.ai.inference` 및 `SENTIS_ANALYTICS_ENABLED` 심볼 제거(에디터 AI 패키지 출시 빌드 분리).

#### [G6-06] `P2` — Steam Deck 검증(1280×800), 연령등급(GRAC), 루트 문서(`AGENTS.md`/`README.md`) 현행화
- **현황 및 검증 근거**:
  - 공포·유혈/주사기 폭력 표현에 대한 한국 게임물관리위원회(GRAC)/IARC 등급 분류 및 Steam 성인 콘텐츠 설문이 필요하며, Steam Deck 1280×800 해상도·컨트롤러 검증이 미수행 상태입니다.
  - 루트에 `README.md`, `CHANGELOG.md`가 없고, `c:\Scotoma\AGENTS.md:15–17, 31`이 구버전(`6000.3.5f2`, `3D Core`, 단일 씬 `Main`)에 머물러 있습니다.
- **분류 사유 (P2)**: 정식 런칭 준비 및 팀/오픈소스 운영 문서 최신화를 위한 마무리 단계 과제입니다.
- **권장 조치**: Steam 스토어 캡슐·트레일러·데모 빌드를 준비하고, Steam Deck 레이아웃·프레임 검증 및 등급 심의를 진행하며, `AGENTS.md`·`README.md`·`CHANGELOG.md`를 최신 사양에 맞게 갱신합니다.

---

## 6. 권장 상용화 로드맵 (Phase 1 → Phase 2 → Phase 3)

| 단계 | 목표 마일스톤 | 핵심 실행 과제 (대상 ID) | 완료 게이트 (Exit Criteria) |
| :--- | :--- | :--- | :--- |
| **Phase 1: 알파 완성 & P0 차단 해소** | **엔드투엔드 완주 가능한 상용 기본 골격 완성** | ① 2F(`Floor2_ResearchLab`)·옥상(`Rooftop_Helipad`) 씬 완성 및 강제 브리지 제거(`G1-01`)<br>② `com.unity.ai.navigation` NavMesh 도입 및 `GazeDetector`↔`MonsterAI` LOS 통합(`G1-02`, `G1-03`)<br>③ 괴물 정식 3D 모델/애니메이션, 48kHz 오디오/AudioMixer, `MedicalTrolley` 복구(`G2-01`~`G2-03`)<br>④ `R` 리셋 핫키 제거, GameOver 루프 구현, 포커스 이탈 자동 일시정지(`G1-04`, `G1-05`, `G4-03`)<br>⑤ New Input System(`.inputactions`), 세이브/로드, 내장 한글/다국어 폰트, 디스플레이·품질 URP 설정, UI 버그 수정(`G3-01`~`G3-03`, `G4-01`, `G4-02`)<br>⑥ `Dnk_Dev` 라이선스 확인, Credits UI/`THIRD_PARTY_NOTICES.txt`, `ProjectSettings` 브랜딩, `Test Framework` + 클린 클론 재현성 확보(`G5-01`, `G5-02`, `G6-01`~`G6-03`) | 6개 스토리 씬 무결성 통과, 클린 클론에서 0 에러 빌드 성공, EditMode/PlayMode 스모크 테스트 100% 통과, 법무·메타데이터 P0 0건 달성 |
| **Phase 2: 상용 품질 & 플랫폼 고도화 (P1)** | **Steam 글로벌 풀프라이스 수준 UX·안정성 확보** | ① Steamworks SDK 연동(Cloud/도전과제/오버레이)(`G6-04`)<br>② `com.unity.localization` 영문 현지화(`G3-04`), 접근성(자막/색각/멀미·`Focus` 48–55 Hz 흔들림 제거)(`G1-07`, `G3-06`), 온보딩 튜토리얼·종료 확인(`G1-06`, `G3-05`)<br>③ 방향성 스테레오 공포 사운드·`AudioListener.pause` 오디오 일시정지 분리(`G2-04`, `G2-09`), 정식 소품/프리팹, URP SSAO/Decal, 셰이더/PSO 사전 웜업, IL2CPP + `.asmdef` + 크래시 리포팅(`G2-05`~`G2-07`, `G4-04`, `G4-05`, `G4-07`, `G5-03`)<br>④ 미사용 데모 에셋·학사 문서(`03_중간보고서_양식.docx`)·AI 패키지(`SENTIS_ANALYTICS_ENABLED`) 정리, `submitAnalytics: 1` 감사 및 Steam AI Disclosure/Privacy Policy/EULA 확정(`G5-04`, `G6-05`) | 외부 Playtest(비한국어 OS 포함) 완주율·프레임 목표 달성, IL2CPP 릴리즈 빌드 크래시·PSO 히치 0건, Steam 체크리스트 및 개인정보 컴플라이언스 통과 |
| **Phase 3: 출시 확장 & 운영 자동화 (P2)** | **경쟁력 극대화 및 런칭 오퍼레이션 완비** | ① 1인칭 뷰모델/컷신 및 난이도/멀티 엔딩 리플레이 모드(`G1-08`, `G2-08`)<br>② CI/CD 자동 빌드·테스트·SteamPipe 배포(`.github/workflows`)(`G5-05`), Addressables/메모리 최적화(`G4-06`)<br>③ Steam Deck 1280×800 검증, GRAC 심의, 일본어/중국어 확장 및 `AGENTS.md`/`README.md` 최신화(`G3-07`, `G6-06`) | Steam Next Fest 데모/정식 런칭, CI 원클릭 릴리즈 및 라이브 패치 체계 가동 |
