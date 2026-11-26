# SCOTOMA: Blind Angle — Steam 법무 컴플라이언스 · 텔레메트리 비활성화 · AI 콘텐츠 고지서 (G6-05)

- **최종 갱신일**: 2026-11-26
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
- `THIRD_PARTY_NOTICES.txt`: CC BY 4.0 10종 + SIL OFL 1.1 전문 + CC0/Asset Store EULA 고지
- `ThirdPartyNoticesBuildPostprocessor.cs`: 정식 빌드 완료 시 `THIRD_PARTY_NOTICES.txt`, `EULA.md`, `PRIVACY_POLICY.md` 3종을 빌드 출력 루트에 자동 복사

---

## 3. Steam 생성형 AI 콘텐츠 고지 (AI-Generated Content Disclosure) 템플릿
Steamworks 파트너 포털 **Store Page → Content Survey → AI-Generated Content** 제출 시 아래 내용을 기준으로 기재합니다.

- **Pre-Generated AI Content (사전 생성 콘텐츠)**:
  - **사용 여부**: *없음 (No)* — 게임 내 3D 모델, 텍스처, 폰트, 오디오 에셋은 Unity Asset Store(Standard EULA), Sketchfab(CC BY 4.0), Kenney(CC0), Google Fonts/Nanum(SIL OFL 1.1) 및 절차적 코드 생성(Procedural Texture/Audio)으로 구성되어 있으며, 사전 생성된 AI 아트/음성 에셋을 포함하지 않습니다. *(향후 마케팅 키아트나 인게임 에셋에 AI 도구를 도입할 경우 출시 전 본 항목을 즉시 갱신하여 Steam에 고지해야 합니다.)*
- **Live-Generated AI Content (실시간 생성 콘텐츠)**:
  - **사용 여부**: *없음 (No)* — 런타임 중 LLM, 이미지/음성 생성 모델, 또는 `com.unity.ai.inference` 추론 엔진을 호출하지 않습니다.
- **개발 생산성 보조 도구 (Code/QA Assistance)**:
  - 개발·테스트 자동화 과정에서 AI 코딩 보조 도구를 활용하였으나, Steam 정책상 런타임/에셋 생성형 AI 콘텐츠에 해당하지 않습니다.

---

## 4. 연령 등급 및 콘텐츠 경고 체크리스트 (ESRB / PEGI / GRAC)
- **권장 목표 등급**: 15세 이용가 (GRAC) / Teen~Mature (ESRB) / PEGI 16
- **주요 콘텐츠 기술 요소**:
  - 공포/심리적 압박(어둠, 정전, 추적자 괴물, 깜짝 연출)
  - 비유혈 무력화(괴사 약물 주사기 NC-7 주입)
  - 광과민성/멀미 경고(`EULA.md` 제4조 및 인게임 **[현기증 흔들림/왜곡 감소]** 접근성 옵션 제공)
