[한국어](../GRC%20판정%20조작모드/ROADMAP.md) · [English](../GRC%20판정%20조작모드-en/ROADMAP.md) · [日本語](../GRC%20판정%20조작모드-ja/ROADMAP.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ROADMAP.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Improvement Roadmap and Future Direction

This document outlines the **project's development roadmap, technical debt, and future plans**.

## 1) Version History

### v1.0.0 (Current)
- ✅ Basic judgment hooking
- ✅ Force Perfect
- ✅ Basic statistics collection
- ✅ Harmony-based patching
- ✅ MelonLoader compatible

**Key limitations**:
- ❌ No hotkeys / UI
- ❌ Cannot change settings at runtime
- ❌ Excessive logging
- ❌ Insufficient caching

---

## 2) v1.1.0 (Priority: HIGH)

### 2.1 Estimated Schedule
- **Planned**: January–February 2026
- **Goal**: Performance and stability improvements

### 2.2 Core Features

#### 2.2.1 Strengthened Reflection Caching

```csharp
// Before: Looking up Assembly on every judgment
var assembly = AppDomain.CurrentDomain.GetAssemblies()
    .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");

// After: Cache on first discovery
private static Assembly cachedAssembly = null;

public static Assembly GetAssembly()
{
    return cachedAssembly ??= AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
}
```

**Expected impact**:
- Throughput per second: 500 → 1,000+ (2×)
- CPU usage: 15% → 5%
- FPS improvement: 50 → 55+

#### 2.2.2 Unified Logging Policy

```csharp
// Before: Scattered logging
MelonLogger.Msg("Judgment: " + grade);
DebugMod.Log("Judgment: " + grade);  // Elsewhere

// After: Unified interface
Logger.Log(LogLevel.Info, "Judgment: " + grade);
Logger.Log(LogLevel.Debug, "Details", debugmod: true);
```

#### 2.2.3 Log Buffering

```csharp
// Batch logs for 1,000 judgments and write at once
// Effect: 99% reduction in disk I/O
```

### 2.3 Bug Fixes

- [ ] Improve `NUM` judgment exclusion logic
- [ ] Reduce Enum matching failure rate
- [ ] Audit for memory leaks
- [ ] Strengthen exception handling

### 2.4 Testing

```text
Test items:
□ 100 consecutive songs played (check for memory leaks)
□ Variety of songs (compatibility check)
□ Frame drop measurement
□ Statistics accuracy verification
```

---

## 3) v1.2.0 (Priority: HIGH)

### 3.1 Estimated Schedule
- **Planned**: February–March 2026
- **Goal**: Feature expansion and UI improvements

### 3.2 Core Features

#### 3.2.1 Hotkey System

```text
// Planned hotkey bindings
- Ctrl+J: Toggle judgment manipulation
- Ctrl+Shift+J: Switch mode (Perfect/Great/Stats)
- Ctrl+Alt+J: Print statistics
- F2: Reset
```

**Implementation plan**:
```csharp
public class HotkeyManager
{
    [HarmonyPrefix]
    private static void OnKeyDown(KeyCode key)
    {
        if (Input.GetKeyDown(KeyCode.J) && Input.GetKey(KeyCode.LeftControl))
        {
            ToggleManipulation();
        }
    }
}
```

#### 3.2.2 Simple UI Overlay

```text
Top-right of game screen:
┌─────────────────────────┐
│ GRC Judge Mod v1.2      │
│ Mode: Perfect           │
│ Accuracy: 95.3%         │
│ Perfect: 100/105        │
└─────────────────────────┘
```

#### 3.2.3 Per-Song Statistics Persistence

```csharp
// UserData/GRCJudgeMod/songs/ folder
// - song_name_difficulty.json
// - Best accuracy, play count, last played timestamp per song
```

### 3.3 Improvements

- [ ] More accurate Enum matching algorithm
- [ ] Console command support (`setmode`, `stats`, `reset`)
- [ ] Automatic game version detection

---

## 4) v1.3.0 (Priority: MEDIUM)

### 4.1 Estimated Schedule
- **Planned**: March–April 2026
- **Goal**: Add advanced features

### 4.2 Core Features

#### 4.2.1 Multiple Judgment Modes

```csharp
public enum JudgeModePreset
{
    AllPerfect,      // All judgments → Perfect
    GradeBased,      // Keep actual judgments
    TimingBased,     // Determined by timing offset
    Hybrid,          // 50% Perfect, 50% actual judgment
    Custom           // User-defined
}
```

#### 4.2.2 Judgment Analysis Dashboard

```text
Weekly accuracy trend:
Mon Tue Wed Thu Fri Sat Sun
 90  91  92  93  95  94  96 (%)

Recent Perfect streak:
███████░░░ 7/10

Timing bias:
Early ████████░░ 80%
Late  ██░░░░░░░░ 20%
```

#### 4.2.3 Event System

```csharp
// Plugin developers can subscribe to events
JudgeEvents.OnJudgeProcessed += MyHandler;
JudgeEvents.OnStatsUpdated += MyHandler;
```

### 4.4 Additional Features

- [ ] Auto-load configuration per game version
- [ ] Web-based statistics viewer (local server)
- [ ] Automatic screenshot saving
- [ ] Judgment sound feedback (Optional)

---

## 5) v2.0.0 (Priority: LOW, Long-Term Plan)

### 5.1 Estimated Schedule
- **Planned**: H2 2026–2027
- **Goal**: Architecture redesign and generalization

### 5.2 Core Changes

#### 5.2.1 Game-Agnostic Architecture

**Current**:
```text
GRC Judge Mod
  └─ Supports GUNVOLT RECORDS Cychronicle only
```

**Target**:
```text
GRC Judge Framework
  ├─ GUNVOLT RECORDS Cychronicle plugin
  ├─ (Other rhythm game) plugin
  └─ (Other rhythm game) plugin
```

#### 5.2.2 Configuration-File-Driven Adaptation

```json
// config/gunvolt.json
{
  "game": "GUNVOLT RECORDS Cychronicle",
  "version": "1.0~1.2",
  "targetType": "IntiCreates.cNotecWorkBase",
  "targetMethod": "onJudgeMent",
  "judgeGradeField": "judgeType",
  "enumValueMap": {
    "PERFECT": 0,
    "GREAT": 1
  }
}
```

#### 5.2.3 IL2CPP Support

```csharp
// Current: .NET Assembly based
// Goal: Support IL2CPP games as well
```

### 5.3 Key Features

- [ ] Multi-game support
- [ ] Plugin marketplace
- [ ] Online statistics sync (optional)
- [ ] Mobile companion app integration (view scores)
- [ ] Community-based configuration sharing

---

## 6) Technical Debt

### 6.1 Immediate Fixes Needed (v1.1)

#### 6.1.1 Hardcoded Values

```csharp
// ❌ Current (hardcoded)
private const string TARGET_TYPE = "IntiCreates.cNotecWorkBase";
private const string TARGET_METHOD = "onJudgeMent";

// ✅ Planned (configurable)
private static string targetType;
private static string targetMethod;

// Loaded from config file or configuration API
```

#### 6.1.2 Insufficient Documentation

```csharp
// ❌ Current
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }

// ✅ Planned (XML docs)
/// <summary>Enables/disables judgment manipulation.</summary>
/// <param name="enable">Whether to enable</param>
/// <param name="forcedGrade">Forced grade (null=disable)</param>
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

### 6.2 Long-Term Improvements (v1.3+)

#### 6.2.1 Low Test Coverage
- Unit tests: 0%
- Integration tests: 10%
- **Target**: 70%+

#### 6.2.2 Insufficient Performance Optimization
- Repeated Reflection calls
- Unnecessary logs
- High GC pressure

#### 6.2.3 Error Handling Improvements
- Some exceptions unhandled
- Insufficient fallbacks on failure

---

## 7) Community Feedback Integration Plan

### 7.1 Feedback Collection Channels

```text
1. GitHub Issues
   - Bug reports
   - Feature requests
   
2. Discord Server
   - Real-time discussion
   - Community polls
   
3. Surveys
   - Quarterly user satisfaction
   - Prioritization
```

### 7.2 Prioritization Process

```text
1. Collect issues (1 month)
2. Community voting (1 week)
3. Developer review (1 week)
4. Reflect in roadmap (official announcement)
5. Begin development
```

---

## 8) Resource Needs

### 8.1 Development Staffing

```text
Current: 1 person (personal project)
Needed:
- Lead developer: 1 (full-time)
- QA / Testing: 1 (part-time)
- Documentation: 1 (part-time)
- UI/UX designer: 0.5 (optional)
```

### 8.2 Test Environment

```text
Needed:
- GUNVOLT RECORDS Cychronicle game
- Various PC specs (laptops, desktops)
- Various OS versions (Windows 10, 11)
```

---

## 9) Key Performance Indicators (KPI)

### 9.1 v1.1.0 Targets

| Metric | Current | Target |
|--------|---------|--------|
| FPS impact | -15% | -5% |
| Log size / hour | 1 MB/hr | 0.1 MB/hr |
| Bug reports | - | <5/month |

### 9.2 v1.2.0 Targets

| Metric | Target |
|--------|--------|
| Downloads | 500+ |
| GitHub Stars | 20+ |
| Active users | 100+ |
| Community satisfaction | 4.5/5.0 |

### 9.3 v1.3.0 Targets

| Metric | Target |
|--------|--------|
| Downloads | 2,000+ |
| Number of plugins | 5+ |
| Supported languages | 5+ |
| Maintainability score | 90+ |

---

## 10) Migration Guide

### 10.1 v1.0 → v1.1

```text
Compatibility: 100% preserved
No migration required
(Automatic upgrade recommended)
```

### 10.2 v1.1 → v1.2

```text
Compatibility: 99% (manual hotkey binding setup needed)
Migration:
- Back up config files
- Reconfigure MelonPreferences.cfg
```

### 10.3 v1.2 → v2.0

```text
Compatibility: 70% (major changes)
Migration:
- Plugin structure changes
- Namespace changes
- Some APIs removed/added
```

---

## 11) Progress Tracking and Reporting

### 11.1 Monthly Progress Report

```text
Published on the 1st of every month:
- Completed features
- Work in progress
- Known issues
- Plans for next month
```

### 11.2 Version Release Announcements

```text
Schedule:
v1.1.0: February 15, 2026 (estimated)
v1.2.0: March 15, 2026 (estimated)
v1.3.0: April 15, 2026 (estimated)
v2.0.0: January 2027 (estimated)

For each version:
- Change Log
- Upgrade guide
- New feature tutorials
```

---

## 12) FAQ

### Q1: Will there be conflicts with Online Mode?

**A**: Currently it runs in Local Mode, so online play is unavailable. Planned to be addressed in v2.0.

### Q2: Will other games be supported?

**A**: Multi-game support is planned for v2.0 via a plugin architecture.

### Q3: Are there plans to open-source the project?

**A**: Currently private. Under consideration for public release on GitHub after v1.3.

### Q4: Are there plans for a mobile version?

**A**: Included in long-term plans, but low priority.

### Q5: How long will maintenance continue?

**A**: Guaranteed at least through 2027. Community contributors are welcome.

---

**This roadmap is subject to change depending on circumstances.**  
**For the latest information, refer to GitHub Issues or the official Discord server.**
