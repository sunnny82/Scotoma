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
1. 저장소 클론 후 `.gitignore` 제외 외부 라이선스 에셋 5종을 복원합니다 (`Docs/CleanCloneBootstrap.md` 참고):
   ```powershell
   python Tools/scotoma_external_assets.py restore --source <ASSET_BUNDLE_ZIP_OR_URL>
   python Tools/scotoma_external_assets.py verify
   ```
2. Unity `6000.6.0f1`에서 `Unity/Scotoma_Project`를 엽니다.
3. 자동화 테스트 실행: `Window → General → Test Runner`에서 EditMode & PlayMode 전수 실행.
4. 헤드리스 CLI 빌드 및 SteamPipe 배포 절차는 [Docs/BuildAndReleasePipeline.md](Docs/BuildAndReleasePipeline.md)를 참고하세요.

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
