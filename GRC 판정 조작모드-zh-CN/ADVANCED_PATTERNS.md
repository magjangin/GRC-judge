[한국어](../GRC%20판정%20조작모드/ADVANCED_PATTERNS.md) · [English](../GRC%20판정%20조작모드-en/ADVANCED_PATTERNS.md) · [日本語](../GRC%20판정%20조작모드-ja/ADVANCED_PATTERNS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ADVANCED_PATTERNS.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 高级模式与可扩展性指南

本文档介绍**高级技术、扩展模式与自定义开发**方法。

## 1) 插件/修改器架构

### 1.1 判定修改器（Modifier）模式

```csharp
/// <summary>用于修改判定值的接口</summary>
public interface IJudgeModifier
{
    /// <summary>
    /// 修改原始判定。
    /// </summary>
    /// <param name="original">原始判定</param>
    /// <param name="context">判定上下文</param>
    /// <returns>修改后的判定</returns>
    JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context);
    
    /// <summary>修改器优先级（数值越小越先执行）</summary>
    int Priority { get; }
    
    /// <summary>修改器名称</summary>
    string Name { get; }
}
```

### 1.2 具体实现示例

#### `PassthroughModifier`（直通，不做任何修改）

```csharp
public class PassthroughModifier : IJudgeModifier
{
    public int Priority => int.MaxValue;
    public string Name => "Passthrough";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        return original;  // 不做更改
    }
}
```

#### `PerfectForceModifier`（强制 Perfect）

```csharp
public class PerfectForceModifier : IJudgeModifier
{
    public int Priority => 10;
    public string Name => "PerfectForce";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // 排除 NUM 音符
        if (context.NoteType?.Contains("NUM") ?? false)
            return original;
        
        return JudgeGrade.Perfect;
    }
}
```

#### `TimingBasedModifier`（基于时机的调整）

```csharp
public class TimingBasedModifier : IJudgeModifier
{
    public int Priority => 20;
    public string Name => "TimingBased";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // 根据时机误差决定等级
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

#### `RandomModifier`（随机修改）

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

### 1.3 修改器管理器

```csharp
public class ModifierManager
{
    private List<IJudgeModifier> modifiers = new();
    
    /// <summary>注册修改器</summary>
    public void RegisterModifier(IJudgeModifier modifier)
    {
        modifiers.Add(modifier);
        modifiers = modifiers.OrderBy(m => m.Priority).ToList();
        
        MelonLogger.Msg($"[MODIFIER] {modifier.Name} 已注册 (Priority: {modifier.Priority})");
    }
    
    /// <summary>移除修改器</summary>
    public void UnregisterModifier(string name)
    {
        var modifier = modifiers.FirstOrDefault(m => m.Name == name);
        if (modifier != null)
        {
            modifiers.Remove(modifier);
            MelonLogger.Msg($"[MODIFIER] {name} 已移除");
        }
    }
    
    /// <summary>应用所有修改器</summary>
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

### 1.4 集成

```csharp
public class EnhancedJudgeHooks
{
    private static ModifierManager modifierManager = new();
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        var original = ExtractJudgeGrade(onJudgeParam);
        var context = new JudgeResult { Grade = original };
        
        // 应用修改器
        var modified = modifierManager.ApplyModifiers(original, context);
        
        // 若发生修改则回写到游戏
        if (modified != original)
        {
            SetJudgeGrade(onJudgeParam, modified);
        }
    }
}
```

---

## 2) 事件驱动架构

### 2.1 事件定义

```csharp
/// <summary>判定处理事件参数</summary>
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
    /// <summary>处理判定时触发</summary>
    public static event EventHandler<JudgeProcessedEventArgs> OnJudgeProcessed;
    
    /// <summary>统计数据更新时触发</summary>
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

### 2.2 事件监听器示例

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
            MelonLogger.Msg($"[EVENT] 判定已修改: {e.OriginalGrade} → {e.FinalGrade}");
        }
    }
    
    private void OnStatisticsUpdated_Handler(object sender, StatisticsUpdatedEventArgs e)
    {
        if (e.TotalCount % 10 == 0)
        {
            MelonLogger.Msg($"[EVENT] 总计 {e.TotalCount} 个，准确率: {e.CurrentAccuracy:F1}%");
        }
    }
}
```

---

## 3) 数据保存与加载

### 3.1 基于 JSON 的配置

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

### 3.2 配置管理器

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
            
            MelonLogger.Msg($"[CONFIG] 已加载配置: {CONFIG_PATH}");
            return config;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[CONFIG] 加载配置失败: {ex.Message}");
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
            
            MelonLogger.Msg($"[CONFIG] 已保存配置: {CONFIG_PATH}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[CONFIG] 保存配置失败: {ex.Message}");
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

## 4) 高级统计分析

### 4.1 表现追踪

```csharp
public class PerformanceTracker
{
    private List<JudgeResult> judgeHistory = new();
    
    public void RecordJudge(JudgeResult result)
    {
        judgeHistory.Add(result);
    }
    
    /// <summary>按秒统计准确率</summary>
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
    
    /// <summary>最长连续 Perfect 次数</summary>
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
    
    /// <summary>时机偏移分析</summary>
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

### 4.2 按曲目统计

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
        
        MelonLogger.Msg($"\n=== {songName} 排行榜 ===");
        foreach (var kvp in diffStats)
        {
            var best = kvp.Value.Max(r => r.BestAccuracy);
            MelonLogger.Msg($"{kvp.Key}: {best:F1}%");
        }
    }
}
```

---

## 5) 自定义 UI / 控制台命令

### 5.1 控制台命令系统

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
    public string Description => "设置判定模式: setmode <perfect|great|stats>";
    
    public void Execute(string[] args)
    {
        if (args.Length == 0)
        {
            MelonLogger.Msg("用法: setmode <perfect|great|stats>");
            return;
        }
        
        switch (args[0].ToLower())
        {
            case "perfect":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
                MelonLogger.Msg("已启用强制 Perfect 模式");
                break;
                
            case "great":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
                MelonLogger.Msg("已启用强制 Great 模式");
                break;
                
            case "stats":
                JudgeHooks.SetJudgeManipulation(false);
                MelonLogger.Msg("统计收集模式 (已禁用修改)");
                break;
                
            default:
                MelonLogger.Warning("未知模式");
                break;
        }
    }
}

public class PrintStatsCommand : IConsoleCommand
{
    public string Name => "stats";
    public string Description => "输出当前统计数据";
    
    public void Execute(string[] args)
    {
        var stats = GRCJudgeMod.GetStatistics();
        
        MelonLogger.Msg("\n=== 判定统计 ===");
        MelonLogger.Msg($"Perfect: {stats.GetCount(JudgeGrade.Perfect)}");
        MelonLogger.Msg($"Great:   {stats.GetCount(JudgeGrade.Great)}");
        MelonLogger.Msg($"Good:    {stats.GetCount(JudgeGrade.Good)}");
        MelonLogger.Msg($"Miss:    {stats.GetCount(JudgeGrade.Miss)}");
        MelonLogger.Msg($"总计:    {stats.GetTotalCount()}");
        MelonLogger.Msg($"准确率:  {stats.GetAccuracy():F1}%\n");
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
        MelonLogger.Msg($"[CMD] '{command.Name}' 已注册");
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

## 6) 性能自定义

### 6.1 动态日志级别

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
        MelonLogger.Msg($"日志级别: {level}");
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

## 7) 后续功能开发指南

### 7.1 开发新的 Modifier

1. 实现 `IJudgeModifier` 接口
2. 设置 `Priority`（与其他 Modifier 的执行顺序）
3. 实现 `ModifyJudge()` 逻辑
4. 调用 `ModifierManager.RegisterModifier()`

**模板**：
```csharp
public class MyCustomModifier : IJudgeModifier
{
    public int Priority => 25;  // 优先级
    public string Name => "MyCustom";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // 实现逻辑
        return original;
    }
}
```

### 7.2 开发新的事件监听器

1. 订阅 `JudgeEvents.OnJudgeProcessed`
2. 实现事件处理函数
3. 需要时调用 `Unsubscribe()`

---

**本指南为 GRC Judge Mod 的扩展开发提供基础。有关更复杂的功能，请参阅 [ARCHITECTURE.md](ARCHITECTURE.md)。**
