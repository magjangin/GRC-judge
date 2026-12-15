# 실패 이력 (Dead Ends) 및 다음 작업자 안내 (GRC judge)

> 작성일 2026-11-15 기준 인게임 재검증은 수행하지 않았다.  
> **"실측"**은 디스크에서 직접 읽은 값, **"미확인"**은 다음 세션에서 확인할 항목이다.

## 1. 시도했다가 실패한 것들 (Dead Ends)

코드 주석과 기존 문서에서 실패·크래시·금지 관련 문장을 그대로 옮겼다(파일:줄). 같은 방법을 다시 시도하기 전에 해당 위치를 읽을 것.

- `GRC 판정 조작모드\ANALYSIS.md:58` — 엔트리: `debugmod` (bool)
- `GRC 판정 조작모드\ANALYSIS.md:147` — “숫자 노트/숫자 판정”처럼 일반 판정과 다른 체계로 처리되는 케이스가 있어 예외 처리한 것으로 보입니다.
- `GRC 판정 조작모드\ANALYSIS.md:180` — (A) 재조작**: Prefix에서 실패했을 경우를 대비해, 다시 한 번 `OnJudgeParam`의 모든 enum 필드를 훑으며 `PERFECT`(또는 강제값)과 유사한 enum을 찾아 세팅
- `GRC 판정 조작모드\ANALYSIS.md:232` — ) 로깅/디버그 모드 관찰 포인트
- `GRC 판정 조작모드\ANALYSIS.md:234` — `debugmod` 설정이 존재하지만,
- `GRC 판정 조작모드\ANALYSIS.md:235` — `JudgeHooks.OnJudgeMentPostfix`는 일부 로그를 `DebugMod`로 제어합니다.
- `GRC 판정 조작모드\ANALYSIS.md:245` — 타입/메서드명 변경**: `IntiCreates.cNotecWorkBase.onJudgeMent`가 이름 변경/시그니처 변경되면 후킹 실패
- `GRC 판정 조작모드\ANALYSIS.md:247` — `judgeType` 필드가 없어지거나 다른 이름이면 추출 실패
- `GRC judge\JudgeHooks.cs:204` — 조용히 실패 (너무 많은 로그 방지)
- `GRC judge\JudgeHooks.cs:640` — Postfix에서도 다시 조작 시도 (Prefix에서 실패했을 경우를 대비)
- `GRC judge\JudgeHooks.cs:717` — 조용히 실패 (너무 많은 로그 방지)

## 2. 다음 작업자에게

- 작업 전 `environment-and-build.md` 2절의 Build ID(`13530823`)와 현재 설치본 `.acf`의 `buildid`를 비교한다. 다르면 훅 대상 시그니처부터 다시 확인한다.
- 인게임 동작을 확인하면 설계 의도·우회 사유 및 실패 이력의 **미확인** 항목을 실제 내용으로 바꾼다.
