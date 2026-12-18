[한국어](../GRC%20판정%20조작모드/API_REFERENCE.md) · [English](../GRC%20판정%20조작모드-en/API_REFERENCE.md) · [日本語](../GRC%20판정%20조작모드-ja/API_REFERENCE.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/API_REFERENCE.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - API リファレンス

このドキュメントは、**GRC Judge Mod の公開 API、クラス、メソッド**を網羅した API リファレンスです。

## 1) `GRCJudgeMod` クラス

### 説明
MelonLoader MOD のメインエントリポイント。MOD の初期化、統計管理、グローバル状態制御を行います。

### 主要メソッド

#### `GetStatistics()`

```csharp
/// <summary>
/// 現在の判定統計を返します。
/// </summary>
/// <returns>JudgeStatistics オブジェクト</returns>
public static JudgeStatistics GetStatistics() { }
```

**使用例**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfectCount = stats.GetCount(JudgeGrade.Perfect);
int total = stats.GetTotalCount();
double accuracy = stats.GetAccuracy();  // (Perfect+Great)/Total*100
```

**注意事項**:
- `GetStatistics()` が返すオブジェクトは常に同一インスタンス（シングルトン）
- マルチスレッド環境での同時アクセス時は例外の可能性あり
- ゲームアンロード後にアクセスすると null の可能性あり

---

#### `ForceAllPerfect()`

```csharp
/// <summary>
/// すべての判定を Perfect に強制します。
/// </summary>
public static void ForceAllPerfect() { }
```

**動作**:
- `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)` を呼び出し
- 以降のすべての判定が Perfect に置換される
- NUM 判定は除外

**使用例**:
```csharp
// OnInitializeMelon で自動的に呼び出される
GRCJudgeMod.ForceAllPerfect();

// 以降のゲームプレイにおいて:
// - すべてのノーツ判定 → Perfect 表示
// - スコア計算 → Perfect 基準
```

---

### 主要フィールド

#### `debugmod` (`MelonPreferences_Entry<bool>`)

```csharp
private static MelonPreferences_Entry<bool> debugmod;
```

**説明**: デバッグモードの有効化有無

**デフォルト値**: `false`

**変更方法**:
- MelonLoader 設定ファイル: `MelonPreferences.cfg` を編集
- またはプログラムから:
  ```csharp
  // (現在のコードではプログラムからの変更は公開されていません)
  // MelonPreferences で直接変更する必要があります
  ```

**用途**: ログフィルタリング
```csharp
if (debugmod.Value)
{
    MelonLogger.Msg("[DEBUG] 詳細情報");
}
```

---

## 2) `JudgeHooks` クラス

### 説明
Harmony を通じてゲームの判定メソッドをフックし、判定値の操作または監視を行うコアクラス。

### 公開メソッド

#### `SetJudgeManipulation()`

```csharp
/// <summary>
/// 判定操作機能を有効化／無効化します。
/// </summary>
/// <param name="enable">有効化の有無</param>
/// <param name="forcedGrade">強制する判定グレード (null = 無効化)</param>
public static void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

**使用例**:

```csharp
// Perfect 強制 (統計収集も行う)
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);

// Great 強制
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);

// Good 強制
JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Good);

// 操作無効化 (統計のみ収集)
JudgeHooks.SetJudgeManipulation(false);
```

**パラメータ詳細**:

| パラメータ | 型 | 説明 |
|------------|----|------|
| `enable` | `bool` | `true` = 有効化、`false` = 無効化 |
| `forcedGrade` | `JudgeGrade?` | 強制グレード、`null` = 無効化 |

**副作用**:
- `enable=false` に設定した後も統計収集は継続される
- ゲームプレイ中に UI から動的に呼び出す手段はない（再起動等が必要）

---

#### `IsJudgeManipulationEnabled()`

```csharp
/// <summary>
/// 判定操作が現在有効になっているか確認します。
/// </summary>
/// <returns>操作有効化の有無</returns>
public static bool IsJudgeManipulationEnabled() { }
```

**使用例**:
```csharp
if (JudgeHooks.IsJudgeManipulationEnabled())
{
    MelonLogger.Msg("判定操作が有効中");
}
```

---

#### `GetForcedJudgeGrade()`

```csharp
/// <summary>
/// 現在強制されている判定グレードを返します。
/// </summary>
/// <returns>強制グレード、無効時は null</returns>
public static JudgeGrade? GetForcedJudgeGrade() { }
```

**使用例**:
```csharp
var forced = JudgeHooks.GetForcedJudgeGrade();
if (forced.HasValue)
{
    MelonLogger.Msg($"強制判定: {forced.Value}");
}
```

---

### 内部メソッド（フック用）

#### `OnJudgeMentPrefix()`

```csharp
/// <summary>
/// 判定処理メソッド実行前に呼び出される Harmony Prefix。
/// 判定値を操作します。
/// </summary>
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args) { }
```

**役割**:
1. `OnJudgeParam` オブジェクトを検索
2. `NUM` 判定を確認
3. 操作有効時に判定値を強制注入

**呼び出し頻度**: 1 曲あたり 100〜500 回

