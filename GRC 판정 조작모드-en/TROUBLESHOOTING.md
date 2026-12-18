[한국어](../GRC%20판정%20조작모드/TROUBLESHOOTING.md) · [English](../GRC%20판정%20조작모드-en/TROUBLESHOOTING.md) · [日本語](../GRC%20판정%20조작모드-ja/TROUBLESHOOTING.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/TROUBLESHOOTING.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Troubleshooting and Debugging Guide

This document is a comprehensive troubleshooting guide summarizing **common issues, root cause analysis, and solutions**.

## 1) Initialization Issues

### 1.1 "Mod Does Not Load"

**Symptom**: GRC Judge mod does not appear in the MelonLoader console

**Root Cause Analysis**:

| Cause | How to Verify |
|-------|---------------|
| Wrong DLL location | Check that it is in the `MelonLoader/Mods/` (or `Mods/`) folder |
| Wrong DLL filename | Verify the filename matches `GRC judge.dll` exactly |
| .NET version mismatch | Check the game's .NET version vs. the mod's target framework |
| Missing `MelonInfo` | Check that `AssemblyInfo.cs` contains `[MelonGame]` and `[MelonInfo]` |
| Compile error | Verify the DLL was updated after the latest build |

**Solution**:

```csharp
// 1. Check AssemblyInfo.cs
[assembly: MelonInfo(typeof(GRCJudgeMod), "GRC Judge Mod", "1.0.0", "Author")]
[assembly: MelonGame("INTI CREATES", "GUNVOLT RECORDS Cychronicle")]

// 2. Verify DLL location: <GameFolder>\Mods\GRC judge.dll

// 3. Restart MelonLoader
```

### 1.2 "Cannot Find `Assembly-CSharp`"

**Symptom**: `"assembly not found"` or `"type not found"` in logs

**Causes**:
- The game is still loading scenes
- IL2CPP game (no standard managed `Assembly-CSharp` loaded in the same way)
- Game version changed

**Solution**:

```csharp
// Current code
private static IEnumerator WaitForAssembly()
{
    int timeout = 0;
    while (!IsAssemblyLoaded("Assembly-CSharp") && timeout < 1000)
    {
        timeout++;
        yield return null;
    }
    
    if (timeout >= 1000)
    {
        MelonLogger.Error("Assembly-CSharp load timeout!");
        yield break;
    }
    
    MelonLogger.Msg("Assembly-CSharp loaded");
    // Proceed with patching
}

// Check for IL2CPP game
private static bool IsIL2CPPGame()
{
    return AppDomain.CurrentDomain.GetAssemblies()
        .All(a => a.GetName().Name != "Assembly-CSharp");
}
```

## 2) Hooking Issues

### 2.1 "Cannot Find `onJudgeMent` Method"

**Symptom**: Harmony patching fails; judgment manipulation does not work

**Root Cause Analysis**:

```text
[Cause Checklist]
□ Type renamed: IntiCreates.cNotecWorkBase → different name
□ Method renamed: onJudgeMent → different name
□ Method removed: refactored in game update
□ Method moved: relocated to another class
□ Compiler optimization: method inlined
□ Overloads: multiple methods with the same name
```

**Debugging Process**:

```csharp
public static void DebugFindTargetMethod()
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
    
    if (assembly == null)
    {
        MelonLogger.Error("Assembly-CSharp missing");
        return;
    }
    
    // Step 1: Find all types in the IntiCreates namespace
    var intiCreatesTypes = assembly.GetTypes()
        .Where(t => t.FullName?.StartsWith("IntiCreates") ?? false)
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] Found {intiCreatesTypes.Count} IntiCreates types:");
    foreach (var type in intiCreatesTypes)
        MelonLogger.Msg($"  - {type.FullName}");
    
    // Step 2: Find "Judge"-related methods in each type
    var judgeTypes = intiCreatesTypes
        .Where(t => t.GetMethods().Any(m => m.Name.Contains("Judge")))
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] Types with Judge methods:");
    foreach (var type in judgeTypes)
    {
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name.Contains("Judge"))
            .ToList();
        
        MelonLogger.Msg($"  - {type.Name}:");
        foreach (var method in methods)
            MelonLogger.Msg($"    └─ {method.Name}");
    }
}

// Usage: call from OnInitializeMelon
DebugFindTargetMethod();
```

**Solution**:

```csharp
// Approach 1: Flexible name search
private static MethodInfo FindJudgeMethod(Type type)
{
    var methods = type.GetMethods(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    // Try exact name first
    var exact = methods.FirstOrDefault(m => m.Name == "onJudgeMent");
    if (exact != null) return exact;
    
    // Partial match
    var partial = methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase) &&
        m.Name.Contains("Ment", StringComparison.OrdinalIgnoreCase)
    );
    if (partial != null) return partial;
    
    // Last resort: any method containing Judge
    return methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase)
    );
}

// Approach 2: Try multiple candidate names
private static void ApplyPatchWithFallback(Type type, Harmony harmony)
{
    var methodNames = new[] 
    { 
        "onJudgeMent",      // v1.0
        "OnJudgeMent",      // Different casing convention
        "OnJudge",          // Shortened variant
        "JudgeNote",        // Reversed wording
        "Judge"             // Last resort
    };
    
    MethodInfo targetMethod = null;
    foreach (var methodName in methodNames)
    {
        targetMethod = type.GetMethod(methodName, 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (targetMethod != null)
        {
            MelonLogger.Msg($"[SUCCESS] Found method {methodName}!");
            break;
        }
    }
    
    if (targetMethod == null)
    {
        MelonLogger.Error("Could not find Judge method");
        return;
    }
    
    // Proceed with patching
    harmony.Patch(targetMethod, ...);
}
```

### 2.2 "Prefix / Postfix Is Not Called"

**Symptom**: The method was found, but hooking does not trigger

**Cause**:

```csharp
// ❌ Wrong method signature
[HarmonyPrefix]
public static void OnJudgeMentPrefix()  // Missing parameters!
{
    // ...
}

// ✅ Correct signature (Harmony compatible)
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    // ...
}

// Or concrete parameter
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, OnJudgeParam onJudgeParam)
{
    // ...
}
```

**How to verify**:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    MelonLogger.Msg("[SUCCESS] Prefix called!");  // Does this log appear?
    
    if (__args == null || __args.Length == 0)
    {
        MelonLogger.Warning("No arguments");
        return;
    }
    
    MelonLogger.Msg($"Argument count: {__args.Length}");
    for (var i = 0; i < __args.Length; i++)
        MelonLogger.Msg($"  [{i}] {__args[i]?.GetType().Name ?? "null"}");
}
```

## 3) Judgment Manipulation Issues

### 3.1 "Manipulated, But Judgment Does Not Change"

**Symptom**: Even after forcing Perfect, the game displays other judgment grades

**Root Cause Analysis**:

```text
[Cause Checklist]
□ Field not found in Prefix
□ Enum matching failed (wrong value injected)
□ Field is readonly
□ Postfix or game logic overwrote the value again
□ Game prioritizes another judgment source
```

**Debugging Steps**:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    if (onJudgeParam == null)
    {
        MelonLogger.Error("[DEBUG] OnJudgeParam not found");
        return;
    }
    
    var paramType = onJudgeParam.GetType();
    MelonLogger.Msg($"[DEBUG] OnJudgeParam type: {paramType.FullName}");
    
    // Step 1: List all fields
    var fields = paramType.GetFields(BindingFlags.Public | BindingFlags.NonPublic);
    MelonLogger.Msg($"[DEBUG] Field count: {fields.Length}");
    foreach (var field in fields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name} ({field.FieldType.Name}): {value}");
    }
    
    // Step 2: Find judgment-related fields
    var judgeFields = fields.Where(f => 
        f.Name.ToLower().Contains("judge") || 
        f.Name.ToLower().Contains("grade") ||
        f.Name.ToLower().Contains("type")
    ).ToList();
    
    MelonLogger.Msg($"[DEBUG] Judgment-related fields:");
    foreach (var field in judgeFields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name}: {value} ({field.FieldType.Name})");
        
        // Step 3: Attempt to modify value
        if (field.FieldType.IsEnum)
        {
            try
            {
                var enumValues = Enum.GetValues(field.FieldType);
                var firstValue = enumValues.GetValue(0);
                field.SetValue(onJudgeParam, firstValue);
                
                var newValue = field.GetValue(onJudgeParam);
                MelonLogger.Msg($"  ✓ After set: {newValue}");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"  ✗ Set failed: {ex.Message}");
            }
        }
    }
}
```

