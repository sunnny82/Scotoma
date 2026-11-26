# SCOTOMA: Blind Angle — 텍스처 스트리밍 · 층별 VRAM 예산 프로파일링 및 `TagManager` 정리 (G4-06)

- **실측 일시**: 2026-11-26
- **런타임 스트리밍 예산**: Desktop `1,536 MB` / Steam Deck·4GB 이하 GPU `1,024 MB` (`QualitySettings.streamingMipmapsActive = true`)
- **비동기 스트리밍 레이어**: `ScotomaAssetStreamingManager` (`IScotomaAssetStreamingBackend` — `ResourcesAsyncStreamingBackend` 기본 내장 + `SCOTOMA_ADDRESSABLES` 확장 어댑터, 층 전환 시 `Resources.UnloadUnusedAssets()` 자동 정리)

## 1. 6개 스토리 씬별 의존 텍스처 · 메시 실측 VRAM 예산

| 스토리 씬 | 의존 텍스처 수 | 추정 텍스처 VRAM (MB) | 최대 텍스처 해상도 | 의존 메시 수 | 데스크톱 예산 (1,536 MB) | Steam Deck 예산 (1,024 MB) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| `Main` | 3 | 3.8 MB | 2048px | 0 | PASS | PASS |
| `Entrance_Lobby` | 208 | 685.1 MB | 2048px | 26 | PASS | PASS |
| `Floor2_ResearchLab` | 128 | 704.0 MB | 2048px | 32 | PASS | PASS |
| `Floor3_ExperimentLab` | 104 | 624.7 MB | 2048px | 22 | PASS | PASS |
| `Floor4_PatientWard` | 88 | 519.6 MB | 2048px | 19 | PASS | PASS |
| `Rooftop_Helipad` | 2 | 1.0 MB | 1024px | 0 | PASS | PASS |

- **전 6개 스토리 씬 고유 텍스처 총합**: `298`개 / `848.1 MB` (단일 씬 동시 상주량은 층별 스트리밍 언로드로 예산 내 유지)

## 2. `ProjectSettings/TagManager.asset` 물리 레이어 및 태그 분리

| 인덱스 | 레이어명 | 역할 |
| :---: | :--- | :--- |
| 6 | `Player` | 1인칭 플레이어 캡슐 및 캐릭터 컨트롤러 |
| 7 | `Monster` | 변이체 히트박스 및 시선/주사기 타깃 |
| 8 | `Interactable` | 키카드·단서 서류·분전반·단말기 상호작용 대상 |
| 9 | `EnvironmentOccluder` | 시선 차폐(LOS) 및 A* 내비게이션 정적 벽체/엄폐물 |
| 10 | `AudioSurface` | 바닥 재질별 발소리 레이캐스트 대상 |
| 11 | `Viewmodel` | 1인칭 팔·아이템 뷰모델 (게임플레이 레이캐스트 제외) |
| 12 | `TriggerVolume` | 이벤트 트리거 볼륨 (시선/상호작용 차단 방지) |

- **표준 커스텀 태그**: `Monster`, `Interactable`, `ClueDocument`, `Keycard`, `EmergencyCore`, `AudioSurface`
