# SCOTOMA: Blind Angle — 연령등급(GRAC/IARC) 및 Steam 스토어 제출 가이드 (G6-06)

- **작성일**: 2026-11-26
- **개발사 / 배급사**: Scotoma Studio
- **목표 출시 플랫폼**: Steam (Windows PC / Steam Deck)

---

## 1. 연령등급 분류 신청서 기준 (GRAC · IARC · ESRB · PEGI)

### 권장 목표 등급
| 권역 / 심의기구 | 목표 등급 | 주요 내용기술요소 (Content Descriptors) |
| :--- | :---: | :--- |
| **대한민국 (GRAC — 게임물관리위원회)** | **15세 이용가** | 공포(심리적 긴장·어둠·추적자 괴물), 폭력성(비유혈 괴사 약물 주사 처치) |
| **북미 (ESRB / IARC)** | **Teen (T)** | Horror, Mild Violence, Suspense |
| **유럽 (PEGI / IARC)** | **PEGI 12 ~ 16** | Fear / Horror, Non-realistic / Clinical Violence |
| **일본 (CERO / IARC)** | **CERO C (15세 이상)** | 공포 (Horror) |

### GRAC 자체등급분류 / 직권심의 설문 대응표
1. **폭력성**: 인체 절단·고어·과도한 유혈 묘사 없음. 4층 격리실 변이체 처치는 비유혈 약물 주사(NC-7) 주입 후 쓰러짐 연출로 제한됨.
2. **공포성**: 폐쇄 연구소 정전, 어둠 속 전술 손전등 탐색, 괴물 추적 및 깜짝 연출(Jump-scare/이명) 포함 → 공포 요소 체크 필수.
3. **선정성 / 언어 / 사행성 / 약물 남용**: 해당 없음(인게임 `NC-7`은 가상의 유전자 변이 중화 약물로 현실 마약류·음주·흡연 묘사 없음).
4. **광과민성 및 접근성 고지**: `EULA.md` 제4조 광과민성·멀미 경고 문구 수록 및 인게임 **[현기증 흔들림/왜곡 감소]**, **[색각 보정]**, **[환경음 자막(CC)]** 옵션 제공.

---

## 2. Steam 스토어 자산 규격 체크리스트
Steamworks Partner Portal 등록 시 아래 필수 그래픽/메타데이터 자산을 준비합니다:

- [ ] **Header Capsule**: `920 × 430 px` (PNG/JPG, 로고 가독성 확보)
- [ ] **Small Capsule**: `462 × 174 px`
- [ ] **Main Capsule**: `1232 × 706 px`
- [ ] **Vertical Capsule**: `748 × 896 px`
- [ ] **Library Capsule / Hero / Logo**: `600 × 900 px` / `3840 × 1240 px` / `1280 × 720 px` (투명 PNG)
- [ ] **스크린샷 5종 이상** (`1920 × 1080 px` 무압축 PNG — 1F 정전 로비, B1 분전반 퍼즐, 3F 첫 조우, 4F 정면 맹점 NC-7 주사, 옥상 헬기장 피날레)
- [ ] **게임플레이 트레일러** (`1920 × 1080 60fps`, 60~90초, 1인칭 뷰모델·사각지대 긴장감 강조)
- [ ] **지원 언어 표시**: 한국어(인터페이스/자막), 영어(인터페이스/자막), 일본어(인터페이스/자막), 중국어 간체(인터페이스/자막)
- [ ] **지원 기능 태그**: 싱글플레이어, 컨트롤러 완벽 지원, Steam 도전과제(11종), Steam 클라우드, 접근성 옵션
- [ ] **법무 링크 & AI 고지**: `Docs/SteamComplianceAndAIDisclosure.md`, `EULA.md`, `PRIVACY_POLICY.md`, `THIRD_PARTY_NOTICES.txt` 반영 완료
