# Steamworks SDK 연동 및 출시 가이드 (G6-04)

## 1. 아키텍처 개요
- 런타임 진입점: `Assets/_Project/Scripts/Core/ScotomaSteamManager.cs`
- 추상화 계층: `ISteamPlatformBackend`
  - **네이티브 모드 (`#if STEAMWORKS_NET`)**: `NativeSteamworksBackend` (`SteamAPI.Init`, `SteamRemoteStorage`, `SteamUserStats`, `GameOverlayActivated_t`, `SteamFriends.SetRichPresence`)
  - **오프라인/테스트 폴백**: `LocalSteamPlatformFallback` (Steam 클라이언트 미실행·헤드리스 CI·자동화 테스트 환경에서 무오류 동작)

## 2. Steamworks.NET 활성화 절차
1. [Steamworks.NET](https://github.com/rlabduke/Steamworks.NET) UPM 패키지 또는 `Assets/Plugins/Steamworks.NET/`을 임포트합니다.
2. 프로젝트 루트에 발급받은 정식 AppID가 기록된 `steam_appid.txt`를 배치하고, `ScotomaSteamManager.DefaultSteamAppId`를 정식 AppID로 교체합니다.
3. `ProjectSettings` → `Scripting Define Symbols (Standalone)`에 `STEAMWORKS_NET`을 추가합니다.

## 3. Steam Cloud 매핑
- 세이브 파일 경로: `Application.persistentDataPath` (`%USERPROFILE%/AppData/LocalLow/Scotoma Studio/SCOTOMA/`)
- 동기화 대상: `scotoma_checkpoint.json` (Slot 0), `scotoma_checkpoint_slot1.json` (Slot 1), `scotoma_checkpoint_slot2.json` (Slot 2), `scotoma_clue_archive.json`
- `ScotomaSaveSystem`은 로컬 원자적 쓰기 성공 시 `ScotomaSteamManager.TryWriteCloudFile()`을 호출해 Steam Remote Storage에 미러링합니다.

## 4. 도전과제 11종 (Steamworks Partner 등록 ID)
| API Name | 해금 조건 |
| :--- | :--- |
| `ACH_POWER_RESTORED_1F` | B1 주분전반 60 kW 퍼즐 해결 및 1차 전력 복구 |
| `ACH_REACH_FLOOR_2` | 2층 연구원 업무실 도달 |
| `ACH_SURVIVE_FIRST_ENCOUNTER` | 3층 임상 실험실 변이체 첫 조우 |
| `ACH_SECOND_BLACKOUT` | 1층 정문 생체 스캔 후 2차 정전(Code Black) 발동 |
| `ACH_OBTAIN_NC7_SYRINGE` | 2차 정전 중 3층 약물 준비실 NC-7 괴사 주사기 확보 |
| `ACH_DEFEAT_MONSTER_4F` | 4층 격리실 변이체 정면 사각지대 주사 처치 |
| `ACH_ESCAPE_ROOFTOP` | 옥상 헬기장 구조 헬기 탈출 완료 |
| `ACH_COLLECT_ALL_CLUES` | 연구소 단서 8종 전수 수집 완료 |
| `ACH_TRUE_ENDING` | 단서 8종 전수 수집 + 변이체 처치 진엔딩 달성 (G1-08) |
| `ACH_SPEEDRUN_RANK_S` | 타임어택 클리어 랭크 S 달성 (무사망·15분 기준, G1-08) |
| `ACH_NIGHTMARE_CLEAR` | 악몽 난이도 완주 탈출 달성 (G1-08) |

## 5. Steam Overlay 자동 일시정지
- `GameOverlayActivated_t` 콜백 수신 시 `ScotomaSteamManager.NotifyOverlayActivated(true)`가 `PauseAndOptionsUI.Instance.HandleApplicationFocusLost()`를 즉시 호출하여 게임 시간(`Time.timeScale = 0`)과 오디오를 정지합니다.
