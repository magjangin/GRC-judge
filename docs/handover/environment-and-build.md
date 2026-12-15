# 환경 · 버전 · 빌드 및 배포 (GRC judge)

> 작성일 2026-11-15 (최근 파일 기준 수정일: 2026-11-05).  
> 실제 게임 설치 폴더(Steam `.acf`, `UnityPlayer.dll`, `MelonLoader.dll`)와 프로젝트 파일을 읽어 정리했다.  
> **"실측"** 표시는 디스크에서 직접 읽은 값, **"미확인"**은 다음 세션에서 확인할 항목이다.

## 1. 저장소 메타데이터 및 기존 문서

- **프로젝트 종류:** 게임 모드 (GUNVOLT RECORDS Cychronicle 판정 모드)
- **git 원격:** `H:\local-repos\GRC`
- **최근 커밋:**
  - `0c92c84 Add GitHub Sponsors funding configuration`
  - `ae5a5df Initial commit`
- **먼저 읽을 기존 문서:**
  - [GRC 판정 조작모드\ADVANCED_PATTERNS.md](../../GRC%20판정%20조작모드/ADVANCED_PATTERNS.md)
  - [GRC 판정 조작모드\ANALYSIS.md](../../GRC%20판정%20조작모드/ANALYSIS.md)
  - [GRC 판정 조작모드\API_REFERENCE.md](../../GRC%20판정%20조작모드/API_REFERENCE.md)
  - [GRC 판정 조작모드\ARCHITECTURE.md](../../GRC%20판정%20조작모드/ARCHITECTURE.md)
  - [GRC 판정 조작모드\PERFORMANCE_OPTIMIZATION.md](../../GRC%20판정%20조작모드/PERFORMANCE_OPTIMIZATION.md)
  - [GRC 판정 조작모드\ROADMAP.md](../../GRC%20판정%20조작모드/ROADMAP.md)
  - [GRC 판정 조작모드\STATISTICS_GUIDE.md](../../GRC%20판정%20조작모드/STATISTICS_GUIDE.md)
  - [GRC 판정 조작모드\TROUBLESHOOTING.md](../../GRC%20판정%20조작모드/TROUBLESHOOTING.md)
  - [README.md](../../README.md)

## 2. 게임 버전 및 고정 여부

| 게임 | 설치 경로 | AppID | Steam Build ID (실측) | AutoUpdateBehavior | .acf 읽기 전용 |
| --- | --- | --- | --- | --- | --- |
| GUNVOLT RECORDS Cychronicle | `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle` | 2585040 | **13530823** | 0 | 아니오 |

- **고정 여부:** 고정 안 됨 — `AutoUpdateBehavior`가 `0`(항상 자동 업데이트)이고 `.acf`가 읽기 전용이 아니면 스팀이 게임을 업데이트할 수 있다. 업데이트되면 위 Build ID와 달라지므로 먼저 Build ID를 비교할 것.
- **DepotDownloader 다운그레이드:** 이 폴더에서 다운그레이드 기록은 찾지 못했다(**미확인**). 버전을 고정하려면 DepotDownloader로 위 Build ID의 매니페스트를 받아 두고, `.acf`를 읽기 전용으로 바꿔 업데이트를 막는다.

## 3. 런타임 백엔드 및 디컴파일 경로

- **GUNVOLT RECORDS Cychronicle:** Unity / **Mono** / Unity `2021.3.31f1` / x64 (실측)
  - 설치된 MelonLoader: `0.7.3.0 (net6)` (실측)
  - 참조 어셈블리: `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\GUNVOLT_RECORDS_Cychronicle_Data\Managed\`
- 모드/앱 프로젝트 `GRC judge\GRC judge.csproj` 타깃 프레임워크: `v4.7.2` (구형 csproj)
- 디컴파일본은 이 폴더에 없다. Mono는 `ilspycmd`로 `<Game>_Data/Managed/Assembly-CSharp.dll`을, Il2Cpp는 `MelonLoader/Il2CppAssemblies/`를 SignatureDumper로 덤프해서 본다.

## 4. 빌드 명령 및 배포 경로

- 솔루션: `GRC judge.sln`
- `GRC judge\GRC judge.csproj` (구형 csproj → Visual Studio MSBuild 필요):
  ```powershell
  msbuild "GRC judge\GRC judge.csproj" /p:Configuration=Release
  ```
  - 게임 경로 속성: `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle` (`-p:` 로 덮어쓸 수 있으면 다른 설치 경로로 빌드 가능)
- 빌드/배포 스크립트: `build.bat`
- 배포는 스크립트가 처리한다: `build.bat` (내용에 Mods 경로 복사 포함)
- 배포 위치: `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\Mods\`

## 5. GitHub 릴리스 배포 규칙

- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)
