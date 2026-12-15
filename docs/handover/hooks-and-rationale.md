# 설계 의도 · 훅 시그니처 및 주입 파이프라인 (GRC judge)

> `IntiCreates.cNotecWorkBase.onJudgeMent`를 후킹해 판정 통계를 모으고 기본값으로 모든 판정을 Perfect로 강제하며, 기록 저장은 차단한다.

## 1. 설계 의도와 우회 사유 (Rationale)

코드 주석과 기존 문서에서 작성자가 남긴 의도·주의 문장을 그대로 옮겼다(파일:줄).

- `GRC 판정 조작모드\ANALYSIS.md:81` — Harmony Patching의 핵심 대상:
- `GRC 판정 조작모드\ANALYSIS.md:83` — 타입**: `IntiCreates.cNotecWorkBase`
- `GRC 판정 조작모드\ANALYSIS.md:84` — 노트(Note) 처리의 기본 클래스로 추정
- `GRC 판정 조작모드\ANALYSIS.md:143` — `noteType`, `noteTypeId`, `type` 계열(대소문자/언더스코어 변형 포함)
- `GRC 판정 조작모드\ANALYSIS.md:218` — `IntiCreates.cFairyModeNotesManager` 타입을 얻고
- `GRC 판정 조작모드\ANALYSIS.md:389` — 게임 업데이트에서 `IntiCreates.cNotecWorkBase` 클래스 이름 변경
- `GRC 판정 조작모드\ANALYSIS.md:422` — ) 로컬 모드 구현 시 주의점
- `GRC 판정 조작모드\ANALYSIS.md:501` — 이 문서는 **로컬 모드** 기반 GRC judge 모드의 기본 구조를 설명하는 핵심 분석 문서입니다. 더 상세한 내용은 다음 문서들을 참고하세요:
- `GRC judge\GRCJudgeMod.cs:142` — cNotecWorkBase의 onJudgeMent 메서드 검색 및 후킹
- `GRC judge\GRCJudgeMod.cs:197` — cFairyModeNotesManager 인스턴스 찾기
- `GRC judge\JudgeHooks.cs:388` — noteType, noteTypeId, type 등의 필드에서 num 확인

## 2. 핵심 훅 시그니처와 주입 파이프라인

- **Melon 특성:**
  - `"INTI CREATES", "GUNVOLT RECORDS Cychronicle"`
  - `typeof(GRC_judge.GRCJudgeMod), "GRC judge", "1.0.0", "GRC2"`
- **Harmony 대상(소스에서 수집):**
  - `Manual: UnityEngine.Object"FindObjectOfType", new Type[] { })`
- **주요 소스 파일(큰 순):**
  - `GRC judge\JudgeHooks.cs`
  - `GRC judge\JudgeRecordBlockHook.cs`
  - `GRC judge\GRCJudgeMod.cs`
  - `GRC judge\JudgeStatistics.cs`
  - `GRC judge\Properties\AssemblyInfo.cs`
  - `GRC judge\JudgeResult.cs`
  - `GRC judge\JudgeGrade.cs`
