[한국어](../GRC%20판정%20조작모드/ANALYSIS.md) · [English](../GRC%20판정%20조작모드-en/ANALYSIS.md) · [日本語](../GRC%20판정%20조작모드-ja/ANALYSIS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ANALYSIS.md)

> 本文档为韩语原版的翻译。

# GRC judge 分析文档

本文档基于**代码层面对 `GRC judge` 模组的内部运行机制进行详细分析**。

## 0) 本地模式（Local Mode）概述

### 什么是本地模式？

本项目基于**本地模式**运行。本地模式具有以下含义：

- **本地执行环境**：通过 MelonLoader **直接在游戏进程内运行**的模组形式
  - 并非基于在线/云端，而是在用户的本地 PC 上运行
  - 与游戏可执行文件处于同一进程内存空间中
- **直接访问能力**：可**直接访问**游戏的程序集、内存和运行时状态
  - 通过 Harmony 对游戏方法进行 Hook/Patch
  - 通过反射（Reflection）查询与修改游戏对象的字段/属性/方法
  - 可对游戏场景与对象实例进行即时控制
- **持续性与实时性**
  - 模组在游戏运行时内始终保持激活并工作
  - 可对游戏事件（判定、场景切换等）作出**即时响应**
  - 不重启游戏无法修改配置/功能（需重启生效）

### 本地模式的优势

- **性能**：无网络开销 → 延迟最小化
- **可靠性**：直接读取游戏进程所持有的信息 → 数据可信度高
- **自由度**：在 Reflection/Harmony 能力范围内可自由打补丁和修改

### 本地模式的局限

- **可移植性**：需要安装 MelonLoader（通常无法用于在线游玩）
- **稳定性**：游戏版本或程序集结构变化时模组兼容性会被破坏
- **访问限制**：受限于运营方政策或安全机制，可能无法使用模组

## 1) 模组概述

- **平台/加载器**：MelonLoader
- **补丁框架**：Harmony
- **目标游戏**：`INTI CREATES / GUNVOLT RECORDS Cychronicle`
- **运行模式**：本地模式（直接在游戏进程内执行）
- **核心目标**
  - Hook 游戏的“判定处理”路径以观察判定信息（统计收集）
  - 必要时将判定结果强制替换为指定值（默认：`Perfect`）

## 2) 入口点与初始化流程

### 2.1 MelonLoader 入口

- 程序集特性：
  - 在 `Properties/AssemblyInfo.cs` 中声明了 `MelonInfo` 和 `MelonGame`，供加载器匹配游戏与模组。

### 2.2 初始化：`GRCJudgeMod.OnInitializeMelon()`

初始化阶段执行的操作：

- 创建 MelonPreferences 配置
  - 分类：`GRCJudge`
  - 条目：`debugmod`（`bool`）
- 创建 Harmony 实例：`"GRC.judge"`
- 启动**等待游戏程序集（`Assembly-CSharp`）加载的协程**
- **自动启用判定修改**
  - 调用 `ForceAllPerfect()` → 内部调用 `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)`

重点说明：

- 该模组并非仅做“观察”，在初始化时**默认即开启替换（强制 Perfect）**功能。

## 3) Hook（补丁）位置

### 3.1 目标程序集

在本地模式下，目标是**运行时加载的程序集**。

- 从 `AppDomain.CurrentDomain.GetAssemblies()` 中查找名为 `Assembly-CSharp` 的程序集。
  - `Assembly-CSharp.dll` 是 Unity 游戏 C# 脚本的编译产物
  - 随游戏启动被加载进内存
- 由于程序集查找可能会被重复执行，建议进行**缓存**（当前代码中的可优化点）

### 3.2 目标类型/方法

Harmony 补丁的核心目标：

- **类型**：`IntiCreates.cNotecWorkBase`
  - 推测为音符（Note）处理的基类
  - 所有音符判定大概率都会经过此类的方法
