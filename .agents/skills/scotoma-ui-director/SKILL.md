---
name: scotoma-ui-director
description: 스코토마: 사각지대(SCOTOMA: Blind Angle)의 Unity UGUI/TextMeshPro UI에서 전형적인 AI 슬롭(청록 슬레이트 박스, L자 SF 코너 브래킷, 중첩 카드, 평면적 버튼)을 완전히 제거하고, 안과 시야검사(Perimetry)·임상 기록물·암실 절제미에 기반한 심리 공포 UI로 설계·리디자인·감사할 때 사용합니다.
---

# 스코토마 UI 아트 디렉터 (Scotoma UI Director)

**스코토마: 사각지대(`SCOTOMA: Blind Angle`)**의 모든 UI(`Main` 타이틀, 인게임 `No-HUD`, 일시정지/옵션, 인벤토리, 임상 문서 리더, B1 분전함 퍼즐, 사망/엔딩 화면)를 **AI 생성 프로토타입·웹 대시보드 인상(AI Slop)**에서 벗어나, 실제 상용 1인칭 심리 공포 게임(Resident Evil 7/8, Silent Hill 2 Remake, Signalis, Alan Wake 2 수준)의 밀도 높은 시각 언어로 재구축하기 위한 프로젝트 전용 디렉션 스킬입니다.

> 함께 활용하면 좋은 설치 스킬:
> - `impeccable` (AI 슬롭 패턴 감사·비평·마감)
> - `game-ui-ux` (게임 HUD·메뉴 스택·게임패드 포커스 UX)
> - Unity 공식 플러그인 `ui-ugui` (Unity 6 UGUI/Canvas/TMP 구현 베스트 프랙티스)

---

## 1. 사용 시점

- `Assets/_Project/Scripts/UI/` 산하 UI 스크립트(`ScotomaUiTheme`, `TitleMenuController`, `HUDController`, `PauseAndOptionsUI`, `DocumentReaderUI`, `InventoryUI`, `BreakerPuzzleUI`)의 시각 디자인을 개편하거나 신규 UI를 제작할 때
- 현재 UI가 "AI 슬롭 같다", "웹/SF 템플릿 같다", "공포 분위기와 따로 논다"는 피드백을 해결할 때
- `ScotomaUiTheme`의 팔레트·텍스처·스프라이트·TMP 스타일·전환 연출을 일관된 아트 디렉션으로 통합할 때

---

## 2. 안티-AI 슬롭 금지 목록 (Hard Bans)

아래 패턴은 기존 코드베이스에서도 발견된 전형적인 AI 슬롭 신호이므로 **신규·리디자인 UI에서 전면 금지**합니다.

1. **다크 슬레이트 + 네온 청록/민트 조합 금지**
   - 금지 예: `new Color(0.16f, 0.38f, 0.38f)` 탭 강조, `new Color(0.58f, 0.94f, 0.88f)` 민트색 아이템 제목, 차가운 청록색 테두리.
   - 이유: 전형적인 AI SF/사이버펑크 대시보드 색감으로 폐쇄 임상 병동의 건조한 심리 공포 몰입을 즉시 깨뜨립니다.
2. **절차적 픽셀 루프 장식 클리셰 금지**
   - 금지 예: 모든 패널에 반복되는 4모서리 밝은 L자 코너 브래킷, 4코너 원형 리벳, 기계적인 3~4px 균일 스캔라인, 좌측 4px 직사각형 강조 스트립 버튼.
3. **중첩 박스(Box-in-Box) 대시보드 레이아웃 금지**
   - 금지 예: 화면 중앙에 둥둥 떠 있는 대칭형 반투명 박스 안에 또 다른 사각 카드와 테두리 버튼을 쌓는 구조.
