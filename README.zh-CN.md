[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# GRC judge

这是一个用于 `GUNVOLT RECORDS Cychronicle` 的 **MelonLoader 模组**。  
它通过 **Harmony** Hook 游戏的判定处理方法来收集判定结果（统计），在当前实现中，**将所有判定强制为 Perfect** 的功能默认开启。

## 主要功能

- **判定 Hook**：Hook `Assembly-CSharp` 中的 `IntiCreates.cNotecWorkBase.onJudgeMent`
- **判定强制（替换）**：找到 `OnJudgeParam` 内部的 `judgeType`（或类似的字段/属性），**强制改为 Perfect**
  - `num` 判定（推测为与数字相关的判定）不在操作范围内
- **判定统计累计**：累计 `Perfect/Great/Good/Miss` 计数（准确率 = Perfect+Great 的比例）
- **自动演奏开关（反射）**：提供调用 `IntiCreates.cFairyModeNotesManager.setIsAutoPlay(bool)` 以及读取 `mIsCurrentAutoPlay` 字段的功能
  - 注意：当前代码中没有“调用该开关的 UI/热键”，只存在 API。

## 环境要求

- Windows
- Visual Studio 2019/2022（含 MSBuild）
- 目标游戏：`GUNVOLT RECORDS Cychronicle`
- 已安装 MelonLoader（游戏文件夹中存在 `MelonLoader` 文件夹）

## 安装（用户）

1. 为游戏安装 MelonLoader。
2. 将构建好的模组 DLL（`GRC judge.dll`）放入游戏文件夹的 `Mods` 目录。
   - 例）`...\GUNVOLT RECORDS Cychronicle\Mods\GRC judge.dll`
3. 启动游戏后，在 MelonLoader 控制台/日志中确认模组已加载。

## 构建（开发者）

本项目引用游戏安装路径中的 DLL。因此，需要**先按照你电脑上的游戏安装路径修改路径**。

- **`GRC judge/GRC judge.csproj`**
  - 各个 `HintPath` 默认指向 `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\...`。
  - 请改为你自己环境中的游戏安装路径。
- **`build.bat`**
  - 请根据你的环境修改 `GAME_PATH` 变量。

构建/部署：

- 运行 `build.bat`
  - 进行 Debug 构建后，将生成的 DLL 复制到 `GAME_PATH\Mods\`。

## 设置

- MelonPreferences 类别：`GRCJudge`
- 条目：`debugmod`（bool）
  - `true`：输出调试日志（部分判定日志）
  - `false`：尽量减少调试日志

设置文件的位置可能因 MelonLoader 版本而异，但通常保存在 `UserData` 下（例如 `UserData/MelonPreferences.cfg`）。

## 工作原理概要

- 模组初始化（`OnInitializeMelon`）时：
  - 等待 `Assembly-CSharp` 加载完成后 Hook `onJudgeMent`。
  - **自动启用判定操作**，默认将所有判定强制为 `Perfect`。
- 加载特定的游玩相关场景时（`OnSceneWasInitialized`）：
  - 查找 `cFairyModeNotesManager` 实例，并重试自动演奏/判定操作相关的处理。

## 注意事项 / 免责声明

- 本模组可以操纵游戏判定，因此具有**作弊（不正当行为）性质**。在在线/排行榜/共享环境中使用可能会带来不利后果。
- 如果游戏更新导致类型/字段/方法名称发生变化，Hook 可能会失败。
- 请仅将本仓库作为以教育/研究为目的的逆向工程参考资料使用。

## 文档

- 分析文档：[`GRC 판정 조작모드-zh-CN/ANALYSIS.md`](GRC%20판정%20조작모드-zh-CN/ANALYSIS.md)
