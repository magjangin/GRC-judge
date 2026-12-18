[한국어](../GRC%20판정%20조작모드/ANALYSIS.md) · [English](../GRC%20판정%20조작모드-en/ANALYSIS.md) · [日本語](../GRC%20판정%20조작모드-ja/ANALYSIS.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ANALYSIS.md)

> このドキュメントは韓国語版の翻訳です。

# GRC judge 分析ドキュメント

このドキュメントは、`GRC judge` MOD の内部動作を**コード基準で詳細に分析**したものです。

## 0) ローカルモード（Local Mode）概要

### ローカルモードとは？

このプロジェクトは**ローカルモード**をベースに動作します。ローカルモードとは次を意味します:

- **ローカル実行環境**: MelonLoader を通じて**ゲームプロセス内で直接実行**される MOD 形式
  - オンライン／クラウドベースではなく、ユーザーのローカル PC 上で動作
  - ゲーム実行ファイルと同じプロセスメモリ空間で動作
- **直接アクセス性**: ゲームのアセンブリ、メモリ、ランタイム状態に**直接アクセス可能**
  - Harmony を通じてゲームメソッドをフック／パッチ
  - リフレクションでゲームオブジェクトのフィールド／プロパティ／メソッドを参照および操作
  - ゲームシーン、オブジェクトインスタンスに対する即座の制御が可能
- **持続性とリアルタイム性**
  - MOD がゲームランタイム内で常に有効化されて動作
  - ゲームイベント（判定、シーン遷移など）に**即座に反応**可能
  - ゲームを再起動せずに設定／機能を変更することは不可（再起動が必要）

### ローカルモードの利点

- **パフォーマンス**: ネットワークオーバーヘッドなし → 遅延を最小化
- **信頼性**: ゲームプロセスが保持する情報を直接読み取り → データの信頼度が高い
- **自由度**: Reflection/Harmony の範囲内で自由なパッチ／操作が可能

### ローカルモードの制約

- **ポータビリティ**: MelonLoader の導入が必要（オンラインプレイ不可な場合が多い）
- **安定性**: ゲームバージョン／アセンブリ構造変更時に MOD の互換性が壊れる
- **アクセス制限**: 運営の方針／セキュリティにより MOD 使用が不可能な場合がある

## 1) MOD 概要

- **プラットフォーム／ローダー**: MelonLoader
- **パッチフレームワーク**: Harmony
- **対象ゲーム**: `INTI CREATES / GUNVOLT RECORDS Cychronicle`
- **実行モード**: ローカルモード（ゲームプロセス内で直接実行）
- **主な目標**
  - ゲームの「判定処理」パスをフックして判定情報を観察（統計収集）
  - 必要に応じて判定結果を強制的に特定の値（デフォルト: `Perfect`）に置換

## 2) エントリポイントおよび初期化フロー

### 2.1 MelonLoader エントリ

- アセンブリ属性:
  - `Properties/AssemblyInfo.cs` に `MelonInfo`、`MelonGame` が宣言されており、ローダーがゲーム／MOD のマッチングを行います。

### 2.2 初期化: `GRCJudgeMod.OnInitializeMelon()`

初期化で実行する処理:

- MelonPreferences 設定の作成
  - カテゴリ: `GRCJudge`
  - エントリ: `debugmod` (`bool`)
- Harmony インスタンス作成: `"GRC.judge"`
- **ゲームアセンブリ (`Assembly-CSharp`) のロード待機コルーチン**を開始
- **判定操作の自動有効化**
  - `ForceAllPerfect()` 呼び出し → 内部的に `JudgeHooks.SetJudgeManipulation(true, JudgeGrade.Perfect)`

重要ポイント:

- この MOD は「観察」だけを行うのではなく、初期化時点で**デフォルトで置換（Perfect 強制）**機能がオンになります。

## 3) フック（パッチ）ポイント

### 3.1 対象アセンブリ

ローカルモードでは**実行時にロードされたアセンブリ**をターゲットにします。

- `AppDomain.CurrentDomain.GetAssemblies()` から名前が `Assembly-CSharp` であるアセンブリを検索して使用します。
  - `Assembly-CSharp.dll` は Unity ゲームの C# スクリプトのコンパイル済み成果物
  - ゲームの実行に伴いメモリへロードされる
- アセンブリ検索が繰り返し実行される可能性があるため、**キャッシュ**を推奨（現在のコードにおける最適化ポイント）

### 3.2 対象型／メソッド

