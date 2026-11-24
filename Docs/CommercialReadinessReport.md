# 스코토마: 사각지대 (`SCOTOMA: Blind Angle`) — 정식 상용 출시(PC/Steam) 준비도 점검 및 P0/P1/P2 갭 리포트

---

## 1. 문서 개요 및 점검 기준 (Metadata & Scope)

| 항목 | 내용 |
| :--- | :--- |
| **최종 갱신 기준** | `2026-11-25` (Track 1 완료 + 프로젝트 파일 정리·런타임 최적화 반영 — 불필요 압축·학사 문서·빈 폴더·임시 파일 정리, `GameManager.Instance` 매 프레임 스캔 제거, `Physics.SyncTransforms`/코루틴/셰이더 캐싱 최적화, `AudioListener.pause` 일시정지 오디오 정지 연동 완료) |
| **점검 대상 저장소** | `c:\Scotoma` (Unity 프로젝트: `Unity/Scotoma_Project/`, 문서: `Docs/` 25개, 설치 도구: `Tools/` 10개) |
| **실측 엔진 및 파이프라인** | Unity `6000.6.0f1 (f7f8ed4d1e24)` (`ProjectSettings/ProjectVersion.txt:1–2`), Universal Render Pipeline `17.6.0` (`Packages/manifest.json:7`), UGUI `2.6.0`, Input System `1.19.0` |
| **목표 플랫폼 및 출시 기준** | PC(Windows) / Steam 정식 상용 출시 (유료 풀프라이스 또는 상업 인디 호러 패키지 기준) |
| **점검 방법론** | `commercial-grade-project-advisor` **5대 프린시펄 전문가 관점**(① 제품 기획·UX/게임성, ② 시스템 아키텍트·테크 리드, ③ 성능·QA/안정성, ④ 보안·컴플라이언스·운영, ⑤ 상용화·비즈니스 전략) 기반 **6대 상용화 필수 영역** 전수 대조 검증 |
| **검증 방식** | 저장소 내 런타임 C# 스크립트(33개), 에디터 스크립트(47개), `ProjectSettings/*.asset`, `Packages/manifest.json`, `.unity` 씬(6개), 프리팹(47개), `Docs/`·`THIRD_PARTY_NOTICES.txt` 및 Unity Play Mode 실측 결과 대조 |

> **참고**: 본 문서는 **현재 시점 기준 잔여 미구현·결함 및 신규 도출 과제**만 관리합니다. 이미 구현 및 Play Mode 검증이 완료된 항목(`G1-02`~`G1-05`, `G2-09`, `G2-11`, `G3-03`, `G3-09`, `G3-10`, `G4-01`, `G4-03`, `G6-02` 등)은 체크리스트에서 제거하고 Section 2.2 구현 기준선으로 이관했습니다.

---

## 2. 현재 프로젝트 현황 요약 (Implemented vs. Drift)

### 2.1. 실측 코드·에셋 현황 요약
- **스크립트 구성 (`Assets/_Project/Scripts/`)**:
  - 런타임 C# 스크립트 **33개** (`Core` 9, `Player` 5, `UI` 7, `Interaction` 7, `Monster` 2, `Gaze` 1, `Audio` 1, `Utils` 1), 에디터 C# 스크립트 **47개**, 서드파티 C# 스크립트 **2개**(`GasStationCarAlarm.cs`, `GasStationCarryable.cs`).
  - **모듈 경계 / 테스트 / 입력 / 오디오 인프라**: `.asmdef`/`.asmref` **0개**, EditMode/PlayMode 테스트 **0개**, `.inputactions` **0개**, `Assets/_Project/Audio/` 내 오디오 파일 **0개**(`.gitkeep` 1개만 존재), 프로젝트 전체 `.mixer`(`AudioMixer`) **0개**.
- **씬 및 에셋 구성 (`Assets/`)**:
  - `_Project/Scenes/*.unity` **6개**: `Main.unity`, `Entrance_Lobby.unity`, `Floor3_ExperimentLab.unity`, `Floor4_PatientWard.unity` (4개 빌드 등록), `Map_Blockout_A.unity`, `Map_Work.unity` (2개 미등록 개발용 씬). 이 외 서드파티 데모 씬 5개(`Dnk_Dev/HospitalHorrorPack/Map_Hosp1.unity`, `GasStation` 데모 3종, `ElectricalShield/Scene/Scene.unity`) 존재.
  - 최근 병합(`9fd5cd2`)으로 1F 비상계단실(`Lobby_Emergency_Stairwell`), 2F `Map_Blockout_A` 승강기·비상계단 전실, 3·4F 승강기·비상계단 수직 코어(`VerticalCore`) 메시 및 Occlusion 데이터가 4개 씬에 반영되었습니다.
  - `_Project/Prefabs/*.prefab` **47개**: 소품·탈출 덕트·사다리 프리팹 위주이며, `Player`/`Monster`/`Keycard`/`Door` 핵심 게임플레이 프리팹은 여전히 부재합니다.

### 2.2. 이미 구현 및 검증 완료된 핵심 기능 (현행 기준선)
1. **시선 역학·사각지대 AI·3단계 난이도·4F 즉발 주사 처치 및 런타임 A* 길찾기 (`ScotomaDifficulty.cs`, `GazeDetector.cs`, `MonsterAI.cs`, `RuntimeFloorNavGrid.cs`, `PlayerInteractor.cs`, `HUDController.cs`)**:
   - `GazeDetector` 단일 진실 공급원(SSOT) 기반 괴물 **정면 중앙 맹점(`±18°~±28°`)**, **좌우 측면 초광각 시야**, **후방 사각지대**, **근접 접촉 감지** 및 웅크리기 카메라 높이 연동 시선 차폐(LOS) 판정이 일원화되어 있습니다.
   - `ScotomaDifficulty` 3단계 프리셋(**탐색 / 표준 / 악몽**)이 옵션 UI(`PauseAndOptionsUI`)·`ScotomaUserSettings`·`MonsterAI`·`PlayerController`에 실시간 연동되어 1회 부상 유예(탐색·표준), 악몽 달리기 청각 감지(`12m`), 웨이포인트 순찰 정지 리듬을 지원합니다.
   - 4F 클라이맥스 주사 처치가 **단발 `[E]` 즉발**, 정면 사각지대 주사 접근 근접 유예(`0.75~1.0m`), 사거리 확장(`2.65~3.10m`), 조준점 하단 최소 컨텍스트 프롬프트(`Runtime_Context_Prompt`)로 정상화되었으며, `RuntimeFloorNavGrid` 0-GC A* 경로 탐색과 연동됩니다.
2. **1F 로비 & B1 발전기실 퍼즐·계단 붕괴·수직 코어 (`LobbyPowerAndPuzzleController.cs`, `BasementStairCollapseEffect.cs`, `BreakerPuzzleUI.cs`, `BasementMapTraversal.cs`, `NextAreaElevator.cs`)**:
   - 1차 정전 → 지하 철계단 진입 시 `BasementStairCollapseEffect` 붕괴 연출 → 5스위치 `60 kW` 정격 부하 밸런싱 분전반 퍼즐(`BreakerPuzzleUI`, 과부하 트립·3D 스파크·지하 배전 복구 지침서 단서 바인딩) → 전력 복구·직원 게이트 잠금 → 수동 사다리·천장 환풍구 파손 복귀 → 1F 키카드 인증 및 승강기 탑승이 구현되어 있습니다.
   - 1F 지하계단 맞은편 비상계단실(`Lobby_Emergency_Stairwell`) 및 3·4F `BindUpperFloorCore()`(`NextAreaElevator`, `Upper_Emergency_Stair_Exit`, `Emergency_Fire_Door_Hinge`, `Stairwell_Arrival`) 연동과 4F 정문 출입증 기반 2차 정전 비상 프로토콜이 구현되어 있습니다.
