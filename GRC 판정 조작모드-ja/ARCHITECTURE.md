[한국어](../GRC%20판정%20조작모드/ARCHITECTURE.md) · [English](../GRC%20판정%20조작모드-en/ARCHITECTURE.md) · [日本語](../GRC%20판정%20조작모드-ja/ARCHITECTURE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ARCHITECTURE.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - アーキテクチャ詳細分析

このドキュメントは、GRC Judge MOD の**システムアーキテクチャ、構成要素、相互作用**を詳細に分析します。

## 1) システムレイヤーアーキテクチャ

```text
┌─────────────────────────────────────┐
│   MelonLoader Runtime Layer         │
│   (ゲームプロセス内で実行)           │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   GRC Judge Mod Layer               │
│  ┌──────────────┐   ┌─────────────┐ │
│  │ GRCJudgeMod  │   │ JudgeHooks  │ │
│  │ (初期化/統計) │   │ (フック/操作)│ │
│  └──────────────┘   └─────────────┘ │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Harmony Patching Layer            │
│   (メソッド Prefix/Postfix)         │
└──────────────────┬──────────────────┘
                   │
┌──────────────────▼──────────────────┐
│   Assembly-CSharp Layer             │
│   (ゲームアセンブリランタイム)       │
│  ┌──────────────┐   ┌─────────────┐ │
│  │cNotecWorkBase│   │OnJudgeParam │ │
│  │ (ノーツ判定)  │   │ (判定データ) │ │
│  └──────────────┘   └─────────────┘ │
└─────────────────────────────────────┘
```

## 2) コアコンポーネント詳細

### 2.1 `GRCJudgeMod`（エントリポイント）

**責務**:
- MelonLoader 初期化フック処理
- 静的状態管理（統計、設定）
- ライフサイクルイベント処理

**状態変数**:
```csharp
public class GRCJudgeMod : MelonMod
{
    private static JudgeStatistics statistics;
    private static bool initialized = false;
    private static Harmony harmony = null;
    
    public static JudgeStatistics GetStatistics() => statistics;
}
```

**初期化順序**:
1. MelonPreferences 登録
2. Harmony インスタンス作成
3. アセンブリロード待機（コルーチン）
4. フック適用
5. 判定操作の自動有効化

### 2.2 `JudgeHooks`（フックの中枢）

**責務**:
- Harmony Prefix/Postfix 定義
- 判定値操作ロジック
- 判定統計の累積

**主要メソッド**:
```csharp
public class JudgeHooks
{
    // 判定操作スイッチ
    private static bool enableJudgeManipulation = false;
    private static JudgeGrade? forcedJudgeGrade = null;
    
    // Prefix: 元のメソッド実行前
    [HarmonyPrefix]
    public static void OnJudgeMentPrefix(object[] __args) { }
    
    // Postfix: 元のメソッド実行後
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object[] __args) { }
}
```

### 2.3 データモデル

#### `JudgeGrade`（判定グレード）
```csharp
public enum JudgeGrade
{
    Perfect = 0,
    Great = 1,
    Good = 2,
    Miss = 3
}
```

#### `JudgeResult`（判定結果）
```csharp
public class JudgeResult
{
    public JudgeGrade Grade { get; set; }        // 判定グレード
    public int TimeDifference { get; set; }      // 時間誤差 (サンプル)
    public bool IsEarly { get; set; }            // 早く押したか
    public DateTime Timestamp { get; set; }      // 判定時刻
    public string NoteType { get; set; }         // ノーツタイプ
}
```

#### `JudgeStatistics`（判定統計）
```csharp
public class JudgeStatistics
{
    private Dictionary<JudgeGrade, int> counts = new();
    
    public void AddJudge(JudgeResult result) { }
    public int GetCount(JudgeGrade grade) { }
    public int GetTotalCount() { }
    public double GetAccuracy() { }  // (Perfect+Great)/Total*100
    public void Reset() { }
}
```

## 3) データフロー（Data Flow）

### 3.1 判定処理の全体フロー

```text
[プレイヤー入力]
      ↓
[ゲーム: onJudgeMent() 呼び出し決定]
      ↓
[Harmony Prefix 実行]
├─ OnJudgeParam 検索
├─ 操作有効化の確認
└─ 判定値を強制注入 (if enabled)
      ↓
[元の onJudgeMent() 実行]
└─ ゲームロジック: スコア／エフェクト／UI 処理
      ↓
[Harmony Postfix 実行]
├─ 再操作 (fallback)
└─ 統計累積
      ↓
[判定結果を表示]
```

### 3.2 メモリアクセス経路

```text
ゲームインスタンス
 └─ cNotecWorkBase (ノーツ処理クラス)
     └─ onJudgeMent() メソッド呼び出し
         └─ OnJudgeParam オブジェクト (メソッド引数)
             ├─ judgeType (enum)      [操作対象]
             ├─ type (int)            [操作対象]
             ├─ timeDifference (int)  [抽出対象]
             └─ isEarly (bool)        [抽出対象]
```

### 3.3 リフレクション探索順序

```text
1. Assembly-CSharp ロード確認
2. IntiCreates.cNotecWorkBase 型検索
3. onJudgeMent メソッド探索
   ├─ Public メソッド試行
   └─ NonPublic メソッド試行
4. メソッドパラメータ解析
   └─ OnJudgeParam 引数の識別
5. OnJudgeParam 内部フィールド探索
   ├─ judgeType フィールド／プロパティ検索
   ├─ timeDifference フィールド検索
   └─ isEarly フィールド検索
```

## 4) Harmony パッチメカニズム

### 4.1 パッチ適用プロセス

```csharp
// 1. 対象メソッド取得
var targetMethod = targetType.GetMethod("onJudgeMent", flags);

// 2. パッチメソッド定義
var prefixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPrefix)
);

var postfixMethod = new HarmonyMethod(
    typeof(JudgeHooks), 
    nameof(JudgeHooks.OnJudgeMentPostfix)
);

// 3. パッチ適用
harmony.Patch(
    targetMethod,
    prefix: prefixMethod,
    postfix: postfixMethod
);
```

### 4.2 Prefix 実行コンテキスト

```text
[Harmony が元のメソッドを呼び出す前]
    ↓
[パラメータキャプチャ]
├─ __instance: メソッド所有オブジェクト
├─ __args: すべてのメソッド引数
├─ __originalMethod: 元のメソッド情報
└─ __runOriginal: 元の処理を実行するか (デフォルト=true)
    ↓
[JudgeHooks.OnJudgeMentPrefix() 実行]
    ↓
[return 値]
├─ false: 元のメソッドをスキップ
└─ true: 元のメソッドを実行 (デフォルト)
```

### 4.3 Postfix 実行コンテキスト

```text
[元のメソッド完了後]
    ↓
[パラメータキャプチャ]
├─ __instance: メソッド所有オブジェクト
├─ __args: メソッド引数
└─ __return: 元の戻り値 (ref)
    ↓
[JudgeHooks.OnJudgeMentPostfix() 実行]
    ↓
[戻り値変更不可]
└─ __return は読み取り専用
```

## 5) フィールド操作アルゴリズム

### 5.1 判定タイプフィールドの検索

```csharp
public static FieldInfo FindJudgeTypeField(Type paramType)
{
    var fields = paramType.GetFields(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    foreach (var field in fields)
    {
        // 1. 名前ベースのマッチング
        if (field.Name.ToLower().Contains("judge") && 
            field.Name.ToLower().Contains("type"))
            return field;
        
        // 2. 型ベースのマッチング
        if (field.FieldType.IsEnum || field.FieldType == typeof(int))
        {
            // Enum 値が判定グレードに似ているか確認
            if (IsJudgeGradeEnum(field.FieldType))
                return field;
        }
    }
    
    return null;
}
```

### 5.2 Enum 値マッチングアルゴリズム

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade targetGrade)
{
    var targetName = targetGrade.ToString().ToUpper();  // "PERFECT"
    var enumNames = Enum.GetNames(enumType);
    
    // 戦略 1: 完全一致
    var exactMatch = enumNames.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    if (exactMatch != null)
        return Enum.Parse(enumType, exactMatch);
    
    // 戦略 2: 部分一致 (JUDGE_PERFECT, TYPE_PERFECT など)
    var partialMatches = enumNames.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)).ToList();
    
    if (partialMatches.Count == 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    // 戦略 3: 最初の候補を選択 (ambiguous)
    if (partialMatches.Count > 1)
        return Enum.Parse(enumType, partialMatches[0]);
    
    return null;  // 見つからない
}
```

### 5.3 整数マッピング

```csharp
public static int ConvertJudgeGradeToInt(JudgeGrade grade)
{
    return grade switch
    {
        JudgeGrade.Perfect => 0,
        JudgeGrade.Great => 1,
        JudgeGrade.Good => 2,
        JudgeGrade.Miss => 3,
        _ => -1
    };
}
```

## 6) 初期化ライフサイクル

### 6.1 タイムライン

```text
[t=0] ゲーム起動
     └─ MelonLoader が MOD をロード
         └─ GRCJudgeMod.cs ロード
             └─ GRCJudgeMod クラスインスタンス化
                 └─ MelonMod.OnInitializeMelon() 呼び出し