Harmony パッチの中核ターゲット:

- **型**: `IntiCreates.cNotecWorkBase`
  - ノーツ（Note）処理の基本クラスと推定
  - すべてのノーツ判定はこのクラスのメソッドを通る可能性が高い
- **メソッド**: `onJudgeMent`（instance、public/non-public すべて探索）
  - 判定処理の中心メソッド
  - Postfix フックにより判定情報を観察
  - Prefix フックにより判定値を操作

### 3.3 Harmony パッチの仕組み

```csharp
// 想定パッチコード構造
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
var targetMethod = targetType.GetMethod("onJudgeMent", 
    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

harmony.Patch(
    targetMethod,
    prefix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPrefix)),
    postfix: new HarmonyMethod(typeof(JudgeHooks), nameof(JudgeHooks.OnJudgeMentPostfix))
);
```

**Prefix** の役割:
- 元のメソッド**実行前**に呼び出される
- 判定値を事前に操作したり、条件に応じて**実行をスキップ**可能（`__runOriginal = false`）

**Postfix** の役割:
- 元のメソッド**実行後**に呼び出される
- 最終判定結果を観察／記録可能
- 戻り値の変更は不可（読み取り専用）

パッチ方式:

- Prefix: `JudgeHooks.OnJudgeMentPrefix`
- Postfix: `JudgeHooks.OnJudgeMentPostfix`

設計意図:

- `onJudgeMent` はノーツ判定処理の中心にある可能性が高く、
- パラメータとして `OnJudgeParam`（または類似の構造体／クラス）が渡されると想定してこれを操作／観察します。

## 4) 判定操作（Perfect 強制）メカニズム

### 4.1 操作スイッチ

- `JudgeHooks` 内部の静的状態:
  - `enableJudgeManipulation` (`bool`)
  - `forcedJudgeGrade` (`JudgeGrade?`)

設定 API:

- `JudgeHooks.SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null)`

### 4.2 操作対象外: `num` 判定のスキップ

判定操作はすべての判定に適用されるわけではありません。

- `IsNumJudgment(onJudgeParam, onJudgeParamType)` が `true` の場合、操作／監視をスキップします。
- 実装では `OnJudgeParam` オブジェクトから以下の候補フィールド／プロパティを探索し、文字列に `NUM` が含まれるかを検査します:
  - `noteType`、`noteTypeId`、`type` 系（大文字・小文字／アンダースコアのバリエーション含む）

意味（推定）:

- 「数字ノーツ／数字判定」のように通常判定とは異なる体系で処理されるケースがあるため、例外処理していると考えられます。

### 4.3 Prefix 操作: `OnJudgeMentPrefix`

戦略:

1. `__args` から `OnJudgeParam` と見られる引数を探します。
   - 条件: `Name == "OnJudgeParam"`、`FullName` に `"OnJudgeParam"` を含む、または `Name` に `"Judge"` と `"Param"` を含む
2. `num` 判定であれば即座にリターン
3. `OnJudgeParam` 内部の「判定タイプ／結果」と見られるフィールド／プロパティを幅広く探索し、強制判定値を注入します。

探索候補（フィールド／プロパティ名）:

- `judgeType`、`type`、`result`、`judge`、`grade`、`judgeGrade`、`judgeResult` など多様なバリエーション

注入方式:

- 対象が **Enum** の場合:
  - 強制グレード文字列（例: `PERFECT`）との一致／部分一致で enum 値を探して設定
  - `JUDGE_PERFECT`、`TYPE_PERFECT`、`E_PERFECT` など可能なパターンまで含めてマッチング幅を拡大
- 対象が **int** の場合:
  - 内部マッピングを通じて注入:
    - `Perfect=0`、`Great=1`、`Good=2`、`Miss=3`

意味:

- ゲーム内部の判定 enum／整数表現がプロジェクトの `JudgeGrade` と厳密に一致しない可能性があるため、
  - 「名前ベースの一致」＋「部分一致」＋「整数マッピング」の 3 重防御で強制判定を試みます。

### 4.4 Postfix 操作: `OnJudgeMentPostfix`

Postfix でも 2 つの処理を行います:

- **(A) 再操作**: Prefix で失敗した場合に備え、再度 `OnJudgeParam` のすべての enum フィールドを走査して `PERFECT`（または強制値）に類似する enum を探して設定
- **(B) 監視**: `OnJudgeParam.judgeType` から判定グレードを抽出して統計に累積

