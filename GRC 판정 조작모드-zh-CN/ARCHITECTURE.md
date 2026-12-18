[한국어](../GRC%20판정%20조작모드/ARCHITECTURE.md) · [English](../GRC%20판정%20조작모드-en/ARCHITECTURE.md) · [日本語](../GRC%20판정%20조작모드-ja/ARCHITECTURE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ARCHITECTURE.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 架构详细分析

本文档对 GRC Judge 模组的**系统架构、组成部分与交互关系**进行详细分析。

## 1) 系统分层架构

```text
┌─────────────────────────────────────┐
│   MelonLoader Runtime Layer         │
│   (在游戏进程内运行)                  │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   GRC Judge Mod Layer               │
│  ┌──────────────┐   ┌─────────────┐ │
│  │ GRCJudgeMod  │   │ JudgeHooks  │ │
│  │ (初始化/统计) │   │ (Hook/修改) │ │
│  └──────────────┘   └─────────────┘ │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Harmony Patching Layer            │
│   (方法 Prefix/Postfix)             │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Assembly-CSharp Layer             │
│   (游戏程序集运行时)                  │
│  ┌──────────────┐   ┌─────────────┐ │
│  │cNotecWorkBase│   │OnJudgeParam │ │
│  │ (音符判定)    │   │ (判定数据)   │ │
│  └──────────────┘   └─────────────┘ │
└─────────────────────────────────────┘
```

## 2) 核心组件详解

### 2.1 `GRCJudgeMod`（入口点）

**职责**：
- 处理 MelonLoader 初始化 Hook
- 管理静态状态（统计、配置）
- 处理生命周期事件

**状态变量**：
```csharp
public class GRCJudgeMod : MelonMod
{
    private static JudgeStatistics statistics;
    private static bool initialized = false;
    private static Harmony harmony = null;
    
    public static JudgeStatistics GetStatistics() => statistics;
}
```

**初始化顺序**：
1. 注册 MelonPreferences
2. 创建 Harmony 实例
3. 等待程序集加载（协程）
4. 应用 Hook
5. 自动启用判定修改

### 2.2 `JudgeHooks`（Hook 核心）

**职责**：
- 定义 Harmony Prefix/Postfix
- 实现判定值修改逻辑
- 累计判定统计数据

**核心方法**：
```csharp
public class JudgeHooks
{
    // 判定修改开关
    private static bool enableJudgeManipulation = false;
    private static JudgeGrade? forcedJudgeGrade = null;
    
    // Prefix: 原方法执行前
    [HarmonyPrefix]
    public static void OnJudgeMentPrefix(object[] __args) { }
    
    // Postfix: 原方法执行后
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object[] __args) { }
}
```

### 2.3 数据模型

#### `JudgeGrade`（判定等级）
```csharp
public enum JudgeGrade
{
    Perfect = 0,
    Great = 1,
    Good = 2,
    Miss = 3
}
```

#### `JudgeResult`（判定结果）
```csharp
public class JudgeResult
{
    public JudgeGrade Grade { get; set; }        // 判定等级
    public int TimeDifference { get; set; }      // 时间误差 (采样数)
    public bool IsEarly { get; set; }            // 是否提前按下
    public DateTime Timestamp { get; set; }      // 判定时间戳
    public string NoteType { get; set; }         // 音符类型
}
```

#### `JudgeStatistics`（判定统计）
```csharp
public class JudgeStatistics
{
    private Dictionary<JudgeGrade, int> counts = new();
    
    public void AddJudge(JudgeResult result) { }
    public int GetCount(JudgeGrade grade) { }
    public int GetTotalCount() { }
    public double GetAccuracy() { }  // (Perfect+Great)/Total*100
    public void Reset() { }
}
```

## 3) 数据流（Data Flow）

### 3.1 判定处理整体流程

```text
[玩家输入]
      ↓
[游戏: 决定调用 onJudgeMent()]
      ↓
[执行 Harmony Prefix]
├─ 查找 OnJudgeParam
├─ 检查是否启用修改
└─ 强制注入判定值 (if enabled)
      ↓
[执行原始 onJudgeMent()]
└─ 游戏逻辑: 处理分数/特效/UI
      ↓
[执行 Harmony Postfix]
├─ 二次修改 (fallback)
└─ 累计统计
      ↓
[显示判定结果]
```

### 3.2 内存访问路径

```text
游戏实例
 └─ cNotecWorkBase (音符处理类)
     └─ onJudgeMent() 方法调用
         └─ OnJudgeParam 对象 (方法参数)
             ├─ judgeType (enum)      [修改目标]
             ├─ type (int)            [修改目标]
             ├─ timeDifference (int)  [提取目标]
             └─ isEarly (bool)        [提取目标]
```

### 3.3 反射搜索顺序

```text
1. 检查 Assembly-CSharp 是否已加载
2. 查找 IntiCreates.cNotecWorkBase 类型
3. 搜索 onJudgeMent 方法
   ├─ 尝试 Public 方法
   └─ 尝试 NonPublic 方法
4. 分析方法参数
   └─ 识别 OnJudgeParam 参数
5. 搜索 OnJudgeParam 内部字段
   ├─ 查找 judgeType 字段/属性
   ├─ 查找 timeDifference 字段
   └─ 查找 isEarly 字段
```

## 4) Harmony 补丁机制

### 4.1 补丁应用流程

```csharp
// 1. 获取目标方法
var targetMethod = targetType.GetMethod("onJudgeMent", flags);

// 2. 定义补丁方法
var prefixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPrefix)
);

var postfixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPostfix)
);

// 3. 应用补丁
harmony.Patch(
    targetMethod,
    prefix: prefixMethod,
    postfix: postfixMethod
);
```

### 4.2 Prefix 执行上下文

```text
[Harmony 调用原方法前]
    ↓
[捕获参数]
├─ __instance: 方法所属对象
├─ __args: 全部方法参数
├─ __originalMethod: 原方法信息
└─ __runOriginal: 是否执行原方法 (默认=true)
    ↓
[执行 JudgeHooks.OnJudgeMentPrefix()]
    ↓
[返回值]
├─ false: 跳过原方法
└─ true: 执行原方法 (默认)
```

### 4.3 Postfix 执行上下文

```text
[原方法执行完成后]
    ↓
[捕获参数]
├─ __instance: 方法所属对象
├─ __args: 方法参数
└─ __return: 原返回值 (ref)
    ↓
[执行 JudgeHooks.OnJudgeMentPostfix()]
    ↓
[不可修改返回值]
└─ __return 为只读
```

## 5) 字段修改算法

### 5.1 查找判定类型字段

```csharp
public static FieldInfo FindJudgeTypeField(Type paramType)
{
    var fields = paramType.GetFields(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    foreach (var field in fields)
    {
        // 1. 基于名称的匹配
        if (field.Name.ToLower().Contains("judge") && 
            field.Name.ToLower().Contains("type"))
            return field;
        
        // 2. 基于类型的匹配
        if (field.FieldType.IsEnum || field.FieldType == typeof(int))
        {
            // 检查枚举值是否与判定等级相似
            if (IsJudgeGradeEnum(field.FieldType))
                return field;
        }
    }
    
    return null;
}
```

### 5.2 枚举值匹配算法

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade targetGrade)
{
    var targetName = targetGrade.ToString().ToUpper();  // "PERFECT"
    var enumNames = Enum.GetNames(enumType);
    
    // 策略 1: 精确匹配
    var exactMatch = enumNames.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    if (exactMatch != null)
        return Enum.Parse(enumType, exactMatch);
    
    // 策略 2: 部分匹配 (JUDGE_PERFECT, TYPE_PERFECT 等)
    var partialMatches = enumNames.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)).ToList();
    
    if (partialMatches.Count == 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    // 策略 3: 选择第一个候选项 (存在歧义时)
    if (partialMatches.Count > 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    return null;  // 未找到
}
```

### 5.3 整数映射

```csharp
public static int ConvertJudgeGradeToInt(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => 0,
        JudgeGrade.Great => 1,
        JudgeGrade.Good => 2,
        JudgeGrade.Miss => 3,
        _ => -1
    };
}
```

## 6) 初始化生命周期

### 6.1 时间线

```text
[t=0] 游戏启动
     └─ MelonLoader 加载模组
         └─ 加载 GRCJudgeMod.cs
             └─ 实例化 GRCJudgeMod 类
                 └─ 调用 MelonMod.OnInitializeMelon()