[t=1] MelonPreferences 登録
     └─ GRCJudge カテゴリ
         └─ debugmod エントリ

[t=2] Harmony インスタンス作成
     └─ ID: "GRC.judge"

[t=3] Assembly-CSharp ロード待機コルーチン開始
     └─ while (!AssemblyLoaded("Assembly-CSharp"))
         yield return null;

[t=4~200] ゲームシーンロード、Assembly-CSharp がメモリに展開
     └─ コルーチンが継続確認

[t=201] Assembly-CSharp ロード検出
     └─ コルーチン終了
         └─ JudgeHooks.ApplyPatch(harmony) 呼び出し
             └─ Harmony パッチ適用

[t=202] 判定操作自動有効化
     └─ ForceAllPerfect() 呼び出し
         └─ JudgeHooks.SetJudgeManipulation(true, Perfect)

[t=203~] 通常のゲームプレイ
     └─ 判定ごとに Prefix/Postfix 呼び出し
```

## 7) 静的状態管理（Static State）

### 7.1 グローバル状態変数

```csharp
// GRCJudgeMod
public static class GRCJudgeMod
{
    private static JudgeStatistics statistics;            // グローバル統計
    private static MelonPreferences_Entry<bool> debugmod; // デバッグモード
    private static bool initialized = false;              // 初期化完了フラグ
}

