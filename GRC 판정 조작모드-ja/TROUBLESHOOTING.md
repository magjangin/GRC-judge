[한국어](../GRC%20판정%20조작모드/TROUBLESHOOTING.md) · [English](../GRC%20판정%20조작모드-en/TROUBLESHOOTING.md) · [日本語](../GRC%20판정%20조작모드-ja/TROUBLESHOOTING.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/TROUBLESHOOTING.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - トラブルシューティングおよびデバッグガイド

このドキュメントは、**一般的な問題、原因分析、解決方法**をまとめた包括的なトラブルシューティングガイドです。

## 1) 初期化に関する問題

### 1.1 「MOD がロードされない」

**症状**: MelonLoader コンソールに GRC Judge MOD が表示されない

**原因分析**:

| 原因 | 確認方法 |
|------|----------|
| DLL の配置場所が誤っている | `MelonLoader/Mods/`（または `Mods/`）フォルダにあるか確認 |
| DLL ファイル名の誤り | ファイル名が `GRC judge.dll` と正確に一致するか確認 |
| .NET バージョンの不一致 | ゲームの .NET バージョンと MOD のターゲットバージョンを確認 |
| `MelonInfo` の欠落 | `AssemblyInfo.cs` に `[MelonGame]`、`[MelonInfo]` があるか確認 |
| コンパイルエラー | 直近のビルド後に DLL が更新されているか確認 |

**解決策**:

```csharp
// 1. AssemblyInfo.cs を確認
[assembly: MelonInfo(typeof(GRCJudgeMod), "GRC Judge Mod", "1.0.0", "Author")]
[assembly: MelonGame("INTI CREATES", "GUNVOLT RECORDS Cychronicle")]

// 2. DLL の配置を確認: <GameFolder>\Mods\GRC judge.dll

// 3. MelonLoader を再起動
```

### 1.2 「`Assembly-CSharp` が見つからない」

**症状**: `"assembly not found"` または `"type not found"` ログが出力される

**原因**:
- ゲームがまだシーンをロード中
- IL2CPP ゲーム（通常のマネージド `Assembly-CSharp` が存在しない）
- ゲームバージョンの変更

**解決策**:

```csharp
// 現在のコード
private static IEnumerator WaitForAssembly()
{
    int timeout = 0;
    while (!IsAssemblyLoaded("Assembly-CSharp") && timeout < 1000)
    {
        timeout++;
        yield return null;
    }
    
    if (timeout >= 1000)
    {
        MelonLogger.Error("Assembly-CSharp ロードタイムアウト！");
        yield break;
    }
    
    MelonLogger.Msg("Assembly-CSharp ロード完了");
    // パッチ適用へ進む
}

// IL2CPP ゲームへの対応チェック
private static bool IsIL2CPPGame()
{
    return AppDomain.CurrentDomain.GetAssemblies()
        .All(a => a.GetName().Name != "Assembly-CSharp");
}
```

## 2) フックに関する問題

### 2.1 「`onJudgeMent` メソッドが見つからない」

**症状**: Harmony パッチ適用に失敗し、判定操作が動作しない

**原因分析**:

```text
[原因チェックリスト]
□ 型名の変更: IntiCreates.cNotecWorkBase → 別の名前
□ メソッド名の変更: onJudgeMent → 別の名前
□ メソッドの削除: ゲーム側のリファクタリング
□ メソッドの移動: 別クラスへの移動
□ コンパイル最適化: メソッドのインライン化
□ オーバーロード: 同名の複数メソッド
```

**デバッグプロセス**:

```csharp
public static void DebugFindTargetMethod()
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
    
    if (assembly == null)
    {
        MelonLogger.Error("Assembly-CSharp なし");
        return;
    }
    
    // 第 1 段階: IntiCreates 名前空間のすべての型を検索
    var intiCreatesTypes = assembly.GetTypes()
        .Where(t => t.FullName?.StartsWith("IntiCreates") ?? false)
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] IntiCreates 型を {intiCreatesTypes.Count} 件検出:");
    foreach (var type in intiCreatesTypes)
        MelonLogger.Msg($"  - {type.FullName}");
    
    // 第 2 段階: 各型から "Judge" 関連メソッドを検索
    var judgeTypes = intiCreatesTypes
        .Where(t => t.GetMethods().Any(m => m.Name.Contains("Judge")))
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] Judge メソッドを持つ型:");
    foreach (var type in judgeTypes)
    {
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name.Contains("Judge"))
            .ToList();
        
        MelonLogger.Msg($"  - {type.Name}:");
        foreach (var method in methods)
            MelonLogger.Msg($"    └─ {method.Name}");
    }
}

// 使用例: OnInitializeMelon から呼び出し
DebugFindTargetMethod();
```

**解決策**:

```csharp
// 方法 1: 柔軟な名前検索
private static MethodInfo FindJudgeMethod(Type type)
{
    var methods = type.GetMethods(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    // まず正確な名前で試行
    var exact = methods.FirstOrDefault(m => m.Name == "onJudgeMent");
    if (exact != null) return exact;
    
    // 部分一致
    var partial = methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase) &&
        m.Name.Contains("Ment", StringComparison.OrdinalIgnoreCase)
    );
    if (partial != null) return partial;
    
    // 最終手段: Judge を含むメソッド
    return methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase)
    );
}

// 方法 2: 複数候補を順次試行
private static void ApplyPatchWithFallback(Type type, Harmony harmony)
{
    var methodNames = new[] 
    { 
        "onJudgeMent",      // v1.0
        "OnJudgeMent",      // 別命名規則
        "OnJudge",          // 略称版
        "JudgeNote",        // 語順逆転
        "Judge"             // 最終手段
    };
    
    MethodInfo targetMethod = null;
    foreach (var methodName in methodNames)
    {
        targetMethod = type.GetMethod(methodName, 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (targetMethod != null)
        {
            MelonLogger.Msg($"[SUCCESS] {methodName} メソッドを検出！");
            break;
        }
    }
    
    if (targetMethod == null)
    {
        MelonLogger.Error("Judge メソッドが見つかりません");
        return;
    }
    
    // パッチ適用へ進む
    harmony.Patch(targetMethod, ...);
}
```

### 2.2 「Prefix/Postfix が呼び出されない」

**症状**: メソッドは見つかったがフックが動作しない

**原因**:

```csharp
// ❌ 誤ったメソッドシグネチャ
[HarmonyPrefix]
public static void OnJudgeMentPrefix()  // パラメータなし！
{
    // ...
}

// ✅ 正しいシグネチャ (Harmony 互換)
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    // ...
}

// または具体的なパラメータ
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, OnJudgeParam onJudgeParam)
{
    // ...
}
```

**確認方法**:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    MelonLogger.Msg("[SUCCESS] Prefix 呼び出し確認！");  // このログが出るか？
    
    if (__args == null || __args.Length == 0)
    {
        MelonLogger.Warning("引数なし");
        return;
    }
    
    MelonLogger.Msg($"引数数: {__args.Length}");
    for (var i = 0; i < __args.Length; i++)
        MelonLogger.Msg($"  [{i}] {__args[i]?.GetType().Name ?? "null"}");
}
```

## 3) 判定操作に関する問題

### 3.1 「操作したのに判定が変わらない」

**症状**: Perfect 強制設定後もゲーム内で別の判定が表示される

**原因分析**:

```text
[原因チェックリスト]
□ Prefix でフィールドが見つからない
□ Enum マッチング失敗 (誤った値の注入)
□ フィールドが読み取り専用 (readonly)
□ Postfix またはゲーム側が値を再上書き
□ ゲームが別の判定ソースを優先している
```

**デバッグ手順**:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    if (onJudgeParam == null)
    {
        MelonLogger.Error("[DEBUG] OnJudgeParam が見つかりません");
        return;
    }
    
    var paramType = onJudgeParam.GetType();
    MelonLogger.Msg($"[DEBUG] OnJudgeParam 型: {paramType.FullName}");
    
    // 第 1 段階: 全フィールドを列挙
    var fields = paramType.GetFields(BindingFlags.Public | BindingFlags.NonPublic);
    MelonLogger.Msg($"[DEBUG] フィールド数: {fields.Length}");
    foreach (var field in fields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name} ({field.FieldType.Name}): {value}");
    }
    
    // 第 2 段階: 判定関連フィールドを検索
    var judgeFields = fields.Where(f => 
        f.Name.ToLower().Contains("judge") || 
        f.Name.ToLower().Contains("grade") ||
        f.Name.ToLower().Contains("type")
    ).ToList();
    
    MelonLogger.Msg($"[DEBUG] 判定関連フィールド:");
    foreach (var field in judgeFields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name}: {value} ({field.FieldType.Name})");
        
        // 第 3 段階: 値変更を試行
        if (field.FieldType.IsEnum)
        {
            try
            {
                var enumValues = Enum.GetValues(field.FieldType);
                var firstValue = enumValues.GetValue(0);
                field.SetValue(onJudgeParam, firstValue);
                
                var newValue = field.GetValue(onJudgeParam);
                MelonLogger.Msg($"  ✓ 設定後: {newValue}");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"  ✗ 設定失敗: {ex.Message}");
            }
        }
    }
}
```