- **方法**：`onJudgeMent`（实例方法，同时查找 public/non-public）
  - 判定处理的核心方法
  - 通过 Postfix Hook 观察判定信息
  - 通过 Prefix Hook 修改判定值

### 3.3 Harmony 补丁机制

```csharp
// 预期补丁代码结构
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
var targetMethod = targetType.GetMethod("onJudgeMent", 
    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

harmony.Patch(
    targetMethod,
    prefix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPrefix)),
    postfix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPostfix))
);
```

**Prefix** 的作用：
- 在原方法**执行前**调用
- 可预先修改判定值，或根据条件**跳过执行**（`__runOriginal = false`）

**Postfix** 的作用：
- 在原方法**执行后**调用
- 可观察并记录最终判定结果
- 不可修改返回值（只读）

补丁方式：

- Prefix：`JudgeHooks.OnJudgeMentPrefix`
- Postfix：`JudgeHooks.OnJudgeMentPostfix`

设计意图：

- `onJudgeMent` 极可能处于音符判定处理的核心位置，
- 假设参数中会传入 `OnJudgeParam`（或类似结构体/类），并对其进行修改和观察。

## 4) 判定修改（强制 Perfect）机制

### 4.1 修改开关

- `JudgeHooks` 内部静态状态：
  - `enableJudgeManipulation`（`bool`）
  - `forcedJudgeGrade`（`JudgeGrade?`）

配置 API：

- `JudgeHooks.SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null)`

### 4.2 排除修改对象：跳过 `num` 判定

判定修改并非应用于所有判定。

- 若 `IsNumJudgment(onJudgeParam, onJudgeParamType)` 返回 `true`，则跳过修改与监控。
- 实现中会搜索 `OnJudgeParam` 对象上的以下候选字段/属性，检查其字符串是否包含 `NUM`：
  - `noteType`、`noteTypeId`、`type` 系列（含大小写与下划线变体）

含义（推测）：

- 可能存在如“数字音符/数字判定”等采用不同于普通判定体系处理的情况，因此将其作为例外排除。

### 4.3 Prefix 修改：`OnJudgeMentPrefix`

策略：

1. 从 `__args` 中查找看似 `OnJudgeParam` 的参数。
   - 条件：`Name == "OnJudgeParam"`、`FullName` 包含 `"OnJudgeParam"`，或 `Name` 同时包含 `"Judge"` 和 `"Param"`
2. 若为 `num` 判定则立即返回
3. 广泛搜索 `OnJudgeParam` 内部看似“判定类型/结果”的字段/属性，并注入强制判定值。

搜索候选（字段/属性名）：

- `judgeType`、`type`、`result`、`judge`、`grade`、`judgeGrade`、`judgeResult` 等多种变体

注入方式：

- 若目标为 **Enum**：
  - 通过与强制等级字符串（如 `PERFECT`）的精确/部分匹配查找枚举值并设置
  - 将匹配范围扩展至 `JUDGE_PERFECT`、`TYPE_PERFECT`、`E_PERFECT` 等可能模式
- 若目标为 **int**：
  - 通过内部映射注入：
    - `Perfect=0`、`Great=1`、`Good=2`、`Miss=3`

含义：

- 游戏内部的判定枚举/整数表示可能与本项目的 `JudgeGrade` 不完全一致，
  - 因此采用“基于名称匹配”+“部分匹配”+“整数映射”的三重防护来尝试强制判定。

### 4.4 Postfix 修改：`OnJudgeMentPostfix`

Postfix 同样执行两项操作：

- **(A) 二次修改**：为防止 Prefix 失败，再次遍历 `OnJudgeParam` 的所有枚举字段，查找类似 `PERFECT`（或强制值）的枚举项并赋值
- **(B) 监控**：从 `OnJudgeParam.judgeType` 提取判定等级并累加到统计数据中

## 5) 判定监控（统计累计）结构

### 5.1 数据模型

- `JudgeGrade`（`Perfect/Great/Good/Miss`）
- `JudgeResult`
  - `Grade`
  - `TimeDifference`（采样单位差值，绝对值）
  - `IsEarly`（是否提前按下）
