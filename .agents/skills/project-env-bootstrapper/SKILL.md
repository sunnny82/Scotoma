---
name: project-env-bootstrapper
description: 웹, 모바일 앱, 게임 프로젝트를 위한 초기 개발 환경을 설계하고 설정합니다. 새로운 디지털 프로젝트 시작, 보일러플레이트 구성, 프로젝트 디렉터리 구조 설계, 설정 명령어 및 AI 에이전트 규칙(Antigravity AGENTS.md, Cursor 규칙 등)을 생성할 때 사용합니다.
---

# 프로젝트 환경 부트스트래퍼 (Project Env Bootstrapper)

웹, 모바일 앱, 게임 엔진 등 신규 디지털 서비스 개발 시 최적의 아키텍처, 필수 설정 파일, AI 코딩 에이전트 규칙을 자동으로 구성하여 초기 개발 환경 설정을 자동화합니다.

## 사용 시점

- 새로운 웹, 모바일 애플리케이션 또는 게임 프로젝트를 처음부터 시작할 때
- 최적의 기술 스택 추천, 패키지 의존성 구성, 디렉터리 구조 설계를 요청할 때
- 프로젝트 초기화 CLI 명령어 및 셋업 체크리스트를 생성할 때
- Antigravity `AGENTS.md` 또는 `.agents/rules/`, Cursor `.cursorrules` 등 AI 코딩 에이전트 규칙을 설정할 때

## 핵심 워크플로

### 1. 요구사항 및 기술 스택 평가

프로젝트의 타깃 플랫폼, 성능 요구사항, 팀 규모 및 장기 유지보수성을 분석합니다.

- **웹 (프론트엔드/백엔드)**: 프로젝트 규모에 따라 최적의 스택(Next.js, Vite/React, Spring Boot, FastAPI, Go, NestJS, Supabase 등)을 추천합니다. 기존에 익숙한 스택보다 더 뛰어난 성능이나 개발 생산성을 제공하는 대안이 있다면 적극적으로 제안합니다.
- **모바일**: 네이티브 기능 활용도, 오프라인 지원 필요성, 개발 주기 속도에 맞춰 크로스플랫폼(React Native/Expo, Flutter)과 네이티브(Swift/Kotlin)를 비교 평가합니다.
- **게임 엔진**: 2D/3D 그래픽 범위, 물리 연산, 타깃 배포 환경에 적합한 엔진(Unity, Unreal Engine 5, Godot)과 언어(C#, C++, GDScript)를 매칭합니다.

### 2. 표준 디렉터리 아키텍처 설계

관심사 분리 원칙을 적용하여 깔끔하고 확장 가능한 폴더 구조를 설계합니다.

- 유지보수성과 모듈화를 고려한 기능(Feature) 또는 도메인(Domain) 중심의 구조 설계
- 프레젠테이션/UI, 비즈니스 로직/서비스, 데이터 접근 계층 및 환경 설정 간의 명확한 분리
- 정적 애셋, 테스트 코드, 문서, 에이전트 규칙을 위한 전용 디렉터리 구성

### 3. 필수 설정 파일 스캐폴딩

선택한 기술 스택에 최적화된 상용 수준의 설정 파일을 생성합니다.

- **패키지 및 빌드 설정**: `package.json`, `build.gradle`, `pubspec.yaml` 또는 엔진 프로젝트 설정 파일
- **환경 변수 및 보안**: 필수 키 목록과 설명이 기재된 `.env.example`, 빌드 산출물과 대용량 캐시 및 비밀값이 제외된 플랫폼별 `.gitignore`
- **코드 품질 관리**: 일관된 코딩 스타일 유지를 위한 린터 및 포매터 설정(ESLint, Prettier, Spotless, EditorConfig)
- **컨테이너화 (선택 사항)**: 백엔드나 멀티 서비스 개발 시 로컬 개발용 `Dockerfile` 및 `docker-compose.yml` 지원

### 4. AI 코딩 에이전트 맞춤 규칙 설정 (Antigravity & IDE Rules)

AI 코딩 어시스턴트가 프로젝트의 컨벤션을 준수할 수 있도록 맞춤형 규칙 파일을 항상 생성합니다.

- **Antigravity 규칙**:
  - 프로젝트 루트에 아키텍처 불변 규칙, 설계 원칙, 테스트 요구사항, 보안 규칙을 담은 `AGENTS.md` 생성 (Antigravity에서 항상 활성화)
  - 복잡한 대규모 프로젝트의 경우 `.agents/rules/*.md` 디렉터리에 YAML Frontmatter를 포함한 모듈형 규칙 파일 생성:
    ```yaml
    ---
    trigger: model_decision
    description: "API 설계 및 백엔드 데이터 처리를 위한 지침"
    ---
    ```
- **Cursor / 다중 에디터 지원**: 교차 에디터 지원이 필요한 경우 `.cursorrules` 또는 `.github/copilot-instructions.md` 제공

### 5. CLI 초기화 명령어 및 검증 체크리스트

환경을 바로 구축할 수 있는 순차적 터미널 명령어 모음을 제공합니다.

- 리포지토리 초기화, 패키지 설치, 로컬 실행까지 단계별 CLI 명령어
- 환경이 정상적으로 동작하는지 확인하는 스모크 테스트 명령어 (개발 서버 구동, 기본 테스트 실행 등)

## 주의사항 및 제약 조건

- 최신 LTS 안정 버전이 존재하는 경우 구버전이나 지원 종료된 라이브러리를 권장하지 않습니다.
- 보안 정보 유출을 방지하기 위해 `.gitignore`에 `.env` 및 민감 파일이 반드시 포함되도록 합니다.
- Antigravity 규칙의 트리거는 반드시 소문자(`always_on`, `model_decision`, `glob`, `manual`)로 작성합니다.
- 게임 엔진의 경우 빌드 캐시 및 대용량 에셋 디렉터리(`Library/`, `Temp/`, `DerivedDataCache/` 등)가 `.gitignore`에 명시적으로 제외되도록 합니다.
