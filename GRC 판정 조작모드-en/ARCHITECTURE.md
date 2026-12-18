[한국어](../GRC%20판정%20조작모드/ARCHITECTURE.md) · [English](../GRC%20판정%20조작모드-en/ARCHITECTURE.md) · [日本語](../GRC%20판정%20조작모드-ja/ARCHITECTURE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ARCHITECTURE.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Detailed Architecture Analysis

This document analyzes the **system architecture, components, and interactions** of the GRC Judge mod in detail.

## 1) System Layer Architecture

```text
┌─────────────────────────────────────┐
│   MelonLoader Runtime Layer         │
│   (Runs inside game process)        │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   GRC Judge Mod Layer               │
│  ┌──────────────┐   ┌─────────────┐ │
│  │ GRCJudgeMod  │   │ JudgeHooks  │ │
│  │ (Init/Stats) │   │ (Hook/Manip)│ │
│  └──────────────┘   └─────────────┘ │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Harmony Patching Layer            │
│   (Method Prefix/Postfix)           │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Assembly-CSharp Layer             │
│   (Game Assembly Runtime)           │
│  ┌──────────────┐   ┌─────────────┐ │
│  │cNotecWorkBase│   │OnJudgeParam │ │
│  │(Note Judge)  │   │(Judge Data) │ │
│  └──────────────┘   └─────────────┘ │
└─────────────────────────────────────┘
```

## 2) Core Components in Detail

### 2.1 `GRCJudgeMod` (Entry Point)

**Responsibilities**:
- Handles MelonLoader initialization hooks
- Manages static state (statistics, configuration)
- Handles lifecycle events

**State fields**:
```csharp
public class GRCJudgeMod : MelonMod
{
    private static JudgeStatistics statistics;
    private static bool initialized = false;
    private static Harmony harmony = null;
    
    public static JudgeStatistics GetStatistics() => statistics;
}
```

**Initialization sequence**:
1. Register MelonPreferences
2. Create Harmony instance
3. Wait for assembly load (coroutine)
4. Apply hooks
5. Automatically enable judgment manipulation

### 2.2 `JudgeHooks` (Hooking Core)

**Responsibilities**:
- Defines Harmony Prefix/Postfix hooks
- Implements judgment value manipulation logic
- Accumulates judgment statistics

**Core methods**:
```csharp
public class JudgeHooks
{
    // Judgment manipulation switch
    private static bool enableJudgeManipulation = false;
    private static JudgeGrade? forcedJudgeGrade = null;
    
    // Prefix: before original method execution
    [HarmonyPrefix]
    public static void OnJudgeMentPrefix(object[] __args) { }
    
    // Postfix: after original method execution
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object[] __args) { }
}
```

### 2.3 Data Models

#### `JudgeGrade`
```csharp
public enum JudgeGrade
{
    Perfect = 0,
    Great = 1,
    Good = 2,
    Miss = 3
}
```

#### `JudgeResult`
```csharp
public class JudgeResult
{
    public JudgeGrade Grade { get; set; }        // Judgment grade
    public int TimeDifference { get; set; }      // Timing offset (samples)
    public bool IsEarly { get; set; }            // Whether hit early
    public DateTime Timestamp { get; set; }      // Judgment timestamp
    public string NoteType { get; set; }         // Note type
}
```

#### `JudgeStatistics`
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

## 3) Data Flow

### 3.1 Overall Judgment Processing Flow

```text
[Player Input]
      ↓
[Game: Decides to call onJudgeMent()]
      ↓
[Harmony Prefix Executes]
├─ Find OnJudgeParam
├─ Check if manipulation is enabled
└─ Force judgment value (if enabled)
      ↓
[Original onJudgeMent() Executes]
└─ Game logic: process score/effects/UI
      ↓
[Harmony Postfix Executes]
├─ Re-manipulate (fallback)
└─ Accumulate statistics
      ↓
[Display Judgment Result]
```

### 3.2 Memory Access Path

```text
Game Instance
 └─ cNotecWorkBase (note handling class)
     └─ onJudgeMent() method call
         └─ OnJudgeParam object (method argument)
             ├─ judgeType (enum)      [Manipulation target]
             ├─ type (int)            [Manipulation target]
             ├─ timeDifference (int)  [Extraction target]
             └─ isEarly (bool)        [Extraction target]
```

### 3.3 Reflection Search Order

```text
1. Verify Assembly-CSharp is loaded
2. Locate IntiCreates.cNotecWorkBase type
3. Search for onJudgeMent method
   ├─ Try Public methods
   └─ Try NonPublic methods
4. Inspect method parameters
   └─ Identify OnJudgeParam argument
5. Search fields inside OnJudgeParam
   ├─ Locate judgeType field/property
   ├─ Locate timeDifference field
   └─ Locate isEarly field
```

## 4) Harmony Patching Mechanism

### 4.1 Patch Application Process

```csharp
// 1. Obtain target method
var targetMethod = targetType.GetMethod("onJudgeMent", flags);

// 2. Define patch methods
var prefixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPrefix)
);

var postfixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPostfix)
);

// 3. Apply patch
harmony.Patch(
    targetMethod,
    prefix: prefixMethod,
    postfix: postfixMethod
);
```

### 4.2 Prefix Execution Context

```text
[Before Harmony invokes the original method]
    ↓
[Capture parameters]
├─ __instance: object owning the method
├─ __args: all method arguments
├─ __originalMethod: original method info
└─ __runOriginal: whether to run original (default=true)
    ↓
[Execute JudgeHooks.OnJudgeMentPrefix()]
    ↓
[Return value]
├─ false: skip original method
└─ true: execute original method (default)
```

### 4.3 Postfix Execution Context

```text
[After original method completes]
    ↓
[Capture parameters]
├─ __instance: object owning the method
├─ __args: method arguments
└─ __return: original return value (ref)
    ↓
[Execute JudgeHooks.OnJudgeMentPostfix()]
    ↓
[Return value cannot be modified]
└─ __return is read-only
```

## 5) Field Manipulation Algorithms

### 5.1 Locating the Judgment Type Field

```csharp
public static FieldInfo FindJudgeTypeField(Type paramType)
{
    var fields = paramType.GetFields(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    foreach (var field in fields)
    {
        // 1. Name-based matching
        if (field.Name.ToLower().Contains("judge") && 
            field.Name.ToLower().Contains("type"))
            return field;
        
        // 2. Type-based matching
        if (field.FieldType.IsEnum || field.FieldType == typeof(int))
        {
            // Check whether enum values resemble judgment grades
            if (IsJudgeGradeEnum(field.FieldType))
                return field;
        }
    }
    
    return null;
}
```

### 5.2 Enum Value Matching Algorithm

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade targetGrade)
{
    var targetName = targetGrade.ToString().ToUpper();  // "PERFECT"
    var enumNames = Enum.GetNames(enumType);
    
    // Strategy 1: Exact match
    var exactMatch = enumNames.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    if (exactMatch != null)
        return Enum.Parse(enumType, exactMatch);
    
    // Strategy 2: Partial match (JUDGE_PERFECT, TYPE_PERFECT, etc.)
    var partialMatches = enumNames.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)).ToList();
    
    if (partialMatches.Count == 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    // Strategy 3: Select first candidate (ambiguous)
    if (partialMatches.Count > 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    return null;  // Not found
}
```

### 5.3 Integer Mapping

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

## 6) Initialization Lifecycle

### 6.1 Timeline

```text
[t=0] Game launches
     └─ MelonLoader loads mods
         └─ GRCJudgeMod.cs loaded
             └─ GRCJudgeMod class instantiated
                 └─ MelonMod.OnInitializeMelon() called

[t=1] MelonPreferences registered
     └─ GRCJudge category
         └─ debugmod entry

[t=2] Harmony instance created
     └─ ID: "GRC.judge"

[t=3] Start coroutine waiting for Assembly-CSharp load
     └─ while (!AssemblyLoaded("Assembly-CSharp"))
         yield return null;

[t=4~200] Game scenes load, Assembly-CSharp enters memory
     └─ Coroutine keeps polling

[t=201] Assembly-CSharp load detected
     └─ Coroutine finishes
         └─ JudgeHooks.ApplyPatch(harmony) called
             └─ Harmony patches applied

[t=202] Judgment manipulation automatically enabled
     └─ ForceAllPerfect() called
         └─ JudgeHooks.SetJudgeManipulation(true, Perfect)

[t=203~] Normal gameplay
     └─ Prefix/Postfix invoked on every judgment
```

## 7) Static State Management

### 7.1 Global State Variables

```csharp
// GRCJudgeMod
public static class GRCJudgeMod
{
    private static JudgeStatistics statistics;            // Global statistics
    private static MelonPreferences_Entry<bool> debugmod; // Debug mode
    private static bool initialized = false;              // Initialization flag
}

// JudgeHooks
public class JudgeHooks
{
    private static bool enableJudgeManipulation = false;        // Manipulation enabled
    private static JudgeGrade? forcedJudgeGrade = null;         // Forced grade
    private static Type cachedOnJudgeParamType = null;          // Cache
    private static Dictionary<Type, FieldInfo[]> fieldCache;    // Field cache
}
```

### 7.2 State Synchronization Issues

**Problem**: Accessing static state in a multithreaded context

```csharp
// ❌ Unsafe
private static JudgeStatistics statistics;
public static void AddJudge(JudgeResult result)
{
    statistics.AddJudge(result);  // Potential race condition
}

// ✅ Safe
private static readonly object lockObject = new();
public static void AddJudge(JudgeResult result)
{
    lock (lockObject)
    {
        statistics.AddJudge(result);
    }
}
```

## 8) Error Handling Strategy

### 8.1 Error Handling by Layer

```text
[Reflection Errors]
├─ Type not found
├─ Method not found
├─ Field not found
└─ → Fallback: subsequent broad search attempt

[Prefix Errors]
├─ ArgumentException (enum value missing)
├─ FieldAccessException (inaccessible)
└─ → Continue execution (run original method)

[Postfix Errors]
├─ Null reference
├─ Type cast error
└─ → Log only (no impact on game)

[Statistics Accumulation Errors]
├─ Enum parsing failure
└─ → Add to uncategorized bucket
```

### 8.2 Exception Handling Skeleton

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    try
    {
        var onJudgeParam = FindOnJudgeParam(__args);
        if (onJudgeParam == null) return;
        
        if (IsNumJudgment(onJudgeParam)) return;  // Exclude special case
        
        if (enableJudgeManipulation)
        {
            ManipulateJudgeType(onJudgeParam);
        }
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Prefix error: {ex.Message}");
        // Gameplay continues
    }
}
```

## 9) Performance Considerations

### 9.1 Cost of Repeated Calls

**Judgment frequency**: Typically 100–500 judgments per song
→ Over 1,000 combined Prefix/Postfix calls

**Expensive operations**:
- ❌ Calling `Type.GetFields()` every time (very expensive)
- ❌ Calling `Enum.Parse()` every time (slow)
- ❌ Performing string searches every time (allocation/contention)

### 9.2 Caching Strategy

```csharp
private static Dictionary<Type, FieldInfo> fieldCache = new();

public static FieldInfo GetJudgeTypeField(Type paramType)
{
    // Step 1: Check cache
    if (fieldCache.TryGetValue(paramType, out var cached))
        return cached;
    
    // Step 2: Search (performed only on first call)
    var field = SearchForField(paramType, "judgeType");
    
    // Step 3: Cache result
    if (field != null)
        fieldCache[paramType] = field;
    
    return field;
}
```

### 9.3 Memory Impact

```text
Statistics storage:
- JudgeStatistics: ~100 bytes (4 ints)
- 100 judgments: 100 * size of JudgeResult
- JudgeResult: ~50 bytes
- Total memory: ~5KB (per song)

Caches:
- fieldCache: Type → FieldInfo dictionary
- Max ~1KB (1–2 types per game)

Log buffer:
- Disk file: ~1MB/hour (high verbosity)
```

---

This architecture was designed to balance **stability, extensibility, and performance**.
