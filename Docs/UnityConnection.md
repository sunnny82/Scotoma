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

## 인증 및 명령 목록 전송 오류 점검 (2026-11-16)

이번 콘솔 오류 6건은 게임 코드 예외가 아니라 다음 두 종류였다.

- `UnityConnectWebRequestException: Token Exchange failed due a failure with the web request.` 2건: Unity Editor의 서비스 인증 요청 실패. 계정 API 접근 시간 초과 경고도 함께 기록됐다.
- `/api/commands` 전송 연결 종료 2건과 `Cannot be changed after headers are sent` 2건: 클라이언트가 응답을 받는 도중 연결을 끊고, Pipeline 서버가 이미 전송한 응답의 상태 코드를 다시 쓰려다 발생한 후속 예외다. 로컬 패키지 소스의 `HandleCommandsRequest` 예외 처리에서 확인했다. 어떤 클라이언트가 먼저 연결을 끊었는지, 그 이유가 타임아웃인지까지는 로그만으로 확정하지 않는다.

계정 상태는 온라인·로그인·오프라인 아님·현재 오류 코드 0이었다. 기존 세션의 접근 인증 갱신 콜백은 실패했으나, 이후 Editor의 `CloudProjectSettings.GetServiceTokenAsync` 요청은 성공했다. 실제 토큰 내용은 출력하거나 파일에 저장하지 않았다. 이는 현재 인증 요청이 작동한다는 확인이며 간헐적인 서버·네트워크 문제의 영구 수정은 아니다.

명령 목록 전체를 반복 조회하지 말고 필요한 명령에 한정해 스키마를 조회한다. 조회 중 응답을 취소하거나 짧은 제한 시간에 연결을 끊지 않는다. 예:

```powershell
unity status --until-ready --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --format json
unity command --query "console get" --detail full --timeout 60 --project-path "C:/GameDev/Scotoma/Unity/Scotoma_Project" --caller plugin --skill unity-cli --format json
```

Play 시작·종료와 재컴파일은 연결 포트를 바꿀 수 있다. 다음 명령을 보내기 전에 `unity status --until-ready`로 다시 준비 상태를 확인하고 프로젝트 경로로 지정한다. 패키지 캐시에 예외 무시 코드를 덧붙이거나 게임 코드로 콘솔 오류를 숨기지 않는다.

기존 오류·경고는 `Temp/ConsoleBeforeConnectionRecovery.json`에 보관했다. 이후 콘솔을 정리하고 컴파일·실제 Play 프레임 진행·새 오류 발생 여부를 별도로 점검했다. Play가 302프레임까지 진행했고 스파크 시뮬레이션·사다리 이동 시작 후 초기화·고정 객실·탑승 거절 검사를 통과했다. Play 중과 종료 후 현재 콘솔 오류는 0개다. 씬은 원래 시작 위치와 저장 상태를 유지한다. 종료 후 계정 API 시간 초과 경고 1건은 재발했으므로 계정 연동이 영구 복구됐다는 뜻은 아니다.

인증 오류가 다시 반복되면 Unity Hub와 Editor를 저장 후 재시작하고 로그인 상태를 확인한다. Unity 측에서도 이 인증 오류에 [Hub와 Editor 재시작을 안내했다](https://discussions.unity.com/t/unity-6-3-lts-is-now-available/1697328?page=2). 이번 작업에서는 게임 코드·Scene·Prefab·Packages·ProjectSettings를 변경하지 않았다.
