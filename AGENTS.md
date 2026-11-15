# Unity 프로젝트 개발 규칙 (Scotoma)

## 1. 기본 불변 규칙 (Core Golden Rules)
- 유니티 프로젝트 경로는 `./Unity/Scotoma_Project/`이다.
- 작업 전 관련 C# 파일과 유니티 에디터 상태를 먼저 확인한다.
- 한 번에 하나의 기능 단위로 작게 수정한다 (Karpathy Guidelines).
- Packages, ProjectSettings, Scene, Prefab을 승인 없이 임의로 삭제하거나 변경하지 않는다.
- 변경 후 유니티 컴파일 확인 -> 콘솔 오류 점검 -> 플레이 모드 검증 순서를 거친다.

---

## 2. 프로젝트 개요 및 기술 스택
- **프로젝트명**: 스코토마: 사각지대 (SCOTOMA: Blind Angle)
- **장르**: 3D 1인칭 시선 역학 심리 공포 게임
- **엔진 및 버전**: Unity 6000.3.5f2 (3D Core 템플릿)
- **개발 언어 및 런타임**: C# (.NET Standard 2.1 / Unity 6 C#)
- **핵심 목표**: 1인칭 시점으로 4개 구역(중앙홀 및 방 3개)을 탐색하며 괴물을 주변 시야(화면 구석)에 걸쳐둔 채 키카드 3개를 회수하여 방폭 해치로 탈출.

---

## 3. 디렉터리 아키텍처 및 역할 분리
모든 자체 제작 에셋은 서드파티 패키지와의 충돌 방지를 위해 `Assets/_Project/` 산하에 격리 관리합니다.

```
Unity/Scotoma_Project/
├── Assets/
│   └── _Project/
│       ├── Audio/          # 효과음(SFX), 앰비언스 사운드
│       ├── Materials/      # 머티리얼, 물리 머티리얼, 셰이더
│       ├── Prefabs/        # Player, Monster, Keycard, Door 등 프리팹
│       ├── Scenes/         # Main 씬 (단일 씬 구성)
│       ├── Scripts/        # C# 스크립트 모듈
│       │   ├── Core/       # GameManager, GameState, ResetRun 라이프사이클
│       │   ├── Gaze/       # 3D Vector 내적(Dot) 및 외적(Cross) 시선 판정
│       │   ├── Interaction/# IInteractable, Keycard, BlastHatch 방폭해치
│       │   ├── Monster/    # 괴물 상태별 AI(정지/돌진/기습)
│       │   ├── Player/     # 1인칭 Rigidbody 이동, 마우스 회전, 눈 깜빡임
│       │   ├── UI/         # Canvas HUD, 피로도 바, 키카드 카운터, 게임 상태 패널
│       │   └── Utils/      # ObjectPoolManager, Gizmo 시각화 유틸
│       └── Settings/       # Input System 액션 맵, 렌더링 세팅
├── Packages/               # Unity 패키지 매니페스트
└── ProjectSettings/        # 에디터 및 프로젝트 설정
```

---

## 4. 코어 메커니즘 및 수학적 불변 규칙
### 4.1. 시선 판정 알고리즘
카메라의 전방 벡터($\vec{F}$)와 카메라에서 괴물을 향하는 단위 방향 벡터($\vec{D}$)를 기반으로 매 물리 틱마다 시선을 판정합니다:
- **내적 판정 (Dot Product, $\vec{F} \cdot \vec{D} = \cos\theta$)**:
  - **정면 초점** ($0^\circ \sim 28^\circ$, $\text{Dot} > 0.88$): 괴물 순간이동 및 등 뒤 기습 (위험 상태)
  - **주변 시야 억제** ($28^\circ \sim 72^\circ$, $0.31 \le \text{Dot} \le 0.88$): 괴물 석화 정지 및 안구 피로도 누적 (생존 구역)
  - **시야 완전 이탈** ($> 72^\circ$, $\text{Dot} < 0.31$): 괴물 초고속 돌진 추격 (사망 위험)
- **외적 판정 (Cross Product, $\vec{F} \times \vec{D}$)**:
  - 외적 벡터의 $Y$성분 부호($>0$: 우측, $<0$: 좌측)로 괴물이 화면 좌/우 중 어느 쪽에 위치하는지 판별하여 시각/청각 피드백 연동.

### 4.2. 안구 피로도 및 눈 깜빡임 시스템
- 괴물을 주변 시야로 억제할 때 안구 피로도가 지속적으로 누적됩니다.
- 플레이어는 `Spacebar` 입력을 통해 눈을 깜빡여 피로도를 즉시 해소할 수 있으나, 깜빡이는 동안 시야가 암전되고 괴물의 억제가 풀립니다.

### 4.3. 단일 씬 상태 머신 및 무재로드 즉시 재시작 (`ResetRun`)
- 게임 상태는 `GameState` 열거형(`Ready`, `Playing`, `Paused`, `GameOver`, `Victory`)으로 중앙 관리합니다.
- 게임오버나 재도전 시 무거운 `SceneManager.LoadScene()`을 호출하지 않고, `ResetRun()` 메서드를 통해 플레이어 위치, 괴물 위치, 키카드 상태, 피로도 및 UI를 메모리 상에서 즉시 리셋합니다.

### 4.4. UI 조작 간섭 차단
- 인게임 상호작용 및 클릭 로직 실행 전 `EventSystem.current.IsPointerOverGameObject()`를 반드시 확인하여 UI 클릭과 인게임 입력 간의 간섭을 차단합니다.

---

## 5. C# 코딩 컨벤션 및 최적화 수칙
- **변수 및 접근 제한자**:
  - 인스펙터 노출 변수는 `[SerializeField] private`를 사용하며 `public` 필드 노출은 지양합니다.
  - 클래스 내부 상태 및 상수는 명확한 캡슐화 원칙을 지킵니다.
- **가비지 컬렉션(GC) 최소화**:
  - `Update()` / `FixedUpdate()` 루프 내 `new`, 문자열 연결(`+`), LINQ 쿼리 호출을 엄격히 금지합니다.
  - 안개/스파크 파티클 및 빈번히 재사용되는 오브젝트는 `UnityEngine.Pool.ObjectPool<T>`을 활용합니다.
- **Gizmos 디버깅 지원**:
  - 시선 3단계 각도 경계($28^\circ$, $72^\circ$) 및 상호작용 범위는 에디터 Scene 뷰에서 `OnDrawGizmosSelected()`를 통해 직관적으로 확인할 수 있도록 시각화 코드를 포함합니다.

---

## 6. Unity CLI / MCP 명령 확인

- 명령 이름을 추측하지 말고 연결된 에디터의 명령 목록·도구 스키마를 먼저 확인한다.
- 열린 씬 목록의 현재 명령은 `scene list_open`이다. `scene list`는 지원하지 않으며 호출하면 콘솔 오류가 기록된다.
- 셸에서는 `unity command scene list_open --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --caller plugin --skill unity-cli --format json`을 사용한다.
- MCP에서는 노출된 실제 도구 이름·그룹 스키마를 따른다. 개별 도구 모드의 `scene_list_open`과 그룹 모드의 호출 형식을 혼동하지 않는다.
- 연결 확인·명령 변경·오류 처리 방법은 `Docs/UnityConnection.md`를 참고한다. 연결 명령 오류를 해결하기 위해 게임 코드나 Pipeline 패키지에 임의의 별칭을 추가하지 않는다.
