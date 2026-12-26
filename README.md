# DiskLens

Windows と macOS のディスク使用量を円グラフで表示します。大きなフォルダーをたどり、ファイルの用途と削除の目安を確認しながら整理できます。

**[macOS 13 以降・Appleシリコンと Intel 共通（DMG）](https://github.com/M-k31t0/DiskLens/releases/latest/download/DiskLens-macOS-universal.dmg)**　·　**[Windows x64（MSI）](https://github.com/M-k31t0/DiskLens/releases/latest/download/DiskLens-Setup-x64.msi)**　·　[Windows ポータブル版（ZIP）](https://github.com/M-k31t0/DiskLens/releases/latest/download/DiskLens-Windows-x64.zip)　·　[リリース一覧](https://github.com/M-k31t0/DiskLens/releases)

![サンプルデータを使った DiskLens の画面。映像や写真など、フォルダーごとの使用量を円グラフで比較できます。](docs/preview.png)

## インストールと起動

### macOS

DMG を開き、**DiskLens** を **Applications** にドラッグします。「アプリケーション」から起動すると、初回はホームフォルダを自動でスキャンします。⌘O で別のフォルダを選択できます。

Apple Developer ID による署名と公証は行っていません。初回に開けない場合は、[Apple の案内](https://support.apple.com/ja-jp/102445)を確認してください。[Mac 版の使い方と画面](macos/README.md)もご覧ください。

### Windows

1. `DiskLens-Setup-x64.msi` を開きます。
2. デスクトップにもアイコンを置く場合はチェックを入れ、「インストール」を押します。
3. スタートメニューかデスクトップから **DiskLens** を起動します。初回は Windows のあるドライブを自動でスキャンします。Esc で中止できます。

アプリと必要な DLL はユーザー専用のフォルダーにインストールされます。アンインストールは Windows の「設定」→「アプリ」から行えます。インストールせずに使う場合はポータブル版の ZIP をすべて展開して、`DiskLens.exe` を開いてください。

Windows 10 / 11 x64、.NET Framework 4.8 以降、Microsoft Edge WebView2 Runtime が必要です。インストーラと実行ファイルには Windows のコード署名がありません。ダウンロードしたファイルの SHA-256 はリリースページで確認できます。

## アップデート

v0.6.0 から、起動時と起動中の6時間ごとに GitHub Releases で最新版を確認します。右上の下向き矢印に青い点が付いたら、アイコンを押します。確認だけでインストールが始まることはありません。

- **Mac** では「更新して再起動」を選びます。検証後にアプリが自動で置き換わります。「ダウンロード」と表示される旧版からは初回のみ手動で置き換えてください。macOS が起動を制限した場合は [Mac 版ガイド](macos/README.md#差分スキャンと更新) をご覧ください。
- **Windows** では「更新して再起動」を選びます。

Windows 版 v0.5.0 以前をお使いの場合は、初回のみ上の MSI で更新してください。ポータブル版からはインストール版に切り替えられます。引き続き ZIP で使う場合はリリースページから新しい ZIP を取得してください。

## できること

- 円グラフからフォルダーを開き、容量の大きな項目を探せます。内訳では検索や並べ替えもできます。
- 前回の結果と変更履歴が利用できる場合、未変更のフォルダーの集計を再利用します。Windows は NTFS、Mac は FSEvents を使います。
- 緑のチェックは削除候補、グレーの目は要確認、赤い錠前は削除不可です。削除候補でも必要なファイルは残してください。
- ほうきのアイコンを押すと、更新から30日以上経った候補を容量順に表示します。「一時」「ログ・診断」「ダウンロード」で絞り込めます。グレーの目が付く候補は1件ずつ確認して追加します。
- 整理リストに追加した項目は、確認後に OS のごみ箱へ移せます。スキャンだけでファイルが削除されることはありません。

![左はライトモード、右はダークモードの内訳です。目は要確認、錠前は削除不可、チェックは削除候補を示します。](docs/status-icons.png)

フォルダー名や代表的なファイル名、拡張子、配下の容量の内訳から「RAW写真と現像設定」「映像と音声の素材」などの用途を推定します。ファイルの中身は読み取らず、スキャン情報を外部に送信しません。次回のスキャン用の情報はユーザーごとに暗号化し、PC 内に保存します。

詳しい操作は [Mac 版ガイド](macos/README.md) と [Windows 版ガイド](USAGE.md)、ビルドとテストの手順は[開発メモ](DEVELOPMENT.md)をご覧ください。
