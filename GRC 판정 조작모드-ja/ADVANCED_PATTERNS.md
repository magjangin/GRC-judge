[한국어](../GRC%20판정%20조작모드/ADVANCED_PATTERNS.md) · [English](../GRC%20판정%20조작모드-en/ADVANCED_PATTERNS.md) · [日本語](../GRC%20판정%20조작모드-ja/ADVANCED_PATTERNS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ADVANCED_PATTERNS.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - 高度なパターンと拡張性ガイド

このドキュメントでは、**高度な技術、拡張パターン、カスタマイズ**の方法を説明します。

## 1) プラグイン／モディファイアアーキテクチャ

### 1.1 判定修正者（Modifier）パターン

```csharp
/// <summary>判定値を修正するインターフェース</summary>
public interface IJudgeModifier
{
    /// <summary>
    /// 元の判定を修正します。
    /// </summary>
    /// <param name="original">元の判定</param>
    /// <param name="context">判定コンテキスト</param>
    /// <returns>修正後の判定</returns>
    JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context);
    
    /// <summary>修正者の優先順位（小さいほど先に実行）</summary>
    int Priority { get; }
    
    /// <summary>修正者の名前</summary>
    string Name { get; }
}
```

### 1.2 具体的な実装例

#### `PassthroughModifier`（何もしない）

```csharp
public class PassthroughModifier : IJudgeModifier
{
    public int Priority => int.MaxValue;
    public string Name => "Passthrough";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        return original;  // 変更なし
    }
}
```

#### `PerfectForceModifier`（Perfect 強制）

```csharp
public class PerfectForceModifier : IJudgeModifier
{
    public int Priority => 10;
    public string Name => "PerfectForce";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // NUM ノーツを除外
        if (context.NoteType?.Contains("NUM") ?? false)
            return original;
        
        return JudgeGrade.Perfect;
    }
}
```

#### `TimingBasedModifier`（タイミングベース調整）

```csharp
public class TimingBasedModifier : IJudgeModifier
{
    public int Priority => 20;
    public string Name => "TimingBased";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // タイミング誤差でグレードを決定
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

#### `RandomModifier`（ランダム）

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

### 1.3 修正者マネージャー

```csharp
public class ModifierManager
{
    private List<IJudgeModifier> modifiers = new();
    
    /// <summary>修正者の登録</summary>
    public void RegisterModifier(IJudgeModifier modifier)
    {
        modifiers.Add(modifier);
        modifiers = modifiers.OrderBy(m => m.Priority).ToList();
        
        MelonLogger.Msg($"[MODIFIER] {modifier.Name} 登録完了 (Priority: {modifier.Priority})");
    }
    
    /// <summary>修正者の削除</summary>
    public void UnregisterModifier(string name)
    {
        var modifier = modifiers.FirstOrDefault(m => m.Name == name);
        if (modifier != null)
        {
            modifiers.Remove(modifier);
            MelonLogger.Msg($"[MODIFIER] {name} 削除完了");
        }
    }
    
    /// <summary>すべての修正者を適用</summary>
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

### 1.4 統合

```csharp
public class EnhancedJudgeHooks
{
    private static ModifierManager modifierManager = new();
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        var original = ExtractJudgeGrade(onJudgeParam);
        var context = new JudgeResult { Grade = original };
        
        // 修正者を適用
        var modified = modifierManager.ApplyModifiers(original, context);
        
        // 修正された場合はゲームに反映
        if (modified != original)
        {
            SetJudgeGrade(onJudgeParam, modified);
        }
    }
}
```

---

## 2) イベント駆動アーキテクチャ

### 2.1 イベント定義

```csharp
/// <summary>判定処理イベント</summary>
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
    /// <summary>判定が処理されるときに発生</summary>
    public static event EventHandler<JudgeProcessedEventArgs> OnJudgeProcessed;
    
    /// <summary>統計が更新されるときに発生</summary>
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

### 2.2 イベントリスナー例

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
            MelonLogger.Msg($"[EVENT] 判定修正: {e.OriginalGrade} → {e.FinalGrade}");
        }
    }
    
    private void OnStatisticsUpdated_Handler(object sender, StatisticsUpdatedEventArgs e)
    {
        if (e.TotalCount % 10 == 0)
        {
            MelonLogger.Msg($"[EVENT] 合計 {e.TotalCount} 件, 精度: {e.CurrentAccuracy:F1}%");
        }
    }
}
```

---

## 3) データの保存および読み込み

### 3.1 JSON ベース設定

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

### 3.2 設定マネージャー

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
            
            MelonLogger.Msg($"[CONFIG] 設定読み込み: {CONFIG_PATH}");
            return config;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[CONFIG] 設定読み込み失敗: {ex.Message}");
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
            
            MelonLogger.Msg($"[CONFIG] 設定保存: {CONFIG_PATH}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[CONFIG] 設定保存失敗: {ex.Message}");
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

## 4) 統計の高度な分析

### 4.1 パフォーマンス追跡

```csharp
public class PerformanceTracker
{
    private List<JudgeResult> judgeHistory = new();
    
    public void RecordJudge(JudgeResult result)
    {
        judgeHistory.Add(result);
    }
    
    /// <summary>時間帯別の精度</summary>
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
    
    /// <summary>連続した Perfect 数の最大値</summary>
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
    
    /// <summary>タイミング偏りの分析</summary>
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

### 4.2 楽曲別統計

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
        
        MelonLogger.Msg($"\n=== {songName} ランキング ===");
        foreach (var kvp in diffStats)
        {
            var best = kvp.Value.Max(r => r.BestAccuracy);
            MelonLogger.Msg($"{kvp.Key}: {best:F1}%");
        }
    }
}
```

---

## 5) カスタム UI／コンソールコマンド

### 5.1 コンソールコマンドシステム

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
    public string Description => "判定モード設定: setmode <perfect|great|stats>";
    
    public void Execute(string[] args)
    {
        if (args.Length == 0)
        {
            MelonLogger.Msg("使い方: setmode <perfect|great|stats>");
            return;
        }
        
        switch (args[0].ToLower())
        {
            case "perfect":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
                MelonLogger.Msg("Perfect 強制モード有効化");
                break;
                
            case "great":
                JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
                MelonLogger.Msg("Great 強制モード有効化");
                break;
                
            case "stats":
                JudgeHooks.SetJudgeManipulation(false);
                MelonLogger.Msg("統計収集モード (操作無効化)");
                break;
                
            default:
                MelonLogger.Warning("不明なモード");
                break;
        }
    }
}

public class PrintStatsCommand : IConsoleCommand
{
    public string Name => "stats";
    public string Description => "現在の統計を出力";
    
    public void Execute(string[] args)
    {
        var stats = GRCJudgeMod.GetStatistics();
        
        MelonLogger.Msg("\n=== 判定統計 ===");
        MelonLogger.Msg($"Perfect: {stats.GetCount(JudgeGrade.Perfect)}");
        MelonLogger.Msg($"Great:   {stats.GetCount(JudgeGrade.Great)}");
        MelonLogger.Msg($"Good:    {stats.GetCount(JudgeGrade.Good)}");
        MelonLogger.Msg($"Miss:    {stats.GetCount(JudgeGrade.Miss)}");
        MelonLogger.Msg($"合計:    {stats.GetTotalCount()}");
        MelonLogger.Msg($"精度:    {stats.GetAccuracy():F1}%\n");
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
        MelonLogger.Msg($"[CMD] '{command.Name}' 登録完了");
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

## 6) パフォーマンスカスタマイズ

### 6.1 動的ログレベル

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
        MelonLogger.Msg($"ログレベル: {level}");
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

## 7) 今後の機能開発ガイド

### 7.1 新しい Modifier の開発

1. `IJudgeModifier` インターフェースを実装
2. `Priority` を設定（他の Modifier との順序）
3. `ModifyJudge()` ロジックを実装
4. `ModifierManager.RegisterModifier()` を呼び出し

**テンプレート**:
```csharp
public class MyCustomModifier : IJudgeModifier
{
    public int Priority => 25;  // 優先順位
    public string Name => "MyCustom";
    
    public JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context)
    {
        // ロジック実装
        return original;
    }
}
```

### 7.2 新しいイベントリスナーの開発

1. `JudgeEvents.OnJudgeProcessed` を購読
2. イベントハンドラーを実装
3. 必要に応じて `Unsubscribe()`

---

**このガイドは GRC Judge Mod の拡張開発のための基礎を提供します。より複雑な機能については [ARCHITECTURE.md](ARCHITECTURE.md) を参照してください。**