// JudgeHooks
public class JudgeHooks
{
    private static bool enableJudgeManipulation = false;        // 操作有効化
    private static JudgeGrade? forcedJudgeGrade = null;         // 強制グレード
    private static Type cachedOnJudgeParamType = null;          // キャッシュ
    private static Dictionary<Type, FieldInfo[]> fieldCache;    // フィールドキャッシュ
}
```

### 7.2 状態同期の課題

**問題**: マルチスレッド環境での静的状態へのアクセス

```csharp
// ❌ 安全ではない
private static JudgeStatistics statistics;
public static void AddJudge(JudgeResult result)
{
    statistics.AddJudge(result);  // Race condition の可能性
}

// ✅ 安全
private static readonly object lockObject = new();
public static void AddJudge(JudgeResult result)
{
    lock (lockObject)
    {
        statistics.AddJudge(result);
    }
}
```

## 8) エラー処理戦略

### 8.1 レイヤー別エラー処理

```text
[Reflection エラー]
├─ Type not found
├─ Method not found
├─ Field not found
└─ → Fallback: 広範囲探索の後続試行

[Prefix エラー]
├─ ArgumentException (enum 値なし)
├─ FieldAccessException (アクセス不可)
└─ → 継続実行 (元のメソッドを実行)

[Postfix エラー]
├─ Null reference
├─ Type cast error
└─ → ログのみ記録 (ゲームへの影響なし)

[統計累積エラー]
├─ Enum パース失敗
└─ → 未分類カテゴリに追加
```

### 8.2 例外処理の骨格

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    try
    {
        var onJudgeParam = FindOnJudgeParam(__args);
        if (onJudgeParam == null) return;
        
        if (IsNumJudgment(onJudgeParam)) return;  // 特殊ケースを除外
        
        if (enableJudgeManipulation)
        {
            ManipulateJudgeType(onJudgeParam);
        }
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Prefix エラー: {ex.Message}");
        // ゲーム進行は継続
    }
}
```

## 9) パフォーマンスに関する考慮事項

### 9.1 反復呼び出しコスト

**判定頻度**: 通常 1 曲あたり 100〜500 回の判定
→ Prefix/Postfix 合計 1,000 回以上呼び出し

**コストが高い処理**:
- ❌ 毎回 `Type.GetFields()` を呼び出す（非常に高コスト）
- ❌ 毎回 `Enum.Parse()` を呼び出す（低速）
- ❌ 毎回文字列検索を実行（競合・負荷）

### 9.2 キャッシュ戦略

```csharp
private static Dictionary<Type, FieldInfo> fieldCache = new();

public static FieldInfo GetJudgeTypeField(Type paramType)
{
    // 1次: キャッシュ確認
    if (fieldCache.TryGetValue(paramType, out var cached))
        return cached;
    
    // 2次: 探索 (初回呼び出し時のみ実行)
    var field = SearchForField(paramType, "judgeType");
    
    // 3次: キャッシュ保存
    if (field != null)
        fieldCache[paramType] = field;
    
    return field;
}
```

### 9.3 メモリへの影響

```text
統計ストレージ:
- JudgeStatistics: ~100 bytes (int 4 個)
- 判定 100 件: 100 * JudgeResult サイズ
- JudgeResult: ~50 bytes
- 合計メモリ: ~5KB (1 曲あたり)

キャッシュ:
- fieldCache: Type → FieldInfo 辞書
- 最大 ~1KB (ゲームあたり 1〜2 個の Type)

ログバッファ:
- ディスクファイル: ~1MB/時間 (high verbosity)
```

---

このアーキテクチャは**安定性、拡張性、パフォーマンス**のバランスを取るよう設計されています。