## 5) 判定監視（統計累積）構造

### 5.1 データモデル

- `JudgeGrade` (`Perfect/Great/Good/Miss`)
- `JudgeResult`
  - `Grade`
  - `TimeDifference`（サンプル単位の差、絶対値）
  - `IsEarly`（早く押したかどうか）
- `JudgeStatistics`
  - `Dictionary<JudgeGrade, int> counts`
  - `AddJudge`、`GetCount`、`GetTotalCount`
  - `GetAccuracy()` = `(Perfect + Great) / Total * 100`

### 5.2 累積フロー

- `GRCJudgeMod` が静的な `JudgeStatistics` を保持
  - `GRCJudgeMod.GetStatistics()` でアクセス
- `JudgeHooks.OnJudgeMentPostfix` で判定をパースすると:
  - `new JudgeResult(...)`
  - `GRCJudgeMod.GetStatistics().AddJudge(result)`

現在のコードにおける時刻／early 情報:

- `OnJudgeMentPostfix` は `OnJudgeParam` 内部のフィールド名を走査し
  - `time/diff/delta` キーワードがあれば `timeDifference` 候補として使用
  - `early/before` キーワードがあれば `isEarly` 候補として使用
- ただし、フィールド名／型はゲームビルドごとに変わる可能性があるため「best-effort」抽出となっています。

## 6) オートプレイ（Reflection）制御

### 6.1 インスタンス探索

- シーン初期化時 (`OnSceneWasInitialized`) に
  - シーン名に `FairyMode`、`PlayMovie`、`Play` が含まれれば
  - `IntiCreates.cFairyModeNotesManager` 型を取得し
  - `UnityEngine.Object.FindObjectOfType<T>()` をリフレクションで呼び出してインスタンスを探します。

### 6.2 制御／参照

- 有効化／無効化:
  - `setIsAutoPlay(bool)` メソッドをリフレクションで探して呼び出し
- 状態参照:
  - `mIsCurrentAutoPlay` フィールドをリフレクションで参照

現状の限界:

- API は存在するものの、現在のプロジェクトにはこれを呼び出す**ホットキー／コマンド／UI が実装されていません**。

## 7) ログ／デバッグモードの観察ポイント

- `debugmod` 設定が存在しますが、
  - `JudgeHooks.OnJudgeMentPostfix` は一部のログを `DebugMod` で制御します。
- 一方、`JudgeHooks.JudgePostfix` は常に `MelonLogger.Msg(...)` で判定ログを出力します。

解釈:

- 過去に汎用フック (`JudgePrefix/JudgePostfix`) を使用していたところから `onJudgeMent` 専用 (`OnJudgeMentPrefix/OnJudgeMentPostfix`) へ移行する過程で、ログ方針が一貫しないまま残った痕跡である可能性があります。
- 実際、現在の `GRCJudgeMod` は `JudgePrefix/JudgePostfix` をパッチに使用せず、`OnJudgeMentPrefix/OnJudgeMentPostfix` のみをパッチしています。

## 8) 壊れうる箇所（リスク）

- **型／メソッド名の変更**: `IntiCreates.cNotecWorkBase.onJudgeMent` が名前変更／シグネチャ変更されるとフック失敗
- **`OnJudgeParam` 構造の変更**:
  - `judgeType` フィールドがなくなるか別名になると抽出失敗
  - enum 値名が `PERFECT` と全く異なると名前マッチング失敗
- **整数マッピングの不一致**:
  - `Perfect=0` などのマッピングがゲームと異なると誤った置換が発生する可能性
- **パフォーマンス／ログ過剰**:
  - 判定は非常に高頻度で発生するため、ログが過剰だとフレームドロップやログファイルの肥大化を招く可能性

## 9) 改善提案（今後の作業アイデア）

- **トグル機能の提供**
  - Perfect 強制の on/off、強制グレード選択 (`Perfect/Great/Good/Miss`)、オートプレイのトグルをホットキーやコンソールコマンドに連携
- **ログ方針の統一**
  - すべての判定ログを `debugmod` でゲートするか rate-limit を適用
- **判定抽出の安定化**
  - `OnJudgeParam` の実際のフィールド名を一度探索してキャッシュし、毎回の全数調査コストを削減
  - ゲームバージョン別のマッピングテーブル（型名／フィールド名／enum 名）を分離して保守性を向上
- **置換範囲の制御**
  - `num` 以外にも特定のノーツタイプ／状況（例: ロングノーツのティックなど）を除外できるよう設定化

