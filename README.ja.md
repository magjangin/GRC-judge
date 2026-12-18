[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

# GRC judge

`GUNVOLT RECORDS Cychronicle` 用の **MelonLoader MOD** です。  
ゲームの判定処理メソッドを **Harmony** でフックして判定結果を収集 (統計) し、現在の実装では**すべての判定を Perfect に強制する**機能が既定で有効になります。

## 主な機能

- **判定のフック**: `Assembly-CSharp` の `IntiCreates.cNotecWorkBase.onJudgeMent` をフック
- **判定の強制 (置き換え)**: `OnJudgeParam` 内部の `judgeType` (または類似のフィールド/プロパティ) を見つけて**強制的に Perfect** に変更
  - `num` 判定 (数値関連の判定と推定) は操作の対象から除外
- **判定統計の累積**: `Perfect/Great/Good/Miss` のカウントを累積 (精度 = Perfect+Great の割合)
- **オートプレイの切り替え (リフレクション)**: `IntiCreates.cFairyModeNotesManager.setIsAutoPlay(bool)` の呼び出しと `mIsCurrentAutoPlay` フィールドの参照機能を提供
  - 注意: 現在のコードには「切り替えを呼び出す UI/ホットキー」はなく、API だけが存在します。

## 必要環境

- Windows
- Visual Studio 2019/2022 (MSBuild を含む)
- 対象ゲーム: `GUNVOLT RECORDS Cychronicle`
- MelonLoader のインストール (ゲームフォルダに `MelonLoader` フォルダが存在すること)

## インストール (ユーザー向け)

1. ゲームに MelonLoader をインストールします。
2. ビルドした MOD の DLL (`GRC judge.dll`) をゲームフォルダの `Mods` ディレクトリに入れます。
   - 例) `...\GUNVOLT RECORDS Cychronicle\Mods\GRC judge.dll`
3. ゲームを起動し、MelonLoader のコンソール/ログで MOD が読み込まれたことを確認します。

## ビルド (開発者向け)

このプロジェクトはゲームのインストールパスにある DLL を参照します。そのため、**ご自身の PC のゲームのインストールパスに合わせて、先にパスを修正する**必要があります。

- **`GRC judge/GRC judge.csproj`**
  - `HintPath` は既定で `H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\...` を指しています。
  - ご自身の環境のゲームのインストールパスに修正してください。
- **`build.bat`**
  - `GAME_PATH` 変数をご自身の環境に合わせて修正してください。

ビルド/配置:

- `build.bat` を実行
  - Debug ビルドの後、生成された DLL を `GAME_PATH\Mods\` にコピーします。

## 設定

- MelonPreferences カテゴリ: `GRCJudge`
- エントリ: `debugmod` (bool)
  - `true`: デバッグログ (一部の判定ログ) を出力
  - `false`: デバッグログを最小限に抑える

設定ファイルの場所は MelonLoader のバージョンによって異なる場合がありますが、通常は `UserData` の下に保存されます (例: `UserData/MelonPreferences.cfg`)。

## 動作の概要

- MOD の初期化 (`OnInitializeMelon`) 時:
  - `Assembly-CSharp` の読み込みを待ってから `onJudgeMent` をフックします。
  - **判定の操作を自動的に有効化**し、既定ですべての判定を `Perfect` に強制します。
- 特定のプレイ関連シーンの読み込み時 (`OnSceneWasInitialized`):
  - `cFairyModeNotesManager` のインスタンスを探し、オートプレイ/判定操作に関する処理を再試行します。

## 注意事項 / 免責事項

- この MOD はゲームの判定を操作できるため、**チート (不正行為) の性格**を持ちます。オンライン/ランキング/共有環境で使用すると、不利益が生じる可能性があります。
- ゲームのアップデートによって型/フィールド/メソッドの名前が変わると、フックに失敗する可能性があります。
- 本リポジトリは、教育/研究目的のリバースエンジニアリングの参考資料としてのみ使用してください。

## ドキュメント

- 分析ドキュメント: [`GRC 판정 조작모드-ja/ANALYSIS.md`](GRC%20판정%20조작모드-ja/ANALYSIS.md)