### 3.2 "Enum Value Match Failure"

**Symptom**: The field was found, but the enum value cannot be assigned

**Cause**:

```csharp
// Game enum values differ from expectation
// Game: enum Judge { Perfect=10, Great=20, Good=30, Miss=40 }
// Mod:  enum JudgeGrade { Perfect=0, Great=1, Good=2, Miss=3 }

// ❌ Name-only exact matching may fail
var targetValue = Enum.Parse(gameEnumType, "Perfect");
```

**Solution**:

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade target)
{
    var targetName = target.ToString();
    var names = Enum.GetNames(enumType);
    
    MelonLogger.Msg($"[DEBUG] Enum type: {enumType.FullName}");
    MelonLogger.Msg($"[DEBUG] Target: {targetName}, available names: {string.Join(", ", names)}");
    
    // Strategy 1: Exact match
    var exactMatch = names.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    
    if (exactMatch != null)
    {
        var value = Enum.Parse(enumType, exactMatch);
        MelonLogger.Msg($"[DEBUG] Exact match: {exactMatch} = {value}");
        return value;
    }
    
    // Strategy 2: Partial match
    var partialMatches = names.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)
    ).ToList();
    
    if (partialMatches.Count == 1)
    {
        var value = Enum.Parse(enumType, partialMatches[0]);
        MelonLogger.Msg($"[DEBUG] Partial match: {partialMatches[0]} = {value}");
        return value;
    }
    
    // Strategy 3: Positional (Perfect=first, Great=second, ...)
    var targetIndex = (int)target;
    if (targetIndex < names.Length)
    {
        var value = Enum.Parse(enumType, names[targetIndex]);
        MelonLogger.Msg($"[DEBUG] Positional match: {names[targetIndex]} (index {targetIndex}) = {value}");
        return value;
    }
    
    MelonLogger.Error($"[DEBUG] No matching Enum value found!");
    return null;
}
```

## 4) Statistics Issues

### 4.1 "Statistics Do Not Accumulate"

**Symptom**: `GetStatistics().GetTotalCount()` = `0`

**Causes**:

```text
□ Postfix is not called (→ see 2.2)
□ Everything skipped due to IsNumJudgment()
□ Bug in statistics accumulation logic
□ Accidental statistics reset
```

**Diagnostic Code**:

```csharp
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg("[DEBUG] Postfix called - adding statistics...");
    
    if (IsNumJudgment(onJudgeParam))
    {
        MelonLogger.Msg("[DEBUG] NUM judgment - skipped");
        return;
    }
    
    try
    {
        var result = ExtractJudgeResult(onJudgeParam);
        if (result == null)
        {
            MelonLogger.Warning("[DEBUG] JudgeResult null");
            return;
        }
        
        GRCJudgeMod.GetStatistics().AddJudge(result);
        
        var stats = GRCJudgeMod.GetStatistics();
        MelonLogger.Msg($"[DEBUG] Statistics added - total {stats.GetTotalCount()}");
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"[DEBUG] Failed to add statistics: {ex.Message}\n{ex.StackTrace}");
    }
}
```

### 4.2 "Statistics Calculation Error"

**Symptom**: `GetAccuracy()` returns `NaN` or infinity

**Solution**:

```csharp
public double GetAccuracy()
{
    int total = GetTotalCount();
    
    // ❌ Risky: division by zero
    // return (perfectCount + greatCount) / (double)total * 100;
    
    // ✅ Safe
    if (total == 0)
        return 0.0;
    
    return (perfectCount + greatCount) / (double)total * 100;
}
```

## 5) Performance Issues

### 5.1 "Frame Drops Occur"

**Symptom**: Game FPS drops sharply (60 → 20)

**Root Cause Analysis**:

```text
Causes by priority:
1. Repeated Reflection calls (Assembly, Type, Field every time)
2. Excessive logging (logging on every judgment)
3. String allocations (calling ToLower() every time)
4. Increased GC pressure (excessive object allocations)
```

**Solution** → See [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md)

### 5.2 "Memory Leak"

**Symptom**: Memory usage grows continuously as gameplay progresses

**Debugging**:

```csharp
private static class MemoryMonitor
{
    private static long lastMemory = 0;
    private static int callCount = 0;
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        callCount++;
        
