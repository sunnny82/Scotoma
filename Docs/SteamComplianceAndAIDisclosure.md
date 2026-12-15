# SCOTOMA: Blind Angle — Steam 법무 컴플라이언스 · 텔레메트리 비활성화 · AI 콘텐츠 고지서 (G6-05)

- **최종 갱신일**: 2026-12-15
- **적용 대상**: Steam 상점 등록 및 Windows PC 릴리즈 빌드

---

## 1. 텔레메트리 및 분석(Analytics) 차단 검증
| 항목 | 파일 위치 | 설정값 | 상태 |
|---|---|---|---|
| Unity Analytics / HW Stats | `Unity/Scotoma_Project/ProjectSettings/ProjectSettings.asset` | `submitAnalytics: 0` | 비활성화 완료 |
| Sentis / Inference 텔레메트리 심볼 | `ProjectSettings.asset` (`scriptingDefineSymbols.Standalone`) | `SENTIS_ANALYTICS_ENABLED` 제거 (`APP_UI_EDITOR_ONLY`만 유지) | 제거 완료 |
| 미사용 AI 추론 패키지 | `Unity/Scotoma_Project/Packages/manifest.json` | `com.unity.ai.inference` 제거 | 제거 완료 |
| Unity Pipeline Eval 텔레메트리 | `ProjectSettings/Packages/com.unity.pipeline/EditorPipelineConfig.json` | `"m_EvalTelemetryEnabled": false` | 비활성화 완료 |
| 크래시 진단 로그 | `ScotomaCrashDiagnostics.cs` / `ScotomaUserSettings.CrashDiagnosticsEnabled` | 기본값 `false` (옵트인 로컬 저장 전용, 외부 전송 없음) | 준수 완료 |

---

## 2. 법무 문서 및 빌드 자동 동봉
- `EULA.md`: 최종 사용자 라이선스 계약, 광과민성/심리 공포 경고, 제3자 라이선스 안내
- `PRIVACY_POLICY.md`: 무수집 원칙, 로컬 저장소 목록, 옵트인 크래시 로그 정책, Steam Cloud 안내
- `THIRD_PARTY_NOTICES.txt`: CC BY 4.0 12종 + SIL OFL 1.1 전문 + CC0/MIT/Asset Store EULA + 발걸음·변이체 효과음·AI 생성 BGM 고지
- `ThirdPartyNoticesBuildPostprocessor.cs`: 정식 빌드 완료 시 `THIRD_PARTY_NOTICES.txt`, `EULA.md`, `PRIVACY_POLICY.md` 3종을 빌드 출력 루트에 자동 복사

---

## 3. Steam 생성형 AI 콘텐츠 고지 (AI-Generated Content Disclosure) 템플릿
Steamworks 파트너 포털 **Store Page → Content Survey → AI-Generated Content** 제출 시 아래 내용을 기준으로 기재합니다.

- **Pre-Generated AI Content (사전 생성 콘텐츠)**:
  - **사용 여부**: *있음 (Yes)* — 아래 2개 영역에 사전 생성형 AI 에셋을 활용하고 수동 보정·검증을 거쳐 적용했습니다. 그 외 3D 환경·소품·폰트·효과음은 Unity Asset Store(Standard EULA), Sketchfab(CC BY 4.0), Poly Haven/AmbientCG/Freesound(CC0/CC BY), Microsoft Rocketbox(MIT), SIL OFL 1.1 폰트 및 절차적 코드 생성으로 구성되어 있습니다.
    1. **변이체 3D 캐릭터 초기 모델 (`Patient207`)**: Tripo 3D로 초기 메시 및 기본 텍스처(`Assets/_Project/Models/Patient207/tripo_convert_*.fbx`)를 생성한 뒤, URP Lit 머티리얼·금속도/매끄러움 마스크·밉맵 스트리밍·애니메이션 컨트롤러 연동·보폭/포획 프레이밍 보정을 수동 구현·검증했습니다.
    2. **간헐적 공포 배경음악 3곡 (`BGM_Take_01~03.wav`)**: Stable Audio로 배경음악 3곡(`Assets/_Project/Resources/Audio/BGM/`)을 생성한 뒤, 48kHz 음량·페이드 보정 및 `ScotomaIntermittentMusic.cs` 간헐 재생 스케줄러를 구현·검증했습니다.
  - **NoAI 에셋 준수**: Sketchfab `Laboratory Cabinet Storage` 등 제작자가 NoAI 태그를 명시한 외부 에셋은 생성형 AI 입력·학습에 일절 사용하지 않았습니다.
- **Live-Generated AI Content (실시간 생성 콘텐츠)**:
  - **사용 여부**: *없음 (No)* — 런타임 중 LLM, 이미지/음성 생성 모델, 또는 `com.unity.ai.inference` 추론 엔진을 호출하지 않습니다.
- **개발 생산성 보조 도구 (Code/QA Assistance)**:
  - 개발·테스트 자동화·문서화 과정에서 AI 코딩 보조 도구(Antigravity, Codex)를 활용했으며, 게임 핵심 규칙 설계·씬 배치·실플레이 디버깅·자동화 테스트 통과를 직접 검증했습니다.

---

## 4. 연령 등급 및 콘텐츠 경고 체크리스트 (ESRB / PEGI / GRAC)
- **권장 목표 등급**: 15세 이용가 (GRAC) / Teen~Mature (ESRB) / PEGI 16
- **주요 콘텐츠 기술 요소**:
  - 공포/심리적 압박(어둠, 정전, 추적자 괴물, 깜짝 연출)
  - 비유혈 무력화(괴사 약물 주사기 NC-7 주입)
  - 광과민성/멀미 경고(`EULA.md` 제4조 및 인게임 **[현기증 흔들림/왜곡 감소]** 접근성 옵션 제공)
