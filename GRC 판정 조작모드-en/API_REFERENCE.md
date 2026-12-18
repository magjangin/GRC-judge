[한국어](../GRC%20판정%20조작모드/API_REFERENCE.md) · [English](../GRC%20판정%20조작모드-en/API_REFERENCE.md) · [日本語](../GRC%20판정%20조작모드-ja/API_REFERENCE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/API_REFERENCE.md)

> This is a translation of the Korean document.

# GRC Judge Mod - API Reference

This document is the complete API reference covering the **public APIs, classes, and methods of GRC Judge Mod**.

## 1) `GRCJudgeMod` Class

### Description
Main entry point for the MelonLoader mod. Handles mod initialization, statistics management, and global state control.

### Key Methods

#### `GetStatistics()`

```csharp
/// <summary>
/// Returns the current judgment statistics.
/// </summary>
/// <returns>JudgeStatistics object</returns>
public static JudgeStatistics GetStatistics() { }
```

**Usage example**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfectCount = stats.GetCount(JudgeGrade.Perfect);
int total = stats.GetTotalCount();
double accuracy = stats.GetAccuracy();  // (Perfect+Great)/Total*100
```

**Notes**:
- The object returned by `GetStatistics()` is always the same instance (singleton)
- Concurrent access in multithreaded environments may throw exceptions
- May be `null` if accessed after game unload

---

#### `ForceAllPerfect()`

```csharp
/// <summary>
/// Forces all judgments to Perfect.
/// </summary>
public static void ForceAllPerfect() { }
```

**Behavior**:
- Calls `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)`
- All subsequent judgments are replaced with Perfect
- Excludes `NUM` judgments

**Usage example**:
```csharp
// Called automatically in OnInitializeMelon
GRCJudgeMod.ForceAllPerfect();

// In subsequent gameplay:
// - Every note judgment → displays Perfect
// - Score calculation → calculated as Perfect
```

---

### Key Fields

#### `debugmod` (`MelonPreferences_Entry<bool>`)

```csharp
private static MelonPreferences_Entry<bool> debugmod;
```

**Description**: Whether debug mode is enabled

**Default**: `false`

**How to modify**:
- MelonLoader config file: edit `MelonPreferences.cfg`
- Or programmatically:
  ```csharp
  // (Programmatic modification is not exposed in the current code)
  // Must be modified directly in MelonPreferences
  ```

**Usage**: Log filtering
```csharp
if (debugmod.Value)
{
    MelonLogger.Msg("[DEBUG] Detailed information");
}
```

---

## 2) `JudgeHooks` Class

### Description
Core class that hooks the game's judgment method via Harmony and manipulates or monitors judgment values.

### Public Methods

#### `SetJudgeManipulation()`

```csharp
/// <summary>
/// Enables or disables judgment manipulation.
/// </summary>
/// <param name="enable">Whether to enable</param>
/// <param name="forcedGrade">Judgment grade to force (null = disable)</param>
public static void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

**Usage examples**:

```csharp
// Force Perfect (also collects statistics)
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);

// Force Great
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);

// Force Good
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Good);

// Disable manipulation (statistics collection only)
JudgeHooks.SetJudgeManipulation(false);
```

**Parameter details**:

| Parameter | Type | Description |
|-----------|------|-------------|
| `enable` | `bool` | `true` = enable, `false` = disable |
| `forcedGrade` | `JudgeGrade?` | Forced grade, `null` = disable |

**Side effects**:
- Statistics collection continues even after setting `enable = false`
- Cannot be called interactively via UI during gameplay without restart/external call

---

#### `IsJudgeManipulationEnabled()`

```csharp
/// <summary>
/// Checks whether judgment manipulation is currently enabled.
/// </summary>
/// <returns>Whether manipulation is enabled</returns>
public static bool IsJudgeManipulationEnabled() { }
```

**Usage example**:
```csharp
if (JudgeHooks.IsJudgeManipulationEnabled())
{
    MelonLogger.Msg("Judgment manipulation is active");
}
```

---

#### `GetForcedJudgeGrade()`

```csharp
/// <summary>
/// Returns the currently forced judgment grade.
/// </summary>
/// <returns>Forced grade, or null if disabled</returns>
public static JudgeGrade? GetForcedJudgeGrade() { }
```

**Usage example**:
```csharp
var forced = JudgeHooks.GetForcedJudgeGrade();
if (forced.HasValue)
{
    MelonLogger.Msg($"Forced judgment: {forced.Value}");
}
```

---

### Internal Methods (For Hooking)

#### `OnJudgeMentPrefix()`

```csharp
/// <summary>
/// Harmony Prefix called before the judgment method executes.
/// Manipulates the judgment value.
/// </summary>
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args) { }
```

