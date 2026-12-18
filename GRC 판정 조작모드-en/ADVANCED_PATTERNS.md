[한국어](../GRC%20판정%20조작모드/ADVANCED_PATTERNS.md) · [English](../GRC%20판정%20조작모드-en/ADVANCED_PATTERNS.md) · [日本語](../GRC%20판정%20조작모드-ja/ADVANCED_PATTERNS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ADVANCED_PATTERNS.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Advanced Patterns and Extensibility Guide

This document explains **advanced techniques, extension patterns, and customization** approaches.

## 1) Plugin / Modifier Architecture

### 1.1 Judgment Modifier Pattern

```csharp
/// <summary>Interface for modifying judgment values</summary>
public interface IJudgeModifier
{
    /// <summary>
    /// Modifies the original judgment.
    /// </summary>
    /// <param name="original">Original judgment</param>
    /// <param name="context">Judgment context</param>
    /// <returns>Modified judgment</returns>
    JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context);
    
    /// <summary>Modifier priority (lower runs first)</summary>
    int Priority { get; }
    
    /// <summary>Modifier name</summary>
    string Name { get; }
}
```

### 1.2 Concrete Implementation Examples

#### `PassthroughModifier` (No-op)

```csharp
public class PassthroughModifier : IJudgeModifier
{
    public int Priority => int.MaxValue;
    public string Name => "Passthrough";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        return original;  // No change
    }
}
```

#### `PerfectForceModifier` (Force Perfect)

```csharp
public class PerfectForceModifier : IJudgeModifier
{
    public int Priority => 10;
    public string Name => "PerfectForce";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // Exclude NUM notes
        if (context.NoteType?.Contains("NUM") ?? false)
            return original;
        
        return JudgeGrade.Perfect;
    }
}
```

#### `TimingBasedModifier` (Timing-Based Adjustment)

```csharp
public class TimingBasedModifier : IJudgeModifier
{
    public int Priority => 20;
    public string Name => "TimingBased";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // Determine grade from timing offset
        int timeDiff = Math.Abs(context.TimeDifference);
        
        if (timeDiff <= 5)
            return JudgeGrade.Perfect;
        else if (timeDiff <= 15)
            return JudgeGrade.Great;
        else if (timeDiff <= 30)
            return JudgeGrade.Good;
        else
            return JudgeGrade.Miss;
    }
}
```

#### `RandomModifier` (Randomized)

```csharp
public class RandomModifier : IJudgeModifier
{
    private Random random = new Random();
    
    public int Priority => 50;
    public string Name => "Random";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // 50% Perfect, 30% Great, 20% Good
        int roll = random.Next(100);
        
        if (roll < 50)
            return JudgeGrade.Perfect;
        else if (roll < 80)
            return JudgeGrade.Great;
        else
            return JudgeGrade.Good;
    }
}
```

### 1.3 Modifier Manager

```csharp
public class ModifierManager
{
    private List<IJudgeModifier> modifiers = new();
    
    /// <summary>Register a modifier</summary>
    public void RegisterModifier(IJudgeModifier modifier)
    {
        modifiers.Add(modifier);
        modifiers = modifiers.OrderBy(m => m.Priority).ToList();
        
        MelonLogger.Msg($"[MODIFIER] {modifier.Name} registered (Priority: {modifier.Priority})");
    }
    
    /// <summary>Unregister a modifier</summary>
    public void UnregisterModifier(string name)
    {
        var modifier = modifiers.FirstOrDefault(m => m.Name == name);
        if (modifier != null)
        {
            modifiers.Remove(modifier);
            MelonLogger.Msg($"[MODIFIER] {name} removed");
        }
    }
    
    /// <summary>Apply all registered modifiers</summary>
    public JudgeGrade ApplyModifiers(JudgeGrade original, JudgeResult context)
    {
        var result = original;
        
        foreach (var modifier in modifiers)
        {
            result = modifier.ModifyJudge(result, context);
        }
        
        return result;
    }
}
```

### 1.4 Integration

```csharp
public class EnhancedJudgeHooks
{
    private static ModifierManager modifierManager = new();
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        var original = ExtractJudgeGrade(onJudgeParam);
        var context = new JudgeResult { Grade = original };
        
        // Apply modifiers
        var modified = modifierManager.ApplyModifiers(original, context);
        
        // Apply back to the game if modified
        if (modified != original)
        {
            SetJudgeGrade(onJudgeParam, modified);
        }
    }
}
```

---

## 2) Event-Driven Architecture

### 2.1 Event Definitions

```csharp
/// <summary>Judgment processed event</summary>
public class JudgeProcessedEventArgs : EventArgs
{
    public JudgeResult Result { get; set; }
    public JudgeGrade OriginalGrade { get; set; }
    public JudgeGrade FinalGrade { get; set; }
    public DateTime ProcessedAt { get; set; }
    public bool Manipulated { get; set; }
}

public static class JudgeEvents
{
    /// <summary>Raised when a judgment is processed</summary>
    public static event EventHandler<JudgeProcessedEventArgs> OnJudgeProcessed;
    
    /// <summary>Raised when statistics are updated</summary>
    public static event EventHandler<StatisticsUpdatedEventArgs> OnStatisticsUpdated;
    
    internal static void RaiseJudgeProcessed(JudgeProcessedEventArgs e)
    {
        OnJudgeProcessed?.Invoke(null, e);
    }
    
    internal static void RaiseStatisticsUpdated(StatisticsUpdatedEventArgs e)
    {
        OnStatisticsUpdated?.Invoke(null, e);
    }
}

public class StatisticsUpdatedEventArgs : EventArgs
{
    public int TotalCount { get; set; }
    public double CurrentAccuracy { get; set; }
    public JudgeGrade MostRecentGrade { get; set; }
}
```

### 2.2 Event Listener Example

```csharp
public class JudgeEventListener
{
    public void Subscribe()
    {
        JudgeEvents.OnJudgeProcessed += OnJudgeProcessed_Handler;
        JudgeEvents.OnStatisticsUpdated += OnStatisticsUpdated_Handler;
    }
    
    public void Unsubscribe()
    {
        JudgeEvents.OnJudgeProcessed -= OnJudgeProcessed_Handler;
        JudgeEvents.OnStatisticsUpdated -= OnStatisticsUpdated_Handler;
    }
    
    private void OnJudgeProcessed_Handler(object sender, JudgeProcessedEventArgs e)
    {
        if (e.Manipulated)
        {
            MelonLogger.Msg($"[EVENT] Judgment modified: {e.OriginalGrade} → {e.FinalGrade}");
        }
    }
    
    private void OnStatisticsUpdated_Handler(object sender, StatisticsUpdatedEventArgs e)
    {
        if (e.TotalCount % 10 == 0)
        {
            MelonLogger.Msg($"[EVENT] Total {e.TotalCount}, Accuracy: {e.CurrentAccuracy:F1}%");
        }
    }
}
```

---

## 3) Saving and Loading Data

### 3.1 JSON-Based Configuration

```csharp
public class JudgeModConfig
{
    public string ModeName { get; set; }
    public bool EnableManipulation { get; set; }
    public JudgeGrade ForcedGrade { get; set; }
    public bool EnableLogging { get; set; }
    public int LogLevel { get; set; }  // 0=Off, 1=Error, 2=Warning, 3=Info
    public Dictionary<string, bool> Modifiers { get; set; }
}
```

### 3.2 Configuration Manager

```csharp
public class ConfigManager
{
    private const string CONFIG_PATH = "UserData/GRCJudgeMod/config.json";
    
    public static JudgeModConfig LoadConfig()
    {
        if (!File.Exists(CONFIG_PATH))
        {
            return CreateDefaultConfig();
        }
        
        try
        {
            string json = File.ReadAllText(CONFIG_PATH);
            var config = JsonUtility.FromJson<JudgeModConfig>(json);
            
            MelonLogger.Msg($"[CONFIG] Loaded config: {CONFIG_PATH}");
            return config;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[CONFIG] Failed to load config: {ex.Message}");
            return CreateDefaultConfig();
        }
    }
    
    public static void SaveConfig(JudgeModConfig config)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CONFIG_PATH));
            
            string json = JsonUtility.ToJson(config, true);
            File.WriteAllText(CONFIG_PATH, json);
            
            MelonLogger.Msg($"[CONFIG] Saved config: {CONFIG_PATH}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[CONFIG] Failed to save config: {ex.Message}");
        }
    }
    
    private static JudgeModConfig CreateDefaultConfig()
    {
        return new JudgeModConfig
        {
            ModeName = "Default",
            EnableManipulation = true,
            ForcedGrade = JudgeGrade.Perfect,
            EnableLogging = true,
            LogLevel = 2,
            Modifiers = new()
            {
                ["PerfectForce"] = true,
                ["Random"] = false
            }
        };
    }
}
```

---

## 4) Advanced Statistical Analysis

### 4.1 Performance Tracking

```csharp
public class PerformanceTracker
{
    private List<JudgeResult> judgeHistory = new();
    
    public void RecordJudge(JudgeResult result)
    {
        judgeHistory.Add(result);
    }
    
    /// <summary>Accuracy by second</summary>
    public Dictionary<int, double> GetAccuracyBySecond()
    {
        var grouped = judgeHistory
            .GroupBy(r => (int)r.Timestamp.TotalSeconds)
            .ToDictionary(
                g => g.Key,
                g => g.Count(r => r.Grade == JudgeGrade.Perfect || 
                                   r.Grade == JudgeGrade.Great) 
                    / (double)g.Count() * 100
            );
        
        return grouped;
    }
    
    /// <summary>Longest consecutive Perfect streak</summary>
    public int GetLongestPerfectStreak()
    {
        int maxStreak = 0;
        int currentStreak = 0;
        
        foreach (var judge in judgeHistory)
        {
            if (judge.Grade == JudgeGrade.Perfect)
            {
                currentStreak++;
                maxStreak = Math.Max(maxStreak, currentStreak);
            }
            else
            {
                currentStreak = 0;
            }
        }
        
        return maxStreak;
    }
    
    /// <summary>Timing bias analysis</summary>
    public TimingBias AnalyzeTimingBias()
    {
        var earlyCount = judgeHistory.Count(r => r.IsEarly);
        var lateCount = judgeHistory.Count(r => !r.IsEarly);
        
        return new TimingBias
        {
            EarlyRatio = earlyCount / (double)(earlyCount + lateCount),
            AverageEarlyTiming = judgeHistory
                .Where(r => r.IsEarly)
                .Average(r => r.TimeDifference),
            AverageLateTiming = judgeHistory
                .Where(r => !r.IsEarly)
                .Average(r => r.TimeDifference)
        };
    }
}

public class TimingBias
{
    public double EarlyRatio { get; set; }
    public double AverageEarlyTiming { get; set; }
    public double AverageLateTiming { get; set; }
}
```

### 4.2 Per-Song Statistics

```csharp
public class SongStatistics
{
    public string SongName { get; set; }
    public string Difficulty { get; set; }
    public DateTime PlayedAt { get; set; }
    public JudgeStatistics JudgeStats { get; set; }
    public int HighScore { get; set; }
    public double BestAccuracy { get; set; }
}

public class SongStatsManager
{
    private Dictionary<string, List<SongStatistics>> songRecords = new();
    
    public void RecordPlay(string songName, string difficulty, SongStatistics stats)
    {
        var key = $"{songName}_{difficulty}";
        
        if (!songRecords.ContainsKey(key))
            songRecords[key] = new List<SongStatistics>();
        
        songRecords[key].Add(stats);
    }
    
    public SongStatistics GetBestRun(string songName, string difficulty)
    {
        var key = $"{songName}_{difficulty}";
        
        if (!songRecords.TryGetValue(key, out var runs))
            return null;
        
        return runs.OrderByDescending(r => r.BestAccuracy).FirstOrDefault();
    }
    
    public void PrintLeaderboard(string songName)
    {
        var diffStats = songRecords
            .Where(kvp => kvp.Key.StartsWith(songName))
            .OrderByDescending(kvp => kvp.Value.Max(r => r.BestAccuracy))
            .ToList();
        
        MelonLogger.Msg($"\n=== {songName} Leaderboard ===");
        foreach (var kvp in diffStats)
        {
            var best = kvp.Value.Max(r => r.BestAccuracy);
            MelonLogger.Msg($"{kvp.Key}: {best:F1}%");
        }
    }
}
```

---

## 5) Custom UI / Console Commands

### 5.1 Console Command System

```csharp
public interface IConsoleCommand
{
    string Name { get; }
    string Description { get; }
    void Execute(string[] args);
}

public class SetModeCommand : IConsoleCommand
{
    public string Name => "setmode";
    public string Description => "Set judgment mode: setmode <perfect|great|stats>";
    
    public void Execute(string[] args)
    {
        if (args.Length == 0)
        {
            MelonLogger.Msg("Usage: setmode <perfect|great|stats>");
            return;
        }
        
        switch (args[0].ToLower())
        {
            case "perfect":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
                MelonLogger.Msg("Forced Perfect mode enabled");
                break;
                
            case "great":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
                MelonLogger.Msg("Forced Great mode enabled");
                break;
                
            case "stats":
                JudgeHooks.SetJudgeManipulation(false);
                MelonLogger.Msg("Statistics-only mode (manipulation disabled)");
                break;
                
            default:
                MelonLogger.Warning("Unknown mode");
                break;
        }
    }
}

public class PrintStatsCommand : IConsoleCommand
{
    public string Name => "stats";
    public string Description => "Print current statistics";
    
    public void Execute(string[] args)
    {
        var stats = GRCJudgeMod.GetStatistics();
        
        MelonLogger.Msg("\n=== Judgment Statistics ===");
        MelonLogger.Msg($"Perfect: {stats.GetCount(JudgeGrade.Perfect)}");
        MelonLogger.Msg($"Great:   {stats.GetCount(JudgeGrade.Great)}");
        MelonLogger.Msg($"Good:    {stats.GetCount(JudgeGrade.Good)}");
        MelonLogger.Msg($"Miss:    {stats.GetCount(JudgeGrade.Miss)}");
        MelonLogger.Msg($"Total:   {stats.GetTotalCount()}");
        MelonLogger.Msg($"Accuracy:{stats.GetAccuracy():F1}%\n");
    }
}

public class ConsoleCommandManager
{
    private Dictionary<string, IConsoleCommand> commands = new();
    
    public ConsoleCommandManager()
    {
        RegisterCommand(new SetModeCommand());
        RegisterCommand(new PrintStatsCommand());
    }
    
    public void RegisterCommand(IConsoleCommand command)
    {
        commands[command.Name] = command;
        MelonLogger.Msg($"[CMD] '{command.Name}' registered");
    }
    
    public bool ExecuteCommand(string input)
    {
        var parts = input.Split(' ');
        var commandName = parts[0].ToLower();
        var args = parts.Skip(1).ToArray();
        
        if (commands.TryGetValue(commandName, out var command))
        {
            command.Execute(args);
            return true;
        }
        
        return false;
    }
}
```

---

## 6) Performance Customization

### 6.1 Dynamic Log Level

```csharp
public enum LogLevel
{
    Off = 0,
    Error = 1,
    Warning = 2,
    Info = 3,
    Debug = 4
}

public class Logger
{
    private static LogLevel currentLevel = LogLevel.Info;
    
    public static void SetLogLevel(LogLevel level)
    {
        currentLevel = level;
        MelonLogger.Msg($"Log level: {level}");
    }
    
    public static void LogError(string message)
    {
        if (currentLevel >= LogLevel.Error)
            MelonLogger.Error(message);
    }
    
    public static void LogWarning(string message)
    {
        if (currentLevel >= LogLevel.Warning)
            MelonLogger.Warning(message);
    }
    
    public static void LogInfo(string message)
    {
        if (currentLevel >= LogLevel.Info)
            MelonLogger.Msg(message);
    }
    
    public static void LogDebug(string message)
    {
        if (currentLevel >= LogLevel.Debug)
            MelonLogger.Msg($"[DEBUG] {message}");
    }
}
```

---

## 7) Future Feature Development Guide

### 7.1 Developing a New Modifier

1. Implement the `IJudgeModifier` interface
2. Set `Priority` (ordering relative to other modifiers)
3. Implement `ModifyJudge()` logic
4. Call `ModifierManager.RegisterModifier()`

**Template**:
```csharp
public class MyCustomModifier : IJudgeModifier
{
    public int Priority => 25;  // Priority
    public string Name => "MyCustom";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // Implement logic
        return original;
    }
}
```

### 7.2 Developing a New Event Listener

1. Subscribe to `JudgeEvents.OnJudgeProcessed`
2. Implement the event handler
3. Call `Unsubscribe()` when no longer needed

---

**This guide provides a foundation for extending GRC Judge Mod. For more complex details, refer to [ARCHITECTURE.md](ARCHITECTURE.md).**