- `JudgeStatistics`
  - `Dictionary<JudgeGrade, int> counts`
  - `AddJudge`、`GetCount`、`GetTotalCount`
  - `GetAccuracy()` = `(Perfect + Great) / Total * 100`

### 5.2 累计流程

- `GRCJudgeMod` 持有静态 `JudgeStatistics`
  - 通过 `GRCJudgeMod.GetStatistics()` 访问
- 当 `JudgeHooks.OnJudgeMentPostfix` 解析出判定时：
  - `new JudgeResult(...)`
  - `GRCJudgeMod.GetStatistics().AddJudge(result)`

当前代码中的时间/early 信息：

- `OnJudgeMentPostfix` 会扫描 `OnJudgeParam` 内部的字段名：
  - 含 `time/diff/delta` 关键词的字段用作 `timeDifference` 候选
  - 含 `early/before` 关键词的字段用作 `isEarly` 候选
- 不过由于不同游戏版本的字段名/类型可能变化，属于“尽力提取（best-effort）”。

## 6) 自动演奏（Reflection）控制

### 6.1 实例搜索

- 在场景初始化时（`OnSceneWasInitialized`）：
  - 若场景名称包含 `FairyMode`、`PlayMovie`、`Play`
  - 获取 `IntiCreates.cFairyModeNotesManager` 类型
  - 通过反射调用 `UnityEngine.Object.FindObjectOfType<T>()` 查找实例

### 6.2 控制/查询

- 启用/禁用：
  - 通过反射查找并调用 `setIsAutoPlay(bool)` 方法
- 状态查询：
  - 通过反射读取 `mIsCurrentAutoPlay` 字段

当前限制：

- 虽然已有 API，但当前项目中**尚未实现调用它的快捷键/命令/UI**。

## 7) 日志/调试模式观察点

- 虽然存在 `debugmod` 配置，
  - `JudgeHooks.OnJudgeMentPostfix` 会用 `DebugMod` 控制部分日志。
- 而 `JudgeHooks.JudgePostfix` 则始终通过 `MelonLogger.Msg(...)` 输出判定日志。

分析：

- 这可能是过去从通用 Hook（`JudgePrefix/JudgePostfix`）迁移到 `onJudgeMent` 专用 Hook（`OnJudgeMentPrefix/OnJudgeMentPostfix`）过程中，日志策略未完全统一而遗留的痕迹。
- 实际上当前 `GRCJudgeMod` 并未使用 `JudgePrefix/JudgePostfix` 打补丁，仅对 `OnJudgeMentPrefix/OnJudgeMentPostfix` 打补丁。

## 8) 潜在失效点（风险）

- **类型/方法重命名**：若 `IntiCreates.cNotecWorkBase.onJudgeMent` 被重命名或签名变更，Hook 将失败
- **`OnJudgeParam` 结构变更**：
  - `judgeType` 字段被移除或改名会导致提取失败
  - 枚举值名称与 `PERFECT` 完全不同会导致名称匹配失败
- **整数映射不一致**：
  - 若 `Perfect=0` 等映射与游戏内部不一致，可能导致错误替换
- **性能/日志过多**：
  - 判定发生频率极高，日志过多会导致帧率下降或日志文件膨胀

## 9) 改进建议（后续方向）

- **提供开关功能**
  - 将强制 Perfect 开关、强制等级选择（`Perfect/Great/Good/Miss`）以及自动演奏开关绑定到快捷键或控制台命令
- **统一日志策略**
  - 将所有判定日志统一受 `debugmod` 控制或进行限频（rate-limit）
- **稳定判定提取**
  - 仅探索一次并缓存 `OnJudgeParam` 的实际字段名，避免每次全量扫描
  - 按游戏版本拆分映射表（类型名/字段名/枚举名），便于维护
- **控制替换范围**
  - 支持配置化排除除 `num` 之外的特定音符类型或场景（如长按音符 Tick 等）

