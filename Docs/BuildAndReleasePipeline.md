# SCOTOMA: Blind Angle — CI/CD 자동 빌드·테스트 및 SteamPipe 배포 가이드 (G5-05)

## 1. 파이프라인 구성
- **Unity CLI 빌드 스크립트**: `Unity/Scotoma_Project/Assets/_Project/Scripts/Editor/ScotomaBuildPipeline.cs`
  - `ScotomaBuildPipeline.RunPreBuildValidation`: `G5-01` 외부 에셋 무결성 + `G5-04` 릴리즈 위생(6개 스토리 씬) + `G4-05` IL2CPP 설정 사전 검증
  - `ScotomaBuildPipeline.BuildWindows64Release`: Windows x64 IL2CPP(`LZ4HC`) 정식 릴리즈 빌드 + 법무 문서 3종(`THIRD_PARTY_NOTICES.txt`, `EULA.md`, `PRIVACY_POLICY.md`) 자동 동봉
  - `ScotomaBuildPipeline.BuildWindows64Development`: 개발·QA용 디버그 빌드
- **GitHub Actions 워크플로**:
  - `.github/workflows/unity-ci.yml`: `main` 푸시 및 PR 시 외부 에셋 매니페스트·4개 언어 키 동수 검증 및 Unity EditMode/PlayMode 자동 테스트 실행
  - `.github/workflows/unity-release-steampipe.yml`: `v*` 태그 푸시 또는 수동 실행 시 외부 에셋 복원 → Windows x64 IL2CPP 빌드 → 법무 문서 동봉 확인 → 아티팩트 업로드 → SteamPipe(`beta` 브랜치) 배포
- **SteamPipe VDF 템플릿**:
  - `Tools/steampipe/app_build.vdf`
  - `Tools/steampipe/depot_build_win64.vdf` (`.pdb` 및 Unity 임시 디버그 폴더 자동 제외)

## 2. 로컬 헤드리스 CLI 실행 예시 (Windows)
```powershell
# 1. 사전 검증 (G5-01 / G5-04 / G4-05)
& "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "C:\Scotoma\Unity\Scotoma_Project" `
  -executeMethod Scotoma.EditorScripts.ScotomaBuildPipeline.RunPreBuildValidation

# 2. Windows x64 IL2CPP 정식 빌드
& "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "C:\Scotoma\Unity\Scotoma_Project" `
  -executeMethod Scotoma.EditorScripts.ScotomaBuildPipeline.BuildWindows64Release `
  -outputPath "C:\Scotoma\Builds\Windows64_Release\SCOTOMA.exe" `
  -buildVersion "1.0.0"

# 3. 로컬 SteamCMD 업로드 (Steamworks 정식 AppID/DepotID 반영 후)
steamcmd +login <STEAM_BUILD_ACCOUNT> +run_app_build "C:\Scotoma\Tools\steampipe\app_build.vdf" +quit
```

## 3. GitHub Repository Secrets / Variables 설정
| 이름 | 유형 | 용도 |
| :--- | :---: | :--- |
| `UNITY_CI_ENABLED` | Variable (`true`) | Unity 라이선스 시크릿 등록 후 GitHub Actions 내 Unity 테스트 잡 활성화 |
| `UNITY_LICENSE` / `UNITY_EMAIL` / `UNITY_PASSWORD` | Secret | `game-ci` 헤드리스 Unity 라이선스 인증 |
| `SCOTOMA_ASSET_BUNDLE_URL` | Secret | 릴리즈 빌드 시 `.gitignore` 제외 외부 라이선스 에셋 5종 복원 URL |
| `STEAM_APP_ID` / `STEAM_USERNAME` / `STEAM_CONFIG_VDF` | Secret | SteamPipe 자동 업로드 인증 |
