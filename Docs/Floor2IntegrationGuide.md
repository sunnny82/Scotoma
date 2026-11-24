# 2층 연구원 업무실 (`Floor2_ResearchLab`) 플러그앤플레이 연동 가이드

2층 맵이 제작 완료되면 **C# 코드를 한 줄도 수정하지 않고** 아래 3단계만으로 `Main(타이틀) → 1F 로비/B1 → 2F 연구실 → 3F 임상 실험실 → 4F 병동 → 옥상 탈출` 전체 흐름에 즉시 편입됩니다.

---

## 현재 동작 방식 (2층 미제작 vs 제작 완료 자동 전환)

| 상태 | `1F` 승강기 출발 시 동작 |
| :--- | :--- |
| **현재 (`Floor2_ResearchLab.unity` 없음)** | `FloorTransitionManager`가 2층 씬 부재를 자동 감지해 `1F → 3F`로 브리지 전환 (기존 플레이 흐름 유지) |
| **2층 씬 추가 완료 후** | `FloorTransitionManager`가 `Floor2_ResearchLab.unity`를 자동 감지해 `1F → 2F → 3F` 정식 스토리 흐름으로 즉시 전환 |

---

## 2층 씬 연결 3단계 절차

### 1단계: 씬 파일 경로 맞추기
완성된 2층 씬을 아래 경로·파일명으로 저장합니다:
```text
Unity/Scotoma_Project/Assets/_Project/Scenes/Floor2_ResearchLab.unity
```
- 씬 안에 플레이어(`PlayerController` + `CharacterController` + 자식 `Camera`/`AudioListener`)가 1개 배치되어 있어야 합니다.
- `MapWalkthroughControls`, `PlayerInteractor`, `GazeDetector`, `HUDController`, `EventSystem`은 없어도 런타임에 자동 부착됩니다.

### 2단계: 게임플레이 마커 배치 (원클릭 생성)
`Floor2_ResearchLab.unity`를 연 상태에서 Unity 상단 메뉴를 실행합니다:
```text
Scotoma → Scenes → Create Floor2 Gameplay Marker Stubs
```
생성된 `Floor2_Gameplay_Markers` 아래 7개 빈 오브젝트를 Scene 뷰에서 해당 위치로 드래그한 뒤 씬을 저장합니다:

| 마커 이름 | 역할 | 비고 / 호환 별칭 |
| :--- | :--- | :--- |
| `Elevator_Arrival_From_1F` | 1F 승강기 타고 도착 시 플레이어 스폰 위치·방향 | 미배치 시 씬의 플레이어 초기 위치 유지 (`Player_Arrival_Position` 호환) |
| `Stair_Arrival_From_1F` | 2차 정전 이후 비상계단 도착 위치 | `Emergency_Stair_Connection_NotImplemented` 호환 |
| `Elevator_2F_Code` | 2F → 3F 승강기 문/버튼 조준(`E`) 좌표 + LED 부착점 | 씬에 1F 방식 `NextAreaElevator`를 직접 배치해도 자동 연동됨 (`Closed_Lift_Door` 호환) |
| `Stair_2F_Code` | 2F 비상계단 방화문 조준(`E`) 좌표 + LED 부착점 | 2차 정전 전에는 적색 잠금, 해제 시 녹색 전환 (`Stair_Fire_Door` 호환) |
| `Floor3_Keycard_Position` | **3층행 보안 키카드** 스폰 위치 (책상/선반 위) | 수동 `Keycard(Role=Floor2_ToElevator3F)` 배치 시 중복 생성 안 함 |
| `Clue_2F_Vision_Report` | **단서 1**: 괴물 시각 편향(Scotoma) 관찰 보고서 (**시야각 도식 포함**) | `Hall_Duty_Log` / `Research_Desk_Log` / `Office_Binder` 호환 |
| `Clue_2F_Necrosis_Protocol` | **단서 2**: 변이 세포 괴사제(NC-7) 대응 지침 | `Observation_Logbook` / `Analysis_Report` / `Lab_Clipboard` 호환 |

### 3단계: Build Settings 동기화 및 검증
Unity 상단 메뉴에서 아래 항목을 차례로 실행합니다:
1. **`Scotoma → Scenes → Sync Build Settings (Main -> 1F -> 2F -> 3F -> 4F -> RF)`**
   - `EditorBuildSettings.asset`에 스토리 순서대로 2층 씬을 자동 등록합니다. (Unity 6 `BuildProfile`에서 `Override Global Scene List`가 켜져 있으면 활성 프로필의 커스텀 씬 목록도 함께 동기화합니다.)
2. **`Scotoma → Scenes → Validate Floor2 Integration`**
   - 콘솔에 `[PASS]` / `[WARN]` / `[FAIL]` 체크리스트가 출력됩니다.
3. **`Scotoma → Scenes → Validate Build Settings (Pre-Build Check)`** *(선택 — 빌드 시에도 자동 실행)*
   - 빌드 직전 자동 가드(`BuildSceneValidationGuard`, `IPreprocessBuildWithReport`)를 미리 실행해 글로벌 `EditorBuildSettings` 또는 활성 Unity 6 `BuildProfile`의 커스텀 씬 오버라이드 목록을 대상으로 누락·비활성·깨진 씬 여부를 점검합니다.
   - 2층 씬 파일이 프로젝트에 존재하는데 Build Settings(또는 활성 `BuildProfile`) 등록을 깜빡한 채 플레이어 빌드를 시도하면, 빌드가 자동으로 차단(`BuildFailedException`)되어 `.exe` 빌드에서 2층이 건너뛰어지는 실수를 원천 방지합니다.

---

## 2층 자동 적용 게임플레이 사양 (`FloorScenarioController` & `ClueDocumentBinder`)

- **신체 변이 단계**: `Stage0_Normal` (걷기·달리기·점프·웅크리기 모두 정상 작동 — 3층 점프 불가 변이 직전 정상 상태 체감).
- **괴물 배치**: 없음 (기획서 기준 괴물 첫 조우는 3층 승강기 개방 시점). 대신 2층 단서 2종을 통해 플레이어가 괴물과 만나기 전 **정면 사각지대(±20°) 법칙과 NC-7 주사기 기믹**을 자연스럽게 학습합니다.
- **진행 루프**: `1F 승강기` → `2F 진입 독백` → 단서 2종 열람(일시정지 아카이브 자동 기록) → `3F행 보안 키카드` 획득(승강기 LED 적색→녹색 전환) → `2F 승강기 [E]` → `Floor3_ExperimentLab` 자동 전환.
- **일시정지/옵션 UI**: `PauseAndOptionsUI`가 `Floor2_ResearchLab`을 `"2F 연구원 업무실"`로 자동 표기하며, `ESC` 일시정지·현재 층 체크포인트 재시작·수집 단서 아카이브 모두 동일하게 동작합니다.
