# SCOTOMA: Blind Angle (스코토마: 사각지대)

**3D 1인칭 시선 사각지대(Scotoma) 심리 공포 탈출 게임** — Unity `6000.6.0f1` / URP `17.6.0` / Windows PC (Steam)

---

## 1. 게임 개요
폐쇄된 유전자 조작 연구소에서 깨어난 생존자가 **양옆 측면 초광각 시야와 정면 중앙 맹점(Scotoma)** 을 지닌 선행 변이체를 피해, 1층 로비·지하 전기실·2층 연구실·3층 실험실·4층 병동을 거쳐 옥상 헬기장으로 탈출하는 1인칭 생존 공포 게임입니다.

### 핵심 특징
- **역발상 시선 사각지대 공포**: 괴물은 양옆으로 벌어진 눈으로 측면을 감시하지만 정면 중앙(`±18°~±28°`)은 보지 못합니다. 4층 클라이맥스에서는 정면 맹점으로 접근해 NC-7 괴사 주사기를 단발 `[E]`로 주입해 처치할 수 있습니다.
- **6개 스토리 씬 완결 캠페인**: `Main` → `Entrance_Lobby (1F/B1)` → `Floor2_ResearchLab` → `Floor3_ExperimentLab` → `Floor4_PatientWard` → `Rooftop_Helipad`
- **멀티 엔딩 · 타임어택 랭크 · 3단계 난이도**: 탐색 / 표준 / 악몽 난이도, 단서 8/8 전수 수집 진엔딩(기밀 부록 #09 해금), `S / A / B / C` 클리어 랭크, 선택형 타임어택 타이머 HUD.
- **1인칭 뷰모델 & 시네마틱 컷신**: 임상 장갑 손·보안 키카드·물리 열쇠·NC-7 주사기 뷰모델 및 3F 첫 조우·4F 주사 처치 1인칭 컷신.
- **글로벌 PC/Steam 상용 품질**:
  - 4개 언어 실시간 전환 (`한국어`, `English`, `日本語`, `简体中文`) + 번들 CJK 폰트 & TMP SDF 폴백 + 커스텀 호러 커서
  - New Input System 풀 리바인딩 + 게임패드 완전 지원 + Steam Deck (`1280×800`) 최적화 프로필
  - 접근성 3종(현기증 흔들림/왜곡 감소, 색각 보정 4종, 방향성 환경음 자막 CC)
  - 5버스 `AudioMixer` + 48kHz 마스터링 52종 음원 + 방향성 이명 + 표면 재질별 발소리
  - 멀티 슬롯(3슬롯) 원자적 JSON 세이브(SHA-256, v1→v2 업그레이더) + Steamworks 통합 레이어(도전과제 11종·Cloud·Overlay 자동 일시정지·Rich Presence)

---

## 2. 기본 조작법 (KB+M / Gamepad)
| 기능 | 키보드 / 마우스 | 게임패드 |
| :--- | :--- | :--- |
| 이동 / 시점 | `WASD` / 마우스 | 좌스틱 / 우스틱 |
| 달리기 / 웅크리기 / 점프 | `Shift` / `Ctrl` / `Space` | `L3` / `B` / `A` |
| 상호작용 / 주사 처치 | `E` (또는 좌클릭) | `X` |
| 전술 손전등 토글 | `F` | `Y` |
| 인벤토리 · 단서 보관함 | `Q` | `D-Pad Up` |
| 일시정지 · 환경 설정 | `ESC` | `Start` |

*(모든 주요 키는 인게임 및 타이틀 환경 설정에서 실시간 리바인딩 가능)*

---

## 3. 클린 클론 부트스트랩 및 빌드

Windows 실행 빌드는 압축을 모두 푼 뒤 `SCOTOMA.exe`를 실행합니다. Unity 에디터에서 소스를 열 경우에는 Unity `6000.6.0f1`의 `Unity/Scotoma_Project`에서 아래 에셋을 준비합니다.

| 에셋 | 공개 클론에서 설치하는 방법 |
| :--- | :--- |
| [Free Street Litter Sampler](https://www.fab.com/listings/ac54468d-10f8-4498-b062-991daf114dfd), [Free Surface Decals](https://taproot-solutions-llc.itch.io/free-surface-decals) | FBX ZIP과 `.unitypackage`를 `Temp/Imports/PolyHaven/`에 두고 디테일 에셋 설치 절차를 따릅니다. [설치 절차](Docs/MapDetailAssets.md) |
| [Turnstile Fare Gate – Subway Vending Machine](https://www.fab.com/listings/8e96e3cc-c578-46af-a4fe-e3e72b292bc7) | FBX ZIP을 `Temp/Imports/Fab/rsg_ny_subway_station_gates_vending_fbx.zip`에 두고 `python Tools/import_staff_gate.py`를 실행합니다. 에디터에서 `Prepare Lobby Staff Gate`와 `Prepare Lobby Amenities`로 재질을 준비합니다. |
| [Electrical shield](https://assetstore.unity.com/packages/3d/props/electrical-shield-118266) | **My Assets**에서 다운로드한 뒤 `python Tools/install_electrical_shield.py`를 실행합니다. 이미 Unity에 임포트했다면 `python Tools/install_electrical_shield.py --manifest-only`를 실행한 뒤 `Prepare Lobby Electrical Room` 메뉴를 사용합니다. |
| [Gas & Dash FREE](https://assetstore.unity.com/packages/3d/environments/gas-dash-free-modular-gas-station-convenience-store-with-interio-422960) | **My Assets**에서 다운로드·임포트합니다. 원래 폴더인 `Assets/RetroStyleGames/GasStation`을 사용합니다. |
| [PBR - Hospital Horror Pack. Free v1.2](https://assetstore.unity.com/packages/3d/environments/pbr-hospital-horror-pack-free-80117) | **My Assets**에서 다운로드·임포트합니다. `Assets/Dnk_Dev/HospitalHorrorPack`의 경로를 유지합니다. |

위 팩의 원본 대신 Git에 보관된 `.meta`가 씬의 에셋 참조를 유지합니다. 설치 후 `python Tools/scotoma_external_assets.py verify`로 누락 파일과 버전을 확인하세요. 팀용 번들은 [외부 에셋 복원 가이드](Docs/CleanCloneBootstrap.md), Windows 빌드는 [빌드 가이드](Docs/BuildAndReleasePipeline.md)를 참고하세요.

---

## 4. 주요 문서 인덱스
- [AGENTS.md](AGENTS.md) — 프로젝트 개발 규칙 및 아키텍처 불변 규칙
- [CHANGELOG.md](CHANGELOG.md) — Phase 1~3 마일스톤 변경 이력
- [Docs/CommercialReadinessReport.md](Docs/CommercialReadinessReport.md) — 상용 출시 준비도 종합 점검표
- [Docs/CleanCloneBootstrap.md](Docs/CleanCloneBootstrap.md) — 외부 에셋 복원 및 클린 클론 가이드
- [Docs/BuildAndReleasePipeline.md](Docs/BuildAndReleasePipeline.md) — CI/CD · Windows x64 IL2CPP · SteamPipe 가이드
- [Docs/SteamworksIntegration.md](Docs/SteamworksIntegration.md) — Steamworks SDK 연동 가이드
- [Docs/SteamDeckVerification.md](Docs/SteamDeckVerification.md) — Steam Deck (`1280×800`) 검증 체크리스트
- [Docs/AgeRatingAndStoreSubmission.md](Docs/AgeRatingAndStoreSubmission.md) — GRAC / IARC 연령등급 및 스토어 자산 가이드
- [Docs/MemoryAndVramBudget.md](Docs/MemoryAndVramBudget.md) — 층별 VRAM 예산 프로파일링 및 `TagManager` 명세
- [EULA.md](EULA.md) · [PRIVACY_POLICY.md](PRIVACY_POLICY.md) · [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt) — 법무 및 서드파티 라이선스 고지
