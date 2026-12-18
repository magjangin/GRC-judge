[한국어](../GRC%20판정%20조작모드/PERFORMANCE_OPTIMIZATION.md) · [English](../GRC%20판정%20조작모드-en/PERFORMANCE_OPTIMIZATION.md) · [日本語](../GRC%20판정%20조작모드-ja/PERFORMANCE_OPTIMIZATION.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/PERFORMANCE_OPTIMIZATION.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - パフォーマンス最適化ガイド

このドキュメントでは、ローカルモード環境における**パフォーマンス最適化手法、ボトルネック分析、チューニング戦略**を扱います。

## 1) パフォーマンスボトルネック分析

### 1.1 主なボトルネック箇所

#### Reflection 呼び出し（最も高コスト）

```csharp
// ❌ 非効率: 判定のたびに型を探索
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");  // 毎回！
    var type = assembly.GetType("IntiCreates.cNotecWorkBase");         // 毎回！
    var fields = type.GetFields();                                     // 毎回！
}
```

**パフォーマンスへの影響**: ~10〜50ms/呼び出し（1,000 判定 = 10〜50 秒）

#### `Enum.Parse()` 呼び出し（高コスト）

```csharp
// ❌ 非効率: 毎判定ごとに Parse
object result = Enum.Parse(enumType, "PERFECT");
```

**パフォーマンスへの影響**: ~1〜5ms/呼び出し（1,000 判定 = 1〜5 秒）

#### 文字列検索（中程度のコスト）

```csharp
// ❌ 非効率: 全フィールド走査 + 部分一致
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))  // 文字列演算
    {
        // ...
    }
}
```

**パフォーマンスへの影響**: ~0.1〜1ms/呼び出し

#### ログ出力（単発は軽いが累積する）

```csharp
// ❌ 非効率: 判定ごとにログ出力
MelonLogger.Msg($"Judge: {grade} at {DateTime.Now}");  // 1,000 判定 = 1,000 回ログ
```

**パフォーマンスへの影響**: ~0.01〜0.1ms/呼び出し だが累積すると無視できない

### 1.2 ベンチマーク推定値

```text
初期化 (1 回):
├─ Assembly ロード待機: ~1〜5 秒 (ゲーム起動時)
├─ Type 探索: ~50ms
└─ パッチ適用: ~100ms

ゲームプレイ (1,000 判定):
├─ Prefix 呼び出し: 1,000 * 5ms = 5 秒
├─ Postfix 呼び出し: 1,000 * 10ms = 10 秒
├─ 統計累積: 1,000 * 0.1ms = 0.1 秒
└─ ログ出力: 1,000 * 0.1ms = 0.1 秒
合計: ~15 秒のオーバーヘッド (FPS 低下が観測される)
```

## 2) Reflection キャッシュ戦略

### 2.1 アセンブリキャッシュ

```csharp
public class ReflectionCache
{
    private static Assembly cachedAssembly = null;
    
    public static Assembly GetCSharpAssembly()
    {
        if (cachedAssembly != null)
            return cachedAssembly;
        
        cachedAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
        
        return cachedAssembly;
    }
}

// 使用例: 呼び出しごとにキャッシュを確認
var assembly = ReflectionCache.GetCSharpAssembly();
```

**パフォーマンス向上**: 10〜50ms → 0.001ms（50,000 倍改善）

### 2.2 型キャッシュ

```csharp
private static Type cachedOnJudgeParamType = null;

public static Type GetOnJudgeParamType()
{
    if (cachedOnJudgeParamType != null)
        return cachedOnJudgeParamType;
    
    var assembly = ReflectionCache.GetCSharpAssembly();
    cachedOnJudgeParamType = assembly?.GetType("IntiCreates.cNotecWorkBase");
    
    return cachedOnJudgeParamType;
}
```

**パフォーマンス向上**: 10〜20ms → 0.001ms

### 2.3 フィールド情報キャッシュ

```csharp
private static Dictionary<Type, Dictionary<string, FieldInfo>> fieldCache = 
    new Dictionary<Type, Dictionary<string, FieldInfo>>();

public static FieldInfo GetCachedField(Type type, string fieldName)
{
    // 第 1 段階: Type 別キャッシュを確認
    if (!fieldCache.TryGetValue(type, out var typeCache))
    {
        typeCache = new Dictionary<string, FieldInfo>();
        fieldCache[type] = typeCache;
    }
    
    // 第 2 段階: フィールド名別キャッシュを確認
    if (typeCache.TryGetValue(fieldName, out var field))
        return field;
    
    // 第 3 段階: 探索 (初回呼び出し時のみ)
    field = type.GetField(fieldName, 
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    
    if (field != null)
        typeCache[fieldName] = field;
    
    return field;
}
```

**使用例**:
```csharp
var judgeTypeField = GetCachedField(onJudgeParamType, "judgeType");
var value = judgeTypeField?.GetValue(onJudgeParam);
```

**パフォーマンス向上**: 5〜10ms → 0.01ms

### 2.4 Enum 値の事前構築

```csharp
private static Dictionary<Type, Dictionary<string, object>> enumValueCache = 
    new Dictionary<Type, Dictionary<string, object>>();

public static void PreBuildEnumCache(Type enumType)
{
    if (enumValueCache.ContainsKey(enumType))
        return;
    
    var cache = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    
    foreach (var name in Enum.GetNames(enumType))
    {
        var value = Enum.Parse(enumType, name);
        cache[name] = value;
        
        // Perfect と PERFECT の両方を同じ値にマッピング
        cache[name.ToUpper()] = value;
        cache[name.ToLower()] = value;
    }
    
    enumValueCache[enumType] = cache;
}

public static object GetEnumValue(Type enumType, string searchName)
{
    if (!enumValueCache.TryGetValue(enumType, out var cache))
    {
        PreBuildEnumCache(enumType);
        cache = enumValueCache[enumType];
    }
    
    // 完全一致
    if (cache.TryGetValue(searchName, out var result))
        return result;
    
    // 部分一致
    var partialMatches = cache.Keys
        .Where(k => k.Contains(searchName, StringComparison.OrdinalIgnoreCase))
        .ToList();
    
    return partialMatches.Count > 0 ? cache[partialMatches[0]] : null;
}
```

**パフォーマンス向上**: 1〜5ms → 0.01ms

## 3) ログ出力の最適化

### 3.1 条件付きログ出力

```csharp
// ❌ 非効率: 毎回フォーマット
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");  // 常に実行
}

// ✅ 効率的: 条件確認後にログ出力
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    if (!debugmod.Value)  // 先にフラグを確認
        return;
    
    MelonLogger.Msg($"Judge: {GetGrade(onJudgeParam)}");
}
```

### 3.2 レートリミッティング

```csharp
private static int judgeCounter = 0;
private const int LOG_INTERVAL = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    judgeCounter++;
    
    // 100 回ごとに 1 回だけログ出力
    if (judgeCounter % LOG_INTERVAL == 0)
    {
        MelonLogger.Msg($"Processed {judgeCounter} judges");
    }
}
```

**効果**: 1,000 回ログ → 10 回ログ（100 倍削減）

### 3.3 バッファリングログ出力

```csharp
private static List<string> logBuffer = new List<string>(100);
private const int BUFFER_SIZE = 100;

[HarmonyPostfix]
public static void OnJudgeMentPostfix(JudgeResult result)
{
    logBuffer.Add($"{DateTime.Now:HH:mm:ss.fff}: {result.Grade}");
    
    // バッファがいっぱいになったときのみフラッシュ
    if (logBuffer.Count >= BUFFER_SIZE)
    {
        FlushLogs();
    }
}

private static void FlushLogs()
{
    foreach (var log in logBuffer)
        MelonLogger.Msg(log);
    
    logBuffer.Clear();
}
```

## 4) メモリ最適化

### 4.1 文字列インターニング

```csharp
// ❌ 非効率: 毎回文字列生成／検索
private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => "Perfect",      // 1,000 回分の参照
        JudgeGrade.Great => "Great",
        _ => "Unknown"
    };
}

// ✅ 効率的: 静的文字列参照
private static readonly string STR_PERFECT = "Perfect";
private static readonly string STR_GREAT = "Great";

private static string GetGradeStr(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => STR_PERFECT,    // 文字列再利用
        JudgeGrade.Great => STR_GREAT,
        _ => "Unknown"
    };
}
```

### 4.2 オブジェクトプーリング

```csharp
public class JudgeResultPool
{
    private static Stack<JudgeResult> pool = new Stack<JudgeResult>(1000);
    
    public static JudgeResult Rent()
    {
        return pool.Count > 0 ? pool.Pop() : new JudgeResult();
    }
    
    public static void Return(JudgeResult result)
    {
        result.Clear();
        pool.Push(result);
    }
}

// 使用例
var result = JudgeResultPool.Rent();
result.Grade = judgeGrade;
// ... 処理 ...
JudgeResultPool.Return(result);
```

**効果**: GC 負荷軽減 → フレームドロップ緩和

### 4.3 配列の再利用

```csharp
// ❌ 非効率: 毎回新しい配列を生成
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var judgeParams = __args.Where(a => a != null).ToArray();  // 毎回！
}

// ✅ 効率的: 静的配列を再利用
private static object[] tempArgs = new object[16];

[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    Array.Copy(__args, tempArgs, Math.Min(__args.Length, 16));
}
```

## 5) アルゴリズム最適化

### 5.1 フィールド探索の最適化

```csharp
// ❌ 非効率: O(n) で全フィールドを走査
private static FieldInfo FindJudgeField(Type paramType)
{
    var fields = paramType.GetFields(flags);
    
    foreach (var field in fields)
    {
        if (field.Name.ToLower().Contains("judge"))
            return field;
    }
    return null;
}

// ✅ 効率的: O(1) で既知の候補を直接参照
private static FieldInfo FindJudgeField(Type paramType)
{
    // 既知の候補フィールド名リスト（優先順）
    var candidateNames = new[] { "judgeType", "type", "grade", "result" };
    
    foreach (var name in candidateNames)
    {
        var field = paramType.GetField(name, flags);
        if (field != null)
            return field;
    }
    
    return null;
}
```

### 5.2 早期終了（Early Exit）

```csharp
// ❌ 非効率: 全フィールドを確認してしまう
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    
    // NUM 判定確認
    if (IsNumJudgment(onJudgeParam))
        return;  // ← ここで即座に抜ける
    
    // 操作
    ManipulateJudge(onJudgeParam);
}

private static bool IsNumJudgment(object onJudgeParam)
{
    // 早期終了: フィールド 1 つ確認後すぐ返却
    var field = GetCachedField(onJudgeParam.GetType(), "noteType");
    var value = field?.GetValue(onJudgeParam) as string;
    
    return value?.Contains("NUM") ?? false;
}
```

## 6) GC 最適化

### 6.1 GC 割り当て追跡

```csharp
// パフォーマンスプロファイリング: 各処理の GC 割り当て量を計測
private static long GetCurrentGCBytes()
{
    return GC.GetTotalMemory(false);
}

[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    var before = GetCurrentGCBytes();
    
    // 処理実行
    var result = ExtractJudgeResult(onJudgeParam);
    
    var after = GetCurrentGCBytes();
    var allocated = after - before;
    
    if (allocated > 1024)  // 1KB 以上割り当て？
    {
        MelonLogger.Warning($"GC 割り当て過多: {allocated} bytes");
    }
}
```

### 6.2 GC プレッシャーの削減

```csharp
// ❌ 非効率: 毎回新しいオブジェクトを生成
private static JudgeResult BuildResult(object onJudgeParam)
{
    var result = new JudgeResult();  // ← GC 割り当て
    result.Grade = ExtractGrade(onJudgeParam);
    result.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return result;
}

// ✅ 効率的: オブジェクトを再利用
private static JudgeResult resultCache = new JudgeResult();

private static JudgeResult BuildResult(object onJudgeParam)
{
    resultCache.Grade = ExtractGrade(onJudgeParam);
    resultCache.TimeDiff = ExtractTimeDiff(onJudgeParam);
    return resultCache;
}
```

## 7) プロファイリングと計測

### 7.1 パフォーマンス計測ユーティリティ

```csharp
public class PerformanceTimer
{
    private readonly string name;
    private readonly System.Diagnostics.Stopwatch sw;
    
    public PerformanceTimer(string name)
    {
        this.name = name;
        this.sw = System.Diagnostics.Stopwatch.StartNew();
    }
    
    public void Stop()
    {
        sw.Stop();
        MelonLogger.Msg($"{name}: {sw.ElapsedMilliseconds}ms");
    }
}

// 使用例
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var timer = new PerformanceTimer("OnJudgeMentPrefix");
    
    // ... コード ...
    
    timer.Stop();
}
```

### 7.2 定期パフォーマンスレポート

```csharp
private static class PerformanceMetrics
{
    public static int TotalJudges { get; set; }
    public static long TotalMilliseconds { get; set; }
    public static DateTime LastReportTime { get; set; }
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        TotalJudges++;
        
        // 10 秒ごとにレポート
        if (DateTime.Now - LastReportTime > TimeSpan.FromSeconds(10))
        {
            var avgMs = (double)TotalMilliseconds / TotalJudges;
            MelonLogger.Msg($"Avg: {avgMs:F3}ms/judge, Total: {TotalJudges}");
            
            LastReportTime = DateTime.Now;
            TotalJudges = 0;
            TotalMilliseconds = 0;
        }
    }
}
```

## 8) チューニングチェックリスト

```text
パフォーマンス最適化の優先順位:

優先度 1: Reflection キャッシュ
   □ Assembly キャッシュ
   □ Type キャッシュ
   □ FieldInfo キャッシュ
   □ Enum 値の事前構築

優先度 2: ログ最適化
   □ debugmod 条件確認
   □ レートリミッティング適用
   □ バッファリング実装

優先度 3: メモリ最適化
   □ 文字列インターニング
   □ オブジェクトプーリング
   □ 配列再利用

優先度 4: アルゴリズム改善
   □ フィールド探索順の最適化
   □ 早期終了の追加
   □ 不要な演算の削除

優先度 5: GC 最適化
   □ 割り当て追跡
   □ GC 頻度の削減
   □ メモリリーク確認
```

---

**最適化戦略**: 計測 → ボトルネック把握 → キャッシュ → ログ最適化 の順で進めてください！
