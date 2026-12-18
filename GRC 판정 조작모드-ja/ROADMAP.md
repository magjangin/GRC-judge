[한국어](../GRC%20판정%20조작모드/ROADMAP.md) · [English](../GRC%20판정%20조작모드-en/ROADMAP.md) · [日本語](../GRC%20판정%20조작모드-ja/ROADMAP.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ROADMAP.md)

> このドキュメントは韓国語版の翻訳です。

# GRC Judge Mod - 改善ロードマップと今後の方向性

このドキュメントは、**プロジェクトの開発ロードマップ、技術的負債、今後の計画**をまとめたものです。

## 1) バージョン履歴

### v1.0.0（現在）
- ✅ 基本的な判定フック
- ✅ Perfect 強制
- ✅ 基本的な統計収集
- ✅ Harmony ベースのパッチ
- ✅ MelonLoader 互換

**主な限界**:
- ❌ ホットキー／UI なし
- ❌ リアルタイム設定変更不可
- ❌ ログ過剰
- ❌ キャッシュ不十分

---

## 2) v1.1.0（優先度: HIGH）

### 2.1 予定スケジュール
- **計画**: 2026 年 1 月〜2 月
- **目標**: パフォーマンスおよび安定性の改善

### 2.2 主要機能

#### 2.2.1 Reflection キャッシュの強化

```csharp
// Before: 判定ごとに Assembly を探索
var assembly = AppDomain.CurrentDomain.GetAssemblies()
    .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");

// After: 初回発見時にキャッシュ
private static Assembly cachedAssembly = null;

public static Assembly GetAssembly()
{
    return cachedAssembly ??= AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
}
```

**期待効果**:
- 秒間スループット: 500 → 1,000+（2 倍）
- CPU 使用率: 15% → 5%
- FPS 改善: 50 → 55+

#### 2.2.2 ログポリシーの統一

```csharp
// Before: ログが分散
MelonLogger.Msg("判定: " + grade);
DebugMod.Log("判定: " + grade);  // 別の場所で

// After: 統一インターフェース
Logger.Log(LogLevel.Info, "判定: " + grade);
Logger.Log(LogLevel.Debug, "詳細情報", debugmod: true);
```

#### 2.2.3 ログバッファリング

```csharp
// 1,000 件の判定ログをまとめて一度に記録
// 効果: ディスク I/O を 99% 削減
```

### 2.3 バグ修正

- [ ] NUM 判定除外ロジックの改善
- [ ] Enum マッチング失敗率の低減
- [ ] メモリリークの検証
- [ ] 例外処理の強化

### 2.4 テスト

```text
テスト項目:
□ 100 曲連続プレイ（メモリリーク確認）
□ さまざまな楽曲（互換性確認）
□ フレームドロップ測定
□ 統計精度の検証
```

---

## 3) v1.2.0（優先度: HIGH）

### 3.1 予定スケジュール
- **計画**: 2026 年 2 月〜3 月
- **目標**: 機能拡張および UI 改善

### 3.2 主要機能

#### 3.2.1 ホットキーシステム

```text
// 想定ホットキーバインディング
- Ctrl+J: 判定操作トグル
- Ctrl+Shift+J: モード変更 (Perfect/Great/Stats)
- Ctrl+Alt+J: 統計出力
- F2: リセット
```

**実装計画**:
```csharp
public class HotkeyManager
{
    [HarmonyPrefix]
    private static void OnKeyDown(KeyCode key)
    {
        if (Input.GetKeyDown(KeyCode.J) && Input.GetKey(KeyCode.LeftControl))
        {
            ToggleManipulation();
        }
    }
}
```

#### 3.2.2 簡易 UI オーバーレイ

```text
ゲーム画面右上:
┌─────────────────────────┐
│ GRC Judge Mod v1.2      │
│ Mode: Perfect           │
│ Accuracy: 95.3%         │
│ Perfect: 100/105        │
└─────────────────────────┘
```

#### 3.2.3 楽曲別統計の保存

```csharp
// UserData/GRCJudgeMod/songs/ フォルダ
// - song_name_difficulty.json
// - 楽曲ごとの最高精度、プレイ回数、最終プレイ日時
```

### 3.3 改善事項

