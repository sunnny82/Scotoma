---
trigger: always_on
---
@/AGENTS.md 의 규칙을 항시 준수할 것.
기능 추가 및 수정 작업이 완료될 때마다 별도 요청이 없어도 `@/.agents/skills/feature-milestone-committer/SKILL.md` 워크플로(원격 `origin/main` 확인 → 목적/기능별 브랜치 또는 필요 시 `git worktree` 분기 → 컴파일/검증 통과 → 수정 파일만 명시한 한글 커밋 → `main` `--no-ff` 병합 및 `origin/main` 푸시 → 완료 브랜치 정리)를 자동으로 수행할 것.
