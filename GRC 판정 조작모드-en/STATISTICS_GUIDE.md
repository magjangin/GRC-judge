[한국어](../GRC%20판정%20조작모드/STATISTICS_GUIDE.md) · [English](../GRC%20판정%20조작모드-en/STATISTICS_GUIDE.md) · [日本語](../GRC%20판정%20조작모드-ja/STATISTICS_GUIDE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/STATISTICS_GUIDE.md)

> This is a translation of the Korean document.

# GRC Judge Mod - Statistics Analysis Guide

This document covers **judgment data analysis, visualization, and deriving insights**.

## 1) Core Statistical Metrics

### 1.1 Accuracy

**Definition**:
```text
Accuracy = (Perfect + Great) / Total × 100 [%]
```

**Meaning**:
- Ratio of positive judgments (Perfect/Great)
- Core metric representing a player's skill level

**Interpretation**:
| Range | Rating | Situation |
|-------|--------|-----------|
| 90–100% | Master | Chart thoroughly mastered |
| 80–90% | Advanced | Consistent play |
| 70–80% | Intermediate | Above basic skill |
| 50–70% | Beginner | Still learning |
| <50% | Novice | Needs sufficient practice |

### 1.2 Miss Rate

**Definition**:
```text
Miss Rate = Miss / Total × 100 [%]
```

**Meaning**:
- Ratio of completely missed notes
- High Miss count indicates an unfamiliar chart or lack of focus

**How to reduce**:
1. Practice the song repeatedly
2. Adjust scroll speed (start from a slower speed)
3. Check physical condition (fatigue, stress)

### 1.3 Good Ratio

**Definition**:
```text
Good Ratio = Good / Total × 100 [%]
```

**Meaning**:
- Ratio of borderline-timed judgments
- High Good ratio may indicate weak timing sense

## 2) Timing Analysis

### 2.1 Early / Late Bias

```csharp
public class TimingAnalysis
{
    public static void AnalyzeTimingBias(List<JudgeResult> results)
    {
        var earlyCount = results.Count(r => r.IsEarly);
        var lateCount = results.Count(r => !r.IsEarly);
        
        double earlyRatio = earlyCount / (double)(earlyCount + lateCount);
        
        MelonLogger.Msg("=== Timing Analysis ===");
        MelonLogger.Msg($"Early: {earlyCount} ({earlyRatio*100:F1}%)");
        MelonLogger.Msg($"Late:  {lateCount} ({(1-earlyRatio)*100:F1}%)");
        
        if (earlyRatio > 0.6)
            MelonLogger.Msg("→ Early bias: press slightly later");
        else if (earlyRatio < 0.4)
            MelonLogger.Msg("→ Late bias: press slightly earlier");
        else
            MelonLogger.Msg("→ Balanced: good timing");
    }
}
```

### 2.2 Timing Offset Distribution

```csharp
public class TimingDistribution
{
    public static void ShowDistribution(List<JudgeResult> results)
    {
        var histogram = results
            .GroupBy(r => r.TimeDifference / 5)  // Group in 5-sample buckets
            .OrderBy(g => g.Key)
            .ToList();
        
        MelonLogger.Msg("=== Timing Offset Distribution ===");
        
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

## 3) Performance Trend Analysis

### 3.1 Section-by-Section Accuracy Progression

```csharp
public class PerformanceTrend
{
    /// <summary>Track accuracy changes every 100 notes</summary>
    public static void ShowProgressionTrend(List<JudgeResult> results)
    {
        const int WINDOW_SIZE = 100;
        
        MelonLogger.Msg("=== Section Accuracy ===");
        
        for (int i = 0; i < results.Count; i += WINDOW_SIZE)
        {
            var window = results.Skip(i).Take(WINDOW_SIZE).ToList();
            var accuracy = CalculateAccuracy(window);
            var position = i / WINDOW_SIZE + 1;
            
            MelonLogger.Msg($"Section {position}: {accuracy:F1}%");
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

### 3.2 Consecutive Perfect Streak Tracking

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
        
        MelonLogger.Msg("=== Consecutive Perfects ===");
        MelonLogger.Msg($"Current: {current}");
        MelonLogger.Msg($"Best:    {longest}");
    }
}
```

## 4) Per-Song Comparative Analysis

### 4.1 Accuracy by Difficulty

```csharp
public class DifficultyAnalysis
{
    public static void CompareDifficulties(Dictionary<string, JudgeStatistics> byDifficulty)
    {
        MelonLogger.Msg("=== Accuracy by Difficulty ===");
        
        foreach (var kvp in byDifficulty.OrderBy(x => x.Key))
        {
            var accuracy = kvp.Value.GetAccuracy();
            var total = kvp.Value.GetTotalCount();
            
            MelonLogger.Msg($"{kvp.Key}: {accuracy:F1}% ({total} notes)");
        }
    }
}
```

### 4.2 Song-by-Song Performance Ranking

```csharp
public class SongComparison
{
    public static void RankSongs(Dictionary<string, JudgeStatistics> bySong)
    {
        var ranked = bySong
            .OrderByDescending(x => x.Value.GetAccuracy())
            .ThenByDescending(x => x.Value.GetTotalCount())
            .ToList();
        
        MelonLogger.Msg("=== Per-Song Accuracy Ranking ===");
        
        for (int i = 0; i < ranked.Count; i++)
        {
            var song = ranked[i];
            var accuracy = song.Value.GetAccuracy();
            
            MelonLogger.Msg($"{i+1}. {song.Key}: {accuracy:F1}%");
        }
    }
}
```

## 5) Session Analysis

### 5.1 Play Session Definition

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
        
        MelonLogger.Msg($"[SESSION] Started: {currentSession.SessionId}");
    }
    
    public void EndSession()
    {
        if (currentSession == null) return;
        
        currentSession.EndTime = DateTime.Now;
        currentSession.TotalJudges = GRCJudgeMod.GetStatistics().GetTotalCount();
        currentSession.FinalAccuracy = GRCJudgeMod.GetStatistics().GetAccuracy();
        
        sessions.Add(currentSession);
        
        MelonLogger.Msg($"[SESSION] Ended: {currentSession.FinalAccuracy:F1}% " +
            $"({currentSession.TotalJudges} judges)");
        
        currentSession = null;
    }
    
    public void PrintSessionStats()
    {
        if (sessions.Count == 0)
        {
            MelonLogger.Msg("No recorded sessions");
            return;
        }
        
        var totalTime = sessions.Sum(s => (s.EndTime - s.StartTime).TotalSeconds);
        var avgAccuracy = sessions.Average(s => s.FinalAccuracy);
        var bestSession = sessions.MaxBy(s => s.FinalAccuracy);
        
        MelonLogger.Msg("=== Session Statistics ===");
        MelonLogger.Msg($"Session count: {sessions.Count}");
        MelonLogger.Msg($"Total play time: {totalTime / 60:F0} min");
        MelonLogger.Msg($"Average accuracy: {avgAccuracy:F1}%");
        MelonLogger.Msg($"Best accuracy: {bestSession.FinalAccuracy:F1}%");
    }
}
```

## 6) Improvement Tracking

### 6.1 Progress Over Time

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
        MelonLogger.Msg("=== Daily Progress ===");
        
