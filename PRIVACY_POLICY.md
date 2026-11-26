# SCOTOMA: Blind Angle — 개인정보 처리방침 (Privacy Policy)

- **최종 개정일**: 2026-11-26
- **개발사**: Scotoma Studio
- **적용 대상**: **SCOTOMA: Blind Angle** PC 게임 클라이언트

---

## 1. 개인정보 수집 원칙 (No PII Collection by Default)
**SCOTOMA: Blind Angle**은 오프라인 싱글플레이어 게임이며, 기본 상태에서 개발사 자체 서버로 어떠한 개인식별정보(PII), 기기 고유 ID, 위치 정보, 행동 분석(Telemetry/Analytics) 데이터도 수집하거나 외부로 전송하지 않습니다.
- Unity Analytics / HW 통계 전송(`submitAnalytics`)은 프로젝트 설정에서 영구 비활성화되어 있습니다.
- 인게임 광고 SDK 또는 외부 추적 스크립트를 포함하지 않습니다.

## 2. 로컬 기기에 저장되는 데이터
게임 플레이 편의를 위해 아래 파일만 사용자의 로컬 저장소(`%USERPROFILE%\AppData\LocalLow\Scotoma Studio\SCOTOMA\`) 및 OS 환경설정 저장소(`PlayerPrefs`)에 저장됩니다.
1. **체크포인트 세이브 파일** (`scotoma_checkpoint*.json`, `.bak`): 현재 층, 진행 플래그, 경과 시간, 수집 단서/조각 목록
2. **전역 단서 아카이브** (`scotoma_clue_archive.json`): 누적 수집 단서 기록
3. **사용자 환경 설정**: 화면 해상도, 음량, 감도, 언어(`ko`/`en`), 접근성 옵션, 키 바인딩
4. **옵트인 로컬 크래시 진단 로그** (`CrashReports/crash_*.json`): 기본값은 **비활성화(OFF)**이며, 사용자가 환경 설정에서 **[크래시 진단 로그 (옵트인)]**을 명시적으로 켠 경우에만 예외 메시지와 스택 트레이스를 로컬 디스크(최대 10건 순환 보관)에 기록합니다. 자동 네트워크 업로드는 수행하지 않으며, 사용자가 버그 제보 시 직접 첨부하는 용도로만 활용됩니다.

## 3. 제3자 플랫폼 서비스 (Steam)
Steam을 통해 본 소프트웨어를 실행할 경우, Steam 클라이언트(Valve Corporation)는 Steam Cloud 세이브 동기화, 도전과제, Rich Presence 기능을 제공합니다. 해당 데이터 처리는 Valve의 개인정보 처리방침을 따릅니다.

## 4. 데이터 삭제 및 사용자 권리
사용자는 언제든지 게임 내 체크포인트 삭제/초기화 기능 또는 로컬 저장 폴더(`%USERPROFILE%\AppData\LocalLow\Scotoma Studio\SCOTOMA\`) 직접 삭제를 통해 모든 로컬 세이브·설정·진단 로그를 영구 삭제할 수 있습니다.

## 5. 문의처
개인정보 보호 및 법무 관련 문의는 Steam 상점 페이지 공식 지원 채널 또는 Scotoma Studio 공식 문의 창구로 연락해 주십시오.
