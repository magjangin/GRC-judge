[한국어](../GRC%20판정%20조작모드/API_REFERENCE.md) · [English](../GRC%20판정%20조작모드-en/API_REFERENCE.md) · [日本語](../GRC%20판정%20조작모드-ja/API_REFERENCE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/API_REFERENCE.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - API 参考手册

本文档完整整理了 **GRC Judge Mod 的公开 API、类与方法**。

## 1) `GRCJudgeMod` 类

### 说明
MelonLoader 模组的主入口点。负责模组初始化、统计管理与全局状态控制。

### 主要方法

#### `GetStatistics()`

```csharp
/// <summary>
/// 返回当前的判定统计对象。
/// </summary>
/// <returns>JudgeStatistics 对象</returns>
public static JudgeStatistics GetStatistics() { }
```

**使用示例**：
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfectCount = stats.GetCount(JudgeGrade.Perfect);
int total = stats.GetTotalCount();
double accuracy = stats.GetAccuracy();  // (Perfect+Great)/Total*100
```

**注意事项**：
- `GetStatistics()` 返回的对象始终是同一个实例（单例）
- 在多线程环境下并发访问可能抛出异常
- 游戏卸载后访问可能为 null

---

#### `ForceAllPerfect()`

```csharp
/// <summary>
/// 将所有判定强制为 Perfect。
/// </summary>
public static void ForceAllPerfect() { }
```

**行为**：
- 调用 `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)`
- 之后的所有判定均被替换为 Perfect
- 不包括 `NUM` 判定

**使用示例**：
```csharp
// 在 OnInitializeMelon 中自动调用
GRCJudgeMod.ForceAllPerfect();

// 在随后的游玩过程中:
// - 所有音符判定 → 显示为 Perfect
// - 分数计算 → 按 Perfect 标准计算
```

---

### 主要字段

#### `debugmod` (`MelonPreferences_Entry<bool>`)

```csharp
private static MelonPreferences_Entry<bool> debugmod;
```

**说明**：是否启用调试模式

**默认值**：`false`

**修改方式**：
- MelonLoader 配置文件：修改 `MelonPreferences.cfg`
- 或通过代码：
  ```csharp
  // (当前代码中未暴露通过代码直接修改的接口)
  // 需要在 MelonPreferences 中直接修改
  ```

**用途**：日志过滤
```csharp
if (debugmod.Value)
{
    MelonLogger.Msg("[DEBUG] 详细信息");
}
```

---

## 2) `JudgeHooks` 类

### 说明
通过 Harmony Hook 游戏的判定方法，并对判定值进行修改或监控的核心类。

### 公开方法

#### `SetJudgeManipulation()`

```csharp
/// <summary>
/// 启用或禁用判定修改功能。
/// </summary>
/// <param name="enable">是否启用</param>
/// <param name="forcedGrade">要强制的判定等级 (null = 禁用)</param>
public static void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

**使用示例**：

```csharp
// 强制 Perfect（同时收集统计）
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);

// 强制 Great
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);

// 强制 Good
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Good);

// 禁用修改（仅收集统计）
JudgeHooks.SetJudgeManipulation(false);
```

**参数说明**：

| 参数 | 类型 | 说明 |
|------|------|------|
| `enable` | `bool` | `true` = 启用，`false` = 禁用 |
| `forcedGrade` | `JudgeGrade?` | 强制等级，`null` = 禁用 |

**副作用**：
- 即使设置为 `enable=false`，统计收集仍会继续
- 在游戏游玩过程中无法通过内置 UI 调用（需重启或外部调用）

---

#### `IsJudgeManipulationEnabled()`

```csharp
/// <summary>
/// 检查当前是否已启用判定修改。
/// </summary>
/// <returns>是否启用修改</returns>
public static bool IsJudgeManipulationEnabled() { }
```

**使用示例**：
```csharp
if (JudgeHooks.IsJudgeManipulationEnabled())
{
    MelonLogger.Msg("判定修改已启用");
}
```

---

#### `GetForcedJudgeGrade()`

```csharp
/// <summary>
/// 返回当前被强制的判定等级。
/// </summary>
/// <returns>强制等级，禁用时为 null</returns>
public static JudgeGrade? GetForcedJudgeGrade() { }
```

**使用示例**：
```csharp
var forced = JudgeHooks.GetForcedJudgeGrade();
if (forced.HasValue)
{
    MelonLogger.Msg($"强制判定: {forced.Value}");
}
```

---

### 内部方法（用于 Hook）

#### `OnJudgeMentPrefix()`

```csharp
/// <summary>
/// 在判定处理方法执行前调用的 Harmony Prefix。
/// 用于修改判定值。
/// </summary>
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args) { }
```

**职责**：
1. 查找 `OnJudgeParam` 对象
2. 检查是否为 `NUM` 判定
3. 启用修改时强制注入判定值