## 10) 参考文件映射

- 模组入口/初始化：`GRC judge/GRCJudgeMod.cs`
- Hook/修改/解析逻辑：`GRC judge/JudgeHooks.cs`
- 数据模型：`GRC judge/JudgeGrade.cs`、`GRC judge/JudgeResult.cs`、`GRC judge/JudgeStatistics.cs`
- MelonLoader 程序集特性：`GRC judge/Properties/AssemblyInfo.cs`

## 11) 本地模式的数据流

### 11.1 游戏启动 → 模组初始化 → 应用 Hook

```text
[游戏启动]
    ↓
[MelonLoader 初始化]
    ↓
[调用 GRCJudgeMod.OnInitializeMelon()]
    ├─ 创建 MelonPreferences
    ├─ 创建 Harmony 实例
    └─ 启动等待 Assembly-CSharp 加载的协程
         ↓
    [Assembly-CSharp 已加载]
         ↓
    [应用 Harmony 补丁]
         └─ 对 onJudgeMent 添加 Prefix/Postfix Hook
              ↓
    [开始游戏游玩]
```

### 11.2 游玩过程中的判定处理

```text
[玩家判定音符]
    ↓
[调用 onJudgeMent() 方法]
    ↓
[执行 Prefix Hook]
    ├─ 查找 OnJudgeParam
    ├─ 检查是否排除 NUM 判定
    └─ 启用修改时 → 强制注入判定值
         ↓
[执行原始 onJudgeMent()]
    └─ 游戏逻辑按（被强制后的）判定值计算分数/特效
         ↓
[执行 Postfix Hook]
    ├─ 二次修改 (Fallback)
    └─ 累计判定统计
         ↓
[界面输出判定结果]
```

### 11.3 本地模式优缺点总结

**优点**：
- **实时响应**：判定发生瞬间修改数值 → 直接反映到游戏逻辑
- **统计可信度高**：直接从游戏内存提取 → 数据准确
- **自由度高**：可通过 Reflection/Harmony 访问几乎所有所需元素
- **支持离线**：无需网络即可独立运行

**缺点**：
- **稳定性较脆弱**：游戏更新导致字段名/方法名变化时模组失效
- **可移植性受限**：依赖 MelonLoader（可能无法与在线模式共存）
- **政策风险**：游戏运营方可能禁止使用模组
- **性能开销**：反射与日志处理可能引发掉帧

## 12) 本地模式调试与日志策略

### 12.1 使用 `MelonLogger`

```csharp
// 基础日志
MelonLogger.Msg("检测到判定: " + judgeGrade);

// 警告/错误
MelonLogger.Warning("未找到目标修改字段");
MelonLogger.Error("解析 OnJudgeParam 失败");
```

在本地模式下，这些日志会写入**控制台**以及 **MelonLoader 日志文件**（`MelonLoader.log`）。

### 12.2 使用 `debugmod` 设置

```csharp
if (debugmod.Value)  // 从 MelonPreferences 读取的 bool
{
    // 输出详细调试日志
    MelonLogger.Msg($"[DEBUG] OnJudgeParam 结构: {onJudgeParamType.FullName}");
    MelonLogger.Msg($"[DEBUG] 字段列表: {string.Join(", ", fieldNames)}");
}
```

用户在 MelonLoader 配置中开启 `debugmod` 时输出详细信息。

### 12.3 应对日志过多问题

由于本地模式可能影响游戏性能：

- **不要每次判定都打日志**：仅在需要时选择性输出
- **限频（rate-limiting）**：每隔固定间隔仅输出一次日志
- **汇总统计**：仅在回合结束后输出总体统计

```csharp
// 示例：每 100 次判定输出一次日志
if (judgeCount % 100 == 0)
    MelonLogger.Msg($"已处理判定数: {judgeCount}");
```

## 13) 类型/方法查找的稳定性

### 13.1 基于反射查找的局限

