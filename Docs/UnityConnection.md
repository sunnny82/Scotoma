# Unity CLI / MCP 연결과 씬 조회

2026-11-15 현재 프로젝트에서 직접 실행해 확인한 안내다. 에디터·패키지 변경 이후에는 실제 명령 목록을 다시 조회한다.

- 프로젝트: `C:/GameDev/Scotoma/Unity/Scotoma_Project`
- Unity: `6000.6.0f1`
- Pipeline: `com.unity.pipeline 0.9.1-exp.1`
- 셸을 사용할 수 있으면 Unity CLI를 사용한다. MCP는 해당 AI 앱에 별도로 등록하며, 도구 이름과 인수는 현재 클라이언트 스키마를 따른다.

## 열린 씬 목록 조회 오류

오류 메시지:

```text
ExecuteCommandByName: No command named 'scene list' is available.
Commands starting with 'scene list': scene list_open.
```

원인은 클라이언트가 지원하지 않는 `scene list`를 요청한 것이다. 현재 프로젝트의 게임 코드에서 이 명령을 호출하는 부분은 발견되지 않았다. 컴파일 오류나 씬 손상이 아니라 연결 도구의 잘못된 명령 요청이며, 호출하는 AI·자동화에서 명령을 수정해야 한다.

열린 씬을 조회할 때는 다음 명령을 사용한다.

```powershell
unity command scene list_open --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --caller plugin --skill unity-cli --format json
```

실행 확인 결과 `Entrance_Lobby` 한 개가 로드·활성 상태로 반환됐다. `scene list`라는 별칭은 만들지 않았으며, 잘못된 호출을 계속 보내면 오류가 다시 기록된다.

## 용도에 맞는 명령 찾기

```powershell
# Unity 연결 상태
unity status --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --format json

# 현재 연결된 에디터에서 씬 목록 명령 검색
unity command --query "scene list" --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --format json

# 컴파일·현재 콘솔 오류 상태
unity command console status --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --caller plugin --skill unity-cli --format json
```

열린 씬 목록은 `scene list_open`, 오브젝트 계층은 `scene get_hierarchy`다. 프로젝트 전체의 씬 에셋을 찾는 요청은 열린 씬 목록과 다르므로 `asset find`의 스키마를 조회해 사용한다.

MCP 개별 도구 모드에서는 `scene_list_open`으로 노출될 수 있다. `--tool-groups`로 등록한 MCP는 그룹 단위 도구이므로 그룹의 실제 명령 목록과 입력 형식을 확인한다. MCP 도구 이름이나 내부 명령을 임의로 축약하지 않는다.

## AI 앱에 MCP 등록

Unity에서 해당 프로젝트를 연 뒤 사용할 앱에 맞는 한 줄만 실행한다. 명령은 그 앱의 MCP 설정을 변경한다. 끝에 `--dry-run`을 붙이면 변경 없이 미리 볼 수 있다.

```powershell
unity mcp configure claude --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project"
unity mcp configure claude-code --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project"
unity mcp configure cursor --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project"
unity mcp configure antigravity --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project"
```

앱을 다시 열거나 MCP를 재연결하고 읽기 도구로 열린 씬을 조회한다. MCP는 stdio 방식이며 AI 앱이 `unity mcp`를 실행한다. 재컴파일 때 바뀔 수 있는 에디터 포트를 HTTP 주소로 하드코딩하지 않는다.

연결 도구가 보이지 않으면 올바른 프로젝트가 열려 있는지, 컴파일/Safe Mode/모달 창으로 막혀 있지 않은지, 같은 Windows 사용자 계정으로 접근하는지 확인한다. 프로젝트의 Pipeline 패키지를 무조건 재설치하지 않는다.

이번 오류 기록은 원인 확인 후 프로젝트 `Temp/UnityConsoleBeforeSceneCommandFix.json`에 보관하고 기존 콘솔 로그를 정리했다. 이후 올바른 명령과 Play 검증에서 새 오류가 없는지 확인한다. 로그 정리만으로 잘못된 클라이언트 호출이 수정되는 것은 아니다.
