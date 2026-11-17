---
trigger: always_on
---
@/AGENTS.md 의 규칙을 항시 준수할 것.
기능 추가 및 수정 작업이 완료될 때마다 별도 요청이 없어도 `@/.agents/skills/feature-milestone-committer/SKILL.md` 워크플로(목적/기능별 브랜치 생성 → 컴파일/검증 → 한글 커밋 및 원격 푸시 → 완료 시 `main` 병합 및 푸시)를 자동으로 수행할 것.