[t=1] 注册 MelonPreferences
     └─ GRCJudge 分类
         └─ debugmod 条目

[t=2] 创建 Harmony 实例
     └─ ID: "GRC.judge"

[t=3] 启动等待 Assembly-CSharp 加载的协程
     └─ while (!AssemblyLoaded("Assembly-CSharp"))
         yield return null;

[t=4~200] 游戏场景加载，Assembly-CSharp 载入内存
     └─ 协程持续检测

[t=201] 检测到 Assembly-CSharp 已加载
     └─ 协程结束
         └─ 调用 JudgeHooks.ApplyPatch(harmony)
             └─ 应用 Harmony 补丁

[t=202] 自动启用判定修改
     └─ 调用 ForceAllPerfect()
         └─ JudgeHooks.SetJudgeManipulation(true, Perfect)

[t=203~] 正常游玩
     └─ 每次判定触发 Prefix/Postfix
```

## 7) 静态状态管理（Static State）

### 7.1 全局状态变量

```csharp
// GRCJudgeMod
public static class GRCJudgeMod
{
    private static JudgeStatistics statistics;            // 全局统计
    private static MelonPreferences_Entry<bool> debugmod; // 调试模式
    private static bool initialized = false;              // 初始化完成标志
}

// JudgeHooks
public class JudgeHooks
{
    private static bool enableJudgeManipulation = false;        // 启用修改
    private static JudgeGrade? forcedJudgeGrade = null;         // 强制等级
    private static Type cachedOnJudgeParamType = null;          // 缓存
    private static Dictionary<Type, FieldInfo[]> fieldCache;    // 字段缓存
}
```

### 7.2 状态同步问题

**问题**：在多线程环境下访问静态状态

```csharp
// ❌ 不安全
private static JudgeStatistics statistics;
public static void AddJudge(JudgeResult result)
{
    statistics.AddJudge(result);  // 可能发生竞态条件
}

