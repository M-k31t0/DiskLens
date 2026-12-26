# DiskLens 開発メモ

## Mac 版

macOS 15 と Xcode 16.4 のツールチェーン、Python 3.11 以降を使用します。リポジトリのルートから `bash macos/build.sh --test` を実行すると、arm64 と x86_64 のコードを含む macOS 13 以降向けのアプリを作り、`build/DiskLens-macOS-universal.dmg` を作成し、テスト後に SHA-256 を生成します。画面テストにはログイン済みのデスクトップが必要です。ビルドのみの場合は `--test` を省略できます。

- `macos/Sources` が AppKit、WebKit、スキャン、保護判定、FSEvents、Finder、ゴミ箱、アップデートを担当します。`macos/resources.py` が Windows と共通の HTML、CSS、JavaScript と更新用公開鍵をアプリに同梱します。
- `macos/Tests.swift` が一時フォルダに作ったサンプルでスキャン結果、移動前の再確認、暗号化キャッシュ、公開鍵、実際の WebKit 上のクリック操作などを確認します。GitHub Actions では Appleシリコンと Intel の両方でテストし、Appleシリコン環境で作った共通 DMG を保存します。DMG はマウント後にコード署名と両方のアーキテクチャを確認します。既定のローカルビルドと CI にはアドホック署名が付きます。実際の DMG を使い、隔離したテスト用アプリの置き換え、バージョン不一致の拒否、起動失敗時の復旧も検査します。

### Mac のインストール画面

`macos/Installer.swift` が標準解像度と Retina 用の背景を描き、`macos/dmg.py` がアイコンとウインドウの位置を指定します。ビルド用の仮想環境に `macos/dmg-requirements.txt` のパッケージをインストールするため、初回は PyPI への接続またはローカルの wheel が必要です。Finder の操作権限は使いません。

ビルド時に完成した DMG を読み取り専用でマウントし、アプリの署名、Applications リンク、背景の解像度、Finder の表示方式とアイコン位置を検査します。`build/mac-installer.png` はマウントした項目と背景を使ったプレビューです。デザインを変更した際は Finder でも開き、パスバーとステータスバーが表示されていても項目名まで収まることを確認してください。

### Mac の登録フォルダ

`SavedFolders.swift` は、ユーザが選んだフォルダの読み取り専用ブックマークをユーザ別の Application Support に保存します。`macos/Bookmarks.entitlements` は配布版、ローカル版、テスト版の署名に使用します。通常の ⌘O と追加登録の ⇧⌘O を区別し、ホームへの追加集計はアクセスの復元に成功した場所だけで行います。追加分の一覧は通常の差分キャッシュに保存しません。スキャン後はアクセスを終了します。

配布前に、テスト用のフォルダを2つ登録し、ファイル数やサイズを変更してから同じアプリ識別子の新版に差し替えます。初回の再起動で再選択せずに変更が集計されること、登録した場所を移動しても別のフォルダを集計しないこと、登録解除してもファイルが残ることを確認してください。OS や署名条件によっては再選択が必要です。

### Mac の自動更新と配布署名

`Updates.swift` が公開鍵で配布署名を確認し、ダウンロードしたデータの SHA-256 を照合します。`UpdateInstall.swift` が DMG を読み取り専用でマウントし、同じボリュームの一時領域に新版をコピーして、識別子、バージョン、コード署名を検査します。コピーに対して `/usr/sbin/spctl --assess --type execute` を実行し、成功した場合だけアプリを丸ごと交換します。拒否時や判定できない場合は旧版を残し、新版の起動は要求しません。交換後は新しい AppKit プロセスの起動完了を確認してから旧版を終了します。起動に失敗した場合は旧版に戻します。

アドホック署名の配布物は、DiskLens の更新用署名が有効でも macOS が起動を拒否することがあります。[Apple の公証手順](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution) に従い、配布用 Mac に Developer ID Application 証明書と `notarytool` のキーチェーンプロファイルを用意します。次のコマンドでは、アプリと DMG の署名、Apple への公証申請、チケットの添付と検証を済ませてから配布用のチェックサムを作成します。