---

#### `OnJudgeMentPostfix()`

```csharp
/// <summary>
/// 判定処理メソッド実行後に呼び出される Harmony Postfix。
/// 再操作および統計累積を実行します。
/// </summary>
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object __instance, object[] __args) { }
```

**役割**:
1. Prefix の再確認（Fallback）
2. 判定情報の抽出
3. 統計へ累積

**呼び出し頻度**: 1 曲あたり 100〜500 回

---

## 3) `JudgeGrade` 列挙型

### 定義

```csharp
public enum JudgeGrade
{
    /// <summary>完璧なタイミングの判定</summary>
    Perfect = 0,
    
    /// <summary>良いタイミングの判定</summary>
    Great = 1,
    
    /// <summary>通常のタイミングの判定</summary>
    Good = 2,
    
    /// <summary>逃した判定</summary>
    Miss = 3
}
```

### 使用例

```csharp
// 各グレードの比較
JudgeGrade grade = JudgeGrade.Perfect;

if (grade == JudgeGrade.Perfect)
    MelonLogger.Msg("Perfect!");
else if (grade == JudgeGrade.Great)
    MelonLogger.Msg("Great!");
```

### 値変換

```csharp
// int → JudgeGrade
int value = 0;
var grade = (JudgeGrade)value;  // Perfect

// JudgeGrade → int
int intValue = (int)JudgeGrade.Perfect;  // 0

// 文字列 → JudgeGrade
var gradeFromString = Enum.Parse<JudgeGrade>("Perfect");  // JudgeGrade.Perfect
```

---

## 4) `JudgeResult` クラス

### 定義

```csharp
public class JudgeResult
{
    /// <summary>判定グレード</summary>
    public JudgeGrade Grade { get; set; }
    
    /// <summary>入力タイミング誤差 (サンプル単位)</summary>
    public int TimeDifference { get; set; }
    
    /// <summary>早く押したかどうか</summary>
    public bool IsEarly { get; set; }
    
    /// <summary>判定発生時刻</summary>
    public DateTime Timestamp { get; set; }
    
    /// <summary>ノーツタイプ (例: "NORMAL", "NUM")</summary>
    public string NoteType { get; set; }
    
    /// <summary>ノーツインデックス (曲内での連番)</summary>
    public int NoteIndex { get; set; }
}
```

### プロパティ詳細

#### `Grade`

```csharp
public JudgeGrade Grade { get; set; }
```

- **型**: `JudgeGrade`
- **範囲**: `Perfect`、`Great`、`Good`、`Miss`
- **初期値**: `Perfect`（デフォルト値）

#### `TimeDifference`

```csharp
public int TimeDifference { get; set; }
```

- **型**: `int`
- **意味**: 入力が正確なタイミングからどれだけずれたか（サンプル単位）
- **範囲**: 一般的に `-50` 〜 `+50`（ゲームにより異なる）
- **符号**: 負の値 = 早い入力、正の値 = 遅い入力

**例**:
```csharp
if (result.TimeDifference == 0)
    MelonLogger.Msg("正確なタイミング！");
else if (Math.Abs(result.TimeDifference) < 10)
    MelonLogger.Msg("ほぼ正確");
```

#### `IsEarly`

```csharp
public bool IsEarly { get; set; }
```

- **型**: `bool`
- **意味**: プレイヤーが正確なタイミングより早く入力したか
- **例**:
  ```csharp
  if (result.IsEarly)
      MelonLogger.Msg("早く押した");
  else
      MelonLogger.Msg("ジャストまたは遅く押した");
  ```

#### `Timestamp`

```csharp
public DateTime Timestamp { get; set; }
```

- **型**: `DateTime`
- **意味**: 判定が発生した時刻（ゲーム時刻またはシステム時刻）
- **用途**: 判定時間帯別の分析

**例**:
```csharp
var timestamp = result.Timestamp;
MelonLogger.Msg($"判定時刻: {timestamp:HH:mm:ss.fff}");
```

---

## 5) `JudgeStatistics` クラス

### 主要メソッド

#### `AddJudge()`

```csharp
/// <summary>
/// 判定結果を統計に追加します。
/// </summary>
/// <param name="result">追加する判定結果</param>
public void AddJudge(JudgeResult result) { }
```

**使用例**:
```csharp
var result = new JudgeResult 
{ 
    Grade = JudgeGrade.Perfect, 
    TimeDifference = 0 
};
GRCJudgeMod.GetStatistics().AddJudge(result);
```

**注意**:
- NUM 判定は自動的に除外される
- 同じ結果を複数回追加すると累積される

---

#### `GetCount()`

```csharp
/// <summary>
/// 特定グレードの判定数を返します。
/// </summary>
/// <param name="grade">照会するグレード</param>
/// <returns>判定数</returns>
public int GetCount(JudgeGrade grade) { }
```