4. **웹/SaaS 컴포넌트 습관 금지**
   - 금지 예: 둥근 알약(Pill) 배지, 과도한 발광(Glow)·드롭 섀도우, 의미 없는 장식용 `//` 슬래시나 영문 대문자 스탬프 남발, 순백(`#FFFFFF`) 텍스트.
5. **무감각한 상태 전환 금지**
   - 금지 예: `SetActive(true/false)`로 툭 튀어나오는 모달, 기본 `ColorBlock` 색상 반전만 있는 버튼.

---

## 3. 스코토마 고유 시각 정체성: "임상 암실 & 시야검사 아카이브"

스코토마의 핵심 모티프는 **안과 시야검사(Visual Field Perimetry / 중앙 맹점 Scotoma)**, **폐쇄 연구소의 노후 임상 기록물**, **암순응(Scotopic Vision) 절제미**입니다.

### 3.1. 제한된 색채 팔레트 (Scotopic Clinical Palette)

차가운 남청색을 배제하고 **건조한 암흑 + 오래된 백골지 + 산화된 황동/호박색 + 마른 혈흔 적색**으로 색역을 강하게 절제합니다.

| 역할 | 헥스 / 선형 감각 | RGB (0~1) | 사용처 및 제약 |
| :--- | :--- | :--- | :--- |
| **Void Umber-Black** | `#070807` | `(0.027, 0.031, 0.027)` | 풀스크린 암전·비네트·무테 스크림 (청색기 제거) |
| **Darkroom Charcoal** | `#111210` | `(0.067, 0.071, 0.063)` | 최소한의 시트·도구 표면 (불투명도 88~94%) |
| **Bone Ivory (주 텍스트)** | `#DDD8CC` | `(0.867, 0.847, 0.800)` | 제목·활성 항목·자막 (순백 `#FFFFFF` 사용 금지) |
| **Ash Ink (보조 텍스트)** | `#7F7B72` | `(0.498, 0.482, 0.447)` | 비활성 항목·메타데이터·힌트 |
| **Hairline Rule** | `#DDD8CC` @ 14% | `(0.867, 0.847, 0.800, 0.14)` | 1px 헤어라인 구분선·눈금자 (두꺼운 박스 테두리 대체) |
| **Pale Tungsten (포커스)** | `#CBB994` | `(0.796, 0.725, 0.580)` | 선택/호버 텍스트, 1px 좌측 포커스 바, 미세 언더라인 |
| **Clinical Ochre (경고/전력)** | `#B8833B` | `(0.722, 0.514, 0.231)` | 잠금 상태, 분전함 경고, 필수 회로 표식 |
| **Dried Crimson (유일 감정 악센트)** | `#9B2420` | `(0.608, 0.141, 0.125)` | 사망·위험·기밀 도장·맹점 경고선·기록 램프 (**면 채우기 남용 금지**) |
| **Aged Paper (임상 서류)** | `#C8BFA8` | `(0.784, 0.749, 0.659)` | `DocumentReaderUI` 전용 종이 바탕 + 먹색(`#1C1B18`) 본문 |

### 3.2. 화면 성격별 3대 물성 언어 (Material Separation)

모든 UI를 하나의 "단말기 패널"로 뭉뚱그리지 않고, **화면의 서사적 역할에 따라 3가지 물성을 엄격히 분리**합니다.

1. **Darkroom Frameless (암실 무테 에디토리얼)**
   - **적용 대상**: `TitleMenuController`, `PauseAndOptionsUI`(일시정지 메인·설정·아카이브 목록·크레딧·사망·엔딩), `InventoryUI`
   - **원칙**:
     - 중앙에 갇힌 박스 패널을 없애고, **화면 좌측(예: 좌측 10~38% 영역) 비대칭 정렬**과 넉넉한 여백(Negative Space)을 사용합니다.
     - 배경은 3D 씬 위에 부드러운 좌→우 방향 암실 그라데이션 스크림만 얹어 공간감을 유지합니다.
     - 버튼은 사각 테두리를 제거한 **무테 텍스트 리스트**로 구성하고, 호버/포커스 시에만 얇은 좌측 헤어라인 마커(`2px`) + 4~8px 수평 미세 슬라이드 + `Bone Ivory` → `Pale Tungsten` 톤 전환으로 반응합니다.
     - 설정(`Options`)·인벤토리(`InventoryUI`)처럼 정보 밀도가 있는 화면도 굵은 카드 테두리 대신 **1px 수평 헤어라인 구분선, 2컬럼 그리드(좌: 카테고리/목록, 우: 상세 프리뷰/조작), 시야검사 눈금자(°) 디테일**로 정돈합니다.
