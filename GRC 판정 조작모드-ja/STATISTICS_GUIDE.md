[한국어](../GRC%20판정%20조작모드/STATISTICS_GUIDE.md) · [English](../GRC%20판정%20조작모드-en/STATISTICS_GUIDE.md) · [日本語](../GRC%20판정%20조작모드-ja/STATISTICS_GUIDE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/STATISTICS_GUIDE.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - 統計分析ガイド

このドキュメントでは、**判定データの分析、可視化、インサイト導出**の方法を扱います。

## 1) 基本統計指標

### 1.1 精度（Accuracy）

**定義**:
```text
精度 = (Perfect + Great) / Total × 100 [%]
```

**意味**:
- 良い判定（Perfect/Great）の割合
- プレイヤーの技術水準を示す中心的な指標

**解釈**:
| 範囲 | 評価 | 状況 |
|------|------|------|
| 90〜100% | 最上級者 | 楽曲を非常に良く習熟している |
| 80〜90% | 上級者 | 安定したプレイ |
| 70〜80% | 中級者 | 基本実力以上 |
| 50〜70% | 初級者 | まだ練習中 |
| <50% | 未熟練 | 十分な練習が必要 |

### 1.2 Miss 率

**定義**:
```text
Miss率 = Miss / Total × 100 [%]
```

**意味**:
- 完全に見逃したノーツの割合
- Miss が多い場合、未慣れの楽曲か集中力不足

**減らす方法**:
1. 楽曲の反復練習
2. 倍速調整（遅めの速度から始める）
3. コンディション確認（疲労、ストレス）

### 1.3 Good 割合

**定義**:
```text
Good割合 = Good / Total × 100 [%]
```

**意味**:
- タイミングが曖昧な判定の割合
- Good が多い場合、タイミング感が不足している可能性

## 2) タイミング分析

### 2.1 アーリー／レイト偏り（Bias）

```csharp
public class TimingAnalysis
{
    public static void AnalyzeTimingBias(List<JudgeResult> results)
    {
        var earlyCount = results.Count(r => r.IsEarly);
        var lateCount = results.Count(r => !r.IsEarly);
        
        double earlyRatio = earlyCount / (double)(earlyCount + lateCount);
        
        MelonLogger.Msg("=== タイミング分析 ===");
        MelonLogger.Msg($"アーリー: {earlyCount} ({earlyRatio*100:F1}%)");
        MelonLogger.Msg($"レイト:   {lateCount} ({(1-earlyRatio)*100:F1}%)");
        
        if (earlyRatio > 0.6)
            MelonLogger.Msg("→ アーリー偏り: 入力を少し遅めに");
        else if (earlyRatio < 0.4)
            MelonLogger.Msg("→ レイト偏り: 入力を少し早めに");
        else
            MelonLogger.Msg("→ バランス良好: タイミングが安定しています");
    }
}
```

### 2.2 タイミング誤差分布

```csharp
public class TimingDistribution
{
    public static void ShowDistribution(List<JudgeResult> results)
    {
        var histogram = results
            .GroupBy(r => r.TimeDifference / 5)  // 5 サンプル単位でグループ化
            .OrderBy(g => g.Key)
            .ToList();
        
        MelonLogger.Msg("=== タイミング誤差分布 ===");
        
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

## 3) パフォーマンス推移分析

### 3.1 区間別の精度変化

```csharp
public class PerformanceTrend
{
    /// <summary>100 ノーツごとの精度変化を追跡</summary>
    public static void ShowProgressionTrend(List<JudgeResult> results)
    {
        const int WINDOW_SIZE = 100;
        
        MelonLogger.Msg("=== 区間別精度 ===");
        
        for (int i = 0; i < results.Count; i += WINDOW_SIZE)
        {
            var window = results.Skip(i).Take(WINDOW_SIZE).ToList();
            var accuracy = CalculateAccuracy(window);
            var position = i / WINDOW_SIZE + 1;
            
            MelonLogger.Msg($"区間 {position}: {accuracy:F1}%");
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

### 3.2 連続 Perfect 追跡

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
        
        MelonLogger.Msg("=== 連続 Perfect ===");
        MelonLogger.Msg($"現在: {current}");
        MelonLogger.Msg($"最高: {longest}");
    }
}
```

## 4) 楽曲別比較分析

### 4.1 難易度別精度

```csharp
public class DifficultyAnalysis
{
    public static void CompareDifficulties(Dictionary<string, JudgeStatistics> byDifficulty)
    {
        MelonLogger.Msg("=== 難易度別精度 ===");
        
        foreach (var kvp in byDifficulty.OrderBy(x => x.Key))
        {
            var accuracy = kvp.Value.GetAccuracy();
            var total = kvp.Value.GetTotalCount();
            
            MelonLogger.Msg($"{kvp.Key}: {accuracy:F1}% ({total} 件)");
        }
    }
}
```

### 4.2 楽曲別パフォーマンス比較

```csharp
public class SongComparison
{
    public static void RankSongs(Dictionary<string, JudgeStatistics> bySong)
    {
        var ranked = bySong
            .OrderByDescending(x => x.Value.GetAccuracy())
            .ThenByDescending(x => x.Value.GetTotalCount())
            .ToList();
        
        MelonLogger.Msg("=== 楽曲別精度ランキング ===");
        
        for (int i = 0; i < ranked.Count; i++)
        {
            var song = ranked[i];
            var accuracy = song.Value.GetAccuracy();
            
            MelonLogger.Msg($"{i+1}. {song.Key}: {accuracy:F1}%");
        }
    }
}
```

## 5) セッション分析

### 5.1 プレイセッション定義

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
        
        MelonLogger.Msg($"[SESSION] 開始: {currentSession.SessionId}");
    }
    
    public void EndSession()
    {
        if (currentSession == null) return;
        
        currentSession.EndTime = DateTime.Now;
        currentSession.TotalJudges = GRCJudgeMod.GetStatistics().GetTotalCount();
        currentSession.FinalAccuracy = GRCJudgeMod.GetStatistics().GetAccuracy();
        
        sessions.Add(currentSession);
        
        MelonLogger.Msg($"[SESSION] 終了: {currentSession.FinalAccuracy:F1}% " +
            $"({currentSession.TotalJudges} 件)");
        
        currentSession = null;
    }
    
    public void PrintSessionStats()
    {
        if (sessions.Count == 0)
        {
            MelonLogger.Msg("記録されたセッションがありません");
            return;
        }
        
        var totalTime = sessions.Sum(s => (s.EndTime - s.StartTime).TotalSeconds);
        var avgAccuracy = sessions.Average(s => s.FinalAccuracy);
        var bestSession = sessions.MaxBy(s => s.FinalAccuracy);
        
        MelonLogger.Msg("=== セッション統計 ===");
        MelonLogger.Msg($"セッション数: {sessions.Count}");
        MelonLogger.Msg($"総プレイ時間: {totalTime / 60:F0} 分");
        MelonLogger.Msg($"平均精度: {avgAccuracy:F1}%");
        MelonLogger.Msg($"最高精度: {bestSession.FinalAccuracy:F1}%");
    }
}
```

## 6) 改善の追跡

### 6.1 時間帯別の進捗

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
        MelonLogger.Msg("=== 日別進捗 ===");
        
        foreach (var kvp in dailyStats.OrderBy(x => x.Key))
        {
            var date = kvp.Key.ToString("yyyy-MM-dd");
            var accuracy = kvp.Value.GetAccuracy();
            
            MelonLogger.Msg($"{date}: {accuracy:F1}%");
        }
    }
    
    /// <summary>週間平均精度</summary>
    public double GetWeeklyAverage()
    {
        var thisWeek = dailyStats
            .Where(x => (DateTime.Now - x.Key).TotalDays <= 7)
            .Average(x => x.Value.GetAccuracy());
        
        return thisWeek;
    }
}
```

### 6.2 目標の追跡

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
        MelonLogger.Msg($"[GOAL] 目標追加: {name} ({targetAccuracy:F1}%)");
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
                MelonLogger.Msg($"🎉 [GOAL] 達成: {goal.Name} ({daysToAchieve} 日)");
            }
        }
    }
}
```

