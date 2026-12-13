# 클린 클론 및 외부 라이선스 에셋 부트스트랩 가이드 (G5-01)

SCOTOMA 저장소는 별도로 설치해야 하는 서드파티 원본 에셋 6종을 `.gitignore`로 제외하고 `.meta` 파일(GUID)과 SHA-256 매니페스트를 Git에 보관합니다.

## 대상 외부 라이선스 팩 (6종)

| 팩 ID | 경로 (`Unity/Scotoma_Project/` 기준) | 라이선스 |
| :--- | :--- | :--- |
| `free-street-litter-sampler` | `Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler` | Fab Standard License |
| `free-surface-decals-5pack` | `Assets/ThirdParty/Taproot/FreeSurfaceDecals5Pack` | Publisher Free License |
| `staff-gate-retrostyle` | `Assets/ThirdParty/RetroStyleGames/StaffGate` | Fab Standard License |
| `electrical-shield-factoryprops` | `Assets/ThirdParty/FactoryProps/ElectricalShield` | Unity Asset Store Standard EULA |
| `gas-station-retrostyle` | `Assets/RetroStyleGames` | Unity Asset Store Standard EULA |
| `hospital-horror-pack-dnk` | `Assets/Dnk_Dev/HospitalHorrorPack` | Unity Asset Store Standard EULA |

---

## 1. 단일 커맨드 복원 (팀원 온보딩 · 정식 CI 릴리즈 빌드)

비공개 아티팩트 스토리지(사내 NAS, S3/GCS, 비공개 GitHub Release 등)에 보관된 번들을 지정해 한 번에 복원·SHA-256 검증합니다.

```powershell
# 로컬/공유 폴더 번들에서 복원
python Tools/scotoma_external_assets.py restore --source "D:\Scotoma_Assets\scotoma_external_v1.zip"

# CI 환경 변수 기반 원격 복원 (Authorization 헤더 선택)
$env:SCOTOMA_ASSET_BUNDLE_URL  = "https://artifacts.internal/scotoma/scotoma_external_v1.zip"
$env:SCOTOMA_ASSET_BUNDLE_AUTH = "Bearer <TOKEN>"
python Tools/scotoma_external_assets.py restore
```

## 2. 팀용 라이선스 번들 생성 (최초 1회 또는 에셋 갱신 시)

```powershell
# SHA-256 매니페스트 갱신
python Tools/scotoma_external_assets.py generate-manifest

# _Project 참조 에셋만 경량 패키징 (또는 --referenced-only 제거 시 6종 전체 패키징)
python Tools/scotoma_external_assets.py pack --output "scotoma_external_v1.zip" --referenced-only
```

## 3. 무결성 검증 및 Unity 프리빌드 가드

```powershell
# CLI 검증 (종료 코드 0 = 릴리즈 빌드 가능)
python Tools/scotoma_external_assets.py verify
```

- Unity 에디터에서는 `Scotoma > Validation > Verify External Assets (G5-01)` 메뉴로 동일 검증을 실행할 수 있습니다.
- `ExternalAssetIntegrityGuard`(`IPreprocessBuildWithReport`)가 모든 릴리즈 빌드 직전에 참조 에셋 누락 및 CI 스텁 혼입을 자동 차단합니다.

## 4. 시크릿 없는 공개 PR/CI 테스트 전용 스텁 모드

비밀 번들 접근 권한이 없는 PR 검증 러너에서 Unity 컴파일 및 EditMode/PlayMode 자동화 테스트만 실행해야 할 때는 임시 스텁을 생성할 수 있습니다(릴리즈 빌드는 자동 차단됨).

```powershell
python Tools/scotoma_external_assets.py hydrate-ci-stubs
python Tools/scotoma_external_assets.py verify --allow-ci-stubs
```