2. **Physical Clinical Dossier (물리 임상 기록지)**
   - **적용 대상**: `DocumentReaderUI`, 단서 문서 상세, 진엔딩 기밀 기록서
   - **원칙**:
     - 넓은 여백(종이 가장자리 최소 48~64px 패딩), 세리프 본문(`ScotomaDoc_Serif`), 인주 도장(`Dried Crimson`), 미세한 접힘·얼룩·편철 구멍 디테일로 실제 서류를 손에 든 촉감을 구현합니다.
     - 시야검사 도식(Scotoma Diagram)은 안과 시야 측정지(동심원 각도 눈금, 중앙 맹점 음영, 측면 시야 호)처럼 정밀한 임상 도표 스타일을 유지합니다.
3. **Tactile Hardware Overlay (촉각적 산업 설비)**
   - **적용 대상**: `BreakerPuzzleUI` (B1 비상 주분전반)
   - **원칙**:
     - "5개 웹 카드"처럼 보이지 않도록, 실제 낡은 철제 배전함 내부의 **음각 명판·물리 차단기 레버·아날로그/바늘식 또는 눈금식 kW 계기판·유리 커버 파일럿 램프** 구조로 설계합니다.
     - 과부하(60 kW 초과) 시 화면 배너 문구보다 **계기판 레드존 진입, 램프 점멸, 미세 진동(`reduceMotion` 존중), 차단기 트립 사운드**가 먼저 체감되도록 합니다.

### 3.3. 인게임 No-HUD 절제 원칙 (`HUDController`)

- 상시 체력/스태미나/피로도 게이지, 미니맵, 상단 퀘스트 트래커를 **절대 추가하지 않습니다**.
- 중앙 조준점(`Reticle`)은 안과 시야 중심점(Fixation Point)처럼 극도로 작고 절제된 형태를 유지하며, 상호작용 가능 시에만 얇은 동심원/헤어라인 링이 조용히 열립니다.
- 독백 자막(`Monologue`)과 환경음 자막(`Closed Captions`)은 박스 테두리 없이 하단 부드러운 암부 스크림 위에 정갈한 1~2줄로 띄웁니다.
- 초반 온보딩 힌트(`Onboarding`)도 카드 박스가 아닌 얇은 수평선과 1줄 키캡 표시로 3초 내 조용히 사라지게 합니다.

---

## 4. 타이포그래피 & Unity 구현 규약

1. **TextMeshPro(`TextMeshProUGUI`) 우선 전환**:
   - 기존 레거시 `UnityEngine.UI.Text` 대신 `ScotomaUiTheme.GetTmpTerminalFont()` (`Resources/Fonts/ScotomaUI_Sans_SDF` + `ScotomaUI_CJK_SDF` 폴백 체인)를 우선 사용합니다.
   - 문서·서사 제목은 `ScotomaDoc_Serif` 계열과 산세리프를 명확히 페어링해 임상 기록물의 격조를 만듭니다.
2. **명확한 위계와 자간(Tracking)**:
   - 대제목/섹션 헤더: 넓은 자간(`characterSpacing +6 ~ +14`), 얇거나 절제된 굵기, 1px 헤어라인 하단 규칙선.
   - 본문/설명: `15~18pt`, 넉넉한 행간(`lineSpacing 1.35~1.5`), 한 줄 최대 38~46자(한국어 기준) 유지.
   - 숫자/수치(kW, 음량, FOV, 타이머): 고정폭 느낌의 정렬(`Tab`/우측 정렬)로 흔들림 방지.