## 7) データエクスポート

### 7.1 CSV 形式でのエクスポート

```csharp
public class DataExporter
{
    public static void ExportToCSV(List<JudgeResult> judges, string filename)
    {
        try
        {
            var lines = new List<string>();
            
            // ヘッダー
            lines.Add("Index,Grade,TimeDifference,IsEarly,Timestamp");
            
            // データ
            for (int i = 0; i < judges.Count; i++)
            {
                var j = judges[i];
                lines.Add($"{i},{j.Grade},{j.TimeDifference},{j.IsEarly},{j.Timestamp:O}");
            }
            
            File.WriteAllLines(filename, lines);
            MelonLogger.Msg($"[EXPORT] CSV 保存: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] エクスポート失敗: {ex.Message}");
        }
    }
}
```

### 7.2 JSON 形式でのエクスポート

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
            
            MelonLogger.Msg($"[EXPORT] JSON 保存: {filename}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[EXPORT] JSON 保存失敗: {ex.Message}");
        }
    }
}
```

## 8) 高度な分析例

### 8.1 プレイスタイル分析

```csharp
public class PlayStyleAnalysis
{
    public enum PlayStyle
    {
        Aggressive,      // 早い判定、アーリー偏り
        Conservative,    // 安定型、ややレイト
        Inconsistent,    // 不安定、Good が多い
        Perfect,         // 完璧
    }
    
    public static PlayStyle AnalyzeStyle(JudgeStatistics stats, 
        TimingBias timing)
    {
        var accuracy = stats.GetAccuracy();
        var missRatio = stats.GetCount(JudgeGrade.Miss) / 
                       (double)stats.GetTotalCount();
        
        // 完璧
        if (accuracy > 95 && missRatio < 0.02)
            return PlayStyle.Perfect;
        
        // 攻撃的
        if (timing.EarlyRatio > 0.65 && accuracy > 80)
            return PlayStyle.Aggressive;
        
        // 保守的
        if (timing.EarlyRatio < 0.35 && accuracy > 85)
            return PlayStyle.Conservative;
        
        // 不安定
        return PlayStyle.Inconsistent;
    }
}
```

### 8.2 難易度の推定

```csharp
public class DifficultyEstimation
{
    /// <summary>プレイヤーの楽曲別精度に基づく難易度グレード推定</summary>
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

**統計分析を通じてプレイヤーの弱点を把握し、改善の方向性を定めましょう！**
