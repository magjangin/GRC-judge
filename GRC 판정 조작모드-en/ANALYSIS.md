[한국어](../GRC%20판정%20조작모드/ANALYSIS.md) · [English](../GRC%20판정%20조작모드-en/ANALYSIS.md) · [日本語](../GRC%20판정%20조작모드-ja/ANALYSIS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ANALYSIS.md)

> This is a translation of the Korean document.

# GRC judge Analysis Document

This document provides a **code-level detailed analysis** of the internal workings of the `GRC judge` mod.

## 0) Local Mode Overview

### What Is Local Mode?

This project operates based on **Local Mode**. Local Mode means:

- **Local execution environment**: A mod format that runs **directly inside the game process** via MelonLoader
  - Operates on the user's local PC rather than being online/cloud-based
  - Runs in the same process memory space as the game executable
- **Direct accessibility**: **Direct access** to the game's assemblies, memory, and runtime state
  - Hooks/patches game methods via Harmony
  - Inspects and manipulates fields/properties/methods on game objects via Reflection
  - Enables immediate control over game scenes and object instances
- **Persistence and real-time response**
  - The mod remains active within the game runtime at all times
  - Can **react immediately** to game events (judgments, scene transitions, etc.)
  - Settings/features cannot be changed without restarting the game (restart required)

### Advantages of Local Mode

- **Performance**: No network overhead → minimal latency
- **Reliability**: Reads information held directly by the game process → high data fidelity
- **Flexibility**: Free patching and manipulation within the capabilities of Reflection and Harmony

### Limitations of Local Mode

- **Portability**: Requires MelonLoader installation (often incompatible with online play)
- **Stability**: Mod compatibility breaks when game versions or assembly structures change
- **Access restrictions**: Mod usage may be disallowed depending on operator policies or security measures

## 1) Mod Overview

- **Platform / Loader**: MelonLoader
- **Patching Framework**: Harmony
- **Target Game**: `INTI CREATES / GUNVOLT RECORDS Cychronicle`
- **Execution Mode**: Local Mode (runs directly inside the game process)
- **Core Objectives**
  - Hook the game's "judgment handling" path to observe judgment data (collect statistics)
  - When needed, force judgment results to a specific value (default: `Perfect`)

## 2) Entry Point and Initialization Flow

### 2.1 MelonLoader Entry

- Assembly attributes:
  - `MelonInfo` and `MelonGame` are declared in `Properties/AssemblyInfo.cs` so the loader matches the mod to the game.

### 2.2 Initialization: `GRCJudgeMod.OnInitializeMelon()`

What initialization performs:

- Creates MelonPreferences configuration
  - Category: `GRCJudge`
  - Entry: `debugmod` (`bool`)
- Creates Harmony instance: `"GRC.judge"`
- Starts a **coroutine waiting for the game assembly (`Assembly-CSharp`) to load**
- **Automatically enables judgment manipulation**
  - Calls `ForceAllPerfect()` → internally calls `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)`

Key takeaway:

- This mod does not merely "observe"—at initialization time, **substitution (forcing `Perfect`) is turned on by default**.

## 3) Hooking (Patch) Points

### 3.1 Target Assembly

In Local Mode, it targets **assemblies loaded at runtime**:

- Searches `AppDomain.CurrentDomain.GetAssemblies()` for the assembly named `Assembly-CSharp`
  - `Assembly-CSharp.dll` is the compiled output of the Unity game's C# scripts (or IL2CPP-managed metadata)
  - Loaded into memory as the game runs
- Since assembly searches may occur repeatedly, **caching** is recommended (an optimization point in the current code)

### 3.2 Target Type / Method

Core targets for Harmony patching:

- **Type**: `IntiCreates.cNotecWorkBase`
  - Presumably the base class for note handling
  - Most note judgments likely pass through methods on this class
- **Method**: `onJudgeMent` (instance, searches both `public` and `non-public`)
  - Central method for judgment processing
  - Observes judgment data via the Postfix hook
  - Manipulates judgment values via the Prefix hook

### 3.3 Harmony Patching Mechanism

```csharp
// Expected patching code structure
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
var targetMethod = targetType.GetMethod("onJudgeMent", 
    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

harmony.Patch(
    targetMethod,
    prefix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPrefix)),
    postfix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPostfix))
);
```

Role of **Prefix**:
- Called **before** the original method executes
- Can pre-manipulate judgment values or **skip execution** conditionally (`__runOriginal = false`)

Role of **Postfix**:
- Called **after** the original method executes
- Can observe and record the final judgment result
- Cannot modify return values directly when using `__return` as read-only

Patching setup:

- Prefix: `JudgeHooks.OnJudgeMentPrefix`
- Postfix: `JudgeHooks.OnJudgeMentPostfix`

Design intent:

- `onJudgeMent` is very likely at the center of note judgment processing,
- Assuming `OnJudgeParam` (or a similar struct/class) is passed as an argument, it manipulates and observes that parameter.

## 4) Judgment Manipulation (Force Perfect) Mechanism

### 4.1 Manipulation Switches

- Static state inside `JudgeHooks`:
  - `enableJudgeManipulation` (`bool`)
  - `forcedJudgeGrade` (`JudgeGrade?`)

Configuration API:

- `JudgeHooks.SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null)`

### 4.2 Exclusion from Manipulation: Skipping `num` Judgments

Judgment manipulation is not applied to every judgment.

- If `IsNumJudgment(onJudgeParam, onJudgeParamType)` returns `true`, manipulation and monitoring are skipped.
- The implementation inspects candidate fields/properties on `OnJudgeParam` to check whether the string contains `NUM`:
  - `noteType`, `noteTypeId`, `type` variants (including casing/underscore variations)

Meaning (inferred):

- Certain cases such as "number notes / number judgments" appear to be processed under a different system from normal judgments and are excluded as exceptions.

### 4.3 Prefix Manipulation: `OnJudgeMentPrefix`

Strategy:

1. Finds an argument in `__args` that looks like `OnJudgeParam`.
   - Condition: `Name == "OnJudgeParam"`, `FullName` contains `"OnJudgeParam"`, or `Name` contains both `"Judge"` and `"Param"`
2. Returns immediately if it is a `num` judgment
3. Broadly searches fields/properties inside `OnJudgeParam` that represent the "judgment type/result" and injects the forced judgment value.

Candidate names (fields/properties):

- `judgeType`, `type`, `result`, `judge`, `grade`, `judgeGrade`, `judgeResult`, and similar variations

Injection method:

- If the target is an **Enum**:
  - Finds and assigns an enum value matching (exact or substring) the forced grade string (e.g., `PERFECT`)
  - Broadens matching to patterns like `JUDGE_PERFECT`, `TYPE_PERFECT`, `E_PERFECT`, etc.
- If the target is an **int**:
  - Injects via internal integer mapping:
    - `Perfect=0`, `Great=1`, `Good=2`, `Miss=3`

Meaning:

- Because the game's internal judgment enum/integer representation may not match the project's `JudgeGrade` verbatim,
  - It attempts forced judgment with a three-layer defense: "name matching" + "partial matching" + "integer mapping".

### 4.4 Postfix Manipulation: `OnJudgeMentPostfix`

Postfix also does two things:

- **(A) Fallback re-manipulation**: In case Prefix failed, scans all enum fields on `OnJudgeParam` again for an enum value similar to `PERFECT` (or the forced grade) and sets it
- **(B) Monitoring**: Extracts the judgment grade from `OnJudgeParam.judgeType` and accumulates it into statistics

## 5) Judgment Monitoring (Statistics Accumulation) Structure

### 5.1 Data Model

- `JudgeGrade` (`Perfect/Great/Good/Miss`)
- `JudgeResult`
  - `Grade`
  - `TimeDifference` (difference in samples, absolute value)
  - `IsEarly` (whether hit early)
- `JudgeStatistics`
  - `Dictionary<JudgeGrade, int> counts`
  - `AddJudge`, `GetCount`, `GetTotalCount`
  - `GetAccuracy()` = `(Perfect + Great) / Total * 100`

### 5.2 Accumulation Flow

- `GRCJudgeMod` holds a static `JudgeStatistics`
  - Accessed via `GRCJudgeMod.GetStatistics()`
- When `JudgeHooks.OnJudgeMentPostfix` parses a judgment:
  - Creates `new JudgeResult(...)`
  - Calls `GRCJudgeMod.GetStatistics().AddJudge(result)`

Timing / early info in current code:

- `OnJudgeMentPostfix` scans field names inside `OnJudgeParam`:
  - Uses fields with `time/diff/delta` keywords as `timeDifference` candidates
  - Uses fields with `early/before` keywords as `isEarly` candidates
- However, since field names/types can vary across game builds, this is a "best-effort" extraction.

## 6) AutoPlay Control (Reflection)

### 6.1 Instance Lookup

- At scene initialization (`OnSceneWasInitialized`):
  - If the scene name contains `FairyMode`, `PlayMovie`, or `Play`:
  - Resolves `IntiCreates.cFairyModeNotesManager`
  - Calls `UnityEngine.Object.FindObjectOfType<T>()` via reflection to find the instance

### 6.2 Control / Inspection

- Enable/disable:
  - Looks up and calls `setIsAutoPlay(bool)` via reflection
- Read state:
  - Reads the `mIsCurrentAutoPlay` field via reflection

Current limitation:

- Although the API exists, **no hotkey/command/UI calling it is implemented in the current project**.

## 7) Observations on Logging / Debug Mode