### 3.2 「Enum 値の一致に失敗する」

**症状**: フィールドは見つかったが Enum 値を設定できない

**原因**:

```csharp
// ゲームの Enum 値が想定と異なる
// ゲーム: enum Judge { Perfect=10, Great=20, Good=30, Miss=40 }
// MOD:    enum JudgeGrade { Perfect=0, Great=1, Good=2, Miss=3 }

// ❌ 名前ベースの完全一致だけでは不十分な場合あり
var targetValue = Enum.Parse(gameEnumType, "Perfect");
```

**解決策**:

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade target)
{
    var targetName = target.ToString();
    var names = Enum.GetNames(enumType);
    
    MelonLogger.Msg($"[DEBUG] Enum 型: {enumType.FullName}");
    MelonLogger.Msg($"[DEBUG] ターゲット: {targetName}, 候補名: {string.Join(", ", names)}");
    
    // 戦略 1: 完全一致
    var exactMatch = names.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    
    if (exactMatch != null)
    {
        var value = Enum.Parse(enumType, exactMatch);
        MelonLogger.Msg($"[DEBUG] 完全一致: {exactMatch} = {value}");
        return value;
    }
    
    // 戦略 2: 部分一致
    var partialMatches = names.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)
    ).ToList();
    
    if (partialMatches.Count == 1)
    {
        var value = Enum.Parse(enumType, partialMatches[0]);
        MelonLogger.Msg($"[DEBUG] 部分一致: {partialMatches[0]} = {value}");
        return value;
    }
    
    // 戦略 3: 位置ベース (Perfect=1 番目, Great=2 番目, ...)
    var targetIndex = (int)target;
    if (targetIndex < names.Length)
    {
        var value = Enum.Parse(enumType, names[targetIndex]);
        MelonLogger.Msg($"[DEBUG] 位置ベース: {names[targetIndex]} (index {targetIndex}) = {value}");
        return value;
    }
    
    MelonLogger.Error($"[DEBUG] 一致する Enum 値がありません！");
    return null;
}
```

## 4) 統計に関する問題

### 4.1 「統計が累積されない」

**症状**: `GetStatistics().GetTotalCount()` = `0`

**原因**:

```text
□ Postfix が呼び出されない (→ 2.2 参照)
□ IsNumJudgment() によりすべてスキップされている
□ 統計累積ロジックのバグ
□ 誤って統計がリセットされている
```

**確認コード**:

```csharp
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg("[DEBUG] Postfix 呼び出し - 統計追加中...");
    
    if (IsNumJudgment(onJudgeParam))
    {
        MelonLogger.Msg("[DEBUG] NUM 判定 - スキップ");
        return;
    }
    
    try
    {
        var result = ExtractJudgeResult(onJudgeParam);
        if (result == null)
        {
            MelonLogger.Warning("[DEBUG] JudgeResult が null");
            return;
        }
        
        GRCJudgeMod.GetStatistics().AddJudge(result);
        
        var stats = GRCJudgeMod.GetStatistics();
        MelonLogger.Msg($"[DEBUG] 統計追加完了 - 合計 {stats.GetTotalCount()} 件");
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"[DEBUG] 統計追加失敗: {ex.Message}\n{ex.StackTrace}");
    }
}
```

### 4.2 「統計集計エラー」

**症状**: `GetAccuracy()` が `NaN` または無限大になる

**解決策**:

```csharp
public double GetAccuracy()
{
    int total = GetTotalCount();
    
    // ❌ 危険: ゼロ除算
    // return (perfectCount + greatCount) / (double)total * 100;
    
    // ✅ 安全
    if (total == 0)
        return 0.0;
    
    return (perfectCount + greatCount) / (double)total * 100;
}
```

## 5) パフォーマンスの問題

### 5.1 「フレームドロップが発生する」

**症状**: ゲームの FPS が急落する (60 → 20)

**原因分析**:

```text
優先度別の原因:
1. Reflection の反復呼び出し (Assembly、Type、Field を毎回取得)
2. 過剰なログ出力 (判定ごとにログ出力)
3. 文字列演算 (毎回 ToLower() 呼び出し)
4. GC 負荷の増大 (過剰なオブジェクト割り当て)
```

**解決策** → [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md) を参照

### 5.2 「メモリリーク」

**症状**: ゲームを続けるほどメモリ使用量が増加する

**デバッグ**:

```csharp
private static class MemoryMonitor
{
    private static long lastMemory = 0;
    private static int callCount = 0;
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        callCount++;
        
