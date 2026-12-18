[한국어](../GRC%20판정%20조작모드/PERFORMANCE_OPTIMIZATION.md) · [English](../GRC%20판정%20조작모드-en/PERFORMANCE_OPTIMIZATION.md) · [日本語](../GRC%20판정%20조작모드-ja/PERFORMANCE_OPTIMIZATION.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/PERFORMANCE_OPTIMIZATION.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Performance Optimization Guide

This document covers **performance optimization techniques, bottleneck analysis, and tuning strategies** in a Local Mode environment.

## 1) Performance Bottleneck Analysis

### 1.1 Major Bottlenecks

#### Reflection Calls (Most Expensive)

```csharp
// ❌ Inefficient: Looking up types on every judgment
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");  // Every time!
    var type = assembly.GetType("IntiCreates.cNotecWorkBase");         // Every time!
    var fields = type.GetFields();                                     // Every time!
}
```

**Performance impact**: ~10–50 ms/call (1,000 judgments = 10–50 seconds)

#### `Enum.Parse()` Calls (Expensive)

```csharp
// ❌ Inefficient: Parsing on every judgment
object result = Enum.Parse(enumType, "PERFECT");
```

**Performance impact**: ~1–5 ms/call (1,000 judgments = 1–5 seconds)

#### String Searching (Moderate Cost)

```csharp
// ❌ Inefficient: Iterating over all fields + substring matching
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))  // String allocations
    {
        // ...
    }
}
```

**Performance impact**: ~0.1–1 ms/call

#### Logging (Low per Call, Cumulative)

```csharp
// ❌ Inefficient: Logging on every judgment
MelonLogger.Msg($"Judgment: {grade} at {DateTime.Now}");  // 1,000 judgments = 1,000 logs
```

**Performance impact**: ~0.01–0.1 ms/call, significant when accumulated

### 1.2 Benchmark Estimates

```text
Initialization (once):
├─ Wait for Assembly load: ~1–5 s (at game launch)
├─ Type discovery: ~50 ms
└─ Patch application: ~100 ms

Gameplay (1,000 judgments):
├─ Prefix calls: 1,000 * 5 ms = 5 s
├─ Postfix calls: 1,000 * 10 ms = 10 s
├─ Statistics accumulation: 1,000 * 0.1 ms = 0.1 s
└─ Logging: 1,000 * 0.1 ms = 0.1 s
Total: ~15 s overhead (noticeable FPS drops)
```

## 2) Reflection Caching Strategy

### 2.1 Assembly Caching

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

// Usage: check cache on each call
var assembly = ReflectionCache.GetCSharpAssembly();
```

**Speedup**: 10–50 ms → 0.001 ms (50,000× improvement)

### 2.2 Type Caching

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

**Speedup**: 10–20 ms → 0.001 ms

### 2.3 FieldInfo Caching

```csharp
private static Dictionary<Type, Dictionary<string, FieldInfo>> fieldCache = 
    new Dictionary<Type, Dictionary<string, FieldInfo>>();

public static FieldInfo GetCachedField(Type type, string fieldName)
{
    // Step 1: Check per-type cache
    if (!fieldCache.TryGetValue(type, out var typeCache))
    {
        typeCache = new Dictionary<string, FieldInfo>();
        fieldCache[type] = typeCache;
    }
    
    // Step 2: Check per-field-name cache
    if (typeCache.TryGetValue(fieldName, out var field))
        return field;
    
    // Step 3: Look up (only on first call)
    field = type.GetField(fieldName, 
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    
    if (field != null)
        typeCache[fieldName] = field;
    
    return field;
}
```

**Usage example**:
```csharp
var judgeTypeField = GetCachedField(onJudgeParamType, "judgeType");
var value = judgeTypeField?.GetValue(onJudgeParam);
```

**Speedup**: 5–10 ms → 0.01 ms

### 2.4 Prebuilding Enum Value Caches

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
        
        // Map both Perfect and PERFECT to the same value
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
    
    // Exact match
    if (cache.TryGetValue(searchName, out var result))
        return result;
    
    // Partial match
    var partialMatches = cache.Keys
        .Where(k => k.Contains(searchName, StringComparison.OrdinalIgnoreCase))
        .ToList();
    
    return partialMatches.Count > 0 ? cache[partialMatches[0]] : null;
}
```

**Speedup**: 1–5 ms → 0.01 ms

## 3) Logging Optimization

### 3.1 Conditional Logging

```csharp
// ❌ Inefficient: Formats string every time
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");  // Always runs
}

// ✅ Efficient: Check flag before formatting/logging
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    if (!debugmod.Value)  // Check flag first
        return;
    
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");
}
```

### 3.2 Rate Limiting

```csharp
private static int judgeCounter = 0;
private const int LOG_INTERVAL = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    judgeCounter++;
    
    // Log only once every 100 judgments
    if (judgeCounter % LOG_INTERVAL == 0)
    {
        MelonLogger.Msg($"Processed {judgeCounter} judges");
    }
}
```

**Effect**: 1,000 logs → 10 logs (100× reduction)

### 3.3 Buffered Logging

```csharp
private static List<string> logBuffer = new List<string>(100);
private const int BUFFER_SIZE = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(JudgeResult result)
{
    logBuffer.Add($"{DateTime.Now:HH:mm:ss.fff}: {result.Grade}");
    
    // Flush only when buffer is full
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

## 4) Memory Optimization

### 4.1 String Interning / Static Reuse

```csharp
// ❌ Inefficient: Allocates/returns strings repeatedly
private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => "Perfect",      // Repeated literal lookup/usage
        JudgeGrade.Great => "Great",
        _ => "Unknown"
    };
}