- Although the `debugmod` setting exists:
  - `JudgeHooks.OnJudgeMentPostfix` gates some logs with `DebugMod`.
- By contrast, `JudgeHooks.JudgePostfix` always logs judgments via `MelonLogger.Msg(...)`.

Interpretation:

- This may be a leftover inconsistency from migrating from generic hooks (`JudgePrefix/JudgePostfix`) to `onJudgeMent`-specific hooks (`OnJudgeMentPrefix/OnJudgeMentPostfix`).
- In fact, `GRCJudgeMod` currently only patches `OnJudgeMentPrefix/OnJudgeMentPostfix` and does not use `JudgePrefix/JudgePostfix`.

## 8) Potential Breakage Points (Risks)

- **Type/method renaming**: If `IntiCreates.cNotecWorkBase.onJudgeMent` is renamed or its signature changes, hooking will fail
- **`OnJudgeParam` structure changes**:
  - If `judgeType` is removed or renamed, extraction fails
  - If enum member names differ completely from `PERFECT`, name matching fails
- **Integer mapping mismatch**:
  - If `Perfect=0` etc. differs from the game's mapping, incorrect substitution can occur
- **Performance / excessive logging**:
  - Judgments occur very frequently, so excessive logging can cause frame drops or huge log files

## 9) Improvement Suggestions (Future Ideas)

- **Provide toggle controls**
  - Connect toggling forced Perfect on/off, selecting the forced grade (`Perfect/Great/Good/Miss`), and toggling AutoPlay to hotkeys or console commands
- **Unify logging policy**
  - Gate all judgment logs behind `debugmod` or apply rate-limiting
- **Stabilize judgment extraction**
  - Discover and cache `OnJudgeParam`'s actual field names once instead of scanning every time
  - Separate per-game-version mapping tables (type names / field names / enum names) for easier maintenance
- **Control replacement scope**
  - Make it configurable to exclude specific note types or situations (such as hold-note ticks) in addition to `num`

## 10) Reference File Map

- Mod entry / initialization: `GRC judge/GRCJudgeMod.cs`
- Hooking / manipulation / parsing logic: `GRC judge/JudgeHooks.cs`
- Data models: `GRC judge/JudgeGrade.cs`, `GRC judge/JudgeResult.cs`, `GRC judge/JudgeStatistics.cs`
- MelonLoader assembly attributes: `GRC judge/Properties/AssemblyInfo.cs`

## 11) Local Mode Data Flow

### 11.1 Game Launch → Mod Initialization → Hook Application

```text
[Game Start]
    ↓
[MelonLoader Initialization]
    ↓
[GRCJudgeMod.OnInitializeMelon() Called]
    ├─ Create MelonPreferences
    ├─ Create Harmony instance
    └─ Start Assembly-CSharp load-wait coroutine
         ↓
    [Assembly-CSharp Loaded]
         ↓
    [Apply Harmony Patches]
         └─ Hook onJudgeMent with Prefix/Postfix
              ↓
    [Gameplay Begins]
```

### 11.2 Judgment Processing During Gameplay

```text
[Player judges a note]
    ↓
[onJudgeMent() method called]
    ↓
[Prefix Hook runs]
    ├─ Find OnJudgeParam
    ├─ Check NUM judgment exclusion
    └─ If manipulation enabled → Inject forced judgment value
         ↓
[Original onJudgeMent() runs]
    └─ Game logic computes score/effects with (forced) judgment value
         ↓
[Postfix Hook runs]
    ├─ Re-manipulate (Fallback)
    └─ Accumulate judgment statistics
         ↓
[Judgment result displayed on screen]
```

### 11.3 Summary of Local Mode Pros and Cons

**Pros**:
- **Real-time response**: Manipulates values right at judgment time → reflected immediately in game logic
- **High statistical fidelity**: Extracted directly from game memory → accurate data
- **Flexibility**: Can access almost any needed element via Reflection/Harmony
- **Offline capable**: Works standalone without a network

**Cons**:
- **Fragility**: Mod breaks if a game update renames fields/methods
- **Limited portability**: Requires MelonLoader (may not coexist with online modes)
- **Policy risk**: Game operators may prohibit mod usage
- **Performance overhead**: Reflection and logging can reduce frame rates

## 12) Local Mode Debugging and Logging Strategy

### 12.1 Using `MelonLogger`

```csharp
// Basic log
MelonLogger.Msg("Judgment detected: " + judgeGrade);

// Warning / Error
MelonLogger.Warning("Target manipulation field not found");
MelonLogger.Error("Failed to parse OnJudgeParam");
```

In Local Mode, these logs are written to the **console** and the **MelonLoader log file** (`MelonLoader.log`).

### 12.2 Using the `debugmod` Setting