- [ ] より正確な Enum マッチングアルゴリズム
- [ ] コンソールコマンド対応 (`setmode`、`stats`、`reset`)
- [ ] ゲームバージョンの自動検出

---

## 4) v1.3.0（優先度: MEDIUM）

### 4.1 予定スケジュール
- **計画**: 2026 年 3 月〜4 月
- **目標**: 高度な機能の追加

### 4.2 主要機能

#### 4.2.1 マルチ判定モード

```csharp
public enum JudgeModePreset
{
    AllPerfect,      // すべての判定 → Perfect
    GradeBased,      // 実際の判定を維持
    TimingBased,     // タイミング誤差に応じて決定
    Hybrid,          // Perfect 50%、実判定 50%
    Custom           // ユーザー定義
}
```

#### 4.2.2 判定分析ダッシュボード

```text
週間精度推移:
月 火 水 木 金 土 日
90 91 92 93 95 94 96 (%)

最近の Perfect 連続:
███████░░░ 7/10

タイミング偏り:
アーリー ████████░░ 80%
レイト   ██░░░░░░░░ 20%
```

#### 4.2.3 イベントシステム

```csharp
// プラグイン開発者がイベントを購読可能
JudgeEvents.OnJudgeProcessed += MyHandler;
JudgeEvents.OnStatsUpdated += MyHandler;
```

### 4.4 追加予定機能

- [ ] ゲームバージョン別設定の自動読み込み
- [ ] Web ベースの統計閲覧（ローカルサーバー）
- [ ] スクリーンショット自動保存
- [ ] 判定サウンドフィードバック（Optional）

---

## 5) v2.0.0（優先度: LOW、長期計画）

### 5.1 予定スケジュール
- **計画**: 2026 年下半期〜2027 年
- **目標**: アーキテクチャ再設計および汎用化

### 5.2 主な変更

#### 5.2.1 ゲーム非依存アーキテクチャ

**現在**:
```text
GRC Judge Mod
  └─ GUNVOLT RECORDS Cychronicle のみ対応
```

**目標**:
```text
GRC Judge Framework
  ├─ GUNVOLT RECORDS Cychronicle プラグイン
  ├─ (他の音楽ゲーム) プラグイン
  └─ (他の音楽ゲーム) プラグイン
```

#### 5.2.2 設定ファイルベース適応

```json
// config/gunvolt.json
{
  "game": "GUNVOLT RECORDS Cychronicle",
  "version": "1.0~1.2",
  "targetType": "IntiCreates.cNotecWorkBase",
  "targetMethod": "onJudgeMent",
  "judgeGradeField": "judgeType",
  "enumValueMap": {
    "PERFECT": 0,
    "GREAT": 1
  }
}
```

#### 5.2.3 IL2CPP サポート

```csharp
// 現在: .NET Assembly ベース
// 目標: IL2CPP ゲームもサポート
```

### 5.3 主な機能

- [ ] マルチゲーム対応
- [ ] プラグインマーケットプレイス
- [ ] オンライン統計同期（オプション）
- [ ] モバイルアプリ連携（成績閲覧）
- [ ] コミュニティベースの設定共有

---

## 6) 技術的負債（Technical Debt）

### 6.1 即時対応が必要（v1.1）

#### 6.1.1 ハードコードされた値

```csharp
// ❌ 現在 (ハードコード)
private const string TARGET_TYPE = "IntiCreates.cNotecWorkBase";
private const string TARGET_METHOD = "onJudgeMent";

// ✅ 予定 (設定化)
private static string targetType;
private static string targetMethod;

// 設定ファイルまたは設定 API から読み込み
```

#### 6.1.2 不十分なドキュメント

```csharp
// ❌ 現在
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }

// ✅ 予定 (XML ドキュメント)
/// <summary>判定操作を有効化／無効化します。</summary>
/// <param name="enable">有効化の有無</param>
/// <param name="forcedGrade">強制グレード (null=無効化)</param>
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

### 6.2 長期改善（v1.3+）

#### 6.2.1 テストカバレッジ不足
- 単体テスト: 0%
- 結合テスト: 10%
- **目標**: 70% 以上

#### 6.2.2 パフォーマンス最適化不足
- Reflection の反復呼び出し
- 不要なログ
- 高い GC 負荷

#### 6.2.3 エラー処理の改善
- 一部例外の未処理
- 失敗時のフォールバック不足

---

## 7) コミュニティフィードバック統合計画

### 7.1 フィードバック収集チャネル

```text
1. GitHub Issues
   - バグ報告
   - 機能リクエスト
   