**调用频率**：每首曲目 100~500 次

---

#### `OnJudgeMentPostfix()`

```csharp
/// <summary>
/// 在判定处理方法执行后调用的 Harmony Postfix。
/// 执行回退二次修改与统计累计。
/// </summary>
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object __instance, object[] __args) { }
```

**职责**：
1. 再次确认 Prefix 结果（Fallback）
2. 提取判定信息
3. 累计到统计数据

**调用频率**：每首曲目 100~500 次

---

## 3) `JudgeGrade` 枚举

### 定义

```csharp
public enum JudgeGrade
{
    /// <summary>完美时机的判定</summary>
    Perfect = 0,
    
    /// <summary>良好时机的判定</summary>
    Great = 1,
    
    /// <summary>一般时机的判定</summary>
    Good = 2,
    
    /// <summary>漏掉的判定</summary>
    Miss = 3
}
```

### 使用示例

```csharp
// 比较各等级
JudgeGrade grade = JudgeGrade.Perfect;

if (grade == JudgeGrade.Perfect)
    MelonLogger.Msg("Perfect!");
else if (grade == JudgeGrade.Great)
    MelonLogger.Msg("Great!");
```

### 值转换

```csharp
// int → JudgeGrade
int value = 0;
var grade = (JudgeGrade)value;  // Perfect

// JudgeGrade → int
int intValue = (int)JudgeGrade.Perfect;  // 0

// 字符串 → JudgeGrade
var gradeFromString = Enum.Parse<JudgeGrade>("Perfect");  // JudgeGrade.Perfect
```

---

## 4) `JudgeResult` 类

### 定义

```csharp
public class JudgeResult
{
    /// <summary>判定等级</summary>
    public JudgeGrade Grade { get; set; }
    
    /// <summary>输入时机误差 (采样单位)</summary>
    public int TimeDifference { get; set; }
    
    /// <summary>是否提前按下</summary>
    public bool IsEarly { get; set; }
    
    /// <summary>判定发生时间</summary>
    public DateTime Timestamp { get; set; }
    
    /// <summary>音符类型 (例如: "NORMAL", "NUM")</summary>
    public string NoteType { get; set; }
    
    /// <summary>音符索引 (曲目内的序号)</summary>
    public int NoteIndex { get; set; }
}
```

### 属性详情

#### `Grade`

```csharp
public JudgeGrade Grade { get; set; }
```

- **类型**：`JudgeGrade`
- **范围**：`Perfect`、`Great`、`Good`、`Miss`
- **初始值**：`Perfect`（默认值）

#### `TimeDifference`

```csharp
public int TimeDifference { get; set; }
```

- **类型**：`int`
- **含义**：输入偏离准确时机的程度（采样单位）
- **范围**：通常为 `-50`~`+50`（因游戏而异）
- **符号**：负数 = 提前输入，正数 = 延后输入

**示例**：
```csharp
if (result.TimeDifference == 0)
    MelonLogger.Msg("精准时机！");
else if (Math.Abs(result.TimeDifference) < 10)
    MelonLogger.Msg("几乎精准");
```

#### `IsEarly`

```csharp
public bool IsEarly { get; set; }
```

- **类型**：`bool`
- **含义**：玩家是否早于准确时机输入
- **示例**：
  ```csharp
  if (result.IsEarly)
      MelonLogger.Msg("按早了");
  else
      MelonLogger.Msg("准时或按晚了");
  ```

#### `Timestamp`

```csharp
public DateTime Timestamp { get; set; }
```

- **类型**：`DateTime`
- **含义**：判定发生的时间点（游戏时间或系统时间）
- **用途**：按时间段分析判定表现

**示例**：
```csharp
var timestamp = result.Timestamp;
MelonLogger.Msg($"判定时间: {timestamp:HH:mm:ss.fff}");
```

---

## 5) `JudgeStatistics` 类

### 主要方法

#### `AddJudge()`

```csharp
/// <summary>
/// 将判定结果添加到统计数据中。
/// </summary>
/// <param name="result">要添加的判定结果</param>
public void AddJudge(JudgeResult result) { }
```

**使用示例**：
```csharp
var result = new JudgeResult 
{ 
    Grade = JudgeGrade.Perfect, 
    TimeDifference = 0 
};
GRCJudgeMod.GetStatistics().AddJudge(result);
```

**注意**：
- `NUM` 判定会被自动排除
- 多次添加相同结果会累计计数

---

#### `GetCount()`

```csharp
/// <summary>
/// 返回指定等级的判定数量。
/// </summary>
/// <param name="grade">要查询的等级</param>
/// <returns>判定数量</returns>
public int GetCount(JudgeGrade grade) { }
```