        // Check memory every 1,000 calls
        if (callCount % 1000 == 0)
        {
            var currentMemory = GC.GetTotalMemory(false);
            var delta = currentMemory - lastMemory;
            
            MelonLogger.Msg($"[MEMORY] {currentMemory / 1024 / 1024}MB " +
                $"(+{delta / 1024}KB since last check)");
            
            lastMemory = currentMemory;
        }
    }
}
```

**Common Causes and Solutions**:

| Cause | Solution |
|-------|----------|
| Unbounded cache growth | Limit cache size, clear periodically |
| Event listeners not unsubscribed | Clean up in `OnUnload()` |
| String accumulation | Limit `logBuffer` size |
| Circular object references | Use `WeakReference` |

## 6) Game Version Compatibility

### 6.1 "Mod Stops Working After Game Update"

**Response Strategy**:

```csharp
// Step 1: Detect game version
private static string DetectGameVersion()
{
    return UnityEngine.Application.version;  // "1.2.3"
}

// Step 2: Separate configurations per version
private static Dictionary<string, GameConfig> versionConfigs = new()
{
    ["1.0"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.cNotecWorkBase",
        TargetMethod = "onJudgeMent",
        JudgeFieldName = "judgeType"
    },
    ["1.1"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.Note.JudgeHandler",
        TargetMethod = "OnJudge",
        JudgeFieldName = "grade"
    }
};