3. **사망/`GameOver` 루프, 단계적 변이 및 개발 핫키 격리 (`FloorScenarioController.cs`, `PlayerController.cs`, `PauseAndOptionsUI.cs`)**:
   - 괴물 피격 시 충격 줌·사운드·암전 후 `OverlayMode.GameOver` 전용 UI(사망 사유 표시, 체크포인트 재도전 / 타이틀 복귀)가 동작하며, 인게임 `R` 즉시 리셋 핫키 5곳은 모두 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` + `Ctrl+Shift+R`로 격리되었습니다.
   - `PlayerController`의 레거시 48–55 Hz `Focus` 고주파 흔들림과 `UpdateEyeStrain()`이 제거되었고, `FloorScenarioController`의 `MapWalkthroughControls` 런타임 자동 주입도 제거되었습니다.
4. **체크포인트 세이브/로드·이어하기·공용 PC 옵션·UI 안정성 (`ScotomaSaveSystem.cs`, `FloorTransitionManager.cs`, `ScotomaUserSettings.cs`, `TitleMenuController.cs`, `DocumentReaderUI.cs`, `HUDController.cs`)**:
   - `Application.persistentDataPath` 기반 원자적 JSON 체크포인트 세이브(`.tmp → .bak → replace`, SHA-256 체크섬, `.bak` 폴백)와 별도 글로벌 단서 아카이브 영속 저장, 타이틀 `'이어하기'` 버튼 및 `RelayoutNavigationButtons()` 동적 세로 정렬이 구현되어 있습니다.
   - `PauseAndOptionsUI`가 `OnApplicationFocus(false)`/`OnApplicationPause(true)` Alt-Tab 자동 일시정지와 타이틀·인게임 공용 옵션(해상도·화면 모드·VSync·FPS·품질 프리셋·밝기 EV Global Volume·음량·감도·FOV·Y축 반전)을 제공합니다.
   - `DocumentReaderUI` `Expand` 스케일러·동적 클램핑·`ScrollRect`·`blocksRaycasts`, `HUDController` 키보드/패드 Submit 허용, `TitleMenuController` 스크롤 아카이브·Null 가드·조건부 `InputSystemUIInputModule` 교체 및 단서 총량 상수(`ClueDocumentBinder.TotalClueCount = 11`) 통일이 완료되었습니다.
5. **인게임 크레딧·라이선스 고지 자동 동봉 (`ScotomaCreditsCatalog.cs`, `THIRD_PARTY_NOTICES.txt`, `ThirdPartyNoticesBuildPostprocessor.cs`, `Docs/AssetCredits.md`)**:
   - 타이틀/옵션 공용 인게임 크레딧 패널(CC BY 4.0 10종, SIL OFL 1.1 `IBM Plex Sans KR`·`Gowun Batang`, Poly Haven/AmbientCG CC0, Fab/Asset Store EULA)과 빌드 출력 루트 `THIRD_PARTY_NOTICES.txt` 자동 복사가 구현되어 있습니다.
6. **1·2차 정전 조명 명암 대비·`[F]` 손전등·괴물 시야 연동 (`PlayerFlashlightController.cs`, `LobbyPowerAndPuzzleController.cs`, `FloorScenarioController.cs`, `MonsterAI.cs`, `GazeDetector.cs`)**:
   - 1F 로비·지하실 활성 시설 광원 **49개 전수 제어**(정전 중 누수 광원 `0`개), `RenderSettings` Ambient/Reflection/Fog 정전 암전(`0.22/0.18`) vs 전력 복구(`1.18×`) 명암 대비 및 3F/4F 2차 정전 비상 암전이 구현되어 있습니다.
   - `[F]` 토글 무한 전술 손전등(1인칭 뷰모델 + URP SpotLight + 2차 정전 미세 플리커, 정전 시 자동 점등)이 추가되었으며, 점등 시 괴물 측면 시야 감지 거리 확장(`1.38×`)·지연 단축(`0.78×`), 2차 정전 소등 시 은신 보너스(`0.72×`)가 연동됩니다.
7. **공포 톤 UI 테마·번들 완성형 한글 폰트·0-GC 자막 큐 및 서사 보강 (`ScotomaUiTheme.cs`, `DocumentReaderUI.cs`, `PauseAndOptionsUI.cs`, `BreakerPuzzleUI.cs`, `HUDController.cs`, `ClueDocumentBinder.cs`)**:
   - `Assets/_Project/Resources/Fonts/`에 SIL OFL 1.1 완성형 한글 정적 폰트 4종(`ScotomaUI_Sans_*`, `ScotomaDoc_Serif_*`)을 내장해 런타임 UI의 OS `Malgun Gothic` 의존을 100% 제거했습니다.
   - 에이징 임상 서류(`DocumentReaderUI`), CRT 격리 단말(`PauseAndOptionsUI`), 리벳 산화 강철 배전반(`BreakerPuzzleUI`) 프로시저럴 텍스처 테마를 전면 적용했고, `HUDController`에 0-GC 자막 큐·글자 수 비례 유지 시간(`4.0~8.2s`)·모달 열람 시 일시정지·소프트 그라데이션 백플레이트를 구현했습니다.
8. **현실적 공포 소품·1F 정문 출입 패드·상점 지하실 열쇠 런타임 동선 (`ScotomaPropFactory.cs`, `Keycard.cs`, `LobbyPowerAndPuzzleController.cs`, `FloorScenarioController.cs`, `FloorTransitionManager.cs`)**:
   - 네온 큐브/형광 캡슐 대신 인쇄 PVC 출입증·마스터 패스, 강철/황동 물리 열쇠, 3F `Prepared_Syringe_01` 실메시 재사용 및 다중 파트 임상 유리·스틸 NC-7 주사기, 경고 스트라이프 산업용 차단바를 런타임 구축했습니다.
   - 1F 정문 우측 바닥 고정형 생체·카드 출입 패드(`Runtime_MainEntrance_CardReaderPad`, 상태별 LED/화면)와 서쪽 지하실 입구 잠금 철문(`Runtime_BasementEntrance_Door`) + 동쪽 편의점 카운터 물리 열쇠(`Keycard_1F_BasementDoorKey`) 가이드 탐색 동선 및 컨텍스트 프롬프트(`TryGetActiveLookPrompt`)가 구현·검증되었습니다.
9. **런타임 CPU·GC·오디오 일시정지 최적화 및 불필요 파일 정리 (`GameManager.cs`, `ScotomaAudioManager.cs`, `BasementMapTraversal.cs`, `NextAreaElevator.cs`, `FloorScenarioController.cs`, `GazeDetector.cs`, `PlayerController.cs`, `ScotomaPropFactory.cs`)**:
   - `GameManager.Instance` 매 프레임 `FindAnyObjectByType` 전수 스캔 제거, `BasementMapTraversal.SetCrouched` 동일 상태 조기 반환 및 코루틴 핸들 추적, `NextAreaElevator.ApplyDoors` 매 프레임 `Physics.SyncTransforms` 제거, `FloorScenarioController` 0-GC 비스케일 대기·코루틴 추적, `GazeDetector` 루트 캐싱, `PlayerController` 씬 플래그 캐싱, `ScotomaPropFactory.ResolveLitShader()` 셰이더 정적 캐싱을 적용했습니다.
   - `ScotomaAudioManager`에 `AudioListener.pause` 자동 연동(일시정지·문서 열람·포커스 이탈 시 이명/앰비언스 정지) 및 `ignoreListenerPause = true` 전용 UI 2D 채널을 구축했습니다(`G2-09` 완료).
   - 중복 압축(`KitchenSink.zip`), 학사 문서(`03_중간보고서_양식.docx`), 빈 레거시 최상위 Unity 폴더 4종(`Assets/Materials|Prefabs|Scenes|Scripts`), 로컬 임시 다운로드(`Temp/` ~239 MB) 및 `cmd.log`를 정리했습니다.

### 2.3. 기획·문서와 실제 구현 간 주요 드리프트 (Documentation & Design Drift)

| 구분 | 문서 명세 (`AGENTS.md`, 기획서, 가이드) | 실제 프로젝트 구현 상태 |
| :--- | :--- | :--- |
| **엔진/렌더러** | `AGENTS.md:15` — `Unity 6000.3.5f2 (3D Core 템플릿)` | `ProjectVersion.txt:1` = `6000.6.0f1`, `Packages/manifest.json:7` = `URP 17.6.0` |
| **씬 구성** | `AGENTS.md:31` — `Main` 단일 씬 / `Docs/Floor2IntegrationGuide.md` — 6개 스토리 씬 (`Main`→`1F`→`2F`→`3F`→`4F`→`RF`) | `Main.unity`, `1F`, `3F`, `4F`만 빌드 등록. 2F 수직 코어는 `Map_Blockout_A.unity`에 설치됐으나 정규 `Floor2_ResearchLab.unity`·`Rooftop_Helipad.unity`는 **미제작/미등록** |
| **핵심 메커니즘** | `AGENTS.md:48–60` — 플레이어 시선 억제(`28°~72°`) + `Space` 눈 깜빡임 / `BlastHatch` 3키카드 탈출 | **괴물 정면 사각지대(`±20°`)** 모델로 전면 개편 완료. 단, 미사용 `GameManager.cs`·`BlastHatch.cs` 및 4개 씬 내 직렬화된 `MapWalkthroughControls`가 잔존 |
| **코어 프리팹/UI** | `AGENTS.md:30,66` — `Player`/`Monster`/`Keycard`/`Door` 프리팹, No-HUD 방향 | 해당 4종 프리팹 부재(`FloorScenarioController`가 런타임 프리미티브 생성), `GameManager`는 모든 씬에서 0회 배치 |

---

## 3. P0 / P1 / P2 분류 기준 정의 (Tier Definitions & Gate Rules)

| 등급 | 정의 (Classification Criteria) | 출시 게이트 규칙 (Release Gate) | 해당 유형 예시 |
| :--- | :--- | :--- | :--- |
| **P0 — 출시 차단 필수 (Release Blocker)** | ① 캠페인 완결성 훼손(미제작 스토리 씬·엔딩 부재), ② 에셋/프리팹 파손(GUID 누락), ③ 상용 출시 불가 수준의 임시 프로토타입(프리미티브 괴물, 합성음 전용 오디오), ④ 크로스 OS 폰트 깨짐·리바인딩/게임패드 불가·품질 URP 매핑/창 크기 결함, ⑤ 재현 불가 빌드(`.gitignore` 누락)·테스트 전무·미증빙 에셋 라이선스·출시 메타데이터 미설정 | **Hard Stop (출시 절대 불가)**: 단 1건이라도 미해결 시 RC 빌드 승인, Steam 스토어 심사 통과 및 정식 유료 판매가 불가능 | 미제작 2F/옥상 씬, `MedicalTrolley` 파손, 프리미티브 괴물, 22kHz 합성음, `Malgun Gothic` 폴백, `.inputactions` 부재, `Dnk_Dev` 라이선스 미증빙, `DefaultCompany` 설정 |
| **P1 — 상용 품질·플랫폼 필수 (Commercial Quality & Platform Essential)** | 게임의 엔드투엔드 완주 자체는 가능하나, PC/Steam 상용 패키지 구매자가 기본 기대하는 **조작감·시청각 완성도·플랫폼 연동·현지화·접근성·데이터 안전성·유지보수성** 요건 | **Quality Gate (상용 출시 권장 필수)**: P0 해결 후 정식 출시 전 반드시 확보해야 하는 품질 기준 | 신규 수직 코어 E2E 검증, Steamworks, 다국어, 접근성, 온보딩, 방향성 사운드, `AudioListener.pause`, 세이브 덮어쓰기 확인·마이그레이션, `.asmdef`·IL2CPP·크래시 수집 |
| **P2 — 고도화·확장·운영 (Polish, Expansion & Ops)** | 제품의 차별화, 리플레이성, 다권역 확장, 장기 운영 자동화를 강화하는 부가 가치 요소 | **Scale / Ops Gate (확장 단계)**: P0·P1 확정 후 후속 마일스톤으로 분리 | 난이도/멀티 엔딩, 1인칭 뷰모델/컷신, Addressables, CI/CD SteamPipe, Steam Deck 검증, GRAC 심의 |

---

## 4. 종합 요약표 (Executive Gap Dashboard)

### 4.1. 영역별 잔여 P0 / P1 / P2 집계

| 상용화 점검 영역 | 전문가 주 관점 | P0 (출시 차단) | P1 (상용 품질) | P2 (고도화·운영) | 합계 |
| :--- | :--- | :---: | :---: | :---: | :---: |
| **영역 1. 게임플레이·콘텐츠·AI·레벨 완결성** | 제품 기획·UX/게임성 | 2 | 4 | 1 | **7** |
| **영역 2. 시청각 연출·게임 필·에셋 품질** | 제품 기획·아트/오디오 | 3 | 5 | 1 | **9** |
| **영역 3. UI/UX·설정·접근성·로컬라이제이션** | 제품 기획·플랫폼 UX | 2 | 4 | 1 | **7** |
| **영역 4. 기술 아키텍처·입력·저장·성능 최적화** | 시스템 아키텍트·성능 | 1 | 4 | 1 | **6** |
| **영역 5. QA·안정성·자동화 테스트·빌드/CI 파이프라인** | 성능·QA/안정성·운영 | 2 | 2 | 1 | **5** |
| **영역 6. 플랫폼(Steam)·법무/라이선스·스토어 출시 준비** | 보안/컴플라이언스·비즈니스 | 2 | 2 | 1 | **5** |
| **잔여 총계** | — | **12** | **21** | **6** | **39** |

### 4.2. 전체 잔여·신규 식별 항목 인덱스

| ID | 영역 | 등급 | 구분 | 항목명 | 핵심 근거 파일 |
| :--- | :---: | :---: | :---: | :--- | :--- |
| `G1-01` | 1 | **P0** | 잔여 | 2층(`Floor2_ResearchLab`)·옥상(`Rooftop_Helipad`) 정규 씬 미제작 및 1F→3F 강제 스킵 (`#6`) | `EditorBuildSettings.asset`, `FloorTransitionManager.cs`, `Map_Blockout_A.unity` |
| `G1-10` | 1 | **P0** | **신규** | 지하실 주분전함(`Electrical_Main_Distribution`)과 발전기(`Hub_Generator`) 공간 겹침 (`#4`) | `Entrance_Lobby.unity`, `LobbyPowerAndPuzzleController.cs` |
| `G1-06` | 1 | **P1** | 잔여(축소) | 초반 3분 조작 튜토리얼·온보딩 가이드 보강 (`Runtime_Context_Prompt`는 반영 완료) | `HUDController.cs`, `LobbyPowerAndPuzzleController.cs` |
| `G1-07` | 1 | **P1** | 잔여(축소) | 4개 씬 직렬화 `MapWalkthroughControls` 및 미사용 레거시(`GameManager`/`BlastHatch`) 제거 | `Entrance_Lobby`·`Map_Blockout_A`·`Floor3`·`Floor4.unity`, `GameManager.cs`, `BlastHatch.cs` |
| `G1-09` | 1 | **P1** | 잔여 | 1~4F 신규 승강기·비상계단 수직 코어 및 지하 계단 붕괴 E2E 동선·NavGrid/Occlusion 통합 검증 | `Entrance_Lobby`·`Floor3`·`Floor4.unity`, `FloorScenarioController.cs`, `RuntimeFloorNavGrid.cs`, `BasementStairCollapseEffect.cs` |
| `G1-11` | 1 | **P1** | 잔여(축소) | 로비→지하실 잠금 철문·상점 열쇠 **씬 영구 배치** *(Track 1-5 런타임 동선·세이브 연동 완료)* (`#10`) | `Entrance_Lobby.unity`, `LobbyPowerAndPuzzleController.cs` |
| `G1-08` | 1 | **P2** | 잔여(축소) | 멀티 엔딩·수집 보상·타임어택 리플레이성 확장 *(3단계 난이도 프리셋 완료)* | `PauseAndOptionsUI.cs`, `FloorTransitionManager.cs` |
| `G2-01` | 2 | **P0** | 잔여 | `MedicalTrolley.prefab` 파손 참조 (3F·4F 각 3개 인스턴스 및 `M_MedicalTrolley.mat` 텍스처 누락) | `MedicalTrolley.prefab`, `M_MedicalTrolley.mat`, `Floor3_ExperimentLab.unity`, `Floor4_PatientWard.unity` |
| `G2-02` | 2 | **P0** | 잔여 | 괴물 3D 모델·리깅·애니메이터 부재 (17개 프리미티브 조합) | `FloorScenarioController.cs`, `Floor3_ExperimentLab.unity` |
| `G2-03` | 2 | **P0** | 잔여 | 자체 오디오 클립 0개(22kHz 모노 합성음 의존) 및 `AudioMixer` 부재 | `Assets/_Project/Audio/`, `ScotomaAudioManager.cs`, `AudioManager.asset` |
| `G2-04` | 2 | **P1** | 잔여 | 좌/우 방향성(`CrossY`) 스테레오 괴물 청각 피드백 미연동 | `GazeDetector.cs`, `ScotomaAudioManager.cs` |
| `G2-05` | 2 | **P1** | 잔여(축소) | 핵심 게임플레이 정규 프리팹(`Player`/`Monster`/`Keycard`/`Door`) 구축 *(네온 소품 교체·3F `Syringe` 재사용은 Track 1-5 완료)* (`#3`) | `Assets/_Project/Prefabs/`, `ScotomaPropFactory.cs` |
| `G2-06` | 2 | **P1** | 잔여 | URP RendererFeatures(SSAO/Decal) 공백, 4F ReflectionProbe 0개 및 Gamma 색공간 | `UniversalRendererData.asset`, `Floor4_PatientWard.unity`, `ProjectSettings.asset` |
| `G2-07` | 2 | **P1** | 잔여 | 발소리 재질 분류의 씬 이름·하드코딩 좌표 박스 의존 | `PlayerController.cs` |
| `G2-10` | 2 | **P1** | 잔여(축소) | 1F 정문 생체·카드 출입 패드 **씬 영구 배치·전용 3D 프리팹화** *(Track 1-5 런타임 스탠드·LED 연동 완료)* (`#5`) | `Entrance_Lobby.unity`, `ScotomaPropFactory.cs`, `Prefabs/` |
| `G2-08` | 2 | **P2** | 잔여 | 1인칭 팔/아이템 뷰모델 및 시네마틱 컷신 연출 *(전술 손전등 1인칭 뷰모델 반영 완료)* | `PlayerController.cs`, `NecrosisSyringePickup.cs` |
| `G3-01` | 3 | **P0** | 잔여(축소) | `Main.unity` 22개 `Text`의 28KB 서브셋(`ScotomaTerminal.ttf`) 교체 *(런타임 UI 4종 번들 완성형 폰트 전환 완료)* | `Main.unity`, `ScotomaTerminal.ttf`, `ScotomaUiTheme.cs` |
| `G3-02` | 3 | **P0** | 잔여(축소) | `QualitySettings` 0~4등급 URP Asset `null`, 창 크기 조절(`resizableWindow: 0`) 및 다중 모니터 선택 부재 | `QualitySettings.asset`, `ProjectSettings.asset`, `ScotomaUserSettings.cs`, `PauseAndOptionsUI.cs` |
| `G3-04` | 3 | **P1** | 잔여 | 다국어 로컬라이제이션 시스템 부재 (`com.unity.localization` 없음, 한국어 하드코딩) | `Packages/manifest.json`, UI/Core 스크립트 전반 |
| `G3-05` | 3 | **P1** | 잔여(갱신) | 인게임 종료·타이틀 복귀·재시작 및 타이틀 `새 게임` 체크포인트 덮어쓰기 확인 팝업 부재 | `PauseAndOptionsUI.cs`, `TitleMenuController.cs` |
| `G3-06` | 3 | **P1** | 잔여(축소) | 접근성 옵션(환경음 자막 CC·색각 보정·4F 현기증/색수차·렌즈 왜곡 완화 토글) 부재 | `PlayerController.cs`, `ScotomaUserSettings.cs`, `PauseAndOptionsUI.cs` |
| `G3-08` | 3 | **P1** | 잔여 | `MainNavigation` 정식 `VerticalLayoutGroup` 전환 및 신규 UI 다중 해상도·패드 포커스 전수 검수 | `Main.unity`, `TitleMenuController.cs`, `BreakerPuzzleUI.cs`, `PauseAndOptionsUI.cs` |
| `G3-07` | 3 | **P2** | 잔여 | 추가 언어 확장(JP/ZH), TMP SDF 통합 및 커스텀 공포 커서 | `ProjectSettings.asset`, `Assets/_Project/UI/` |
| `G4-02` | 4 | **P0** | 잔여 | `.inputactions` 0개 및 레거시 `UnityEngine.Input.*` 12개 스크립트 전면 의존 | `Packages/manifest.json`, `ProjectSettings.asset`, 12개 런타임 `.cs` |
| `G4-04` | 4 | **P1** | 잔여(축소) | 씬 마커 `GameObject.Find` 문자열 탐색을 명시적 레지스트리로 전환 *(`GameManager` 매 프레임 스캔·`SyncTransforms`·코루틴 추적 정리 완료)* | `LobbyPowerAndPuzzleController.cs`, `FloorScenarioController.cs` |
| `G4-05` | 4 | **P1** | 잔여 | `.asmdef` 모듈 경계 부재 및 `ProjectSettings` IL2CPP/코드 스트리핑 미설정 | `Assets/_Project/Scripts/`, `ProjectSettings.asset` |
| `G4-07` | 4 | **P1** | 잔여 | 셰이더/PSO 사전 웜업 부재 및 런타임 `Shader.Find`·`_EMISSION` 배리언트 스트리핑 리스크 | `GraphicsSettings.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `FloorScenarioController.cs` 외 2개 |
| `G4-08` | 4 | **P1** | **신규** | `ScotomaSaveSystem` 스키마 마이그레이션·`productName` 변경 시 세이브 경로 이전 전략 | `ScotomaSaveSystem.cs`, `ScotomaUserSettings.cs`, `ProjectSettings.asset` |
| `G4-06` | 4 | **P2** | 잔여 | Addressables 스트리밍·텍스처/메모리 예산 최적화 및 `TagManager` 정리 | `Assets/`, `TagManager.asset`, `Packages/manifest.json` |
| `G5-01` | 5 | **P0** | 잔여 | `.gitignore` 외부 에셋 6종 제외로 클린 클론·CI 빌드 재현 불가 | `.gitignore`, `Tools/*.py`, `Assets/ThirdParty/` |
| `G5-02` | 5 | **P0** | 잔여(갱신) | `com.unity.test-framework` 미등록 및 EditMode/PlayMode 자동화 테스트 0개 | `Packages/manifest.json`, `ProjectSettings.asset`, `Assets/_Project/Scripts/` |
| `G5-03` | 5 | **P1** | 잔여 | 크래시 리포팅 비활성·예외 원격 수집 부재 및 디버그 경로 분리 미비 | `ProjectSettings.asset`, `MapWalkthroughControls.cs`, `FloorTransitionManager.cs` |
| `G5-04` | 5 | **P1** | 잔여(축소) | 미출시 데모 씬·블록아웃·대용량 외부 팩 격리 및 정리 *(학사 문서·중복 압축·빈 폴더·임시 파일 정리 완료)* | `Assets/Dnk_Dev/`, `Assets/RetroStyleGames/`, `Map_Blockout_A.unity` |
| `G5-05` | 5 | **P2** | 잔여 | CI/CD 자동 빌드·테스트·SteamPipe 업로드 파이프라인 구축 | 저장소 루트(`.github/` 부재) |
| `G6-01` | 6 | **P0** | 잔여(축소) | `Dnk_Dev/HospitalHorrorPack` 상업 라이선스 증빙 확보 또는 에셋 교체 | `Floor4_PatientWard.unity`, `Assets/Dnk_Dev/`, `Docs/AssetCredits.md` |
| `G6-03` | 6 | **P0** | 잔여 | `ProjectSettings.asset` 출시 기본 메타데이터(`DefaultCompany`, 스플래시, 아이콘) 미설정 | `ProjectSettings/ProjectSettings.asset` |
| `G6-04` | 6 | **P1** | 잔여 | Steamworks SDK 미연동 (Steam Cloud, 도전과제, 오버레이 일시정지, Rich Presence) | `Packages/manifest.json`, `Assets/` (`Plugins/` 부재) |
| `G6-05` | 6 | **P1** | 잔여 | 활성 텔레메트리(`submitAnalytics: 1`)·Steam AI 고지/`NoAI` 심사·미사용 AI 패키지 및 EULA/개인정보방침 | `manifest.json`, `ProjectSettings.asset`, `EditorPipelineConfig.json`, `FreeStreetLitterSampler`, `GasStation` |
| `G6-06` | 6 | **P2** | 잔여 | Steam Deck 검증(1280×800), 연령등급(GRAC), 루트 문서(`AGENTS.md`/`README.md`) 현행화 | `AGENTS.md`, `c:\Scotoma\` 루트 |

---

## 5. 상용화 필수 체크리스트 영역별 상세 점검 (잔여 및 신규 과제)

### 영역 1. 게임플레이·콘텐츠·AI·레벨 완결성 *(렌즈: 제품 기획 & UX/게임성 디렉터)*

#### [G1-01] `P0` — 2층 연구원 업무실(`Floor2_ResearchLab.unity`) 및 옥상 헬기장(`Rooftop_Helipad.unity`) 정규 씬 미제작 및 강제 브리지 스킵
- **현황 및 검증 근거**:
  - `Docs/GameConcept_Template.md:31–41, 73–104` 및 `Docs/Floor2IntegrationGuide.md:11–21`, `FloorSceneRegistryTools.cs:25–33`는 6개 정규 스토리 씬(`Main` → `Entrance_Lobby` → `Floor2_ResearchLab` → `Floor3_ExperimentLab` → `Floor4_PatientWard` → `Rooftop_Helipad`)을 정의합니다.
  - 최근 `7cb55c5`에서 2F 블록아웃 씬(`Map_Blockout_A.unity`)에 승강기와 비상계단 전실(VerticalCore)이 설치되었으나, 정규 스토리 씬 `Floor2_ResearchLab.unity`와 `Rooftop_Helipad.unity`는 여전히 미제작·미등록(`ProjectSettings/EditorBuildSettings.asset`에 4개 씬만 등록) 상태입니다.
  - 이로 인해 `FloorTransitionManager.cs`가 1F 승강기 탑승 시 `HasFloor2To3FKeycard = true`를 강제 부여하고 `1F → 3F`로 스킵하며, 4F 비상계단 방화문 상호작용 시 옥상 씬 없이 `TriggerDirectRooftopEscapeFromStairwell()`로 즉시 엔딩 팝업을 띄웁니다.
- **분류 사유 (P0)**: 전체 6개 스토리 구역 중 2개 구역(약 33%)이 부재하여 2F 서사·사각지대 학습 구간과 최종 헬기장 탈출 클라이맥스가 생략됩니다.
- **권장 조치**:
  1. 수직 코어가 반영된 `Map_Blockout_A.unity`를 기반으로 2F 인테리어·단서·마커를 완성해 `Floor2_ResearchLab.unity`로 승격하고 `Validate Floor2 Integration` 통과.
  2. `Rooftop_Helipad.unity` 제작 및 `FloorTransitionManager.TryOpenRooftopHelipadDoor()`를 실제 옥상 탈출 시퀀스에 연결.
  3. 강제 브리지 스킵 및 `TriggerDirectRooftopEscapeFromStairwell()` 폴백 제거 후 `Scotoma/Scenes/Sync Build Settings`로 6개 씬 등록.

#### [G1-06] `P1` — 초반 3분 온보딩·조작 튜토리얼 부족 및 No-HUD 프롬프트 비노출
- **현황 및 검증 근거**:
  - `HUDController.cs`에서 `useImmersiveNoHud = true`, `showTextPromptsInNoHud = false`가 기본값이어서 `ClueDocument`, `Keycard`, `MonsterAI`의 `[E]` 상호작용 안내 문구가 화면에 표시되지 않고 조준점 색상 변화만 나타납니다.
  - 이동(`WASD`), 달리기(`Shift`), 웅크리기(`Ctrl`), 상호작용(`E`), 일시정지(`ESC`)에 대한 초반 키 가이드가 부재합니다.
- **분류 사유 (P1)**: 첫 실행 유저가 상호작용·웅크리기·정면 사각지대 주사 기습 조작을 직관적으로 인지하지 못해 초반 이탈 위험이 높습니다.
- **권장 조치**: 최소한의 컨텍스트 키 힌트(`[E]` 아이콘/텍스트 토글 옵션 또는 최초 1회 페이드 힌트)를 노출하고, 1F 로비 시작 30초 내 핵심 조작을 학습하는 비침습적 온보딩 가이드를 추가합니다.

#### [G1-07] `P1` *(축소)* — 4개 씬 직렬화 `MapWalkthroughControls` 및 미사용 레거시(`GameManager`/`BlastHatch`) 제거
- **현황 및 검증 근거**:
  - `PlayerController`의 48–55 Hz `Focus` 고주파 흔들림·`UpdateEyeStrain()`과 `FloorScenarioController`의 `MapWalkthroughControls` 런타임 자동 주입은 제거 완료(`404ae8a`)되었습니다.
  - 그러나 실측 결과 `Entrance_Lobby.unity`, `Map_Blockout_A.unity`, `Floor3_ExperimentLab.unity`, `Floor4_PatientWard.unity` **4개 씬의 플레이어 오브젝트 자체에 `MapWalkthroughControls`(`guid: ee0d1ee62b8d14149af4f29bd50010e8`)가 직접 직렬화되어 잔존**하고 있으며, 미사용 레거시 `GameManager.cs`·`BlastHatch.cs`도 남아 있습니다.
- **분류 사유 (P1)**: 씬에 직렬화된 개발/맵 탐색용 `MapWalkthroughControls`가 정식 `PlayerController`·`PauseAndOptionsUI`의 커서 제어와 이중 경합할 여지가 있고, 미사용 레거시 코드가 유지보수 혼선을 유발합니다.
- **권장 조치**: 4개 `.unity` 씬에서 직렬화된 `MapWalkthroughControls` 컴포넌트를 제거(필요 시 에디터 전용 테스트 도구로 분리)하고, 미사용 `GameManager.cs`·`BlastHatch.cs`를 정리합니다.

#### [G1-09] `P1` *(신규)* — 1~4F 신규 승강기·비상계단 수직 코어 및 지하 계단 붕괴 E2E 동선·NavGrid/Occlusion 통합 검증
- **현황 및 검증 근거**:
  - `9fd5cd2` 병합으로 1F 비상계단실(`Lobby_Emergency_Stairwell`, `Entry_Door_Hinge`, `Upper_Stair_Exit_Interact`), 2F 전실(`Map_Blockout_A`), 3·4F 수직 코어(`NextAreaElevator`, `Upper_Emergency_Stair_Exit`, `Emergency_Fire_Door_Hinge`, `Stairwell_Arrival`) 및 지하 계단 붕괴 연출(`BasementStairCollapseEffect`)이 반영되었습니다.
  - 4개 씬 개별 Play Mode 부트스트랩과 바인딩은 오류 0건으로 확인되었으나, ① 3·4F 신설 수직 코어 벽체·방화문(`Emergency_Fire_Door_Hinge`) 개폐에 따른 `RuntimeFloorNavGrid` 장애물 셀 차단/통과 및 괴물 추격·복귀 동선, ② `Stairwell_Arrival` 도착 후 체크포인트 저장·사망 리스폰 위치, ③ 1F 2차 정전 이후 비상계단실 문 개방→상층 출구 진입까지의 풀 체인 실플레이 검증, ④ Occlusion Culling 경계에서 수직 코어 내부 메시 깜빡임(Pop-in) 여부가 미검증 상태입니다.
- **분류 사유 (P1)**: 대규모 레벨 구조 변경 직후 코어 AI 길찾기·세이브/리스폰·오클루전 경계가 맞물리는 지점에서 엣지케이스 끼임이나 시야 컬링 결함이 발생하기 쉽습니다.
- **권장 조치**: `1F(정전·붕괴·분전반·사다리/덕트) → 2F → 3F(승강기·괴물 추격·비상계단) → 4F(주사 처치·정문 출입증) → 1F(2차 정전·비상계단 상승)` 풀 런 플레이테스트를 수행해 `RuntimeFloorNavGrid` 경계·문 콜라이더·스폰 방향·Occlusion을 미세 보정합니다.

#### [G1-10] `P0` *(신규)* — 지하실 주분전함(`Electrical_Main_Distribution`)과 발전기(`Hub_Generator`) 공간 겹침 (`#4`)
- **현황 및 검증 근거**: `Entrance_Lobby.unity`에서 `Electrical_Main_Distribution` `(-24.99, -1.77, 14.77)`이 서쪽 발전기 `Hub_Generator` `(-23.49, -3.15, 14.65)` 및 콘크리트 패드(`X=-24.44~-22.54`)와 물리적으로 겹쳐 있으며, `LobbyPowerAndPuzzleController.cs:1195`에 구좌표 폴백이 하드코딩되어 있습니다.
- **분류 사유 (P0)**: 플레이어가 분전반 문짝/발전기 메쉬 관통을 직접 목격하고 상호작용 동선이 방해받는 레벨 결함입니다.
- **권장 조치**: 씬 수정 승인(Track 2) 시 `Electrical_Main_Distribution`을 발전기와 겹치지 않는 원래 위치/여유 벽면으로 이동하고 `LobbyPowerAndPuzzleController.cs` 하드코딩 폴백을 제거합니다.

#### [G1-11] `P1` *(축소)* — 로비→지하실 잠금 철문·상점 열쇠 씬 영구 배치 (`#10`)
- **현황 및 검증 근거**: Track 1-5에서 `ScotomaPropFactory` 기반 런타임 잠금 철문(`Runtime_BasementEntrance_Door`), 동쪽 편의점 카운터 물리 열쇠(`Keycard_1F_BasementDoorKey`), 잠금 해제 애니메이션·자막 안내·체크포인트 저장 연동이 완료되었습니다. 다만 원본 `Entrance_Lobby.unity`에는 여전히 정적 `Electrical_Door_Open`이 직렬화되어 있어 런타임 비활성화 방식으로 대체 중입니다.
- **분류 사유 (P1)**: Track 2 씬 작업 시 영구 프리팹/네비게이션/라이트맵과 정합을 맞춰야 유지보수와 조명 품질이 완결됩니다.
- **권장 조치**: Track 2 씬 수정 승인 시 `Electrical_Door_Open`을 영구 경첩 문 프리팹으로 교체하고 상점 카운터 열쇠 스폰 마커를 씬에 직렬화합니다.

#### [G1-08] `P2` *(축소)* — 멀티 엔딩·수집 보상·타임어택 리플레이성 확장
- **현황 및 검증 근거**: 3단계 난이도 프리셋(`탐색 / 표준 / 악몽`)은 Track 1-1에서 구현 완료되었습니다. `PauseAndOptionsUI.cs`는 단일 탈출 엔딩 패널(`VictoryCard`)만 제공하며 단서 100% 수집 보상·클리어 랭크는 미구현 상태입니다.
- **분류 사유 (P2)**: 단일 플레이타임 이후 Steam 리텐션과 2회차 도전 동기를 높이는 확장 요소입니다.
- **권장 조치**: 단서 100% 수집 진엔딩 분기, 클리어 타임 랭크 및 도전과제 연동을 P2 마일스톤으로 추가합니다.

---

### 영역 2. 시청각 연출·게임 필·에셋 품질 *(렌즈: 제품 기획 & 아트/오디오 디렉터)*

#### [G2-01] `P0` — `MedicalTrolley.prefab` 파손 참조 (3F·4F 각 3개 인스턴스, `M_MedicalTrolley.mat`·원본 FBX 누락)
- **현황 및 검증 근거**:
  - `Assets/_Project/Prefabs/Floor3/MedicalTrolley.prefab`과 `M_MedicalTrolley.mat`이 `.gitignore:150–153`으로 제외된 `CGTrader/MedicalTrolley` 원본 FBX·텍스처 GUID를 참조하지만, 현재 워킹트리에는 원본 FBX·텍스처가 **0개**(10개 `.meta` 삭제 상태 포함)입니다.
  - `Floor3_ExperimentLab.unity`와 `Floor4_PatientWard.unity`에 각각 **3개씩 총 6개 `PrefabInstance`**가 배치되어 있습니다.
- **분류 사유 (P0)**: 에디터 및 빌드 시 3F·4F 총 6개 오브젝트가 투명 메쉬·누락 머티리얼·물리 충돌 결함으로 깨지는 직접적 에셋 파손입니다.
- **권장 조치**: `MedicalTrolley`를 자체 제작 에셋 또는 저장소 포함 가능한 CC0/허용 에셋으로 교체해 3F·4F의 6개 인스턴스와 `M_MedicalTrolley.mat` 참조를 복구합니다.

#### [G2-02] `P0` — 괴물 3D 모델·리깅·애니메이터 부재 (17개 프리미티브 조합)
- **현황 및 검증 근거**:
  - `FloorScenarioController.cs`의 `SpawnRuntimeMonster()`가 `CreatePrimitive`(`Capsule`/`Cube`/`Sphere`) 17개와 단색 URP Lit 머티리얼로 괴물을 조립하며, `Floor3`/`Floor4` 씬 내 `Animator` 컴포넌트는 `0`개입니다.
- **분류 사유 (P0)**: 공포 게임의 핵심 USP인 괴물("눈이 양옆으로 벌어진 변이체")이 도형 조합 마네킹 수준이면 상용 스토어 출시 및 4F 주사 처치 클라이맥스의 몰입감이 성립하지 않습니다.
- **권장 조치**: 양옆 돌출 안구 컨셉의 정식 `SkinnedMeshRenderer` 괴물 모델, 리깅, 상태별 애니메이션(순찰/추격/수색/주사 피격·사망/첫 조우) 및 `Animator` 컨트롤러를 제작·연동합니다.

#### [G2-03] `P0` — 자체 제작 오디오 클립 0개(22kHz 모노 합성음 의존) 및 `AudioMixer` 부재
- **현황 및 검증 근거**:
  - `Assets/_Project/Audio/` 내 음원 파일이 **0개**, 프로젝트 전체 `.mixer`(`AudioMixer`)가 **0개**입니다.
  - `ScotomaAudioManager.cs`가 4종 루프 및 26종 `ScotomaSfxId`(신규 `BreakerToggle`/`BreakerTrip` 및 계단 붕괴 효과음 포함) 전부를 `22050 Hz` 모노 합성 파형으로 생성하며, `AudioManager.asset`의 `m_SpatializerPlugin`도 비어 있습니다.
- **분류 사유 (P0)**: 호러 장르에서 22kHz 합성음만으로는 상용 유료 출시가 불가능하며, `AudioMixer` 부재로 버스별 리버브·덕킹·공간음향 제어가 불가합니다.
- **권장 조치**: 48kHz 스테레오/3D 마스터링된 실제 SFX(괴물 발소리·호흡·포효·주사·분전반 스위치/아크 트립·금속 계단 붕괴 굉음 포함) 및 앰비언스를 수록하고, `AudioMixer`(Master/Ambience/SFX/UI/Bio) 및 공간 음향(Spatializer + `AudioReverbZone`)을 구축합니다.

#### [G2-04] `P1` — 좌/우 방향성(`CrossY`) 스테레오 괴물 청각 피드백 미연동
- **현황 및 검증 근거**: `GazeDetector.cs`가 `monsterCrossY`/`crossY`를 계산하나, `ScotomaAudioManager.SetPlayerBioAudioIntensity()`는 스칼라 강도만 받아 2D 모노 `heartbeatSource`/`tinnitusSource` 볼륨만 조절하며 괴물 본체 3D 호흡/발소리 `AudioSource`가 없습니다.
- **분류 사유 (P1)**: 시야를 돌리지 않고 괴물의 좌/우 위치와 측면 시야 경계를 청각으로 인지하는 핵심 호러 게임 필이 누락되어 있습니다.
- **권장 조치**: 괴물 본체에 3D 공간 `AudioSource`를 부착하고 `CrossY` 기반 좌/우 스테레오 패닝·신경음 피드백을 연동합니다.

#### [G2-05] `P1` *(축소)* — 핵심 게임플레이 정규 프리팹(`Player`/`Monster`/`Keycard`/`Door`) 구축 (`#3`)
- **현황 및 검증 근거**: Track 1-5에서 `ScotomaPropFactory.cs`를 통해 네온 큐브 키카드·형광 캡슐 주사기·단색 차단바를 인쇄 PVC 출입증·물리 열쇠·3F `Prepared_Syringe_01` 실메시·다중 파트 유리/스틸 주사기·산업용 경고 차단바로 교체 완료했습니다. 다만 `Assets/_Project/Prefabs/` 내 정식 직렬화 `Player.prefab`/`Monster.prefab`/`Keycard.prefab`/`Door.prefab`은 아직 부재합니다.
- **분류 사유 (P1)**: 씬 간 프리팹 일관성과 아티스트 에셋 교체 유지보수성을 위해 정규 프리팹화가 필요합니다.
- **권장 조치**: Track 2/아트 교체 단계에서 `Player`/`Monster`/`Keycard`/`Door` 정규 프리팹을 `Assets/_Project/Prefabs/`에 직렬화합니다.

#### [G2-06] `P1` — URP RendererFeatures(SSAO/Decal) 공백, 4F ReflectionProbe 0개 및 Gamma 색공간
- **현황 및 검증 근거**: `UniversalRendererData.asset`의 `m_RendererFeatures: []`(SSAO/Decal 비활성), `Floor4_PatientWard.unity` `ReflectionProbe` 0개, `UniversalRenderPipelineAsset.asset` 추가 광원 그림자·소프트 섀도우 비활성, `ProjectSettings.asset` `m_ActiveColorSpace: 0`(Gamma) 상태입니다.
- **분류 사유 (P1)**: 호러 환경의 깊이감(접촉 그림자, 얼룩 데칼, 반사 프로브)이 상용 URP 수준에 미치지 못합니다.
- **권장 조치**: `UniversalRendererData`에 SSAO/Decal Renderer Feature를 추가하고 4F에 ReflectionProbe를 배치하며, Linear 색공간 전환 및 그림자 예산을 프로파일링 후 결정합니다.

#### [G2-07] `P1` — 발소리 재질 분류의 씬 이름·하드코딩 좌표 박스 의존
- **현황 및 검증 근거**: `PlayerController.ResolveFloorFootstepSfx()`가 `Entrance_Lobby` 좌표 박스 하드코딩과 콜라이더 이름 문자열 매칭에 의존합니다.
- **분류 사유 (P1)**: 2F/옥상 신규 씬 및 수직 코어 추가 시 발소리 재질 오탐이 발생합니다.
- **권장 조치**: `PhysicsMaterial` 또는 전용 `SurfaceAudioTag` 컴포넌트 매핑 테이블 기반으로 전환합니다.

#### [G2-10] `P1` *(축소)* — 1F 정문 생체·카드 출입 패드 씬 영구 배치 및 전용 3D 프리팹화 (`#5`)
- **현황 및 검증 근거**: Track 1-5에서 `ScotomaPropFactory.CreateMainEntranceReaderPad()` 기반 스탠드형 생체·카드 출입 패드(`Runtime_MainEntrance_CardReaderPad`, 상태별 적/주황/녹색 LED·생체 스캔 화면·조준 프롬프트)가 런타임 배치·검증되었습니다.
- **분류 사유 (P1)**: 씬 파일 영구 배치 및 하이폴리/PBR 전용 리더기 3D 모델 프리팹화로 완성도를 마무리할 필요가 있습니다.
- **권장 조치**: Track 2 씬 수정 승인 시 `Entrance_Lobby.unity` 정문 우측에 전용 출입 패드 프리팹을 영구 배치합니다.

#### [G2-08] `P2` — 1인칭 팔/아이템 뷰모델 및 시네마틱 컷신 연출
- **현황 및 검증 근거**: 주사기 처치·키카드 인증·환풍구 파손 등 모든 액션이 1인칭 팔/아이템 메쉬 없이 카메라 흔들림으로만 표현됩니다.
- **분류 사유 (P2)**: 몰입감과 트레일러 비주얼 퀄리티를 끌어올리는 폴라싱 과제입니다.
- **권장 조치**: 주요 아이템 1인칭 핸드 리그 또는 클라이맥스 처치 컷신 애니메이션을 추가합니다.

---

### 영역 3. UI/UX·설정·접근성·로컬라이제이션 *(렌즈: 제품 기획 & 플랫폼 UX 디렉터)*

#### [G3-01] `P0` *(축소)* — `Main.unity` 22개 `Text`의 28KB 서브셋(`ScotomaTerminal.ttf`) 글리프 깨짐 위험
- **현황 및 검증 근거**:
  - Track 1-4에서 `Assets/_Project/Resources/Fonts/`에 SIL OFL 1.1 완성형 한글 정적 폰트 4종(`ScotomaUI_Sans_*`, `ScotomaDoc_Serif_*`)을 내장하고 `HUDController`, `PauseAndOptionsUI`, `DocumentReaderUI`, `BreakerPuzzleUI`의 OS `Malgun Gothic` 의존을 100% 제거했습니다.
  - 그러나 `Main.unity` 씬에 직렬화된 22개 `Text` 컴포넌트는 아직 28KB 서브셋 `ScotomaTerminal.ttf`를 참조하여, 런타임에 삽입되는 이어하기 요약·단서 제목·크레딧 글리프가 누락될 위험이 남아 있습니다.
- **분류 사유 (P0)**: 타이틀 화면에서 동적 한글 글리프 누락 시 크로스 환경 UI 판독 불가 위험이 잔존합니다.
- **권장 조치**: Track 2 씬 수정 승인 시 `Main.unity`의 22개 `Text` 폰트를 내장 완성형 `ScotomaUI_Sans_*` 또는 `TMP_FontAsset`으로 일괄 교체합니다.

#### [G3-02] `P0` *(축소)* — `QualitySettings` 0~4등급 URP Asset 미연결(`null`), 창 크기 조절(`resizableWindow: 0`) 및 다중 모니터 선택 부재
- **현황 및 검증 근거**:
  - 타이틀·인게임 공용 PC 옵션 UI(해상도·화면 모드·VSync·FPS 제한·품질 프리셋·밝기 EV Global Volume)는 구현 완료(`7a2319d`)되었습니다.
  - 그러나 `ProjectSettings/QualitySettings.asset`의 `0(Very Low)`~`4(Very High)` 5개 등급 `customRenderPipeline`이 여전히 `{fileID: 0}`(null)이고 `5(Ultra)`에만 URP Asset이 연결되어 있어, 플레이어가 품질 프리셋을 바꿔도 실제 URP 렌더링 품질(그림자 해상도·MSAA·렌더 스케일 등)이 차별화되지 않습니다.
  - 또한 `ProjectSettings.asset:104`가 `resizableWindow: 0`이며, 다중 모니터 환경의 타겟 디스플레이(`Display.displays` / `Screen.MoveMainWindowTo`) 선택 기능이 아직 없습니다.
- **분류 사유 (P0)**: 그래픽 품질 프리셋이 실제 GPU 부하 절감으로 이어지지 않고, 창모드 크기 조절·다중 모니터 지정 불가로 PC 유저 불만이 직결됩니다.
- **권장 조치**: 사양별 URP Asset(Low/Medium/High/Ultra)을 생성해 `QualitySettings` 전 등급에 할당하고, `resizableWindow` 활성화 여부 검토 및 다중 모니터 선택 옵션을 `ScotomaUserSettings`·`PauseAndOptionsUI`에 추가합니다.

#### [G3-04] `P1` — 다국어 로컬라이제이션 미구축 (한국어 문자열 전면 하드코딩)
- **현황 및 검증 근거**: `com.unity.localization` 패키지가 미설치되어 있으며, 단서 11종·독백·UI·크레딧·분전반 퍼즐 문자열 전체가 한국어로 하드코딩되어 있습니다.
- **분류 사유 (P1)**: Steam 글로벌 출시 최소 기준인 영어(`en-US`) 지원이 불가능합니다.
- **권장 조치**: `com.unity.localization`을 도입해 String Table 키 기반으로 분리하고 최소 `ko` + `en` 로케일 및 언어 선택 UI를 구축합니다.

#### [G3-05] `P1` *(갱신)* — 인게임 종료·타이틀 복귀·재시작 및 타이틀 `새 게임` 체크포인트 덮어쓰기 확인 팝업 부재
- **현황 및 검증 근거**:
  - 단서 총량 표기 불일치(`10` vs `11`)는 `ClueDocumentBinder.TotalClueCount`로 통일 완료되었습니다.
  - 그러나 인게임 일시정지/엔딩(`PauseAndOptionsUI.cs`)의 `게임 종료`·`타이틀 복귀`·`체크포인트 재시작` 버튼은 확인 팝업 없이 즉시 실행됩니다.
  - 또한 `TitleMenuController.NewGame()`(`TitleMenuController.cs:101–112`)은 유효한 체크포인트(`이어하기`)가 존재할 때도 확인 모달 없이 즉시 `ScotomaSaveSystem.DeleteCheckpoint()`를 호출해 기존 세이브를 삭제합니다.
- **분류 사유 (P1)**: 오클릭 한 번으로 수십 분 진행한 체크포인트나 세션을 즉시 잃는 치명적 UX 사고 위험이 있습니다.
- **권장 조치**: 일시정지 메뉴의 이탈/재시작 버튼과 타이틀 `새 게임`(기존 체크포인트 존재 시)에 확인 모달을 추가합니다.

#### [G3-06] `P1` *(축소)* — 접근성 옵션(환경음 자막 CC·색각 보정·4F 현기증/색수차·렌즈 왜곡 완화 토글) 부재
- **현황 및 검증 근거**:
  - 48–55 Hz `Focus` 고주파 흔들림은 제거 완료(`404ae8a`)되었습니다.
  - 그러나 4F 유전자 변이 현기증의 `ChromaticAberration`·`LensDistortion`·`maxDizzyRollAngle/PitchSway`를 완화하는 멀미 방지 토글, 주요 효과음/환경음 자막(CC), 적/녹 LED 및 조준점 색각 보정 옵션이 아직 없습니다.
- **분류 사유 (P1)**: 멀미·광과민성·색각/청각 장애 플레이어의 접근성과 Steam 접근성 태그 충족을 위한 상용 필수 요소입니다.
- **권장 조치**: 옵션 메뉴에 `현기증 카메라 흔들림/왜곡 감소`, `색각 보정 팔레트/기호`, `환경음 자막(CC)` 토글을 추가합니다.

#### [G3-08] `P1` *(신규)* — `MainNavigation` 정식 `VerticalLayoutGroup` 전환 및 신규 UI 다중 해상도·패드 포커스 전수 검수
- **현황 및 검증 근거**:
  - `0a64efa`에서 `TitleMenuController.RelayoutNavigationButtons()`로 `MainNavigation` 버튼 겹침을 런타임 해결했으나, `Main.unity` 자체는 여전히 `LayoutGroup` 없는 절대 좌표 구조입니다. 향후 다국어 번역이나 `이어하기` 포함 6개 버튼 배치 시 `1280×720`·`1280×800`(Steam Deck)·`21:9`·`32:9`에서 하단 여백 및 텍스트 줄바꿈 내구성이 검증되지 않았습니다.
  - 최근 신규 구현된 `BreakerPuzzleUI`(5스위치 분전반)와 확장된 `PauseAndOptionsUI`(스크롤 옵션·크레딧·GameOver) 역시 키보드/게임패드 전용 포커스 순회 및 소형/초광폭 해상도 전수 검증이 필요합니다.
- **분류 사유 (P1)**: 씬 레이아웃 구조가 코드 좌표 보정에 의존하면 다국어·해상도 변경 시 재발 위험이 크며, 신규 UI의 패드/키보드 접근성 완결성을 보장해야 합니다.
- **권장 조치**: `Main.unity` `MainNavigation`에 정식 `VerticalLayoutGroup`을 도입(또는 씬/코드 일원화)하고, `1280×720`, `1280×800`, `1920×1080`, `2560×1080`, `3840×1080`에서 타이틀·분전반·옵션·크레딧·GameOver UI를 전수 검증합니다.

#### [G3-07] `P2` — 추가 언어 확장(JP/ZH) 및 커스텀 공포 커서 적용
- **현황 및 검증 근거**: `ProjectSettings.asset:17` `defaultCursor: {fileID: 0}`이며 `ja`/`zh-Hans` 번역 테이블이 없습니다.
- **분류 사유 (P2)**: 아시아권 매출 확대와 메뉴 톤앤매너 일관성을 높이는 확장 과제입니다.
- **권장 조치**: Noto Sans CJK 기반 `ja`/`zh-Hans` 추가 및 커스텀 커서 텍스처 적용.

---

### 영역 4. 기술 아키텍처·입력·저장·성능 최적화 *(렌즈: 시스템 아키텍트 & 성능 엔지니어)*

#### [G4-02] `P0` — `.inputactions` 0개 및 레거시 `UnityEngine.Input.*` 12개 스크립트 전면 의존
- **현황 및 검증 근거**:
  - `com.unity.inputsystem: 1.19.0`이 설치되어 있고 `activeInputHandler: 2`(Both) 상태이나 `.inputactions` 에셋은 **0개**이며, 런타임 스크립트 **12개**(`FloorScenarioController`, `GameManager`, `LobbyPowerAndPuzzleController`, `PlayerInteractor`, `BasementMapTraversal`, `MapWalkthroughControls`, `NextAreaElevator`, `PlayerController`, `BreakerPuzzleUI`, `DocumentReaderUI`, `PauseAndOptionsUI`, `TitleMenuController`)가 레거시 `UnityEngine.Input.*`에 의존합니다.
- **분류 사유 (P0)**: 키 리바인딩, Xbox/DualSense 게임패드 조작, Steam Input/Steam Deck 호환이 전부 불가능합니다.
- **권장 조치**: `Assets/_Project/Settings/ScotomaControls.inputactions`를 생성해 12개 스크립트를 Input System 액션으로 마이그레이션하고, 런타임 키 리바인딩 UI 구현 후 `activeInputHandler: 1`(Input System Only) 및 `Main.unity` `InputSystemUIInputModule` 직렬화 전환을 완료합니다.

#### [G4-04] `P1` *(축소)* — 씬 마커 `GameObject.Find` 문자열 탐색을 명시적 레지스트리로 전환
- **현황 및 검증 근거**: `GameManager.Instance` 매 프레임 `FindAnyObjectByType` 스캔 제거, `NextAreaElevator.ApplyDoors()` 매 프레임 `Physics.SyncTransforms()` 제거, `BasementMapTraversal.SetCrouched` 동일 상태 조기 반환 및 코루틴 추적, `FloorScenarioController` 0-GC 대기·코루틴 추적은 완료되었습니다. 다만 초기화 단계의 `GameObject.Find` 문자열 기반 마커 탐색이 잔존합니다.
- **분류 사유 (P1)**: 씬 오브젝트 이름 변경 시 침묵 실패 위험을 예방하기 위해 명시적 직렬화 참조 구조가 필요합니다.
- **권장 조치**: Track 2 씬 정리 단계에서 층별 마커 레지스트리 컴포넌트로 `GameObject.Find` 호출을 단계적 대체합니다.

#### [G4-05] `P1` — `.asmdef` 모듈 경계 부재 및 `ProjectSettings` IL2CPP/코드 스트리핑 미설정
- **현황 및 검증 근거**: `.asmdef`/`.asmref` 0개(런타임 29 + 에디터 47 + 서드파티 2가 단일 `Assembly-CSharp`), `ProjectSettings.asset` Windows Standalone `scriptingBackend`/`managedStrippingLevel` 미설정(Mono 기본값) 상태입니다.
- **분류 사유 (P1)**: Mono 배포는 역컴파일·성능 면에서 불리하며 `.asmdef` 부재는 테스트 어셈블리 분리를 막습니다.
- **권장 조치**: `Scotoma.Runtime`/`Scotoma.Editor`/`Scotoma.Tests.*` 어셈블리를 분리하고 Windows Standalone을 **IL2CPP**(`link.xml` 포함)로 전환합니다.

#### [G4-07] `P1` — 셰이더/PSO 사전 웜업 부재 및 런타임 `Shader.Find`·`_EMISSION` 배리언트 스트리핑 리스크
- **현황 및 검증 근거**: `GraphicsSettings.asset`의 `m_PreloadedShaders: []`, `m_GraphicsStateCollection: {fileID: 0}`, `m_StripUnusedVariants: 1` 상태에서 `FloorScenarioController`, `LobbyPowerAndPuzzleController`, `ClueDocumentBinder`가 런타임 `Shader.Find("Universal Render Pipeline/Lit")` 및 `_EMISSION`을 동적 호출합니다.
- **분류 사유 (P1)**: IL2CPP/릴리즈 빌드에서 미참조 `_EMISSION` 배리언트 스트리핑(핑크/무발광) 또는 최초 조우 시 PSO 컴파일 히치를 유발합니다.
- **권장 조치**: 런타임 `Shader.Find`를 직렬화 머티리얼 참조로 교체하고, PlayMode 트레이스 기반 `ShaderVariantCollection`/`GraphicsStateCollection`을 사전 웜업합니다.

#### [G4-08] `P1` *(신규)* — `ScotomaSaveSystem` 스키마 마이그레이션·`productName` 변경 시 세이브 경로 이전 전략
- **현황 및 검증 근거**:
  - `616bec4`에서 `Application.persistentDataPath` 기반 JSON 체크포인트·글로벌 단서 아카이브 저장이 구현되었으나, 현재 `ProjectSettings.asset`이 `DefaultCompany/Scotoma_Project` 상태여서 `G6-03` 브랜딩 변경 시 저장 폴더 경로와 `PlayerPrefs` 레지스트리 키가 바뀝니다.
  - 또한 향후 2F(`Floor2_ResearchLab`)·옥상(`Rooftop_Helipad`) 추가 및 멀티 슬롯 확장 시 이전 버전 JSON(`SchemaVersion`)을 안전하게 마이그레이션하는 업그레이더가 아직 없습니다.
- **분류 사유 (P1)**: 데모→정식 출시 또는 패치 후 `productName`·스키마 변경으로 기존 유저의 세이브와 수집 아카이브가 소실되면 심각한 신뢰도 타격이 발생합니다.
- **권장 조치**: `G6-03` 브랜딩 확정 전 세이브 경로를 최종 고정(또는 구경로 자동 마이그레이션)하고, `ScotomaSaveSystem`에 버전별 스키마 마이그레이션 루틴 및 손상 복구 테스트를 추가합니다.

#### [G4-06] `P2` — Addressables 비동기 스트리밍·텍스처/메모리 예산 최적화 및 `TagManager` 정리
- **현황 및 검증 근거**: `com.unity.addressables` 미설치, `TagManager.asset` 기본 태그/레이어 상태이며 신규 수직 코어 메시 추가 이후 층별 VRAM 프로파일링이 미수행 상태입니다.
- **분류 사유 (P2)**: 콘텐츠 확장 시 로딩 스파이크·VRAM 사용량을 관리하기 위한 최적화 단계입니다.
- **권장 조치**: 층별 VRAM 예산 프로파일링, `TagManager` 물리/레이어 마스크 분리, 필요 시 Addressables 도입.

---

### 영역 5. QA·안정성·자동화 테스트·빌드/CI 파이프라인 *(렌즈: 성능 & 품질/운영 엔지니어)*

#### [G5-01] `P0` — `.gitignore` 외부 에셋 6종 제외로 클린 클론·CI 빌드 재현 불가
- **현황 및 검증 근거**: `.gitignore:130–158`이 `FreeStreetLitterSampler`, `FreeSurfaceDecals5Pack`, `RetroStyleGames/StaffGate`, `FactoryProps/ElectricalShield`, `CGTrader/MedicalTrolley`, `Assets/RetroStyleGames` 원본을 제외해 클린 클론만으로 정상 빌드가 불가능합니다.
- **분류 사유 (P0)**: CI/CD 자동 빌드·팀 온보딩·핫픽스 검증이 원천 차단됩니다.
- **권장 조치**: 비공개 저장소/Git LFS 또는 사내 아티팩트 스토리지 기반 자동 복원 부트스트랩을 구축해 단일 커맨드 빌드 재현성을 확보합니다.

#### [G5-02] `P0` *(갱신)* — `com.unity.test-framework` 미등록 및 EditMode/PlayMode 자동화 테스트 0개
- **현황 및 검증 근거**: `Packages/manifest.json`에 `com.unity.test-framework`가 명시 등록되어 있지 않고 `Tests/` 디렉터리 및 테스트 `.asmdef`가 **0개**입니다.
- **분류 사유 (P0)**: Input System 전환(`G4-02`), 2F/옥상 추가(`G1-01`), IL2CPP 전환(`G4-05`) 시 핵심 시선·길찾기·세이브·퍼즐·UI 회귀를 자동 감지할 안전망이 없습니다.
- **권장 조치**: `com.unity.test-framework`를 명시 등록하고, EditMode 단위 테스트(`GazeDetector` 각도 경계, `RuntimeFloorNavGrid` 경로 탐색, `ScotomaSaveSystem` 체크섬/복구, `BreakerPuzzleUI` 60kW 밸런싱) 및 PlayMode 스모크 테스트(`Main` 타이틀 버튼 겹침 0건, 1F~4F 부트스트랩·층 전환·`GameOver` 리스폰)를 구축합니다.

#### [G5-03] `P1` — 크래시 리포팅 비활성·원격 예외 로깅 부재 및 디버그 코드 분리 미비
- **현황 및 검증 근거**: `ProjectSettings.asset:330` `enableCrashReportAPI: 0`, 크래시 수집 SDK 부재, `FloorTransitionManager.SyncCurrentFloorFromDirectSceneLaunch` 등 에디터 편의 로직이 Release 가드 없이 혼재합니다.
- **분류 사유 (P1)**: 출시 후 유저 PC 크래시 추적·핫픽스가 불가능합니다.
- **권장 조치**: 크래시/진단 로그 수집 체계(옵트인)를 연동하고 디버그 전용 진입 경로를 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`로 엄격 분리합니다.

#### [G5-04] `P1` *(축소)* — 미출시 데모 씬·블록아웃·대용량 외부 팩 격리 및 정리
- **현황 및 검증 근거**: 학사 양식 문서(`Docs/03_중간보고서_양식.docx`), 중복 압축(`KitchenSink.zip`), 빈 레거시 최상위 폴더 4종(`Assets/Materials|Prefabs|Scenes|Scripts`), 로컬 임시 아카이브(`Temp/` ~239 MB) 및 `cmd.log`는 정리 완료되었습니다. 미출시 씬(`Map_Work.unity`, 서드파티 데모 씬 5종)과 대용량 외부 팩(`Assets/Dnk_Dev/`, `Assets/RetroStyleGames/`) 격리는 씬·에셋 승인 후 진행 대상입니다. *(참고: `Map_Blockout_A.unity`는 `G1-01` 2F 승격 후 정리 대상)*
- **분류 사유 (P1)**: 셰이더 컴파일 시간 증가, 참조 누수 및 라이선스 범위 혼선을 방지해야 합니다.
- **권장 조치**: 씬·에셋 정리 승인 시 실사용 에셋만 남기고 미사용 데모 씬·외부 스크립트를 정리/격리합니다.

#### [G5-05] `P2` — CI/CD 자동 빌드·테스트·SteamPipe 업로드 파이프라인 구축
- **현황 및 검증 근거**: `.github/workflows/` 및 headless Unity CLI 빌드·SteamPipe 업로드 자동화가 부재합니다.
- **분류 사유 (P2)**: 반복 배포 품질과 릴리즈 자동화를 위한 운영 성숙도 과제입니다.
- **권장 조치**: `BuildScript.cs` + 자동 테스트 → Windows x64 IL2CPP 빌드 → 아티팩트/SteamPipe 파이프라인 구축.

---

### 영역 6. 플랫폼(Steam)·법무/라이선스·스토어 출시 준비 *(렌즈: 보안·컴플라이언스·상용화 전략가)*

#### [G6-01] `P0` *(축소)* — `Dnk_Dev/HospitalHorrorPack` 상업 라이선스 증빙 확보 또는 에셋 교체
- **현황 및 검증 근거**:
  - `Assets/ThirdParty/AmbientCG/`(`Metal032`, `PaintedPlaster017` CC0 1.0)는 `Docs/AssetCredits.md` 및 `THIRD_PARTY_NOTICES.txt` 반영 완료(`7a2319d`)되었습니다.
  - 그러나 `Floor4_PatientWard.unity`에서 직접 사용 중인 `Assets/Dnk_Dev/HospitalHorrorPack/`(`P_BedBedding.prefab` 14개, `P_Med_box_01.prefab` 1개)는 폴더 내 라이선스 파일이 없고, `Docs/AssetCredits.md:125–134`의 **상업 배포 라이선스 증빙 체크리스트 3개 항목이 모두 미완료** 상태입니다.
- **분류 사유 (P0)**: 상용 빌드에 포함되는 외부 에셋의 정식 상업 이용 권리·구매 증빙이 미확보된 상태에서는 저작권 침해 및 스토어 테이크다운 리스크가 존재합니다.
- **권장 조치**: `Dnk_Dev/HospitalHorrorPack`의 원본 Unity Asset Store URL·Standard EULA 상업 배포 가능 여부·개발사 계정 구매 영수증을 확보해 `Docs/AssetCredits.md`에 기입하고, 증빙 불가 시 CC0/자체 제작 병상·구급함 에셋으로 교체합니다.

#### [G6-03] `P0` — `ProjectSettings.asset` 출시 기본 메타데이터/브랜딩 미설정
- **현황 및 검증 근거**: `ProjectSettings.asset`에 `companyName: DefaultCompany`, `productName: Scotoma_Project`, `m_ShowUnitySplashScreen: 1`, `m_BuildTargetIcons: []`, `buildNumber.Standalone: 0`이 그대로 남아 있습니다.
- **분류 사유 (P0)**: 기본 실행파일명·아이콘·`DefaultCompany` 세이브 경로로는 Steam 빌드 검수 및 상용 제품 신뢰성을 충족할 수 없습니다.
- **권장 조치**: 공식 개발사명, 정식 게임명(`G4-08` 세이브 경로와 함께 확정), 멀티 사이즈 앱 아이콘, 스플래시 및 버전/빌드 번호 체계를 설정합니다.

#### [G6-04] `P1` — Steamworks SDK 미연동 (Steam Cloud, 도전과제, 오버레이, 리치 프레즌스)
- **현황 및 검증 근거**: `Steamworks.NET` 또는 `Facepunch.Steamworks` 연동이 부재합니다.
- **분류 사유 (P1)**: Steam Cloud 세이브, 도전과제, Steam Overlay 자동 일시정지는 Steam 패키지 구매자의 핵심 기대 요소입니다.
- **권장 조치**: Steamworks SDK를 통합해 AppID 초기화, Cloud 세이브(`ScotomaSaveSystem` 연동), 도전과제, 오버레이 일시정지 콜백을 구현합니다.

#### [G6-05] `P1` — 활성 텔레메트리(`submitAnalytics: 1`)·Steam AI 고지/`NoAI` 심사·미사용 AI 패키지 및 EULA/개인정보방침
- **현황 및 검증 근거**: `ProjectSettings.asset:98` `submitAnalytics: 1`, `EditorPipelineConfig.json:7` `"m_EvalTelemetryEnabled": true`, `GasStation` AI 보조 워크플로 고지 vs `LaboratoryCabinet`/`MedicalTrolley` `NoAI` 제한, 미사용 `com.unity.ai.inference`·`SENTIS_ANALYTICS_ENABLED` 심볼, 루트 `EULA`/`PRIVACY_POLICY.md` 부재 상태입니다.
- **분류 사유 (P1)**: 활성 텔레메트리 개인정보 컴플라이언스 및 Steam AI Disclosure 정확한 기재·`NoAI` 준수는 스토어 심사 필수 요건입니다.
- **권장 조치**: 텔레메트리 비활성/동의 감사, `PRIVACY_POLICY.md`·`EULA` 작성, Steam AI 고지 확정 및 `NoAI` 에셋 분리, 미사용 `com.unity.ai.inference`/`SENTIS_ANALYTICS_ENABLED` 제거.

#### [G6-06] `P2` — Steam Deck 검증(1280×800), 연령등급(GRAC), 루트 문서(`AGENTS.md`/`README.md`) 현행화
- **현황 및 검증 근거**: GRAC/IARC 등급 분류 및 Steam Deck 1280×800 검증이 미수행이며, 루트 `README.md`/`CHANGELOG.md` 부재 및 `AGENTS.md` 구버전 드리프트가 남아 있습니다.
- **분류 사유 (P2)**: 정식 런칭 준비 및 팀 운영 문서 현행화를 위한 마무리 과제입니다.
- **권장 조치**: 스토어 자산·등급 심의·Steam Deck 검증 진행 및 `AGENTS.md`·`README.md`·`CHANGELOG.md` 현행화.

---

## 6. 잔여 권장 상용화 로드맵 (Phase 1 → Phase 2 → Phase 3)

| 단계 | 목표 마일스톤 | 핵심 잔여·신규 실행 과제 (대상 ID) | 완료 게이트 (Exit Criteria) |
| :--- | :--- | :--- | :--- |
| **Phase 1: 잔여 P0 차단 해소 (12건)** | **6개 씬 완결·지하실 겹침 해소·상용 에셋/오디오·입력/폰트·빌드 재현성 확보** | ① `Map_Blockout_A` 기반 `Floor2_ResearchLab` 완성·`Rooftop_Helipad` 제작 및 지하실 주분전함 겹침 해소(`G1-01`, `G1-10`)<br>② `MedicalTrolley` 6개 인스턴스 복구, 괴물 3D 스킨드 모델/애니메이터, 48kHz 오디오/AudioMixer 구축(`G2-01`~`G2-03`)<br>③ `Main.unity` 서브셋 폰트 교체, `QualitySettings` URP Asset 전 등급 매핑·창 크기/다중 모니터 지원(`G3-01`, `G3-02`)<br>④ New Input System(`.inputactions`) 12개 스크립트 마이그레이션·리바인딩·게임패드 지원(`G4-02`)<br>⑤ 클린 클론 에셋 복원/LFS(`G5-01`), `com.unity.test-framework` + EditMode/PlayMode 자동화 테스트(`G5-02`), `Dnk_Dev` 라이선스 증빙/교체(`G6-01`), `ProjectSettings` 정식 브랜딩(`G6-03`) | 6개 스토리 씬 무결성 통과, 클린 클론 0 에러 빌드, EditMode/PlayMode 회귀 테스트 통과, 법무·메타데이터 P0 **0건** 달성 |
| **Phase 2: 상용 품질 & 플랫폼 고도화 (P1 21건)** | **Steam 글로벌 패키지 수준 UX·시청각·안정성 확보** | ① 1~4F 수직 코어·지하 계단 붕괴 E2E 동선·NavGrid/Occlusion 검증(`G1-09`), 지하실 잠금 문·정문 출입 패드 씬 영구 배치(`G1-11`, `G2-10`), 4개 씬 직렬화 `MapWalkthroughControls`·레거시 제거(`G1-07`), 초반 3분 온보딩(`G1-06`)<br>② 방향성 스테레오 괴물 오디오(`G2-04`), 정식 프리팹·SSAO/Decal·4F 프로브·발소리 재질화(`G2-05`~`G2-07`)<br>③ `com.unity.localization` 영문 현지화(`G3-04`), 종료·`새 게임` 덮어쓰기 확인 모달(`G3-05`), 접근성 토글(`G3-06`), `MainNavigation` `VerticalLayoutGroup` 전환 및 다중 해상도/패드 검수(`G3-08`)<br>④ 씬 마커 레지스트리 전환(`G4-04`), `.asmdef` + IL2CPP(`G4-05`), 셰이더/PSO 웜업(`G4-07`), 세이브 마이그레이션(`G4-08`), 크래시 리포팅·데모/외부팩 정리(`G5-03`, `G5-04`), Steamworks SDK·텔레메트리/AI 고지·법무 문서(`G6-04`, `G6-05`) | 외부 Playtest(비한국어 OS 포함) 완주율·프레임 목표 달성, IL2CPP 빌드 크래시·PSO 히치 0건, Steam 체크리스트·개인정보 컴플라이언스 통과 |
| **Phase 3: 출시 확장 & 운영 자동화 (P2 6건)** | **경쟁력 극대화 및 런칭 오퍼레이션 완비** | ① 1인칭 뷰모델/컷신 및 난이도/멀티 엔딩 리플레이 모드(`G1-08`, `G2-08`)<br>② CI/CD 자동 빌드·테스트·SteamPipe 배포(`.github/workflows`)(`G5-05`), Addressables/VRAM 최적화(`G4-06`)<br>③ Steam Deck 1280×800 검증, GRAC 심의, JP/ZH 확장 및 `AGENTS.md`/`README.md` 현행화(`G3-07`, `G6-06`) | Steam Next Fest 데모/정식 런칭, CI 원클릭 릴리즈 체계 가동 |