        // 1,000 回ごとにメモリを確認
        if (callCount % 1000 == 0)
        {
            var currentMemory = GC.GetTotalMemory(false);
            var delta = currentMemory - lastMemory;
            
            MelonLogger.Msg($"[MEMORY] {currentMemory / 1024 / 1024}MB " +
                $"(+{delta / 1024}KB since last check)");
            
            lastMemory = currentMemory;
        }
    }
}
```

**よくある原因と解決策**:

| 原因 | 解決策 |
|------|--------|
| キャッシュの無限増大 | キャッシュサイズ上限の設定、定期的な整理 |
| イベントリスナーの未解除 | `OnUnload()` で解除 |
| 文字列の蓄積 | `logBuffer` にサイズ上限を設定 |
| オブジェクト参照の循環 | 弱参照 (`WeakReference`) を使用 |

## 6) ゲームバージョンの互換性

### 6.1 「バージョンアップデート後に MOD が動作しない」

**対応戦略**:

```csharp
// 第 1 段階: ゲームバージョン検出
private static string DetectGameVersion()
{
    return UnityEngine.Application.version;  // "1.2.3"
}

// 第 2 段階: バージョン別設定の分離
private static Dictionary<string, GameConfig> versionConfigs = new()
{
    ["1.0"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.cNotecWorkBase",
        TargetMethod = "onJudgeMent",
        JudgeFieldName = "judgeType"
    },
    ["1.1"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.Note.JudgeHandler",
        TargetMethod = "OnJudge",
        JudgeFieldName = "grade"
    }
};

