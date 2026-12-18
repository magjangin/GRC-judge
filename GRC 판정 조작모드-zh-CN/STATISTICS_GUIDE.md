[한국어](../GRC%20판정%20조작모드/STATISTICS_GUIDE.md) · [English](../GRC%20판정%20조작모드-en/STATISTICS_GUIDE.md) · [日本語](../GRC%20판정%20조작모드-ja/STATISTICS_GUIDE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/STATISTICS_GUIDE.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 统计分析指南

本文档介绍**判定数据分析、可视化以及洞察提取**的方法。

## 1) 基础统计指标

### 1.1 准确率（Accuracy）

**定义**：
```text
准确率 = (Perfect + Great) / Total × 100 [%]
```

**含义**：
- 良好判定（Perfect/Great）的占比
- 体现玩家技术水平的核心指标

**解读**：
| 范围 | 评价 | 状态 |
|------|------|------|
| 90~100% | 顶尖高手 | 对曲目掌握极佳 |
| 80~90% | 进阶玩家 | 稳定游玩 |
| 70~80% | 中级玩家 | 具备基础以上实力 |
| 50~70% | 初级玩家 | 仍在学习中 |
| <50% | 尚未熟练 | 需要充分练习 |

### 1.2 Miss 率

**定义**：
```text
Miss 率 = Miss / Total × 100 [%]
```

**含义**：
- 完全漏掉音符的比例
- Miss 较多说明尚未适应曲目或注意力不足

**降低方法**：
1. 反复练习曲目
2. 调整流速（从较慢速度开始）
3. 检查状态（疲劳、压力）

### 1.3 Good 占比

**定义**：
```text
Good 占比 = Good / Total × 100 [%]
```

**含义**：
- 时机较为模糊的判定比例
- Good 偏高可能说明节奏/时机把握不足

## 2) 时机分析

### 2.1 提前/延后偏向（Bias）

```csharp
public class TimingAnalysis
{
    public static void AnalyzeTimingBias(List<JudgeResult> results)
    {
        var earlyCount = results.Count(r => r.IsEarly);
        var lateCount = results.Count(r => !r.IsEarly);
        
        double earlyRatio = earlyCount / (double)(earlyCount + lateCount);
        
        MelonLogger.Msg("=== 时机分析 ===");
        MelonLogger.Msg($"提前: {earlyCount} ({earlyRatio*100:F1}%)");
        MelonLogger.Msg($"延后: {lateCount} ({(1-earlyRatio)*100:F1}%)");
        
        if (earlyRatio > 0.6)
            MelonLogger.Msg("→ 提前偏向: 输入可稍微放晚一点");
        else if (earlyRatio < 0.4)
            MelonLogger.Msg("→ 延后偏向: 输入可稍微提前一点");
        else
            MelonLogger.Msg("→ 均衡: 时机把握良好");
    }
}
```

### 2.2 时机误差分布

```csharp
public class TimingDistribution
{
    public static void ShowDistribution(List<JudgeResult> results)
    {
        var histogram = results
            .GroupBy(r => r.TimeDifference / 5)  // 按 5 个采样单位分组
            .OrderBy(g => g.Key)
            .ToList();
        
        MelonLogger.Msg("=== 时机误差分布 ===");
        
        foreach (var group in histogram)
        {
            var timing = group.Key * 5;
            var count = group.Count();
            var bar = new string('█', count / 2);
            
            MelonLogger.Msg($"{timing,4}ms: {bar} ({count})");
        }
    }
}
```

## 3) 表现趋势分析

### 3.1 分段准确率变化

```csharp
public class PerformanceTrend
{
    /// <summary>追踪每 100 个音符的准确率变化</summary>
    public static void ShowProgressionTrend(List<JudgeResult> results)
    {
        const int WINDOW_SIZE = 100;
        
        MelonLogger.Msg("=== 分段准确率 ===");
        
        for (int i = 0; i < results.Count; i += WINDOW_SIZE)
        {
            var window = results.Skip(i).Take(WINDOW_SIZE).ToList();
            var accuracy = CalculateAccuracy(window);
            var position = i / WINDOW_SIZE + 1;
            
            MelonLogger.Msg($"分段 {position}: {accuracy:F1}%");
        }
    }
    
    private static double CalculateAccuracy(List<JudgeResult> judges)
    {
        if (judges.Count == 0) return 0;
        
        var goodCount = judges.Count(j => 
            j.Grade == JudgeGrade.Perfect || j.Grade == JudgeGrade.Great);
        
        return goodCount / (double)judges.Count * 100;
    }
}
```

### 3.2 连续 Perfect 追踪

```csharp
public class StreakAnalysis
{
    public static int GetCurrentStreak(List<JudgeResult> results)
    {
        int streak = 0;
        
        for (int i = results.Count - 1; i >= 0; i--)
        {
            if (results[i].Grade == JudgeGrade.Perfect)
                streak++;
            else
                break;
        }
        
        return streak;
    }
    
    public static int GetLongestStreak(List<JudgeResult> results)
    {
        int maxStreak = 0;
        int currentStreak = 0;
        
        foreach (var judge in results)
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
    
    public static void ShowStreakStats(List<JudgeResult> results)
    {
        var current = GetCurrentStreak(results);
        var longest = GetLongestStreak(results);
        
        MelonLogger.Msg("=== 连续 Perfect ===");
        MelonLogger.Msg($"当前: {current}");
        MelonLogger.Msg($"最高: {longest}");
    }
}
```

## 4) 按曲目对比分析

### 4.1 按难度统计准确率

```csharp
public class DifficultyAnalysis
{
    public static void CompareDifficulties(Dictionary<string, JudgeStatistics> byDifficulty)
    {
        MelonLogger.Msg("=== 按难度统计准确率 ===");
        
        foreach (var kvp in byDifficulty.OrderBy(x => x.Key))
        {
            var accuracy = kvp.Value.GetAccuracy();
            var total = kvp.Value.GetTotalCount();
            
            MelonLogger.Msg($"{kvp.Key}: {accuracy:F1}% ({total} 个)");
        }
    }
}
```

### 4.2 按曲目对比表现

```csharp
public class SongComparison
{
    public static void RankSongs(Dictionary<string, JudgeStatistics> bySong)
    {
        var ranked = bySong
            .OrderByDescending(x => x.Value.GetAccuracy())
            .ThenByDescending(x => x.Value.GetTotalCount())
            .ToList();
        
        MelonLogger.Msg("=== 按曲目准确率排名 ===");
        
        for (int i = 0; i < ranked.Count; i++)
        {
            var song = ranked[i];
            var accuracy = song.Value.GetAccuracy();
            
            MelonLogger.Msg($"{i+1}. {song.Key}: {accuracy:F1}%");
        }
    }
}
```

## 5) 会话分析

### 5.1 游玩会话定义

```csharp
public class PlaySession
{
    public string SessionId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int TotalJudges { get; set; }
    public double FinalAccuracy { get; set; }
    public List<string> SongsPlayed { get; set; }
}

public class SessionAnalyzer
{
    private List<PlaySession> sessions = new();
    private PlaySession currentSession = null;
    
    public void StartSession()
    {
        currentSession = new PlaySession
        {
            SessionId = Guid.NewGuid().ToString(),
            StartTime = DateTime.Now,
            SongsPlayed = new List<string>()
        };
        
        MelonLogger.Msg($"[SESSION] 开始: {currentSession.SessionId}");
    }
    
    public void EndSession()
    {
        if (currentSession == null) return;
        
        currentSession.EndTime = DateTime.Now;
        currentSession.TotalJudges = GRCJudgeMod.GetStatistics().GetTotalCount();
        currentSession.FinalAccuracy = GRCJudgeMod.GetStatistics().GetAccuracy();
        
        sessions.Add(currentSession);
        
        MelonLogger.Msg($"[SESSION] 结束: {currentSession.FinalAccuracy:F1}% " +
            $"({currentSession.TotalJudges} 个)");
        
        currentSession = null;
    }
    
    public void PrintSessionStats()
    {
        if (sessions.Count == 0)
        {
            MelonLogger.Msg("暂无已记录的会话");
            return;
        }
        
        var totalTime = sessions.Sum(s => (s.EndTime - s.StartTime).TotalSeconds);
        var avgAccuracy = sessions.Average(s => s.FinalAccuracy);
        var bestSession = sessions.MaxBy(s => s.FinalAccuracy);
        
        MelonLogger.Msg("=== 会话统计 ===");
        MelonLogger.Msg($"会话数量: {sessions.Count}");
        MelonLogger.Msg($"总游玩时长: {totalTime / 60:F0} 分钟");
        MelonLogger.Msg($"平均准确率: {avgAccuracy:F1}%");
        MelonLogger.Msg($"最高准确率: {bestSession.FinalAccuracy:F1}%");
    }
}
```

## 6) 进步追踪

### 6.1 按时间段追踪进步

```csharp
public class ProgressTracking
{
    private Dictionary<DateTime, JudgeStatistics> dailyStats = new();
    
    public void RecordDailyStats()
    {
        var today = DateTime.Now.Date;
        var stats = GRCJudgeMod.GetStatistics();
        
        if (!dailyStats.ContainsKey(today))
        {
            dailyStats[today] = new JudgeStatistics();
        }
        
        dailyStats[today] = stats;
    }
    
    public void ShowProgress()
    {
        MelonLogger.Msg("=== 每日进步 ===");
        
        foreach (var kvp in dailyStats.OrderBy(x => x.Key))
        {
            var date = kvp.Key.ToString("yyyy-MM-dd");
            var accuracy = kvp.Value.GetAccuracy();
            
            MelonLogger.Msg($"{date}: {accuracy:F1}%");
        }
    }
    
    /// <summary>每周平均准确率</summary>
    public double GetWeeklyAverage()
    {
        var thisWeek = dailyStats
            .Where(x => (DateTime.Now - x.Key).TotalDays <= 7)
            .Average(x => x.Value.GetAccuracy());
        
        return thisWeek;
    }
}
```

### 6.2 目标追踪

```csharp
public class GoalTracking
{
    public class Goal
    {
        public string Name { get; set; }
        public double TargetAccuracy { get; set; }
        public string Song { get; set; }
        public string Difficulty { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? AchievedAt { get; set; }
    }
    
    private List<Goal> goals = new();
    
    public void AddGoal(string name, double targetAccuracy, 
        string song = null, string difficulty = null)
    {
        var goal = new Goal
        {
            Name = name,
            TargetAccuracy = targetAccuracy,
            Song = song,
            Difficulty = difficulty,
            CreatedAt = DateTime.Now
        };
        
        goals.Add(goal);
        MelonLogger.Msg($"[GOAL] 新增目标: {name} ({targetAccuracy:F1}%)");
    }
    
    public void CheckGoals(JudgeStatistics currentStats)
    {
        var currentAccuracy = currentStats.GetAccuracy();
        
        foreach (var goal in goals.Where(g => g.AchievedAt == null))
        {
            if (currentAccuracy >= goal.TargetAccuracy)
            {
                goal.AchievedAt = DateTime.Now;
                
                var daysToAchieve = (goal.AchievedAt.Value - goal.CreatedAt).Days;
                MelonLogger.Msg($"🎉 [GOAL] 达成目标: {goal.Name} ({daysToAchieve} 天)");
            }
        }
    }
}
```

## 7) 数据导出

### 7.1 导出为 CSV 格式

```csharp
public class DataExporter
{
    public static void ExportToCSV(List<JudgeResult> judges, string filename)
    {
        try
        {
            var lines = new List<string>();
            
            // 表头
            lines.Add("Index,Grade,TimeDifference,IsEarly,Timestamp");
            
            // 数据
            for (int i = 0; i < judges.Count; i++)
            {
                var j = judges[i];
                lines.Add($"{i},{j.Grade},{j.TimeDifference},{j.IsEarly},{j.Timestamp:O}");
            }
            
            File.WriteAllLines(filename, lines);
            MelonLogger.Msg($"[EXPORT] CSV 已保存: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] 导出失败: {ex.Message}");
        }
    }
}
```

### 7.2 导出为 JSON 格式

```csharp
public class JsonExporter
{
    public static void ExportStats(JudgeStatistics stats, string filename)
    {
        var data = new
        {
            Perfect = stats.GetCount(JudgeGrade.Perfect),
            Great = stats.GetCount(JudgeGrade.Great),
            Good = stats.GetCount(JudgeGrade.Good),
            Miss = stats.GetCount(JudgeGrade.Miss),
            Total = stats.GetTotalCount(),
            Accuracy = stats.GetAccuracy(),
            ExportedAt = DateTime.Now
        };
        
        try
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(filename, json);
            
            MelonLogger.Msg($"[EXPORT] JSON 已保存: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] JSON 保存失败: {ex.Message}");
        }
    }
}
```

## 8) 高级分析示例

### 8.1 游玩风格分析

```csharp
public class PlayStyleAnalysis
{
    public enum PlayStyle
    {
        Aggressive,      // 判定偏快，提前偏向
        Conservative,    // 稳健型，略微偏晚
        Inconsistent,    // 不稳定，Good 较多
        Perfect,         // 完美
    }
    
    public static PlayStyle AnalyzeStyle(JudgeStatistics stats, 
        TimingBias timing)
    {
        var accuracy = stats.GetAccuracy();
        var missRatio = stats.GetCount(JudgeGrade.Miss) / 
                       (double)stats.GetTotalCount();
        
        // 完美
        if (accuracy > 95 && missRatio < 0.02)
            return PlayStyle.Perfect;
        
        // 激进型
        if (timing.EarlyRatio > 0.65 && accuracy > 80)
            return PlayStyle.Aggressive;
        
        // 保守型
        if (timing.EarlyRatio < 0.35 && accuracy > 85)
            return PlayStyle.Conservative;
        
        // 不稳定
        return PlayStyle.Inconsistent;
    }
}
```

### 8.2 难度推测

```csharp
public class DifficultyEstimation
{
    /// <summary>根据玩家在曲目中的准确率推测适合的难度等级</summary>
    public static string EstimateSuitableDifficulty(double accuracy)
    {
        return accuracy switch
        {
            >= 95 => "EXTREME",
            >= 90 => "HARD",
            >= 80 => "NORMAL",
            >= 70 => "EASY",
            _ => "BEGINNER"
        };
    }
}
```

---

**通过统计分析掌握玩家薄弱环节并制定改进方向！**