**Role**:
1. Locate the `OnJudgeParam` object
2. Check for `NUM` judgment
3. Inject forced judgment value when manipulation is enabled

**Call frequency**: 100–500 times per song

---

#### `OnJudgeMentPostfix()`

```csharp
/// <summary>
/// Harmony Postfix called after the judgment method executes.
/// Performs fallback re-manipulation and accumulates statistics.
/// </summary>
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object __instance, object[] __args) { }
```

**Role**:
1. Re-verify Prefix (Fallback)
2. Extract judgment details
3. Accumulate into statistics

**Call frequency**: 100–500 times per song

---

## 3) `JudgeGrade` Enum

### Definition

```csharp
public enum JudgeGrade
{
    /// <summary>Judgment with perfect timing</summary>
    Perfect = 0,
    
    /// <summary>Judgment with great timing</summary>
    Great = 1,
    
    /// <summary>Judgment with okay timing</summary>
    Good = 2,
    
    /// <summary>Missed judgment</summary>
    Miss = 3
}
```

### Usage Example

```csharp
// Compare grades
JudgeGrade grade = JudgeGrade.Perfect;

if (grade == JudgeGrade.Perfect)
    MelonLogger.Msg("Perfect!");
else if (grade == JudgeGrade.Great)
    MelonLogger.Msg("Great!");
```

### Value Conversions

```csharp
// int → JudgeGrade
int value = 0;
var grade = (JudgeGrade)value;  // Perfect

// JudgeGrade → int
int intValue = (int)JudgeGrade.Perfect;  // 0

// string → JudgeGrade
var gradeFromString = Enum.Parse<JudgeGrade>("Perfect");  // JudgeGrade.Perfect
```

---

## 4) `JudgeResult` Class

### Definition

```csharp
public class JudgeResult
{
    /// <summary>Judgment grade</summary>
    public JudgeGrade Grade { get; set; }
    
    /// <summary>Input timing offset (in samples)</summary>
    public int TimeDifference { get; set; }
    
    /// <summary>Whether pressed early</summary>
    public bool IsEarly { get; set; }
    
    /// <summary>Time when judgment occurred</summary>
    public DateTime Timestamp { get; set; }
    
    /// <summary>Note type (e.g., "NORMAL", "NUM")</summary>
    public string NoteType { get; set; }
    
    /// <summary>Note index (order within the song)</summary>
    public int NoteIndex { get; set; }
}
```

### Property Details

#### `Grade`

```csharp
public JudgeGrade Grade { get; set; }
```

- **Type**: `JudgeGrade`
- **Range**: `Perfect`, `Great`, `Good`, `Miss`
- **Default**: `Perfect`

#### `TimeDifference`

```csharp
public int TimeDifference { get; set; }
```

- **Type**: `int`
- **Meaning**: How far input deviated from exact timing (in samples)
- **Range**: Typically `-50` to `+50` (varies by game)
- **Sign**: Negative = early input, Positive = late input

**Example**:
```csharp
if (result.TimeDifference == 0)
    MelonLogger.Msg("Exact timing!");
else if (Math.Abs(result.TimeDifference) < 10)
    MelonLogger.Msg("Nearly exact");
```

#### `IsEarly`

```csharp
public bool IsEarly { get; set; }
```

- **Type**: `bool`
- **Meaning**: Whether the player hit earlier than the exact timing
- **Example**:
  ```csharp
  if (result.IsEarly)
      MelonLogger.Msg("Pressed early");
  else
      MelonLogger.Msg("Pressed on time or late");
  ```

#### `Timestamp`

```csharp
public DateTime Timestamp { get; set; }
```

- **Type**: `DateTime`
- **Meaning**: Timestamp when the judgment occurred (game or system time)
- **Usage**: Time-bucketed judgment analysis

**Example**:
```csharp
var timestamp = result.Timestamp;
MelonLogger.Msg($"Judgment time: {timestamp:HH:mm:ss.fff}");
```

---

## 5) `JudgeStatistics` Class

### Key Methods

#### `AddJudge()`

```csharp
/// <summary>
/// Adds a judgment result to statistics.
/// </summary>
/// <param name="result">Judgment result to add</param>
public void AddJudge(JudgeResult result) { }
```

**Usage example**:
```csharp
var result = new JudgeResult 
{ 
    Grade = JudgeGrade.Perfect, 
    TimeDifference = 0 
};
GRCJudgeMod.GetStatistics().AddJudge(result);
```

**Notes**:
- `NUM` judgments are automatically excluded
- Adding the same result multiple times accumulates counts

---

#### `GetCount()`

```csharp
/// <summary>
/// Returns the judgment count for a specific grade.
/// </summary>
/// <param name="grade">Grade to query</param>
/// <returns>Judgment count</returns>
public int GetCount(JudgeGrade grade) { }
```