```sh
DISKLENS_DEVELOPER_ID="Developer ID Application: NAME (TEAMID)" \
DISKLENS_NOTARY_PROFILE="DiskLens" bash macos/build.sh --test
```

Developer ID を指定したビルドでは、公証した最終 DMG 内のアプリにも同じ起動判定を行い、失敗したらビルドを中止します。このビルドの DMG と `.sha256` を Windows の署名環境に渡し、そのフォルダに対して `macos/sign.ps1` を実行します。下記の Actions 成果物のダウンロードは省略します。通常の Actions 成果物はアドホック署名で、これに更新用の `.sig` を添付しても Apple の公証は付きません。配布前には別の Mac で旧版から実際に更新し、再起動後のバージョンと DMG の取り外しを確認してください。

正式版は Windows と同じタグで配布します。`macos/Info.plist` の表示バージョンをタグの数値と一致させ、ビルド番号も更新します。リリースコミットの両ジョブが成功したら、Windows の署名環境で次のように処理します。`$run` には確認済みの Actions 実行 ID を設定します。

```powershell
gh run download $run -n DiskLens-macOS -D "build/mac-$run"
./macos/sign.ps1 -Directory "build/mac-$run"
```

スクリプトはチェックサムと DMG の末尾を確認し、Windows と同じ更新鍵で `DiskLens-macOS-universal.dmg`、タグ、SHA-256 を改行区切りで署名します。DMG、同名の `.sha256` と `.sig` を Windows 用ファイルと一緒に GitHub Releases のドラフトに添付し、各ファイルのハッシュを確認して公開します。更新先は両 OS とも最新の正式リリースです。

## Windows 版

ソースからのビルドには Windows x64、.NET Framework 4.8、PowerShell、Microsoft Edge WebView2 Runtime が必要です。PowerShell 7 で動作を確認しています。

- .\build.ps1 で app フォルダーに実行ファイルと依存ファイルを出力します。初回は NuGet の Microsoft.Web.WebView2 1.0.4402.50 をハッシュ検証して展開します。HTML、CSS、JavaScript は EXE 内のリソースです。
- .\build.ps1 -Tests で結合テスト用の build\Checks.exe をビルドします。対話可能な Windows デスクトップ上で実行し、build\results.log で結果を確認できます。作成した一時データで集計を試し、ごみ箱の確認画面をキャンセルします。テスト用キャプチャにはローカルパスや空き容量が含まれるため配布しないでください。
- src\Index.cs はファイルの列挙と変更確認、Captions.cs は用途の推定と保護のルール、Presentation.cs は画面用の集約と整理リストを担当します。Windows と macOS で共通のフォルダー説明は `src/caption-catalog.js` に判定語・文言、`src/folder-captions.js` に判定処理があります。全登録語と誤判定の例を `node tests/folder-captions.test.js` で検証できます。Program.cs は表示と通信、Shell.cs は Windows の操作と確認画面です。
- 実行時に Web サーバーは不要です。WebView2 からはスキャンごとに発行するトークンと項目番号を送り、処理対象はネイティブ側のスナップショットから取得します。任意のパスで移動や削除を要求できる窓口はありません。
- src\ChangeLog.cs が直前のスキャン範囲の変更通知を処理し、src\ScanEstimate.cs が処理速度と未集計のフォルダーから残り時間を推定します。スキャンは最大4並列で、リムーバブルドライブは直列です。
- src\Journal.cs は NTFS のファイル ID 付きディレクトリ列挙と変更履歴の確認を担当します。履歴の起点は各スキャンの開始前です。ジャーナル ID や範囲が不一致の場合、読み取り不能の場合、変更量が上限を超える場合は全件を取得します。
- src\ScanStore.cs は正常終了したスキャンの一覧をページ単位で保存します。Windows の DPAPI でヘッダーと毎回新しく生成する鍵を保護し、各ページは src\CacheCipher.cs から Windows CNG の AES-GCM を使って暗号化します。ページを検証してからファイル ID と位置を索引化し、各スキャン処理が必要な一覧を展開します。セッション中の監視通知だけを使った更新では、ディスク上の起点を維持します。旧形式の読み込みにも対応しています。
- .\build.ps1 -Tests は再起動テストの build\Restart.exe も生成します。PowerShell で $tag = [Guid]::NewGuid().ToString('N') を実行し、.\build\Restart.exe $tag first と .\build\Restart.exe $tag again を順に実行します。テスト専用の一時フォルダー内でファイルを変更し、起動時の集計と強制全件スキャンを比較します。結果は build\restart.log に記録します。
- ZIP の再作成には .\package.ps1 を使います。起動中のアプリに触れずに配布物を作る場合は .\package.ps1 -Stage で build\stage に出力します。
- tests\Speed.cs は、旧版 0.1.0 の EXE を比較用に用意した場合のベンチマークです。実行時に旧版のパスを第1引数として渡します。新旧の集計エンジンを同じ一時データで比較し、追加の更新検知テストを行います。