// ✅ 安全
private static readonly object lockObject = new();
public static void AddJudge(JudgeResult result)
{
    lock (lockObject)
    {
        statistics.AddJudge(result);
    }
}
```

## 8) 错误处理策略

### 8.1 分层错误处理

```text
[Reflection 错误]
├─ Type not found
├─ Method not found
├─ Field not found
└─ → Fallback: 后续进行广范围搜索尝试

[Prefix 错误]
├─ ArgumentException (无对应枚举值)
├─ FieldAccessException (无法访问)
└─ → 继续执行 (运行原方法)

[Postfix 错误]
├─ Null reference
├─ Type cast error
└─ → 仅记录日志 (不影响游戏)

[统计累计错误]
├─ Enum 解析失败
└─ → 归入未分类条目
```

### 8.2 异常处理骨架

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    try
    {
        var onJudgeParam = FindOnJudgeParam(__args);
        if (onJudgeParam == null) return;
        
        if (IsNumJudgment(onJudgeParam)) return;  // 排除特殊情况
        
        if (enableJudgeManipulation)
        {
            ManipulateJudgeType(onJudgeParam);
        }
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Prefix 错误: {ex.Message}");
        // 游戏流程继续
    }
}
```

## 9) 性能考量

### 9.1 重复调用开销

**判定频率**：通常每首曲目 100~500 次判定
→ Prefix/Postfix 合计调用 1,000 次以上

**高开销操作**：
- ❌ 每次调用 `Type.GetFields()`（开销极大）
- ❌ 每次调用 `Enum.Parse()`（较慢）
- ❌ 每次执行字符串搜索（分配与开销）

### 9.2 缓存策略

```csharp
private static Dictionary<Type, FieldInfo> fieldCache = new();

public static FieldInfo GetJudgeTypeField(Type paramType)
{
    // 第 1 步: 检查缓存
    if (fieldCache.TryGetValue(paramType, out var cached))
        return cached;
    
    // 第 2 步: 搜索 (仅首次调用时执行)
    var field = SearchForField(paramType, "judgeType");
    
    // 第 3 步: 写入缓存
    if (field != null)
        fieldCache[paramType] = field;
    
    return field;
}
```

### 9.3 内存影响

```text
统计存储:
- JudgeStatistics: ~100 bytes (4 个 int)
- 100 次判定: 100 * JudgeResult 大小
- JudgeResult: ~50 bytes
- 总内存: ~5KB (每首曲目)

缓存:
- fieldCache: Type → FieldInfo 字典
- 最多 ~1KB (每款游戏 1~2 个 Type)

日志缓冲区:
- 磁盘文件: ~1MB/小时 (high verbosity)
```

---

本架构旨在兼顾**稳定性、可扩展性与性能**的平衡。