**使用示例**：
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfects = stats.GetCount(JudgeGrade.Perfect);      // 95
int greats = stats.GetCount(JudgeGrade.Great);          // 5
int goods = stats.GetCount(JudgeGrade.Good);            // 0
int misses = stats.GetCount(JudgeGrade.Miss);           // 0
```

**返回值**：大于等于 0 的整数

---

#### `GetTotalCount()`

```csharp
/// <summary>
/// 返回总判定数量。
/// </summary>
/// <returns>已累计的所有判定总数</returns>
public int GetTotalCount() { }
```

**使用示例**：
```csharp
int total = stats.GetTotalCount();  // 100
MelonLogger.Msg($"总判定数: {total}");
```

**公式**：
```text
GetTotalCount() = GetCount(Perfect) + GetCount(Great) 
                + GetCount(Good) + GetCount(Miss)
```

---

#### `GetAccuracy()`

```csharp
/// <summary>
/// 计算准确率。(Perfect + Great) / Total * 100
/// </summary>
/// <returns>准确率 (0~100)</returns>
public double GetAccuracy() { }
```

**使用示例**：
```csharp
double accuracy = stats.GetAccuracy();  // 95.0
MelonLogger.Msg($"准确率: {accuracy:F1}%");
```

**公式**：
```text
GetAccuracy() = (Perfect + Great) / Total * 100
```

**边界情况**：
```csharp
// 当 Total = 0 时
GetAccuracy();  // 返回 0.0 (或视实现可能为 NaN)

// 当全部为 Perfect 时
GetAccuracy();  // 返回 100.0
```

---

#### `Reset()`

```csharp
/// <summary>
/// 重置所有统计数据。
/// </summary>
public void Reset() { }
```

**使用示例**：
```csharp
var stats = GRCJudgeMod.GetStatistics();
stats.Reset();

// 重置后
stats.GetTotalCount();  // 0
stats.GetAccuracy();    // 0.0
```

**注意**：不可撤销

---

## 6) 扩展接口（规划中）

### 规划中的 API (v1.3.0 及以上)

```csharp
// 尚未实现
public interface IJudgeModifier
{
    JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context);
}

public static class JudgeHooks
{
    public static event EventHandler<JudgeResultEventArgs> OnJudgeProcessed;
}

public class JudgeResultEventArgs : EventArgs
{
    public JudgeResult Result { get; set; }
    public DateTime ProcessedAt { get; set; }
}
```

---

## 7) 按场景使用指南

### 场景 1：输出完整统计

```csharp
public static void PrintStatistics()
{
    var stats = GRCJudgeMod.GetStatistics();
    
    int perfectCount = stats.GetCount(JudgeGrade.Perfect);
    int greatCount = stats.GetCount(JudgeGrade.Great);
    int goodCount = stats.GetCount(JudgeGrade.Good);
    int missCount = stats.GetCount(JudgeGrade.Miss);
    int total = stats.GetTotalCount();
    
    MelonLogger.Msg("=== 判定统计 ===");
    MelonLogger.Msg($"Perfect: {perfectCount} ({perfectCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Great:   {greatCount} ({greatCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Good:    {goodCount} ({goodCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Miss:    {missCount} ({missCount*100.0/total:F1}%)");
    MelonLogger.Msg($"准确率:  {stats.GetAccuracy():F1}%");
}
```

### 场景 2：仅强制指定等级

```csharp
public static void SetJudgeMode(string mode)
{
    switch (mode.ToLower())
    {
        case "perfect":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
            MelonLogger.Msg("已启用强制 Perfect 模式");
            break;
            
        case "great":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
            MelonLogger.Msg("已启用强制 Great 模式");
            break;
            
        case "stats_only":
            JudgeHooks.SetJudgeManipulation(false);
            MelonLogger.Msg("统计收集模式 (已禁用修改)");
            break;
    }
}
```

### 场景 3：重置统计并重新开始

```csharp
public static void ResetAndPlayAgain()
{
    GRCJudgeMod.GetStatistics().Reset();
    JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
    
    MelonLogger.Msg("统计已重置并开启强制 Perfect 模式");
}
```

---

## 8) 错误处理

### 常见异常

| 异常 | 原因 | 解决方法 |
|------|------|----------|
| `NullReferenceException` | 模组未初始化 | 重启游戏 |
| `InvalidCastException` | 类型不匹配 | 检查类型 |
| `ArgumentOutOfRangeException` | 无效的 Grade 值 | 使用有效的枚举值 |
| `FieldAccessException` | 无法访问字段 | 检查权限/BindingFlags |

### 安全调用模式

```csharp
// ✅ 推荐: null 检查
var stats = GRCJudgeMod.GetStatistics();
if (stats != null)
{
    stats.AddJudge(result);
}

// ❌ 风险: 无 null 检查
GRCJudgeMod.GetStatistics().AddJudge(result);  // 可能引发空引用异常
```

---

**最后更新**：2026 年 1 月 5 日  
**API 版本**：1.0.0  
**兼容游戏**：GUNVOLT RECORDS Cychronicle v1.0~v1.2
