# GRC judge (AGENTS.md)

GUNVOLT RECORDS Cychronicle용 MelonLoader(`0.7.3.0 (net6)`) 판정 모드. `IntiCreates.cNotecWorkBase.onJudgeMent`를 후킹해 판정 통계를 수집하고 기본값으로 모든 판정을 Perfect로 강제하며 기록 저장을 차단한다.
- **대상 게임:** AppID `2585040` / Steam Build ID `13530823` (실측, 버전 고정 안 됨) / Unity `2021.3.31f1` Mono x64
- **프로젝트 / 검증 상태:** `GRC judge.csproj` (.NET Framework `v4.7.2`, C# Harmony) / 2026-11-15 기준 인게임 재검증 미수행

## 핵심 불변 규칙 (Always-On Invariants)

1. **작업 전 Build ID 비교:** `AutoUpdateBehavior=0` 및 `.acf` 읽기 전용 미설정으로 자동 업데이트될 수 있으므로, 작업 전 `.acf`의 `buildid`가 `13530823`과 일치하는지 확인한다. 다르면 훅 대상 시그니처부터 재검증한다.
2. **핵심 훅 대상 유지:** 판정 후킹의 중심은 `IntiCreates.cNotecWorkBase.onJudgeMent`와 `IntiCreates.cFairyModeNotesManager`이며, 숫자 노트 등 특수 판정 예외(`noteType`, `noteTypeId`, `type`)를 누락하지 않는다.
3. **Prefix + Postfix 이중 방어:** `JudgeHooks`는 Prefix 실패 시 Postfix(`OnJudgeMentPostfix`)에서도 `OnJudgeParam`의 enum 필드를 순회해 강제 판정을 재시도한다.
4. **로그 폭주 방지:** 후킹/추출 실패 경로(`JudgeHooks.cs:204`, `717`)는 과도한 로그를 피하기 위해 조용히 실패하며, 상세 로그는 `debugmod` 설정으로 제어한다.
5. **실측/미확인 구분:** 인게임 동작을 직접 검증한 뒤에만 **미확인** 항목(예: DepotDownloader 다운그레이드 여부, 3·5절 항목)을 실제 사실로 갱신한다.
6. **GitHub 릴리스 DLL 직접 배포:** 릴리스 에셋에는 zip 압축본을 올리지 않고 빌드된 `.dll` 파일 자체를 개별 에셋으로 첨부한다(2026-12-01 사용자 지시).

## 빌드 · 테스트 · 실행

- **MSBuild 빌드 (구형 csproj, Visual Studio MSBuild 필요):**
  ```powershell
  msbuild "GRC judge\GRC judge.csproj" /p:Configuration=Release
  ```
- **원클릭 빌드 및 배포 스크립트:** `build.bat` (빌드 및 `Mods/` 복사 포함)
- **배포 경로:** `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\Mods\`
- **참조 어셈블리:** `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\GUNVOLT_RECORDS_Cychronicle_Data\Managed\`

## 상세 문서 라우팅 (docs/handover/)

| 문서 | 다루는 내용 |
| --- | --- |
| [environment-and-build.md](docs/handover/environment-and-build.md) | 저장소 메타데이터, AppID/Build ID, Mono 런타임, 빌드·배포 경로, GitHub 릴리스 규칙 |
| [hooks-and-rationale.md](docs/handover/hooks-and-rationale.md) | 설계 의도·우회 사유(Rationale), Melon 특성, Harmony 대상, 주요 소스 파일 목록 |
| [dead-ends-and-handover.md](docs/handover/dead-ends-and-handover.md) | 실패 이력(Dead Ends), `debugmod`/예외 처리 주의점, 다음 작업자 체크리스트 |
| [README.md](README.md) | 저장소 기본 안내 문서 |
| [ANALYSIS.md](GRC%20판정%20조작모드/ANALYSIS.md) | 기존 상세 분석 문서 모음 (`GRC 판정 조작모드/` 하위 8종 문서 진입점) |