        foreach (var kvp in dailyStats.OrderBy(x => x.Key))
        {
            var date = kvp.Key.ToString("yyyy-MM-dd");
            var accuracy = kvp.Value.GetAccuracy();
            
            MelonLogger.Msg($"{date}: {accuracy:F1}%");
        }
    }
    
    /// <summary>Weekly average accuracy</summary>
    public double GetWeeklyAverage()
    {
        var thisWeek = dailyStats
            .Where(x => (DateTime.Now - x.Key).TotalDays <= 7)
            .Average(x => x.Value.GetAccuracy());
        
        return thisWeek;
    }
}
```

### 6.2 Goal Tracking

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
        MelonLogger.Msg($"[GOAL] Goal added: {name} ({targetAccuracy:F1}%)");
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
                MelonLogger.Msg($"🎉 [GOAL] Achieved: {goal.Name} ({daysToAchieve} days)");
            }
        }
    }
}
```

## 7) Data Export

### 7.1 Exporting to CSV

```csharp
public class DataExporter
{
    public static void ExportToCSV(List<JudgeResult> judges, string filename)
    {
        try
        {
            var lines = new List<string>();
            
            // Header
            lines.Add("Index,Grade,TimeDifference,IsEarly,Timestamp");
            
            // Data
            for (int i = 0; i < judges.Count; i++)
            {
                var j = judges[i];
                lines.Add($"{i},{j.Grade},{j.TimeDifference},{j.IsEarly},{j.Timestamp:O}");
            }
            
            File.WriteAllLines(filename, lines);
            MelonLogger.Msg($"[EXPORT] CSV saved: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] Export failed: {ex.Message}");
        }
    }
}
```

### 7.2 Exporting to JSON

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
            
            MelonLogger.Msg($"[EXPORT] JSON saved: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] JSON save failed: {ex.Message}");
        }
    }
}
```

## 8) Advanced Analysis Examples

### 8.1 Playstyle Analysis

```csharp
public class PlayStyleAnalysis
{
    public enum PlayStyle
    {
        Aggressive,      // Fast hits, early bias
        Conservative,    // Steady, slightly late
        Inconsistent,    // Unstable, many Goods
        Perfect,         // Near-flawless
    }
    
    public static PlayStyle AnalyzeStyle(JudgeStatistics stats, 
        TimingBias timing)
    {
        var accuracy = stats.GetAccuracy();
        var missRatio = stats.GetCount(JudgeGrade.Miss) / 
                       (double)stats.GetTotalCount();
        
        // Perfect
        if (accuracy > 95 && missRatio < 0.02)
            return PlayStyle.Perfect;
        
        // Aggressive
        if (timing.EarlyRatio > 0.65 && accuracy > 80)
            return PlayStyle.Aggressive;
        
        // Conservative
        if (timing.EarlyRatio < 0.35 && accuracy > 85)
            return PlayStyle.Conservative;
        
        // Inconsistent
        return PlayStyle.Inconsistent;
    }
}
```

### 8.2 Difficulty Estimation

```csharp
public class DifficultyEstimation
{
    /// <summary>Estimate suitable difficulty tier based on per-song accuracy</summary>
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

**Use statistical analysis to identify weak points and guide your practice!**
