[한국어](../GRC%20판정%20조작모드/PERFORMANCE_OPTIMIZATION.md) · [English](../GRC%20판정%20조작모드-en/PERFORMANCE_OPTIMIZATION.md) · [日本語](../GRC%20판정%20조작모드-ja/PERFORMANCE_OPTIMIZATION.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/PERFORMANCE_OPTIMIZATION.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 性能优化指南

本文档介绍在本地模式环境下的**性能优化技巧、瓶颈分析与调优策略**。

## 1) 性能瓶颈分析

### 1.1 主要瓶颈点

#### Reflection 调用（开销最高）

```csharp
// ❌ 低效: 每次判定都查找类型
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");  // 每次都查！
    var type = assembly.GetType("IntiCreates.cNotecWorkBase");         // 每次都查！
    var fields = type.GetFields();                                     // 每次都查！
}
```

**性能影响**：~10–50ms/次调用（1,000 次判定 = 10–50 秒）

#### `Enum.Parse()` 调用（开销较高）

```csharp
// ❌ 低效: 每次判定都执行 Parse
object result = Enum.Parse(enumType, "PERFECT");
```

**性能影响**：~1–5ms/次调用（1,000 次判定 = 1–5 秒）

#### 字符串搜索（中等开销）

```csharp
// ❌ 低效: 遍历所有字段 + 部分匹配
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))  // 字符串运算
    {
        // ...
    }
}
```

**性能影响**：~0.1–1ms/次调用

#### 日志记录（单次较低但会累计）

```csharp
// ❌ 低效: 每次判定都打日志
MelonLogger.Msg($"Judge: {grade} at {DateTime.Now}");  // 1,000 次判定 = 1,000 条日志
```

**性能影响**：~0.01–0.1ms/次调用，但累计后影响显著

### 1.2 基准估算

```text
初始化 (1 次):
├─ 等待 Assembly 加载: ~1–5 秒 (游戏启动时)
├─ Type 搜索: ~50ms
└─ 应用补丁: ~100ms

游玩过程 (1,000 次判定):
├─ Prefix 调用: 1,000 * 5ms = 5 秒
├─ Postfix 调用: 1,000 * 10ms = 10 秒
├─ 统计累计: 1,000 * 0.1ms = 0.1 秒
└─ 日志输出: 1,000 * 0.1ms = 0.1 秒
总计: ~15 秒开销 (可观察到明显掉帧)
```

## 2) Reflection 缓存策略

### 2.1 程序集缓存

```csharp
public class ReflectionCache
{
    private static Assembly cachedAssembly = null;
    
    public static Assembly GetCSharpAssembly()
    {
        if (cachedAssembly != null)
            return cachedAssembly;
        
        cachedAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
        
        return cachedAssembly;
    }
}

// 用法: 每次调用先检查缓存
var assembly = ReflectionCache.GetCSharpAssembly();
```

**性能提升**：10–50ms → 0.001ms（提升 50,000 倍）

### 2.2 类型缓存

```csharp
private static Type cachedOnJudgeParamType = null;

public static Type GetOnJudgeParamType()
{
    if (cachedOnJudgeParamType != null)
        return cachedOnJudgeParamType;
    
    var assembly = ReflectionCache.GetCSharpAssembly();
    cachedOnJudgeParamType = assembly?.GetType("IntiCreates.cNotecWorkBase");
    
    return cachedOnJudgeParamType;
}
```

**性能提升**：10–20ms → 0.001ms

### 2.3 字段信息缓存

```csharp
private static Dictionary<Type, Dictionary<string, FieldInfo>> fieldCache = 
    new Dictionary<Type, Dictionary<string, FieldInfo>>();

public static FieldInfo GetCachedField(Type type, string fieldName)
{
    // 第 1 步: 检查按 Type 划分的缓存
    if (!fieldCache.TryGetValue(type, out var typeCache))
    {
        typeCache = new Dictionary<string, FieldInfo>();
        fieldCache[type] = typeCache;
    }
    
    // 第 2 步: 检查按字段名划分的缓存
    if (typeCache.TryGetValue(fieldName, out var field))
        return field;
    
    // 第 3 步: 查找 (仅首次调用时)
    field = type.GetField(fieldName, 
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    
    if (field != null)
        typeCache[fieldName] = field;
    
    return field;
}
```

**使用示例**：
```csharp
var judgeTypeField = GetCachedField(onJudgeParamType, "judgeType");
var value = judgeTypeField?.GetValue(onJudgeParam);
```

**性能提升**：5–10ms → 0.01ms

### 2.4 预构建 Enum 值缓存

```csharp
private static Dictionary<Type, Dictionary<string, object>> enumValueCache = 
    new Dictionary<Type, Dictionary<string, object>>();

public static void PreBuildEnumCache(Type enumType)
{
    if (enumValueCache.ContainsKey(enumType))
        return;
    
    var cache = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    
    foreach (var name in Enum.GetNames(enumType))
    {
        var value = Enum.Parse(enumType, name);
        cache[name] = value;
        
        // 将 Perfect 和 PERFECT 均映射到相同值
        cache[name.ToUpper()] = value;
        cache[name.ToLower()] = value;
    }
    
    enumValueCache[enumType] = cache;
}

public static object GetEnumValue(Type enumType, string searchName)
{
    if (!enumValueCache.TryGetValue(enumType, out var cache))
    {
        PreBuildEnumCache(enumType);
        cache = enumValueCache[enumType];
    }
    
    // 精确匹配
    if (cache.TryGetValue(searchName, out var result))
        return result;
    
    // 部分匹配
    var partialMatches = cache.Keys
        .Where(k => k.Contains(searchName, StringComparison.OrdinalIgnoreCase))
        .ToList();
    
    return partialMatches.Count > 0 ? cache[partialMatches[0]] : null;
}
```

**性能提升**：1–5ms → 0.01ms

## 3) 日志优化

### 3.1 条件日志记录

```csharp
// ❌ 低效: 每次都格式化字符串
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");  // 始终执行
}

// ✅ 高效: 先检查标志再记录日志
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    if (!debugmod.Value)  // 先检查标志
        return;
    
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");
}
```

### 3.2 速率限制（Rate Limiting）

```csharp
private static int judgeCounter = 0;
private const int LOG_INTERVAL = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    judgeCounter++;
    
    // 每 100 次判定仅输出 1 次日志
    if (judgeCounter % LOG_INTERVAL == 0)
    {
        MelonLogger.Msg($"Processed {judgeCounter} judges");
    }
}
```

**效果**：1,000 条日志 → 10 条日志（减少 100 倍）

### 3.3 缓冲日志记录

```csharp
private static List<string> logBuffer = new List<string>(100);
private const int BUFFER_SIZE = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(JudgeResult result)
{
    logBuffer.Add($"{DateTime.Now:HH:mm:ss.fff}: {result.Grade}");
    
    // 仅在缓冲区满时刷新写入
    if (logBuffer.Count >= BUFFER_SIZE)
    {
        FlushLogs();
    }
}

private static void FlushLogs()
{
    foreach (var log in logBuffer)
        MelonLogger.Msg(log);
    
    logBuffer.Clear();
}
```

## 4) 内存优化

### 4.1 字符串驻留/静态复用

```csharp
// ❌ 低效: 每次返回字面量查找
private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => "Perfect",      // 重复 1,000 次
        JudgeGrade.Great => "Great",
        _ => "Unknown"
    };
}

// ✅ 高效: 静态字符串引用
private static readonly string STR_PERFECT = "Perfect";
private static readonly string STR_GREAT = "Great";

private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => STR_PERFECT,    // 复用字符串
        JudgeGrade.Great => STR_GREAT,
        _ => "Unknown"
    };
}
```

### 4.2 对象池（Object Pooling）

```csharp
public class JudgeResultPool
{
    private static Stack<JudgeResult> pool = new Stack<JudgeResult>(1000);
    
    public static JudgeResult Rent()
    {
        return pool.Count > 0 ? pool.Pop() : new JudgeResult();
    }
    
    public static void Return(JudgeResult result)
    {
        result.Clear();
        pool.Push(result);
    }
}

// 用法
var result = JudgeResultPool.Rent();
result.Grade = judgeGrade;
// ... 处理 ...
JudgeResultPool.Return(result);
```

**效果**：降低 GC 压力 → 缓解掉帧

### 4.3 数组复用

```csharp
// ❌ 低效: 每次创建新数组
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var judgeParams = __args.Where(a => a != null).ToArray();  // 每次都分配！
}

// ✅ 高效: 复用静态数组
private static object[] tempArgs = new object[16];

[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    Array.Copy(__args, tempArgs, Math.Min(__args.Length, 16));
}
```

## 5) 算法优化

### 5.1 字段搜索优化

```csharp
// ❌ 低效: O(n) 遍历所有字段
private static FieldInfo FindJudgeField(Type paramType)
{
    var fields = paramType.GetFields(flags);
    
    foreach (var field in fields)
    {
        if (field.Name.ToLower().Contains("judge"))
            return field;
    }
    return null;
}

// ✅ 高效: O(1) 按已知候选直接访问
private static FieldInfo FindJudgeField(Type paramType)
{
    // 已知可能字段名列表（按优先级排列）
    var candidateNames = new[] { "judgeType", "type", "grade", "result" };
    
    foreach (var name in candidateNames)
    {
        var field = paramType.GetField(name, flags);
        if (field != null)
            return field;
    }
    
    return null;
}
```

### 5.2 提前退出（Early Exit）

```csharp
// ❌ 低效: 不必要地检查全部字段
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    
    // 检查 NUM 判定
    if (IsNumJudgment(onJudgeParam))
        return;  // ← 在此处立即退出
    
    // 执行修改
    ManipulateJudge(onJudgeParam);
}

private static bool IsNumJudgment(object onJudgeParam)
{
    // 提前退出: 检查 1 个字段后立即返回
    var field = GetCachedField(onJudgeParam.GetType(), "noteType");
    var value = field?.GetValue(onJudgeParam) as string;
    
    return value?.Contains("NUM") ?? false;
}
```

## 6) GC 优化

### 6.1 追踪 GC 分配

```csharp
// 性能剖析: 测量每次操作的 GC 分配量
private static long GetCurrentGCBytes()
{
    return GC.GetTotalMemory(false);
}

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    var before = GetCurrentGCBytes();
    
    // 执行操作
    var result = ExtractJudgeResult(onJudgeParam);
    
    var after = GetCurrentGCBytes();
    var allocated = after - before;
    
    if (allocated > 1024)  // 分配超过 1KB？
    {
        MelonLogger.Warning($"GC 分配过高: {allocated} bytes");
    }
}
```

### 6.2 减轻 GC 压力

```csharp
// ❌ 低效: 每次都创建新对象
private static JudgeResult BuildResult(object onJudgeParam)
{
    var result = new JudgeResult();  // ← GC 分配
    result.Grade = ExtractGrade(onJudgeParam);
    result.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return result;
}

// ✅ 高效: 复用对象
private static JudgeResult resultCache = new JudgeResult();

private static JudgeResult BuildResult(object onJudgeParam)
{
    resultCache.Grade = ExtractGrade(onJudgeParam);
    resultCache.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return resultCache;
}
```

## 7) 性能剖析与测量

### 7.1 性能测量工具

```csharp
public class PerformanceTimer
{
    private readonly string name;
    private readonly System.Diagnostics.Stopwatch sw;
    
    public PerformanceTimer(string name)
    {
        this.name = name;
        this.sw = System.Diagnostics.Stopwatch.StartNew();
    }
    
    public void Stop()
    {
        sw.Stop();
        MelonLogger.Msg($"{name}: {sw.ElapsedMilliseconds}ms");
    }
}

// 用法
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var timer = new PerformanceTimer("OnJudgeMentPrefix");
    
    // ... 代码 ...
    
    timer.Stop();
}
```

### 7.2 周期性性能报告

```csharp
private static class PerformanceMetrics
{
    public static int TotalJudges { get; set; }
    public static long TotalMilliseconds { get; set; }
    public static DateTime LastReportTime { get; set; }
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        TotalJudges++;
        
        // 每 10 秒报告一次
        if (DateTime.Now - LastReportTime > TimeSpan.FromSeconds(10))
        {
            var avgMs = (double)TotalMilliseconds / TotalJudges;
            MelonLogger.Msg($"Avg: {avgMs:F3}ms/judge, Total: {TotalJudges}");
            
            LastReportTime = DateTime.Now;
            TotalJudges = 0;
            TotalMilliseconds = 0;
        }
    }
}
```

## 8) 调优检查清单

```text
性能优化优先级:

第 1 优先级: Reflection 缓存
   □ Assembly 缓存
   □ Type 缓存
   □ FieldInfo 缓存
   □ 预构建 Enum 值缓存

第 2 优先级: 日志优化
   □ 检查 debugmod 条件
   □ 应用速率限制
   □ 实现缓冲写入

第 3 优先级: 内存优化
   □ 字符串驻留
   □ 对象池化
   □ 数组复用

第 4 优先级: 算法改进
   □ 优化字段搜索顺序
   □ 添加提前退出
   □ 移除冗余运算

第 5 优先级: GC 优化
   □ 追踪内存分配
   □ 降低 GC 频率
   □ 排查内存泄漏
```

---

**优化策略**：按「测量 → 定位瓶颈 → 缓存 → 日志优化」的顺序推进！