// Step 3: Load based on version
public static GameConfig GetConfig()
{
    var version = DetectGameVersion();
    var majorVersion = version.Substring(0, version.LastIndexOf('.'));
    
    if (versionConfigs.TryGetValue(majorVersion, out var config))
        return config;
    
    MelonLogger.Warning($"Unknown version: {version}");
    return versionConfigs.Values.Last();  // Fallback to latest config
}
```

## 7) Log Analysis Guide

### 7.1 Healthy Log Signature

```text
[Normal Operation Scenario]

1. Mod initialization:
   ✓ GRC judge Mod v1.0.0 loaded
   ✓ Assembly-CSharp found
   ✓ Harmony patch applied successfully

2. Gameplay:
   ✓ Judge: Perfect (verified)
   ✓ [STATS] 100 judges processed, accuracy: 95.5%

3. Mod unload:
   ✓ GRC judge Mod unloading...
```

### 7.2 Interpreting Error Logs

| Error Message | Meaning | Solution |
|---------------|---------|----------|
| `"Assembly-CSharp not found"` | Before game scene loads | Wait or restart |
| `"Type not found"` | Version mismatch | Verify game version |
| `"Method not found"` | Method renamed | Locate manually and update config |
| `"Field access failed"` | Insufficient permissions | Add `BindingFlags.NonPublic` |
| `"Enum parse error"` | Name mismatch | Inspect enum values and remap |

---

**General workflow**: Check logs → Identify cause → Review [ARCHITECTURE.md](ARCHITECTURE.md) → Fix → Retest
