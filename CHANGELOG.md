# Changelog

All notable changes to **SCOTOMA: Blind Angle** are documented in this file.

## [1.0.0] - 2026-11-26 — Phase 3 (P2) 완료 · 상용 출시 준비 완결 (P0/P1/P2 잔여 0건)

### Added — Phase 3 (P2 6건 전량 완료)
- **G1-08 멀티 엔딩 · 수집 보상 · 타임어택 리플레이성**:
  - `ScotomaRunRanking.cs`: 일반 탈출 / 단서 8/8 진엔딩(`TrueEnding_FullArchive`) / 악몽 생존자(`NightmareSurvivor`) 3종 엔딩 분기 및 타임어택 클리어 랭크(`S/A/B/C`) 평가.
  - `ScotomaSaveSystem.cs`: 커리어 기록(`scotoma_career_records.json`, SHA-256·백업·Steam Cloud 미러링) 및 진엔딩 해금 특전 **기밀 부록 #09** 타이틀 아카이브 연동.
  - `HUDController.cs` & `PauseAndOptionsUI.cs`: 선택형 우상단 0-GC 타임어택 타이머 HUD 토글 및 엔딩 결과 카드 랭크·최단 기록·보상 표기.
  - `ScotomaSteamManager.cs`: 리플레이 도전과제 3종(`ACH_TRUE_ENDING`, `ACH_SPEEDRUN_RANK_S`, `ACH_NIGHTMARE_CLEAR`) 확장(총 11종).
- **G2-08 1인칭 팔/아이템 뷰모델 및 시네마틱 컷신**:
  - `PlayerViewmodelController.cs`: 임상 장갑 양팔, NC-7 괴사 주사기(준비 자세·플런저 압입), 보안 키카드 스와이프, 물리 열쇠 해금, 환풍구 2핸드 파손 1인칭 뷰모델(`ScotomaShaderRegistry` 기반 `Shader.Find` 0건).
  - 4F 괴물 정면 사각지대 주사 처치 1인칭 시네마틱 컷신 및 3F 괴물 첫 조우 시선 컷신(`ReduceMotionSickness` 옵션 준수).
- **G3-07 추가 언어(JA/ZH) · TMP SDF 통합 · 커스텀 공포 커서**:
  - `strings_ja.json`, `strings_zh.json` 추가 및 `strings_ko.json`·`strings_en.json`과 1:1 키 동수 정합(4개 언어 실시간 전환 및 OS 언어 자동 감지).
  - SIL OFL 1.1 `Noto Sans SC`(`ScotomaUI_CJK_Regular.ttf`) 번들 포함 및 `TMP_FontAsset` SDF(`ScotomaUI_Sans_SDF`, `ScotomaUI_CJK_SDF` 폴백 체인) 통합.
  - 커스텀 64×64 임상 호러 포인터 커서(`Scotoma_HorrorCursor.png`) 생성·`PlayerSettings.defaultCursor` 및 런타임 `Cursor.SetCursor` 적용.
- **G4-06 비동기 스트리밍 · 텍스처/VRAM 예산 최적화 · `TagManager` 정리**:
  - `ScotomaAssetStreamingManager.cs`: 비동기 에셋 스트리밍 어댑터(`IScotomaAssetStreamingBackend`), 데스크톱(`1536 MB`) / Steam Deck(`1024 MB`) 밉맵 스트리밍 예산 적용 및 층 전환 시 `Resources.UnloadUnusedAssets()` 자동 정리.
  - `ScotomaPhysicsLayers.cs` & `ProjectSettings/TagManager.asset`: 표준 커스텀 태그 6종 및 사용자 물리 레이어 6~12(`Player`, `Monster`, `Interactable`, `EnvironmentOccluder`, `AudioSurface`, `Viewmodel`, `TriggerVolume`) 분리.
  - `Docs/MemoryAndVramBudget.md`: 6개 스토리 씬 실측 텍스처/메시 VRAM 예산 리포트 생성.
- **G5-05 CI/CD 자동 빌드 · 테스트 · SteamPipe 배포 파이프라인**:
  - `ScotomaBuildPipeline.cs`: 헤드리스 Unity CLI 사전 검증 및 Windows x64 IL2CPP 릴리즈/개발 빌드 스크립트.
  - `.github/workflows/unity-ci.yml`, `.github/workflows/unity-release-steampipe.yml`, `Tools/steampipe/app_build.vdf`, `Tools/steampipe/depot_build_win64.vdf`, `Docs/BuildAndReleasePipeline.md`.
- **G6-06 Steam Deck(`1280×800`) 검증 · GRAC 연령등급 · 루트 문서 현행화**:
  - `ScotomaUserSettings.cs`: `1280×800`(16:10) 해상도 상시 지원, Steam Deck 환경 자동 감지 및 권장 프로필(`ApplySteamDeckRecommendedProfile`) 추가.
  - `AGENTS.md` 최신화, 루트 `README.md`·`CHANGELOG.md` 작성, `Docs/SteamDeckVerification.md` 및 `Docs/AgeRatingAndStoreSubmission.md` 작성.

## [0.9.0] - 2026-11-26 — Phase 2 (P1 19건 전량 완료)
- URP SSAO/Decal, High+ 그림자, 4F ReflectionProbe 3종, Linear 색공간 전환(`G2-06`).
- KO/EN 로컬라이제이션(`G3-04`), Windows Standalone IL2CPP/Low Stripping(`G4-05`), `ScotomaShaderRegistry`·사전 웜업(`G4-07`), 세이브 v1→v2 업그레이더·멀티 슬롯 3종(`G4-08`).
- 옵트인 크래시 진단 로그(`G5-03`), 릴리즈 빌드 위생 가드(`G5-04`), Steamworks 통합 레이어(`G6-04`), 텔레메트리 차단·법무 문서 3종 자동 동봉(`G6-05`).
- 방향성 이명 스테레오 패닝(`G2-04`), 바닥 표면 재질 기반 발소리(`G2-07`), 단서 8종 통합·조각화·`[Q]` 인벤토리·게임오버 층 롤백·2차 정전 3F 주사기 개편.
- 온보딩 가이드(`G1-06`), 확인 모달(`G3-05`), 접근성 3종(`G3-06`), `VerticalLayoutGroup`·패드 포커스(`G3-08`), 마커 레지스트리 0-폴백(`G4-04`), 정규 프리팹 3종(`G2-05`), 1~4F Occlusion·NavGrid 검증(`G1-09`).

## [0.8.0] - 2026-11-25 — Phase 1 (P0 10건 전량 완료)
- 6개 스토리 씬 완결(`Rooftop_Helipad.unity` 포함, `G1-01`), `SkinnedMeshRenderer` 괴물 리그(`G2-02`), 5버스 `AudioMixer`·48kHz 마스터링 음원(`G2-03`), `MedicalTrolley` 복구(`G2-01`).
- New Input System 전면 마이그레이션·리바인딩·게임패드(`G4-02`), 외부 에셋 SHA-256 매니페스트·복원 CLI(`G5-01`), EditMode/PlayMode 자동화 테스트(`G5-02`).
- 6단계 URP 품질 자산·다중 모니터(`G3-02`), 상업 라이선스 증빙(`G6-01`), 정식 브랜딩·아이콘·세이브 마이그레이션(`G6-03`).