```csharp
if (debugmod.Value)  // bool read from MelonPreferences
{
    // Output detailed debug logs
    MelonLogger.Msg($"[DEBUG] OnJudgeParam structure: {onJudgeParamType.FullName}");
    MelonLogger.Msg($"[DEBUG] Field list: {string.Join(", ", fieldNames)}");
}
```

Outputs detailed information when the user enables `debugmod` in MelonLoader settings.

### 12.3 Handling Excessive Logging

Because Local Mode can impact game performance:

- **Do not log on every judgment**: Log selectively only when needed
- **Rate-limiting**: Log only once per fixed frame/count interval
- **Summary statistics**: Print full statistics only after a round finishes

```csharp
// Example: Log only once every 100 judgments
if (judgeCount % 100 == 0)
    MelonLogger.Msg($"Processed judgments: {judgeCount}");
```

## 13) Stability of Type / Method Lookup

### 13.1 Limitations of Reflection-Based Lookup

Local Mode discovers runtime types using Reflection:

```csharp
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
if (targetType == null)
{
    MelonLogger.Error("Type not found: game version may have changed");
    return;
}
```

**Breakage scenarios**:
- `IntiCreates.cNotecWorkBase` is renamed in a game update
- `onJudgeMent` method is removed or renamed
- Method signature changes (parameters added/removed)

### 13.2 Handling Field Name Changes

The current code partially mitigates this via **broad field-name searching**:

```csharp
// Search candidates: judgeType, type, result, judge, grade, judgeGrade, ...
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))
    {
        // Assume this field is the judgment target
        targetField = field;
        break;
    }
}
```

However, this is **not a complete solution**, and breaks down under major architectural changes in the game.

### 13.3 Recommended Version Management

It is good practice to track compatibility mappings between game and mod versions:

```text
GRC judge Mod v1.0 → Compatible with GUNVOLT RECORDS Cychronicle v1.0~1.2
GRC judge Mod v2.0 → Compatible with GUNVOLT RECORDS Cychronicle v1.3+
```

## 14) Precautions When Implementing Local Mode

### 14.1 Memory Stability

- **Repeated Reflection calls**: Searching fields on every judgment increases GC pressure → **caching is essential**
- **Field access permissions**: Private fields require `BindingFlags.NonPublic`
- **Instance lifetime**: References become invalid if objects are garbage-collected → always null-check

### 14.2 Concurrency / Reentrancy

- Calling another Harmony-patched method from inside a Harmony Postfix can cause issues
- Be careful when calling game APIs during judgment processing

```csharp
// Risk: Potential infinite loop
[HarmonyPostfix]
public static void Postfix(OnJudgeParam param)
{
    if (param.judgeType != JudgeGrade.Perfect)
    {
        param.judgeType = JudgeGrade.Perfect;  // → triggers onJudgeMent again?
    }
}
```

### 14.3 Exception Handling

An unhandled exception in a Prefix/Postfix can crash the entire game, so always wrap with `try-catch`:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    try
    {
        // Hooking logic
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Error during hook: {ex.Message}\n{ex.StackTrace}");
    }
}
```

## 15) Local Mode Testing and Verification Strategy

### 15.1 Functional Testing

**Judgment manipulation verification**:
- Confirm `"Perfect"` is displayed in-game after forcing Perfect
- Verify score calculation behaves properly
- Verify `NUM` judgments are excluded

**Statistics collection verification**:
- Check statistics with `GetStatistics()` after completing a round
- Confirm counts match manually counted judgments

### 15.2 Stability Testing

- **Extended play**: Monitor memory leaks and GC pressure
- **Version compatibility**: Verify mod behavior after game updates
- **Exception handling**: Simulate abnormal inputs (null fields, unexpected enum values, etc.)

### 15.3 Log Analysis

Verify the following in the MelonLoader log:

```text
[Log Analysis Checklist]
- Whether onJudgeMent hooking succeeded
- Whether OnJudgeParam parsing succeeded
- Field/property lookup results
- Forced judgment value
- Statistics accumulation confirmation
- Any errors/exceptions raised
```

---

This document is the core analysis explaining the basic structure of the **Local Mode**-based GRC judge mod. For further details, refer to the following documents:

- [ARCHITECTURE.md](ARCHITECTURE.md) - Detailed architecture analysis
- [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md) - Performance optimization techniques
- [TROUBLESHOOTING.md](TROUBLESHOOTING.md) - Troubleshooting and debugging
- [API_REFERENCE.md](API_REFERENCE.md) - API reference
- [ADVANCED_PATTERNS.md](ADVANCED_PATTERNS.md) - Advanced patterns and extensibility
- [STATISTICS_GUIDE.md](STATISTICS_GUIDE.md) - Statistics analysis guide
- [ROADMAP.md](ROADMAP.md) - Improvement roadmap and future direction
