# DiskLens 開発メモ

ソースからのビルドには Windows x64、.NET Framework 4.8、PowerShell、Microsoft Edge WebView2 Runtime が必要です。PowerShell 7 で動作を確認しています。

- .\build.ps1 で app フォルダーに実行ファイルと依存ファイルを出力します。初回は NuGet の Microsoft.Web.WebView2 1.0.4402.50 をハッシュ検証して展開します。HTML、CSS、JavaScript は EXE 内のリソースです。
- .\build.ps1 -Tests で結合テスト用の build\Checks.exe をビルドします。対話可能な Windows デスクトップ上で実行し、build\results.log で結果を確認できます。作成した一時データで集計を試し、ごみ箱の確認画面をキャンセルします。テスト用キャプチャにはローカルパスや空き容量が含まれるため配布しないでください。
- src\Index.cs はファイルの列挙と変更確認、Captions.cs は用途の推定と保護のルール、Presentation.cs は画面用の集約と整理リストを担当します。Program.cs は表示と通信、Shell.cs は Windows の操作と確認画面です。
- 実行時に Web サーバーは不要です。WebView2 からはスキャンごとに発行するトークンと項目番号を送り、処理対象はネイティブ側のスナップショットから取得します。任意のパスで移動や削除を要求できる窓口はありません。
- src\ChangeLog.cs が直前のスキャン範囲の変更通知を処理し、src\ScanEstimate.cs が処理速度と未集計のフォルダーから残り時間を推定します。スキャンは最大4並列で、リムーバブルドライブは直列です。
- src\Journal.cs は NTFS のファイル ID 付きディレクトリ列挙と変更履歴の確認を担当します。履歴の起点は各スキャンの開始前です。ジャーナル ID や範囲が不一致の場合、読み取り不能の場合、変更量が上限を超える場合は全件を取得します。
- src\ScanStore.cs は正常終了したスキャンのメタデータをユーザー単位の DPAPI でブロックごとに保護し、最後にファイルを置き換えます。セッション中の監視通知だけを使った更新では、次回起動時に変更をまとめて再検証できるよう、ディスク上の起点を維持します。
- .\build.ps1 -Tests は再起動テストの build\Restart.exe も生成します。PowerShell で $tag = [Guid]::NewGuid().ToString('N') を実行し、.\build\Restart.exe $tag first と .\build\Restart.exe $tag again を順に実行します。テスト専用の一時フォルダー内でファイルを変更し、起動時の集計と強制全件スキャンを比較します。結果は build\restart.log に記録します。
- ZIP の再作成には .\package.ps1 を使います。起動中のアプリに触れずに配布物を作る場合は .\package.ps1 -Stage で build\stage に出力します。
- tests\Speed.cs は、旧版 0.1.0 の EXE を比較用に用意した場合のベンチマークです。実行時に旧版のパスを第1引数として渡します。新旧の集計エンジンを同じ一時データで比較し、追加の更新検知テストを行います。

## Windows インストーラ

PowerShell 7 で `./installer.ps1` を実行すると、`build/stage` で本体をビルドし、リポジトリ直下に `DiskLens-Setup-x64.msi` と `.msi.sha256` を出力します。初回は WiX Toolset 3.14.1 のバイナリを GitHub の公式リリースから取得し、SHA-256 を確認して `build` 内に展開します。

既存の ZIP 版と同一のバイナリを使う場合は、そのリリースの `app` と `build/DiskLens.ico` を用意し、`./installer.ps1 -FromApp` を実行します。配布する MSI のバージョンは EXE のファイルバージョンから取得します。

セットアップの定義は `installer/DiskLens.wxs` です。現在のユーザーだけを対象とし、スタートメニューにショートカットを作成します。無人インストール時にデスクトップにも追加する場合は `DESKTOPSHORTCUT=1` を指定します。更新時も UpgradeCode と各コンポーネントの GUID を維持してください。スキャンキャッシュと WebView2 のユーザーデータは MSI の削除対象に含めていません。
