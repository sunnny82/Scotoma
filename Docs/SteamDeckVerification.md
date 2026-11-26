# SCOTOMA: Blind Angle — Steam Deck (`1280×800`) 검증 체크리스트 (G6-06)

## 1. Steam Deck 검증 기준 및 구현 현황
| Valve Steam Deck Verified 기준 | SCOTOMA 구현 및 검증 내용 | 상태 |
| :--- | :--- | :---: |
| **1. 입력(Input)** — 컨트롤러만으로 타이틀·인게임·옵션·퍼즐·인벤토리·확인 모달 조작 완결 | `ScotomaControls.inputactions` `Gamepad` 스킴 완비(좌/우스틱·A/B/X/Y·L3·D-Pad Up·Start), `MainNavigation`·`PauseAndOptionsUI`·`InventoryUI`·`BreakerPuzzleUI` 명시적 포커스 체인 및 자동 초기 포커스 적용 | 완료 |
| **2. 디스플레이(Display)** — 기본 `1280×800` (16:10) 해상도 지원 및 화면 잘림·겹침 없음 | `ScotomaUserSettings.GetAvailableResolutions()`에 `1280×800` 상시 포함, 전 UI 캔버스 `CanvasScaler.ScreenMatchMode.Expand`(1920×1080 기준) 적용 → `1280×800` 16:10 비율에서 세로/가로 클리핑 0건 | 완료 |
| **3. 가독성(Legibility)** — 7인치 화면(1280×800) 최소 폰트 크기 준수 | 주요 메뉴/본문 `16~38px`(1920×1080 기준, 1280×800 스케일 시 최소 `10.7~25px`), 완성형 SIL OFL 1.1 폰트 + TMP SDF 지원, 고대비 색각 보정 옵션 제공 | 완료 |
| **4. 성능 & VRAM 예산** — Proton / SteamOS 환경 40~60 FPS 안정 구동 | `ScotomaUserSettings.IsSteamDeckEnvironment()` 자동 감지 및 `ApplySteamDeckRecommendedProfile()`(1280×800, 60 FPS 제한, Medium/High URP 품질, 75° FOV), `ScotomaAssetStreamingManager` 1,024 MB 텍스처 스트리밍 예산 + 층 전환 시 `Resources.UnloadUnusedAssets()` 자동 정리 | 완료 |
| **5. 런처/안티치트 없음** — 외부 런처·커널 안티치트 없이 즉시 게임 실행 | 단일 Windows x64 IL2CPP 실행 파일(`SCOTOMA.exe`), 외부 런처·안티치트·상시 온라인 인증 없음, 오프라인 완전 구동 및 Steam Cloud 세이브 지원 | 완료 |

## 2. 실기 최종 제출 전 수동 확인 항목 (Steam Deck Devkit / Proton Experimental)
1. SteamOS Game Mode에서 `SCOTOMA.exe` 실행 시 스플래시 → `Main.unity` 타이틀 진입 및 패드 초기 포커스(`새 게임` 또는 `이어하기`) 동작 확인.
2. `1280×800` 16:10 화면에서 옵션 스크롤, `BreakerPuzzleUI` 5스위치, `[Q]`/`D-Pad Up` 인벤토리 3탭, `DocumentReaderUI` 시야각 도식 가독성 육안 확인.
3. Steam 버튼(Overlay) 호출 시 `ScotomaSteamManager.NotifyOverlayActivated(true)`로 즉시 일시정지되는지 확인.
4. 3F/4F 괴물 추격·2차 정전 손전등 점등 구간에서 40~60 FPS 프레임 타임 및 1,024 MB VRAM 예산 유지 확인.