// 第 3 段階: バージョンに基づく読み込み
public static GameConfig GetConfig()
{
    var version = DetectGameVersion();
    var majorVersion = version.Substring(0, version.LastIndexOf('.'));
    
    if (versionConfigs.TryGetValue(majorVersion, out var config))
        return config;
    
    MelonLogger.Warning($"不明なバージョン: {version}");
    return versionConfigs.Values.Last();  // 最新バージョンへフォールバック
}
```

## 7) ログ解析ガイド

### 7.1 正常ログのシグネチャ

```text
[正常動作シナリオ]

1. MOD 初期化:
   ✓ GRC judge Mod v1.0.0 loaded
   ✓ Assembly-CSharp found
   ✓ Harmony patch applied successfully

2. ゲームプレイ:
   ✓ Judge: Perfect (確認済み)
   ✓ [STATS] 100 judges processed, accuracy: 95.5%

3. MOD アンロード:
   ✓ GRC judge Mod unloading...
```

### 7.2 エラーログの解釈

| エラーメッセージ | 意味 | 解決策 |
|------------------|------|--------|
| `"Assembly-CSharp not found"` | ゲームシーンロード前 | 待機または再起動 |
| `"Type not found"` | バージョン不一致 | ゲームバージョンを確認 |
| `"Method not found"` | メソッド名変更 | 手動で探して設定 |
| `"Field access failed"` | 権限不足 | `BindingFlags.NonPublic` を追加 |
| `"Enum parse error"` | 名前不一致 | enum 値を確認してマッピング |

---

**一般的な流れ**: ログ確認 → 原因把握 → [ARCHITECTURE.md](ARCHITECTURE.md) 確認 → 修正 → 再テスト