## Windows インストーラ

PowerShell 7 で `./installer.ps1` を実行すると、`build/stage` で本体をビルドし、リポジトリ直下に `DiskLens-Setup-x64.msi` と `.msi.sha256` を出力します。初回は WiX Toolset 3.14.1 のバイナリを GitHub の公式リリースから取得し、SHA-256 を確認して `build` 内に展開します。

既存の ZIP 版と同一のバイナリを使う場合は、そのリリースの `app` と `build/DiskLens.ico` を用意し、`./installer.ps1 -FromApp` を実行します。配布する MSI のバージョンは EXE のファイルバージョンから取得します。

セットアップの定義は `installer/DiskLens.wxs` です。現在のユーザーだけを対象とし、スタートメニューにショートカットを作成します。無人インストール時にデスクトップにも追加する場合は `DESKTOPSHORTCUT=1` を指定します。更新時も UpgradeCode と各コンポーネントの GUID を維持してください。スキャンキャッシュと WebView2 のユーザーデータは MSI の削除対象に含めていません。

## アプリ内更新用の配布

1. `src/Program.cs` と `src/app.manifest` のバージョンをそろえます。MSI 用の先頭3要素を上げ、タグは `vX.Y.Z` の形式にします。ドラフトやプレリリースはアプリ内更新の対象外です。
2. `./package.ps1 -Stage` で ZIP 版を作り、`./installer.ps1 -FromStage -SignUpdate` で同じバイナリから MSI、SHA-256 と更新用の署名を作ります。MSI を再ビルドした場合は署名も作り直してください。
3. `DiskLens-Setup-x64.msi`、`DiskLens-Setup-x64.msi.sig`、`DiskLens-Setup-x64.msi.sha256`、ZIP とそのチェックサムを GitHub Releases の同じドラフトに添付し、内容を確認してから正式版として公開します。

更新用の秘密鍵はリリース担当者の Windows ユーザーの CNG 鍵ストアにある `DiskLens.GitHubRelease.v1` です。秘密鍵はエクスポート不可で、リポジトリには公開鍵だけが含まれます。鍵のない環境でも `-SignUpdate` を付けずにインストーラをビルドできます。鍵を移行する際は、旧鍵が使えるうちに次の公開鍵を含む移行版を旧鍵で署名してください。旧鍵を失った場合は新しい信頼鍵の配布に手動インストールが必要です。

検証対象は `DiskLens-Setup-x64.msi`、タグ、MSI の SHA-256（小文字の16進数）をこの順に LF で区切り、末尾にも LF を付けた ASCII 文字列です。RSA-3072 と SHA-256、PKCS#1 v1.5 による署名を 384 バイトのファイルとして添付します。これはアプリ独自の更新検証に使います。Windows の Authenticode 署名は付与していません。

`src/GitHubUpdates.cs` は GitHub の公開 API とダウンロード、`src/UpdatePackage.cs` は署名検証、`src/UpdateWindow.cs` は確認と更新の状態管理、`src/UpdateInstall.cs` はアプリ終了後の再検証、MSI 実行と再起動を担当します。`tests/Updates.cs` では通信先をテスト用に差し替え、エラーや不正な配布物を確認します。