// ✅ Efficient: Static string references
private static readonly string STR_PERFECT = "Perfect";
private static readonly string STR_GREAT = "Great";

private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => STR_PERFECT,    // Reuses static string
        JudgeGrade.Great => STR_GREAT,
        _ => "Unknown"
    };
}
```

### 4.2 Object Pooling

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

// Usage
var result = JudgeResultPool.Rent();
result.Grade = judgeGrade;
// ... process ...
JudgeResultPool.Return(result);
```

**Effect**: Reduced GC pressure → fewer frame drops

### 4.3 Array Reuse

```csharp
// ❌ Inefficient: Allocates a new array every time
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var judgeParams = __args.Where(a => a != null).ToArray();  // Every time!
}

// ✅ Efficient: Reuses a static array
private static object[] tempArgs = new object[16];

[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    Array.Copy(__args, tempArgs, Math.Min(__args.Length, 16));
}
```

## 5) Algorithm Optimization

### 5.1 Field Search Optimization

```csharp
// ❌ Inefficient: O(n) scan over all fields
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

// ✅ Efficient: O(1) direct lookup by known candidate names
private static FieldInfo FindJudgeField(Type paramType)
{
    // Ordered list of known candidate field names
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

### 5.2 Early Exit

```csharp
// ❌ Inefficient: Inspecting all fields unnecessarily
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    
    // Check NUM judgment
    if (IsNumJudgment(onJudgeParam))
        return;  // ← Exit early right here
    
    // Manipulate
    ManipulateJudge(onJudgeParam);
}

private static bool IsNumJudgment(object onJudgeParam)
{
    // Early exit: check 1 field and return immediately
    var field = GetCachedField(onJudgeParam.GetType(), "noteType");
    var value = field?.GetValue(onJudgeParam) as string;
    
    return value?.Contains("NUM") ?? false;
}
```

## 6) GC Optimization

### 6.1 Tracking GC Allocations

```csharp
// Performance profiling: measure GC bytes allocated per operation
private static long GetCurrentGCBytes()
{
    return GC.GetTotalMemory(false);
}

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    var before = GetCurrentGCBytes();
    
    // Perform work
    var result = ExtractJudgeResult(onJudgeParam);
    
    var after = GetCurrentGCBytes();
    var allocated = after - before;
    
    if (allocated > 1024)  // Allocated more than 1KB?
    {
        MelonLogger.Warning($"Excessive GC allocation: {allocated} bytes");
    }
}
```

### 6.2 Reducing GC Pressure

```csharp
// ❌ Inefficient: Allocates a new object every time
private static JudgeResult BuildResult(object onJudgeParam)
{
    var result = new JudgeResult();  // ← GC allocation
    result.Grade = ExtractGrade(onJudgeParam);
    result.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return result;
}

// ✅ Efficient: Reuses a cached object
private static JudgeResult resultCache = new JudgeResult();

private static JudgeResult BuildResult(object onJudgeParam)
{
    resultCache.Grade = ExtractGrade(onJudgeParam);
    resultCache.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return resultCache;
}
```

## 7) Profiling and Measurement

### 7.1 Performance Measurement Utility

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

// Usage
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var timer = new PerformanceTimer("OnJudgeMentPrefix");
    
    // ... code ...
    
    timer.Stop();
}
```

### 7.2 Periodic Performance Reports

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
        
        // Report every 10 seconds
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

## 8) Tuning Checklist

```text
Performance Optimization Priorities:

Priority 1: Reflection Caching
   □ Assembly caching
   □ Type caching
   □ FieldInfo caching
   □ Prebuild Enum value caches

Priority 2: Logging Optimization
   □ Conditional check on debugmod
   □ Apply rate limiting
   □ Implement buffering

Priority 3: Memory Optimization
   □ String interning / reuse
   □ Object pooling
   □ Array reuse

Priority 4: Algorithm Improvements
   □ Optimize field search order
   □ Add early exits
   □ Remove redundant operations

Priority 5: GC Optimization
   □ Track allocations
   □ Reduce GC frequency
   □ Check for memory leaks
```

---

**Optimization strategy**: Measure → Identify bottlenecks → Cache → Optimize logging, in that order!