2. Discord サーバー
   - リアルタイム議論
   - コミュニティ投票
   
3. アンケート調査
   - 四半期ごとのユーザー満足度
   - 優先順位の決定
```

### 7.2 優先順位決定プロセス

```text
1. Issue 収集 (1 ヶ月)
2. コミュニティ投票 (1 週間)
3. 開発者レビュー (1 週間)
4. ロードマップ反映 (公式告知)
5. 開発開始
```

---

## 8) リソース要求

### 8.1 開発人員

```text
現状: 1 名 (個人プロジェクト)
必要:
- 主要開発者: 1 名 (フルタイム)
- テスト担当: 1 名 (パートタイム)
- ドキュメント作成: 1 名 (パートタイム)
- UI/UX デザイナー: 0.5 名 (任意)
```

### 8.2 テスト環境

```text
必要:
- GUNVOLT RECORDS Cychronicle ゲーム
- さまざまな PC スペック (ノート PC、デスクトップ)
- さまざまな OS (Windows 10、11)
```

---

## 9) 成功指標（KPI）

### 9.1 v1.1.0 目標

| 指標 | 現在 | 目標 |
|------|------|------|
| FPS 改善 | -15% | -5% |
| ログサイズ／時間 | 1MB/時間 | 0.1MB/時間 |
| バグ報告 | - | <5 件/月 |

### 9.2 v1.2.0 目標

| 指標 | 目標 |
|------|------|
| ダウンロード数 | 500+ |
| GitHub Star | 20+ |
| アクティブユーザー | 100+ |
| コミュニティ満足度 | 4.5/5.0 |

### 9.3 v1.3.0 目標

| 指標 | 目標 |
|------|------|
| ダウンロード数 | 2,000+ |
| プラグイン数 | 5+ |
| 対応言語 | 5+ |
| 保守性スコア | 90+ |

---

## 10) マイグレーションガイド

### 10.1 v1.0 → v1.1

```text
互換性: 100% 維持
マイグレーション不要
(自動アップグレード推奨)
```

### 10.2 v1.1 → v1.2

```text
互換性: 99% (ホットキーバインディングの手動設定が必要)
マイグレーション:
- 設定ファイルのバックアップ
- MelonPreferences.cfg の再設定
```

### 10.3 v1.2 → v2.0

```text
互換性: 70% (大きな変更あり)
マイグレーション:
- プラグイン構造の変更
- 名前空間の変更
- API の一部削除／追加
```

---

## 11) 成果測定および報告

### 11.1 月次進捗レポート

```text
毎月 1 日公開:
- 完了した機能
- 進行中の業務
- 既知の問題
- 翌月の計画
```

### 11.2 バージョンリリース告知

```text
スケジュール:
v1.1.0: 2026 年 2 月 15 日 (予定)
v1.2.0: 2026 年 3 月 15 日 (予定)
v1.3.0: 2026 年 4 月 15 日 (予定)
v2.0.0: 2027 年 1 月 (予定)

各バージョンごと:
- 変更履歴 (Change Log)
- アップグレードガイド
- 新機能チュートリアル
```

---

## 12) よくある質問と回答

### Q1: オンラインモードとの競合はありますか？

**A**: 現在はローカルモードのためオンラインプレイ不可です。v2.0 で改善予定です。

### Q2: 他のゲームにも対応する予定はありますか？

**A**: v2.0 でマルチゲーム対応を計画中です。プラグインアーキテクチャへ変更予定です。

### Q3: オープンソース公開の予定はありますか？

**A**: 現在は非公開です。v1.3 以降に GitHub での公開を検討中です。

### Q4: モバイル版の計画はありますか？

**A**: 長期計画には含まれていますが優先度は低めです。

### Q5: メンテナンスはいつまで継続されますか？

**A**: 少なくとも 2027 年までは保証します。コミュニティからの貢献を歓迎します。

---

**このロードマップは状況に応じて変更される場合があります。**  
**最新情報は GitHub Issues または公式 Discord サーバーをご確認ください。**
