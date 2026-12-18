[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# GRC judge

A **MelonLoader mod** for `GUNVOLT RECORDS Cychronicle`.  
It hooks the game's judgment handling method with **Harmony** to collect judgment results (statistics), and in the current implementation the feature that **forces every judgment to Perfect** is enabled by default.

## Features

- **Judgment hooking**: Hooks `IntiCreates.cNotecWorkBase.onJudgeMent` in `Assembly-CSharp`
- **Judgment forcing (replacement)**: Finds `judgeType` (or a similar field/property) inside `OnJudgeParam` and **forces it to Perfect**
  - `num` judgments (presumably number-related judgments) are excluded from manipulation
- **Cumulative judgment statistics**: Accumulates `Perfect/Great/Good/Miss` counts (accuracy = ratio of Perfect+Great)
- **Autoplay toggle (reflection)**: Provides calls to `IntiCreates.cFairyModeNotesManager.setIsAutoPlay(bool)` and reading of the `mIsCurrentAutoPlay` field
  - Note: The current code has no "UI/hotkey that calls the toggle"; only the API exists.

## Requirements

- Windows
- Visual Studio 2019/2022 (including MSBuild)
- Target game: `GUNVOLT RECORDS Cychronicle`
- MelonLoader installed (a `MelonLoader` folder exists in the game folder)

## Installation (users)

1. Install MelonLoader for the game.
2. Put the built mod DLL (`GRC judge.dll`) into the `Mods` directory in the game folder.
   - e.g. `...\GUNVOLT RECORDS Cychronicle\Mods\GRC judge.dll`
3. Launch the game and confirm in the MelonLoader console/log that the mod has loaded.

## Build (developers)

This project references DLLs in the game installation path. Therefore, you must **first edit the paths to match the game installation path on your PC**.

- **`GRC judge/GRC judge.csproj`**
  - The `HintPath` entries point to `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\...` by default.
  - Change them to the game installation path in your environment.
- **`build.bat`**
  - Change the `GAME_PATH` variable to match your environment.

Build/deploy:

- Run `build.bat`
  - It performs a Debug build and copies the resulting DLL to `GAME_PATH\Mods\`.

## Settings

- MelonPreferences category: `GRCJudge`
- Entry: `debugmod` (bool)
  - `true`: Outputs debug logs (some judgment logs)
  - `false`: Minimizes debug logs

The location of the settings file may vary by MelonLoader version, but it is usually saved under `UserData` (e.g. `UserData/MelonPreferences.cfg`).

## How it works

- When the mod initializes (`OnInitializeMelon`):
  - It waits for `Assembly-CSharp` to load, then hooks `onJudgeMent`.
  - It **enables judgment manipulation automatically**, so by default every judgment is forced to `Perfect`.
- When certain play-related scenes load (`OnSceneWasInitialized`):
  - It finds the `cFairyModeNotesManager` instance and retries the autoplay/judgment manipulation processing.

## Notes / Disclaimer

- This mod can manipulate the game's judgment and is therefore **cheat-like in nature**. Using it in online/leaderboard/shared environments may lead to penalties.
- If a game update renames types/fields/methods, hooking may fail.
- Use this repository only as reverse engineering reference material for educational/research purposes.

## Documentation

- Analysis document: [`GRC 판정 조작모드-en/ANALYSIS.md`](GRC%20판정%20조작모드-en/ANALYSIS.md)