**使用例**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
int perfects = stats.GetCount(JudgeGrade.Perfect);      // 95
int greats = stats.GetCount(JudgeGrade.Great);          // 5
int goods = stats.GetCount(JudgeGrade.Good);            // 0
int misses = stats.GetCount(JudgeGrade.Miss);           // 0
```

**戻り値**: 0 以上の整数

---

#### `GetTotalCount()`

```csharp
/// <summary>
/// 全判定数を返します。
/// </summary>
/// <returns>累積されたすべての判定の合計数</returns>
public int GetTotalCount() { }
```

**使用例**:
```csharp
int total = stats.GetTotalCount();  // 100
MelonLogger.Msg($"合計判定: {total}");
```

**計算式**:
```text
GetTotalCount() = GetCount(Perfect) + GetCount(Great) 
                + GetCount(Good) + GetCount(Miss)
```

---

#### `GetAccuracy()`

```csharp
/// <summary>
/// 精度を計算します。(Perfect + Great) / Total * 100
/// </summary>
/// <returns>精度 (0~100)</returns>
public double GetAccuracy() { }
```

**使用例**:
```csharp
double accuracy = stats.GetAccuracy();  // 95.0
MelonLogger.Msg($"精度: {accuracy:F1}%");
```

**計算式**:
```text
GetAccuracy() = (Perfect + Great) / Total * 100
```

**エッジケース**:
```csharp
// Total = 0 のとき
GetAccuracy();  // 0.0 を返す（または NaN の可能性）

// すべて Perfect のとき
GetAccuracy();  // 100.0 を返す
```

---

#### `Reset()`

```csharp
/// <summary>
/// すべての統計を初期化します。
/// </summary>
public void Reset() { }
```

**使用例**:
```csharp
var stats = GRCJudgeMod.GetStatistics();
stats.Reset();

// 初期化後
stats.GetTotalCount();  // 0
stats.GetAccuracy();    // 0.0
```

**注意**: 取り消し不可

---

## 6) 拡張インターフェース（今後）

### 計画中の API (v1.3.0 以上)

```csharp
// まだ実装されていません
public interface IJudgeModifier
{
    JudgeGrade ModifyJudge(JudgeGrade original, JudgeResult context);
}

public static class JudgeHooks
{
    public static event EventHandler<JudgeResultEventArgs> OnJudgeProcessed;
}

public class JudgeResultEventArgs : EventArgs
{
    public JudgeResult Result { get; set; }
    public DateTime ProcessedAt { get; set; }
}
```

---

## 7) 使用シナリオ別ガイド

### シナリオ 1: 全統計の出力

```csharp
public static void PrintStatistics()
{
    var stats = GRCJudgeMod.GetStatistics();
    
    int perfectCount = stats.GetCount(JudgeGrade.Perfect);
    int greatCount = stats.GetCount(JudgeGrade.Great);
    int goodCount = stats.GetCount(JudgeGrade.Good);
    int missCount = stats.GetCount(JudgeGrade.Miss);
    int total = stats.GetTotalCount();
    
    MelonLogger.Msg("=== 判定統計 ===");
    MelonLogger.Msg($"Perfect: {perfectCount} ({perfectCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Great:   {greatCount} ({greatCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Good:    {goodCount} ({goodCount*100.0/total:F1}%)");
    MelonLogger.Msg($"Miss:    {missCount} ({missCount*100.0/total:F1}%)");
    MelonLogger.Msg($"精度:    {stats.GetAccuracy():F1}%");
}
```

### シナリオ 2: 特定グレードのみ強制

```csharp
public static void SetJudgeMode(string mode)
{
    switch (mode.ToLower())
    {
        case "perfect":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
            MelonLogger.Msg("Perfect 強制モード有効化");
            break;
            
        case "great":
            JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Great);
            MelonLogger.Msg("Great 強制モード有効化");
            break;
            
        case "stats_only":
            JudgeHooks.SetJudgeManipulation(false);
            MelonLogger.Msg("統計収集モード (操作無効化)");
            break;
    }
}
```

### シナリオ 3: 統計のリセットと再開

```csharp
public static void ResetAndPlayAgain()
{
    GRCJudgeMod.GetStatistics().Reset();
    JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect);
    
    MelonLogger.Msg("統計初期化および Perfect 強制モード開始");
}
```

---

## 8) エラー処理

### 一般的な例外

| 例外 | 原因 | 解決策 |
|------|------|--------|
| `NullReferenceException` | MOD 未初期化 | ゲームを再起動 |
| `InvalidCastException` | 型の不一致 | 型を確認 |
| `ArgumentOutOfRangeException` | 不正な Grade 値 | 有効な Enum 値を使用 |
| `FieldAccessException` | フィールドアクセス不可 | 権限／BindingFlags を確認 |

### 安全な呼び出しパターン

```csharp
// ✅ 推奨: null チェック
var stats = GRCJudgeMod.GetStatistics();
if (stats != null)
{
    stats.AddJudge(result);
}

// ❌ 危険: null チェックなし
GRCJudgeMod.GetStatistics().AddJudge(result);  // null 例外の可能性
```

---

**最終更新**: 2026 年 1 月 5 日  
**API バージョン**: 1.0.0  
**互換ゲーム**: GUNVOLT RECORDS Cychronicle v1.0〜v1.2