本地模式通过 Reflection 查找运行时类型：

```csharp
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
if (targetType == null)
{
    MelonLogger.Error("未找到类型: 游戏版本可能已更新");
    return;
}
```

**失效场景**：
- 游戏更新后重命名了 `IntiCreates.cNotecWorkBase` 类
- 移除或重命名了 `onJudgeMent` 方法
- 修改了方法签名（增减参数）

### 13.2 应对字段名变更

当前代码通过**宽泛的字段名搜索**进行部分兼容：

```csharp
// 搜索候选: judgeType, type, result, judge, grade, judgeGrade, ...
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))
    {
        // 推测该字段为判定目标
        targetField = field;
        break;
    }
}
```

但这并非**完整解决方案**，在游戏架构发生重大变动时仍会失效。

### 13.3 建议进行版本管理

建议维护游戏与模组之间的版本兼容映射：

```text
GRC judge Mod v1.0 → 兼容 GUNVOLT RECORDS Cychronicle v1.0~1.2
GRC judge Mod v2.0 → 兼容 GUNVOLT RECORDS Cychronicle v1.3+
```

## 14) 实现本地模式时的注意事项

### 14.1 内存稳定性

- **重复反射调用**：每次判定都搜索字段会增加 GC 压力 → **必须缓存**
- **字段访问权限**：私有字段需要 `BindingFlags.NonPublic`
- **实例生命周期**：对象被 GC 回收后引用会失效 → 始终做 null 检查

### 14.2 并发与重入（Reentrancy）

- 在 Harmony Postfix 中调用其他被 Harmony 补丁过的方法可能引发问题
- 在判定处理期间调用游戏 API 时需考虑稳定性

```csharp
// 风险：可能引发死循环
[HarmonyPostfix]
public static void Postfix(OnJudgeParam param)
{
    if (param.judgeType != JudgeGrade.Perfect)
    {
        param.judgeType = JudgeGrade.Perfect;  // → 是否会再次触发 onJudgeMent？
    }
}
```

### 14.3 异常处理

Prefix/Postfix 中未捕获的异常可能导致整个游戏崩溃，因此必须加上 `try-catch`：

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    try
    {
        // Hook 逻辑
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Hook 执行出错: {ex.Message}\n{ex.StackTrace}");
    }
}
```

## 15) 本地模式测试与验证策略

### 15.1 功能测试

**判定修改验证**：
- 强制 Perfect 后确认游戏内显示 `"Perfect"`
- 确认分数计算是否正常
- 确认 `NUM` 判定是否被正确排除

**统计收集验证**：
- 回合结束后通过 `GetStatistics()` 检查统计数据
- 确认是否与人工计数的判定数量一致

### 15.2 稳定性测试

- **长时间游玩**：监控内存泄漏与 GC 压力
- **版本兼容性**：游戏更新后验证模组是否正常
- **异常处理**：模拟异常场景（null 字段、意外枚举值等）

### 15.3 日志分析

在 MelonLoader 日志中确认以下项目：

```text
[日志分析检查清单]
- onJudgeMent Hook 是否成功
- OnJudgeParam 解析是否成功
- 字段/属性搜索结果
- 被强制后的判定值
- 统计累计确认
- 是否发生错误/异常
```

---

本文档是说明基于**本地模式**的 GRC judge 模组基础结构的核心分析文档。更多详细内容请参阅以下文档：

- [ARCHITECTURE.md](ARCHITECTURE.md) - 架构详细分析
- [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md) - 性能优化技巧
- [TROUBLESHOOTING.md](TROUBLESHOOTING.md) - 故障排查与调试
- [API_REFERENCE.md](API_REFERENCE.md) - API 参考手册
- [ADVANCED_PATTERNS.md](ADVANCED_PATTERNS.md) - 高级模式与扩展性
- [STATISTICS_GUIDE.md](STATISTICS_GUIDE.md) - 统计分析指南
- [ROADMAP.md](ROADMAP.md) - 改进路线图与后续方向