**Usage example**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfects = stats.GetCount(JudgeGrade.Perfect);      // 95
int greats = stats.GetCount(JudgeGrade.Great);          // 5
int goods = stats.GetCount(JudgeGrade.Good);            // 0
int misses = stats.GetCount(JudgeGrade.Miss);           // 0
```

**Return value**: Integer `>= 0`

---

#### `GetTotalCount()`

```csharp
/// <summary>
/// Returns the total judgment count.
/// </summary>
/// <returns>Count of all accumulated judgments</returns>
public int GetTotalCount() { }
```

**Usage example**:
```csharp
int total = stats.GetTotalCount();  // 100
MelonLogger.Msg($"Total judgments: {total}");
```

**Formula**:
```text
GetTotalCount() = GetCount(Perfect) + GetCount(Great) 
                + GetCount(Good) + GetCount(Miss)
```

---

#### `GetAccuracy()`

```csharp
/// <summary>
/// Calculates accuracy: (Perfect + Great) / Total * 100
/// </summary>
/// <returns>Accuracy (0–100)</returns>
public double GetAccuracy() { }
```

**Usage example**:
```csharp
double accuracy = stats.GetAccuracy();  // 95.0
MelonLogger.Msg($"Accuracy: {accuracy:F1}%");
```

**Formula**:
```text
GetAccuracy() = (Perfect + Great) / Total * 100
```

**Edge cases**:
```csharp
// When Total = 0
GetAccuracy();  // Returns 0.0 (or NaN depending on guard)

// When all are Perfect
GetAccuracy();  // Returns 100.0
```

---

#### `Reset()`

```csharp
/// <summary>
/// Resets all statistics.
/// </summary>
public void Reset() { }
```

**Usage example**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
stats.Reset();

// After reset
stats.GetTotalCount();  // 0
stats.GetAccuracy();    // 0.0
```

**Note**: Irreversible

---

## 6) Extension Interfaces (Planned)

### Planned APIs (v1.3.0+)

```csharp
// Not yet implemented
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

## 7) Scenario-Based Usage Guides

### Scenario 1: Printing Full Statistics

```csharp
public static void PrintStatistics()
{
    var stats = GRCJudgeMod.GetStatistics();
    
    int perfectCount = stats.GetCount(JudgeGrade.Perfect);
    int greatCount = stats.GetCount(JudgeGrade.Great);
    int goodCount = stats.GetCount(JudgeGrade.Good);
    int missCount = stats.GetCount(JudgeGrade.Miss);
    int total = stats.GetTotalCount();
    
    MelonLogger.Msg("=== Judgment Statistics ===");
    MelonLogger.Msg($"Perfect: {perfectCount} ({perfectCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Great:   {greatCount} ({greatCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Good:    {goodCount} ({goodCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Miss:    {missCount} ({missCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Accuracy:{stats.GetAccuracy():F1}%");
}
```

### Scenario 2: Forcing Only a Specific Grade

```csharp
public static void SetJudgeMode(string mode)
{
    switch (mode.ToLower())
    {
        case "perfect":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
            MelonLogger.Msg("Forced Perfect mode enabled");
            break;
            
        case "great":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
            MelonLogger.Msg("Forced Great mode enabled");
            break;
            
        case "stats_only":
            JudgeHooks.SetJudgeManipulation(false);
            MelonLogger.Msg("Statistics-only mode (manipulation disabled)");
            break;
    }
}
```

### Scenario 3: Resetting Statistics and Restarting

```csharp
public static void ResetAndPlayAgain()
{
    GRCJudgeMod.GetStatistics().Reset();
    JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
    
    MelonLogger.Msg("Statistics reset and Forced Perfect mode started");
}
```

---

## 8) Error Handling

### Common Exceptions

| Exception | Cause | Resolution |
|-----------|-------|------------|
| `NullReferenceException` | Mod not initialized | Restart the game |
| `InvalidCastException` | Type mismatch | Verify types |
| `ArgumentOutOfRangeException` | Invalid Grade value | Use valid `JudgeGrade` enum values |
| `FieldAccessException` | Field inaccessible | Check binding flags / permissions |

### Safe Calling Pattern

```csharp
// ✅ Recommended: null check
var stats = GRCJudgeMod.GetStatistics();
if (stats != null)
{
    stats.AddJudge(result);
}

// ❌ Risky: no null check
GRCJudgeMod.GetStatistics().AddJudge(result);  // Potential null reference exception
```

---

**Last updated**: January 5, 2026  
**API version**: 1.0.0  
**Compatible game**: GUNVOLT RECORDS Cychronicle v1.0–v1.2