3. **고품질 에셋 vs 절차적 텍스처 기준**:
   - `ScotomaUiTheme`의 C# 픽셀 루프(`ValueNoise` + 하드코딩 도형)는 단순 헤어라인/부드러운 스크림/미세 노이즈에만 제한합니다.
   - 복잡한 프레임·서류 질감·배전함 판넬·시야검사 눈금 링이 필요할 때는 **사전 제작된 고해상도 PNG 스프라이트(9-slice)** 또는 **UI 전용 경량 머티리얼(`ScotomaShaderRegistry` 등록)**을 사용합니다.
4. **스코토마 아키텍처 불변 규칙 준수**:
   - 입력은 `ScotomaInput` 단일 진입점만 사용 (`UnityEngine.Input` 직접 호출 금지).
   - 모달·클릭 가드(`EventSystem.current.IsPointerOverGameObject()`, `PauseAndOptionsUI.IsOpen`, `DocumentReaderUI.IsReading`, `InventoryUI.IsOpen`, `BreakerPuzzleUI.IsOpen`, `*LastClosedFrame`)를 깨뜨리지 않습니다.
   - `Update()` 루프 0-GC 유지 (`new`, 문자열 `+`, LINQ 금지), 런타임 `Shader.Find(...)` 금지.
   - 승인 없이 `.unity` 씬이나 `.prefab`을 직접 변경하지 않습니다.
   - 4개 언어(`KO/EN/JA/ZH`, `ScotomaLocalization`), KB+M + Gamepad `Navigation`, 접근성 옵션(`reduceMotion`, `colorblind`, `closedCaptions`)을 반드시 유지합니다.

---

## 5. UI 리디자인 5단계 실행 워크플로

UI 교체 요청을 받으면 코드를 바로 덮어쓰지 않고 아래 순서를 따릅니다.

1. **감사(Audit)**: 대상 화면의 현재 코드와 스크린샷/레이아웃을 확인하고, §2 안티-AI 슬롭 위반 항목과 정보 위계 문제를 구체적으로 목록화합니다.
2. **시각 시안 합의(Direction Lock)**: 해당 화면이 3대 물성(`Darkroom Frameless` / `Clinical Dossier` / `Tactile Hardware`) 중 어디에 속하는지 명시하고, ASCII 와이어프레임 또는 핵심 변경점(배치·색상·타이포·모션)을 짧게 확정합니다.
3. **테마 토큰 정비(`ScotomaUiTheme`)**: 개별 스크립트에 흩어진 하드코딩 `new Color(...)`를 먼저 `ScotomaUiTheme` 시맨틱 토큰과 공용 스타일 헬퍼(무테 버튼, 헤어라인 구분선, 스크림, TMP 스타일)로 통합합니다.
4. **화면별 점진 교체(Small-Step Refactor)**: 한 번에 1개 UI 모듈씩 교체합니다. (권장 순서: `ScotomaUiTheme` → `TitleMenuController` → `PauseAndOptionsUI` → `InventoryUI` → `DocumentReaderUI` → `BreakerPuzzleUI` → `HUDController` 마감)
5. **다각도 검증(Verify)**:
   - Unity 컴파일 오류 0건 및 콘솔 경고 점검
   - 16:9 / 21:9 해상도 및 4개 언어(`KO/EN/JA/ZH`) 텍스트 클리핑·줄바꿈 확인
   - 마우스 호버/클릭 + 키보드/게임패드 포커스 이동 + `ESC`/`Q` 토글 시 커서 및 `Time.timeScale` 복구 확인
   - `reduceMotion` 활성화 시 모션/진동 억제 확인