## 10) 参考ファイルマップ

- MOD エントリ／初期化: `GRC judge/GRCJudgeMod.cs`
- フック／操作／パースロジック: `GRC judge/JudgeHooks.cs`
- データモデル: `GRC judge/JudgeGrade.cs`、`GRC judge/JudgeResult.cs`、`GRC judge/JudgeStatistics.cs`
- MelonLoader アセンブリ属性: `GRC judge/Properties/AssemblyInfo.cs`

## 11) ローカルモードのデータフロー

### 11.1 ゲーム起動 → MOD 初期化 → フック適用

```text
[ゲーム開始]
    ↓
[MelonLoader 初期化]
    ↓
[GRCJudgeMod.OnInitializeMelon() 呼び出し]
    ├─ MelonPreferences 作成
    ├─ Harmony インスタンス作成
    └─ Assembly-CSharp ロード待機コルーチン開始
         ↓
    [Assembly-CSharp ロード完了]
         ↓
    [Harmony パッチ適用]
         └─ onJudgeMent に Prefix/Postfix フック
              ↓
    [ゲームプレイ開始]
```

### 11.2 ゲームプレイ中の判定処理

```text
[プレイヤーがノーツを判定]
    ↓
[onJudgeMent() メソッド呼び出し]
    ↓
[Prefix フック実行]
    ├─ OnJudgeParam 検索
    ├─ NUM 判定除外の確認
    └─ 操作有効時 → 判定値を強制注入
         ↓
[元の onJudgeMent() 実行]
    └─ ゲームロジックが（強制された）判定値でスコア／エフェクトを計算
         ↓
[Postfix フック実行]
    ├─ 再操作 (Fallback)
    └─ 判定統計の累積
         ↓
[判定結果を画面出力]
```

### 11.3 ローカルモードのメリット・デメリットまとめ

**メリット**:
- **リアルタイム反応**: 判定直後に即座に値を操作 → ゲームロジックへ反映
- **統計の信頼度**: ゲームメモリから直接抽出 → 正確なデータ
- **自由度**: Reflection/Harmony により必要なほぼすべての要素へアクセス可能
- **オフライン動作可能**: ネットワークなしで独立動作

**デメリット**:
- **安定性の脆弱性**: ゲームアップデートによるフィールド名／メソッド名変更時に MOD が動作不可になる
- **ポータビリティ制限**: MelonLoader が必要（オンラインモードと併用できない可能性）
- **ポリシー違反の可能性**: ゲーム運営会社が MOD の使用を禁止している場合がある
- **パフォーマンスオーバーヘッド**: リフレクションとログ処理によるフレーム低下の可能性

## 12) ローカルモードのデバッグおよびログ戦略

### 12.1 `MelonLogger` の活用

```csharp
// 基本ログ
MelonLogger.Msg("判定検出: " + judgeGrade);

// 警告／エラー
MelonLogger.Warning("操作対象フィールドが見つかりません");
MelonLogger.Error("OnJudgeParam のパースに失敗");
```

ローカルモードでは、これらのログが**コンソール**および **MelonLoader ログファイル**（`MelonLoader.log`）に記録されます。

### 12.2 `debugmod` 設定の活用

```csharp
if (debugmod.Value)  // MelonPreferences から読み込んだ bool
{
    // 詳細デバッグログ出力
    MelonLogger.Msg($"[DEBUG] OnJudgeParam 構造: {onJudgeParamType.FullName}");
    MelonLogger.Msg($"[DEBUG] フィールド一覧: {string.Join(", ", fieldNames)}");
}
```

ユーザーが MelonLoader 設定で `debugmod` をオンにすると詳細情報を出力します。

### 12.3 ログ過剰問題への対策

ローカルモードはゲームパフォーマンスに影響を与える可能性があるため:

- **判定ごとにログ出力しない**: 必要なときのみ選択的にログ出力
- **rate-limiting**: 一定間隔ごとに 1 回のみログ出力
- **サマリー統計**: ラウンド終了後に全体統計のみ出力

```csharp
// 例: 100 回ごとに 1 回だけログ出力
if (judgeCount % 100 == 0)
    MelonLogger.Msg($"処理済み判定数: {judgeCount}");
```

## 13) 型／メソッド探索の安定性

### 13.1 Reflection ベース探索の限界

ローカルモードは Reflection でランタイムの型を探索します:

```csharp
var targetType = assembly.GetType("IntiCreates.cNotecWorkBase");
if (targetType == null)
{
    MelonLogger.Error("型が見つかりません: ゲームバージョンが変更された可能性");
    return;
}
```

**壊れるシナリオ**:
- ゲームアップデートでの `IntiCreates.cNotecWorkBase` クラス名変更
- `onJudgeMent` メソッドの削除または名前変更
- メソッドシグネチャの変更（パラメータの追加／削除）

### 13.2 フィールド名変更への対応

現在のコードは**広範なフィールド名探索**により一部対応しています:

```csharp
// 探索候補: judgeType, type, result, judge, grade, judgeGrade, ...
foreach (var field in fields)
{
    if (field.Name.ToLower().Contains("judge") && 
        field.Name.ToLower().Contains("type"))
    {
        // このフィールドを判定対象と推定
        targetField = field;
        break;
    }
}
```

しかし、これは**完全な解決策ではなく**、ゲームアーキテクチャの大幅な変更時には限界があります。

### 13.3 バージョン管理の推奨

ゲームと MOD のバージョンマッピングを管理することを推奨します:

```text
GRC judge Mod v1.0 → GUNVOLT RECORDS Cychronicle v1.0~1.2 互換
GRC judge Mod v2.0 → GUNVOLT RECORDS Cychronicle v1.3+ 互換
```

## 14) ローカルモード実装時の注意点

### 14.1 メモリ安定性

- **Reflection の反復呼び出し**: 判定のたびにフィールドを探索すると GC 負荷が増大 → **キャッシュ必須**
- **フィールドアクセス権限**: private フィールドには `BindingFlags.NonPublic` が必要
- **インスタンスのライフサイクル**: オブジェクトが GC されると参照が無効になる → 常に null チェック

### 14.2 並行性／再入（Reentrancy）

- Harmony Postfix から別の Harmony パッチ対象メソッドを呼び出すと問題が生じる可能性
- 判定処理中にゲーム API を呼び出す際は安定性に配慮

```csharp
// 危険: 無限ループの可能性
[HarmonyPostfix]
public static void Postfix(OnJudgeParam param)
{
    if (param.judgeType != JudgeGrade.Perfect)
    {
        param.judgeType = JudgeGrade.Perfect;  // → 再び onJudgeMent を呼び出す？
    }
}
```

### 14.3 例外処理

Prefix/Postfix 内で発生した例外はゲーム全体をクラッシュさせる可能性があるため、必ず `try-catch` で囲みます:

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    try
    {
        // フックロジック
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"フック中のエラー: {ex.Message}\n{ex.StackTrace}");
    }
}
```

## 15) ローカルモードのテストおよび検証戦略

### 15.1 機能テスト

**判定操作の検証**:
- Perfect 強制後にゲーム内で `"Perfect"` が表示されるか確認
- スコア計算が正しく行われるか確認
- `NUM` 判定が除外されるか確認

**統計収集の検証**:
- ラウンド終了後に `GetStatistics()` で統計を確認
- 手動で数えた判定数と一致するか確認

### 15.2 安定性テスト

- **長時間プレイ**: メモリリークや GC 負荷の監視
- **バージョン互換性**: ゲームアップデート後の MOD 動作確認
- **例外処理**: 異常ケース（null フィールド、予期しない enum 値など）のシミュレーション

### 15.3 ログ分析

MelonLoader ログで以下を確認します:

```text
[ログ分析チェックリスト]
- onJudgeMent フック成功の可否
- OnJudgeParam パース成功の可否
- フィールド／プロパティ探索結果
- 強制された判定値
- 統計累積の確認
- エラー／例外の発生有無
```

---

このドキュメントは、**ローカルモード**ベースの GRC judge MOD の基本構造を説明する中核分析ドキュメントです。より詳しい内容は以下のドキュメントを参照してください:

- [ARCHITECTURE.md](ARCHITECTURE.md) - アーキテクチャ詳細分析
- [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md) - パフォーマンス最適化手法
- [TROUBLESHOOTING.md](TROUBLESHOOTING.md) - トラブルシューティングおよびデバッグ
- [API_REFERENCE.md](API_REFERENCE.md) - API リファレンス
- [ADVANCED_PATTERNS.md](ADVANCED_PATTERNS.md) - 高度なパターンおよび拡張性
- [STATISTICS_GUIDE.md](STATISTICS_GUIDE.md) - 統計分析ガイド
- [ROADMAP.md](ROADMAP.md) - 改善ロードマップおよび今後の方向性
