// The same offline rules run in WebView2 and WKWebView. Only the description
// changes here. The native scan owns every permission and trash decision.
const folderCaption=(()=>{
  'use strict';
  const names=new Map();
  function named(areas,keys,tip,note){
    for(const area of areas.split(' '))for(const key of keys.split('|'))names.set(area+'/'+key,{tip,note});
  }
  // Match whole path components, not incidental substrings ("logs" vs "blogs").
  const system='windows systemdata';
  named(system,'system32','Windows の中核機能','システムの動作に必要なプログラムやライブラリです。');
  named(system,'syswow64','32ビットアプリの互換機能');
  named(system,'winsxs','Windows の更新・修復部品');
  named(system,'softwaredistribution','Windows Update の配信データ');
  named(system,'installer','アプリの修復・更新用データ');
  named(system,'driverstore|drivers','機器を動かすドライバー');
  named(system,'prefetch','アプリの起動を速める記録');
  named(system,'windows.old','更新前の Windows 環境');
  named(system,'$recycle.bin','ごみ箱に移した項目','必要なファイルを元に戻せるか、ごみ箱で確認してください。');
  named(system,'system volume information','ドライブの管理・復元情報');
  named(system,'fonts','システムの書体');
  named(system,'servicing','Windows の保守・更新情報');
  named(system,'minidump','障害発生時の診断記録');
  named(system,'programdata','ユーザー間で共有するアプリ情報');
  named('appdata','roaming','ユーザーごとのアプリ設定');
  named('appdata','local','このPC専用のアプリデータ');
  named('appdata','locallow','制限付きアプリの保存先');
  named('appdata','packages','ストアアプリの個別データ');
  named('appdata','localstate','アプリのローカル保存領域');
  named('appdata','crashdumps','アプリが停止した時の記録');
  const settings='appdata library systemdata';
  named(settings,'chrome|com.google.chrome','Chrome の利用者データ');
  named(settings,'edge|com.microsoft.edgemac','Edge の利用者データ');
  named(settings,'firefox|org.mozilla.firefox','Firefox の利用者データ');
  named(settings,'safari|com.apple.safari','Safari の閲覧・設定データ');
  named(settings,'microsoft','Microsoft 製アプリの共有データ');
  named(settings,'google','Google 製アプリの設定・保存先');
  named(settings,'adobe','Adobe 製品の設定・制作環境');
  named(settings,'office|microsoft office','Office の設定・作業データ');
  named(settings,'discord','Discord の設定とローカルデータ');
  named(settings,'slack','Slack の設定とローカルデータ');
  named(settings,'teams|microsoft teams','Teams の設定とローカルデータ');
  named(settings,'code|com.microsoft.vscode','VS Code の設定・作業履歴');
  named(settings,'docker|com.docker.docker','Docker の設定・実行環境');
  named(settings,'nvidia|nvidia corporation','NVIDIA の設定・ドライバー関連');
  named(settings,'blender foundation','Blender の設定・追加機能');
  named(settings,'logs','アプリの動作・診断記録');
  named('programs','common files','複数のアプリで使う共通部品');
  named('programs','windowsapps','ストアアプリの本体');
  named('programs','xboxgames','Xbox アプリで導入したゲーム');
  named('programs','microsoft office','Office アプリの本体');
  named('programs','dotnet','.NET の実行・開発環境');
  named('programs','microsoft visual studio','Visual Studio の開発環境');
  named('programs','steam','Steam 本体とゲームデータ');
  named('programs library','epic games','Epic Games のアプリ・ゲーム');
  named('appdata browser library','user data|profiles','ブラウザなどの利用者別データ');
  named('appdata browser library cache','gpucache','描画を速めるキャッシュ');
  named('appdata browser library cache','code cache','スクリプトの実行用キャッシュ');
  named('appdata browser library cache','service worker','サイトのオフライン用データ');
  named('appdata browser library cache','cachestorage','サイトが保存した応答データ');
  named('appdata browser library cache','indexeddb|local storage','サイトやアプリのローカル記録');
  named('appdata browser library cache','extensions','機能を追加する拡張モジュール');
  named('appdata browser library cache','cache|caches','再表示を速める一時データ');
  named('library','application support','Mac アプリの作業データ');
  named('library','preferences','アプリごとの環境設定');
  named('library','containers','アプリ別の専用保存領域');
  named('library','group containers','関連アプリの共有データ');
  named('library','keychains','パスワードや証明書の保管庫');
  named('library','mail','メール本文や添付ファイル');
  named('library','messages','メッセージの履歴と添付資料');
  named('library','mobilesync','iPhone などの同期・バックアップ');
  named('library','deriveddata','Xcode のビルド・索引データ');
  named('library','coresimulator','Apple端末のシミュレータ環境');
  named('library','saved application state','前回のウィンドウの復元情報');
  named('library','launchagents','ログイン時などの起動設定');
  named('source hidden protected ordinary','node_modules','JavaScript の依存ライブラリ');
  named('source hidden protected ordinary','.git','Git の変更履歴・ブランチ','ここにはリモートに送っていない履歴も含まれます。');
  named('source hidden protected ordinary','.venv|venv','Python の仮想環境');
  named('source hidden protected ordinary','__pycache__','Python の実行用キャッシュ');
  named('source hidden protected','.gradle','Gradle の設定とビルド資材');
  named('source hidden protected','.nuget','.NET のパッケージ保管場所');
  named('source hidden protected','.ssh','SSH の鍵と接続設定');
  named('source hidden protected','.aws','AWS の接続先と認証設定');
  named('source hidden protected','.config','各種ツールの個人設定');
  named('source hidden protected','.vscode','エディタの設定と拡張機能');
  named('source hidden protected','.codex','Codex の設定と作業履歴');
  named('source hidden protected','.docker','Docker の接続設定');
  named('library programs appdata','steamapps','Steam のゲームライブラリ');
  named('library programs appdata cache','shadercache|dxcache|glcache','ゲームやアプリの描画キャッシュ');
  named('library programs appdata','workshop','コミュニティ制作の追加コンテンツ');
  named('library programs appdata','userdata','アカウント別の保存データ');
  named('cloud','onedrive','OneDrive の同期データ');
  named('cloud','dropbox','Dropbox の同期データ');
  named('cloud','google drive','Google ドライブの同期データ');
  named('cloud','mobile documents|icloud drive','iCloud Drive の同期データ');
  named('cloud','cloudstorage','クラウドサービスの同期領域');
  named('backup archive','filehistory','ファイルの過去のバージョン');
  named('backup archive','windowsimagebackup','PC 環境の復元用イメージ');

  named('hidden source protected ordinary','.svn','Subversion の作業コピー情報');
  named('hidden source protected ordinary','.hg','Mercurial の変更履歴');
  named('hidden source protected ordinary','.idea','JetBrains 製エディタのプロジェクト設定');
  named('hidden source protected ordinary','.vs','Visual Studio の個別設定・索引');
  named('hidden source protected ordinary','.obsidian','Obsidian の保管庫設定');
  named('hidden source protected ordinary','.github','GitHub 上の共同開発用設定');
  named('hidden source protected ordinary','.kube','Kubernetes の接続先・認証設定');
  named('hidden source protected ordinary','.gnupg','GnuPG の鍵と設定');
  named('hidden source protected ordinary','.azure','Azure の接続先・ツール設定');
  named('hidden source protected ordinary','.terraform','Terraform の取得済みモジュール・設定');
  named('hidden source protected ordinary','.npm','npm のパッケージと動作記録');
  named('hidden source protected ordinary','.cargo','Rust の開発ツール・パッケージ');
  named('hidden source protected ordinary','.conda','Conda の環境・パッケージ管理情報');
  named('hidden source protected ordinary','.jupyter','Jupyter の設定と拡張機能');
  named('hidden source protected ordinary','.ipynb_checkpoints','ノートブックの自動保存データ');
  named('hidden source protected ordinary','.pytest_cache','Python テストの実行キャッシュ');
  named('hidden source protected ordinary','.minecraft','Minecraft のゲーム環境');
  named('hidden source protected ordinary','.ollama','Ollama の設定とモデル保存領域');
  named('hidden source protected ordinary','.wine','Windows アプリ用の Wine 環境');
  named('hidden source protected ordinary','site-packages','Python の追加ライブラリ');
  named('hidden source protected ordinary','bower_components','Bower の取得済みライブラリ');
  named(settings,'bravesoftware|brave-browser|com.brave.browser','Brave の閲覧・利用者データ');
  named(settings,'opera software|com.operasoftware.opera','Opera の設定・閲覧データ');
  named(settings,'vivaldi|com.vivaldi.vivaldi','Vivaldi の設定・閲覧データ');
  named(settings,'thunderbird|org.mozilla.thunderbird','Thunderbird のメール・設定');
  named(settings,'jetbrains','JetBrains 製品の設定・作業環境');
  named(settings,'obs-studio|com.obsproject.obs-studio','OBS の録画・配信環境');
  named(settings,'zoom.us|us.zoom.xos','Zoom の設定・会議データ');
  named(settings,'spotify|com.spotify.client','Spotify の再生・設定データ');
  named(settings,'telegram desktop|org.telegram.desktop','Telegram の利用データ');
  named(settings,'whatsapp|net.whatsapp.whatsapp','WhatsApp の利用データ');
  named(settings,'notion|notion.id','Notion の設定・作業データ');
  named(settings,'figma|com.figma.desktop','Figma のデザイン作業環境');
  named(settings,'unity|unityhub','Unity の開発環境・設定');
  named(settings,'unrealengine|unreal engine','Unreal Engine の開発環境');
  named('appdata browser library cache','session storage','サイトのセッション別データ');
  named('appdata browser library cache','webstorage|web storage','Webサイトの保存領域');
  named('appdata browser library cache','webcache|http cache','Webコンテンツのキャッシュ');
  named('appdata browser library cache','crashpad|crash reports','アプリのクラッシュ記録');
  named('appdata browser library cache','grshadercache|dawncache','描画プログラムのキャッシュ');
  named('cache','homebrew','Homebrew の取得済みパッケージ');
  named('library','launchdaemons','バックグラウンドサービスの起動設定');
  named('library','preferencepanes','システム設定の追加パネル');
  named('library','screen savers','スクリーンセーバーの追加素材');
  named('library','cookies','サイトのログイン状態・設定情報');
  named('archive backup apps','backups.backupdb','Time Machine のバックアップ履歴');
  named('ordinary protected documents','virtualbox vms','VirtualBox の仮想マシン');
  named('ordinary protected documents','vmware vms','VMware の仮想マシン');

  const catalog=folderCaptionCatalog;
  const normalized=value=>value.normalize('NFKC').toLowerCase();
  const words=value=>value.normalize('NFKC').replace(/([a-z])([A-Z])/g,'$1 $2').toLowerCase()
    .replace(/[\s_.-]+/g,' ').trim();
  // Compile once. Latin keywords need word boundaries (e.g. "cat" in "education"),
  // while Japanese keywords also appear inside compounds such as 夏休み旅行写真.
  function topicIndex(rows){
    const titles=new Map();
    for(const [aliases,title] of rows)for(const alias of aliases.split('|'))titles.set(words(alias),title);
    const keys=[...titles.keys()].sort((a,b)=>b.length-a.length);
    const alternatives=keys=>keys.map(key=>key.replace(/[.*+?^$(){}|[\]\\]/g,'\\$&')).join('|');
    const latin=key=>/^[a-zà-öø-ÿ]/.test(key);
    const re=new RegExp('(?:^|[^a-zà-öø-ÿ])('+alternatives(keys.filter(latin))+')(?![a-zà-öø-ÿ])|('+
      alternatives(keys.filter(key=>!latin(key)))+')');
    return text=>{
      const match=re.exec(text);
      return match?titles.get(match[1]||match[2]):null;
    };
  }
  const topics={};
  const typedFormats=Object.entries({
    archive:'zip rar 7z tar gz tgz bz2 xz zst lzh',
    code:'js jsx tsx mjs css html py rb php sh swift cs rs go ps1 cpp yaml yml toml',
    data:'db sqlite sqlite3 db3 mdb accdb sql',
    font:'ttf otf woff woff2',
    log:'log etl evtx',
    setup:'pkg msi msix msu appx appxbundle msixbundle'
  });
  for(const type of ['document','photo','video','sound','design','model',...typedFormats.map(([type])=>type)])
    topics[type]=topicIndex(catalog[type]);
  const eventTopic=topicIndex(catalog.events.map(([aliases,...titles])=>[aliases,titles]));
  const pathTips=new Map();
  let pathDepth=0;
  for(const [aliases,title] of catalog.paths)for(const suffix of aliases.split('|')){
    pathTips.set(suffix,title);
    pathDepth=Math.max(pathDepth,suffix.split('/').length);
  }
  const projectExtensions=catalog.projectExtensions.map(([keys,title])=>[keys.split(' '),title]);
  const projectFiles=catalog.projects.map(([keys,title])=>[keys.split('|'),title]);
  const formatIndex=new Map();
  for(const [keys,title] of catalog.formats)for(const key of keys.split(' '))formatIndex.set(key,title);

  const labels={
    photo:'写真・画像',video:'動画',sound:'音声',design:'制作データ',document:'文書',
    archive:'圧縮ファイル',setup:'インストーラー',program:'アプリ部品',code:'コード',
    model:'AIモデル',image:'ディスクイメージ',font:'フォント',log:'ログ',data:'データベース',temp:'一時ファイル'
  };
  const purposes={
    photo:'写真や画像のコレクション',video:'動画の保存場所',sound:'音楽や録音ファイル',design:'編集用の制作データ',
    document:'文書や資料の保管場所',archive:'圧縮してまとめたデータ',setup:'ソフトの導入・更新用ファイル',
    program:'アプリの実行ファイルと部品',code:'プログラムや設定ファイル',model:'AI の学習済みモデル',
    image:'ディスクの複製・仮想環境',font:'デザイン用の書体',log:'動作や障害の記録',data:'アプリが参照するデータ',
    temp:'処理途中の作業ファイル'
  };
  const mixtures=new Map([
    ['photo video','写真と動画のコレクション'],['sound video','映像と音声の素材'],['design video','映像素材と編集データ'],
    ['design photo','画像素材と編集データ'],['design sound','音声素材と制作データ'],['document photo','文書と画像資料'],
    ['document video','動画と関連資料'],['code document','コードとドキュメント'],['code program','プログラムと実行用の部品'],
    ['archive setup','配布用の書庫とインストーラー'],['archive document','文書と圧縮データ'],
    ['data log','保存データと動作記録'],['code model','AIモデルと実行用コード']
  ]);
  const extOf=name=>{
    const pos=name.lastIndexOf('.');
    return pos>0?name.slice(pos+1):'';
  };
  function category(value){
    const v=value.toLowerCase();
    return v==='application'?'program':v==='disk'?'image':v;
  }
  function describe(n){
    if(!n.dir||!n.facts||n.more)return null;
    const {sample,share,mix}=n.facts,primary=category(n.facts.primary),secondary=category(n.facts.secondary);
    const area=n.facts.area.toLowerCase();
    const path=normalized(n.path.replaceAll('\\','/')).replace(/\/+$/,'');
    // Additional scan roots can have a relative path as their display name.
    const leaf=n.name.slice(n.name.lastIndexOf('/')+1);
    const name=normalized(leaf);
    const exact=names.get(area+'/'+name);
    const tip=(text,note)=>{
      // Preserve the native protection explanation and incomplete-scan warnings.
      let detail=n.detail;
      if(note)detail=n.kind==='protect'||n.partial?note+' '+detail:note;
      if(n.kind!=='protect'&&!n.partial&&labels[primary]&&share>=50&&!detail.includes('%')){
        detail=labels[primary]+'が容量の'+share+'%を占めます。'+detail;
      }
      return {tip:n.readOnly?text+'（読み取り専用）':text,detail};
    };
    const components=path.split('/');
    for(let depth=Math.min(pathDepth,components.length);depth>=2;depth--){
      const title=pathTips.get(components.slice(-depth).join('/'));
      if(title)return tip(title);
    }
    if(exact)return tip(exact.tip,exact.note);
    if(name.endsWith('.pvm'))return tip('Parallels の仮想マシン');
    if(name.endsWith('.vmwarevm'))return tip('VMware Fusion の仮想マシン');
    if(name.endsWith('.utm'))return tip('UTM の仮想マシン');
    if(name.endsWith('.xcarchive'))return tip('Xcode のアプリ配布用アーカイブ');
    if(area==='apps'){
      if(name.endsWith('.photoslibrary'))return tip('写真アプリのライブラリ','写真の原本やアルバム、編集履歴をまとめて管理しています。');
      if(name.endsWith('.musiclibrary'))return tip('音楽のライブラリと再生リスト');
      if(name.endsWith('.app'))return tip('Mac アプリの本体');
      if(name.endsWith('.framework'))return tip('アプリに組み込まれた共通機能');
      if(name.endsWith('.fcpbundle'))return tip('Final Cut Pro の編集ライブラリ');
      if(name.endsWith('.logicx'))return tip('Logic Pro の楽曲プロジェクト');
      if(name.endsWith('.xcodeproj')||name.endsWith('.xcworkspace'))return tip('Xcode のプロジェクト設定');
      if(name.endsWith('.imovielibrary'))return tip('iMovie の編集ライブラリ');
      if(name.endsWith('.band'))return tip('GarageBand の楽曲プロジェクト');
      if(name.endsWith('.playground'))return tip('Swift の実験・学習用コード');
      if(name.endsWith('.sparsebundle'))return tip('分割保存したディスクイメージ');
      if(name.endsWith('.pages'))return tip('Pages の文書パッケージ');
      if(name.endsWith('.numbers'))return tip('Numbers の表計算パッケージ');
      if(name.endsWith('.key'))return tip('Keynote のプレゼン資料');
      if(name==='resources')return tip('アプリ内の画像や言語データ');
      if(name==='frameworks')return tip('アプリが利用するライブラリ');
      if(name==='plugins')return tip('追加機能のプラグイン');
    }
    if(name==='mods'&&/\/(?:games|\.?minecraft|steamapps)\//.test(path))return tip('ゲームの追加・変更データ');
    if(/\/steamapps\/common(?:\/[^/]+)?$/.test(path))return tip('Steam で導入したゲーム本体');
    if(/\/steamapps\/downloading$/.test(path))return tip('Steam のダウンロード途中のデータ');
    if(/^(saved games|savegames|セーブデータ)$/.test(name))return tip('ゲームの進行状況と記録','ゲーム内で復元できるか、同期先の状態を確認してください。');
    if(/^(backup|backups|バックアップ)$/.test(name)&&/\/mobilesync\//.test(path))return tip('iPhone・iPad の復元データ');
    if(area==='cloud'&&name.startsWith('onedrive - '))return tip('組織の OneDrive 同期領域');
    if(area==='source'&&/\/node_modules\/[^/]+$/.test(path))return tip('開発用の依存パッケージ');
    if(area==='windows'&&/\/softwaredistribution\/download(?:\/|$)/.test(path))return tip('Windows 更新のダウンロード先');
    if(area==='windows'&&name==='temp')return tip('Windows の一時作業領域');
    if(area==='windows'&&name==='logs')return tip('Windows の動作・更新記録');
    if(area==='windows'||area==='system'||area==='systemdata'||area==='userbase'||area==='profile')return null;
    if(area==='appdata'&&name==='temp')return tip('アプリの一時作業領域');
    if(!n.count){
      if(n.partial)return null;
      if(sample.length)return tip('空のサブフォルダのみ','フォルダの構成をアプリが使う場合があります。');
      return null;
    }
    const files=[],fileSizes=[],stems=[],dirs=new Set(),extensions=new Map();
    for(const [raw,bytes] of sample){
      // macOS may return decomposed Japanese characters, e.g. ヒ + ゚ in レシピ.
      const file=normalized(raw);
      if(bytes<0){dirs.add(file);continue}
      files.push(file);
      fileSizes.push(bytes);
      const dot=raw.lastIndexOf('.');
      stems.push(dot>0?raw.slice(0,dot):raw);
      const ext=extOf(file);
      if(ext)extensions.set(ext,(extensions.get(ext)||0)+bytes);
    }
    const has=exts=>exts.split(' ').some(ext=>extensions.has(ext));
    const mostly=exts=>n.size>0&&exts.split(' ').reduce((sum,ext)=>sum+(extensions.get(ext)||0),0)>=n.size*.5;
    // A stray screenshot or invoice shouldn't label an entire collection.
    const namedFor=re=>re.test(name)||n.size>0&&files.reduce((sum,file,i)=>
      re.test(file)?sum+fileSizes[i]:sum,0)>=n.size*.5;
    const main=type=>primary===type&&share>=50;
    // A matching folder name needs independent evidence of its content type.
    // Otherwise one topic must account for a majority of the whole folder, including subfolders.
    const folderWords=words(leaf);
    let fileWords;
    function subject(lookup){
      const title=lookup(folderWords);
      if(title||n.size<=0)return title;
      if(!fileWords)fileWords=stems.map(words);
      const totals=new Map();
      for(let i=0;i<fileWords.length;i++){
        const key=lookup(fileWords[i]);
        if(!key)continue;
        const bytes=(totals.get(key)||0)+fileSizes[i];
        if(bytes>n.size*.5)return key;
        totals.set(key,bytes);
      }
      return null;
    }
    const exported=/^(exports?|renders?|output|書き出し|書出し|出力|納品用?|完成版)([ _.-]|$)/.test(name);
    const mediaNote='編集プロジェクトから参照されている素材や、元のデータがほかにあるか確認してください。';
    const projectNote='素材へのリンクや編集中のデータを含む場合があります。制作アプリでプロジェクトを確認してください。';
    const buildNote='再構築に必要なソース、設定、配布済みの成果物が揃っているか確認してください。';
    const setupNote='再インストールに必要な版を入手できるか確認してください。';
    const docsNote='提出済みの控えや、後から編集する原本が含まれていないか確認してください。';

    // Project files are often tiny compared with the assets they reference.
    if(has('prproj'))return tip('Premiere Pro の編集プロジェクト',projectNote);
    if(has('aep aepx'))return tip('After Effects の合成データ',projectNote);
    if(has('drp dra'))return tip('DaVinci Resolve のプロジェクト',projectNote);
    if(has('blend blend1'))return tip('Blender の3Dシーン',projectNote);
    for(const [keys,title] of projectExtensions)if(keys.some(ext=>extensions.has(ext)))return tip(title,projectNote);
    if(has('lrcat'))return tip('Lightroom の写真カタログ','元の写真に加え、現像設定や写真の整理情報を確認してください。');
    if(dirs.has('assets')&&dirs.has('projectsettings'))return tip('Unity の制作プロジェクト',projectNote);
    if(has('uproject'))return tip('Unreal Engine のプロジェクト',projectNote);
    if(dirs.has('.obsidian'))return tip('Obsidian のノート保管庫',docsNote);
    if(files.includes('level.dat')&&dirs.has('region'))return tip('Minecraft のワールドデータ');
    if(name==='parallels'&&([...dirs].some(dir=>dir.endsWith('.pvm'))||has('pvm')))
      return tip('Parallels の仮想マシン保管場所');
    if([...dirs].some(dir=>dir.endsWith('.xcodeproj')||dir.endsWith('.xcworkspace')))
      return tip('Xcode のアプリ開発プロジェクト',buildNote);
    for(const [keys,title] of projectFiles)if(keys.some(key=>files.includes(key)))return tip(title,buildNote);
    if(files.includes('package.json')&&(dirs.has('src')||dirs.has('node_modules')||has('js ts jsx tsx')))
      return tip('JavaScript の開発プロジェクト',buildNote);
    if(files.includes('pyproject.toml')||has('ipynb')||files.includes('requirements.txt')&&has('py'))
      return tip(has('ipynb')?'分析用のノートブック':'Python の開発プロジェクト',buildNote);
    if(files.includes('cargo.toml'))return tip('Rust の開発プロジェクト',buildNote);
    if(has('sln slnx csproj vcxproj'))return tip('Visual Studio の開発プロジェクト',buildNote);
    if(files.includes('package.swift'))return tip('Swift パッケージのソース',buildNote);
    if(dirs.has('.git'))return tip('Git で管理する作業フォルダ','コミット前の変更や未送信の履歴がないか確認してください。');
    if(/^(dist|build|out|obj|target)$/.test(name)&&(main('program')||main('code')||has('o obj wasm map class')))
      return tip('ビルドで出力したファイル',buildNote);
    if(name==='src'&&main('code'))return tip('開発中のソースコード',buildNote);
    if(/^(tests?|specs?|__tests__)$/.test(name)&&main('code'))return tip('動作確認用のテストコード',buildNote);
    if(files.includes('index.html')&&has('css js'))return tip('Webページの構成ファイル',buildNote);

    if(has('obj')&&has('mtl'))return tip('3Dモデルと材質の設定',mediaNote);
    if(has('shp')&&has('dbf'))return tip('地図の図形と対応する属性表');
    if(has('cue')&&has('bin'))return tip('ディスクの複製とトラック情報');
    if(!main('video')&&has('idx')&&has('sub'))return tip('映像の字幕と表示位置の情報');
    if(has('safetensors gguf onnx')&&files.includes('config.json'))
      return tip('学習済みモデルと実行設定');
    if(has('sav')&&/^(?:saves?|savedata|save data|セーブ)$/.test(name))return tip('ゲームの進行状況の保存先');
    const balanced=mix>=15&&share+mix>=60;
    const photoVideo=balanced&&[primary,secondary].sort().join(' ')==='photo video';
    if(photoVideo){
      const event=subject(eventTopic);
      if(event)return tip(event[2],mediaNote);
    }
    if(main('video')||mostly('mp4 mov avi mkv webm mxf mts m2ts braw r3d')){
      if(exported)return tip('書き出した動画',mediaNote);
      if(has('srt ass vtt sub'))return tip('動画と字幕ファイル','字幕ファイルを移動すると動画と一緒に読み込めなくなることがあります。');
      if(/プロキシ|^prox(y|ies)( media)?$/.test(name))return tip('編集用の軽量な代替映像','撮影時の原本と再生成方法を編集アプリで確認してください。');
      if(/ゲーム録画|gameplay|shadowplay|^captures$|game clips/.test(name))return tip('ゲームの録画クリップ',mediaNote);
      if(namedFor(/画面(収録|録画)|スクリーン録画|screen[ _-]?record|^obs$/))
        return tip('パソコンの画面録画',mediaNote);
      const title=subject(topics.video)||subject(eventTopic)?.[1];
      if(title)return tip(title,mediaNote);
      if(/録画|recordings?|収録/.test(name))return tip('録画・収録した映像',mediaNote);
      if(mostly('braw r3d mxf mts m2ts')||/撮影|footage|dcim|camera originals/.test(name))
        return tip('カメラの撮影素材',mediaNote);
    }
    const raw='arw cr2 cr3 nef nrw rw2 raf dng orf pef raw srw';
    if(main('photo')||mostly(raw)||mostly('jpg jpeg png webp heic heif avif gif tif tiff svg bmp')){
      if(exported)return tip('書き出した画像',mediaNote);
      if(mostly(raw)){
        if(has('xmp'))return tip('RAW写真と現像設定','XMP には色や明るさなどの調整内容が保存されている場合があります。');
        if(has('jpg jpeg'))return tip('RAW写真とJPEG画像','JPEG だけでは元の RAW データに戻せません。現像に使う原本を確認してください。');
        return tip('カメラのRAW写真','再現像に使える原本です。別の場所にバックアップがあるか確認してください。');
      }
      if(/サムネイル|thumbnails?|^thumbs$/.test(name))return tip('一覧表示用の縮小画像','アプリが作ったプレビューと自作のサムネイルが混ざっていないか確認してください。');
      if(/壁紙|wallpapers?/.test(name))return tip('壁紙・背景用の画像');
      if(/アイコン|^icons?$/.test(name)||mostly('ico icns'))return tip('表示用のアイコン素材',mediaNote);
      const photoTitle=subject(topics.photo);
      if(photoTitle)return tip(photoTitle,mediaNote);
      if(namedFor(/スクリーンショット|画面キャプチャ|screen[ _-]?shots?/))
        return tip('画面のスクリーンショット','手順やエラーの記録として残している画像がないか確認してください。');
      const title=subject(eventTopic)?.[0];
      if(title)return tip(title,mediaNote);
      if(/スキャン|^scans?$/.test(name))return tip('取り込んだ書類や写真',docsNote);
      if(/素材|textures?|^assets$/.test(name))return tip('制作に使う画像素材',mediaNote);
      if(mostly('heic heif'))return tip('HEIC・HEIF形式の写真',mediaNote);
      if(mostly('svg'))return tip('拡大できるベクター画像',mediaNote);
      if(mostly('tif tiff'))return tip('TIFF形式の画像原稿',mediaNote);
      if(namedFor(/dcim|カメラロール|camera roll|^(?:img|dsc|pict)[_-]?\d+\.(?:jpg|jpeg|heic|png)$/))
        return tip('カメラで撮影した写真',mediaNote);
    }
    if(main('sound')||mostly('wav flac mp3 m4a aif aiff ogg opus aac wma m4b')){
      if(/効果音|^sfx$|sound effects?/.test(name))return tip('動画やゲーム用の効果音',mediaNote);
      if(/bgm|伴奏|backing tracks?/.test(name))return tip('BGM・伴奏用の音源',mediaNote);
      const title=subject(topics.sound);
      if(title)return tip(title,mediaNote);
      if(namedFor(/ボイスメモ|録音|収録|voice memos?|recordings?/))return tip('マイクで録音した音声',mediaNote);
      if(/podcasts?|ポッドキャスト/.test(name))return tip('ポッドキャストの音声');
      if(exported||/マスター|mixdown/.test(name))return tip('ミックス後の書き出し音源',mediaNote);
      if(mostly('flac alac'))return tip('ロスレス音源のコレクション');
    }
    if(main('document')||mostly('pdf doc docx docm xls xlsx xlsm ppt pptx csv tsv pages numbers key odt ods odp rtf txt md epub mobi azw3')){
      const title=subject(topics.document);
      if(title)return tip(title,docsNote);
      if(/スキャン|^scans?$/.test(name))return tip('スキャンした書類',docsNote);
      if(mostly('xls xlsx xlsm numbers ods'))return tip('表計算シートと集計表','数式や外部データへの参照が残っていないか確認してください。');
      if(mostly('ppt pptx key odp'))return tip('プレゼン用のスライド',docsNote);
      if(mostly('csv tsv'))return tip('集計や読み込み用の表データ',docsNote);
      if(mostly('epub mobi azw3'))return tip('電子書籍のライブラリ');
      if(mostly('md mdx'))return tip('Markdown のメモ・資料',docsNote);
      if(mostly('doc docx docm odt pages rtf'))return tip('編集できる文書原稿',docsNote);
    }
    if(main('design')||mostly('psd psb ai eps indd idml clip kra procreate fig sketch xd afdesign afphoto')){
      const title=subject(topics.design);
      if(title)return tip(title,projectNote);
    }
    if(main('model')||mostly('gguf safetensors ckpt pt onnx mlmodel tflite')){
      const title=subject(topics.model);
      if(title)return tip(title,'自作のモデルや追加学習の結果が含まれていないか確認してください。');
    }
    for(const [type,formats] of typedFormats){
      if(main(type)||mostly(formats)){
        const title=subject(topics[type]);
        if(title)return tip(title);
      }
    }
    if(mostly('psd psb'))return tip('Photoshop の編集用原稿','書き出した画像にはレイヤーやマスクが残らない場合があります。');
    if(mostly('ai eps'))return tip('イラスト・ロゴの制作原稿',mediaNote);
    if(mostly('indd idml'))return tip('印刷・ページレイアウトの原稿',mediaNote);
    if(mostly('clip kra procreate'))return tip('イラストの作業データ',mediaNote);
    if(mostly('dwg dxf step stp'))return tip('CAD図面や設計データ',mediaNote);
    if(mostly('fbx glb gltf stl usdz'))return tip('3Dモデルと形状データ',mediaNote);
    if(mostly('ttf otf woff woff2'))return tip('文字表示・デザイン用の書体');
    if(mostly('gguf'))return tip('ローカル実行用のAIモデル','利用中のアプリが参照しているモデルと再入手方法を確認してください。');
    if(mostly('safetensors ckpt pt onnx mlmodel'))return tip('機械学習のモデルデータ','追加学習した重みや自作モデルが含まれていないか確認してください。');
    if(mostly('vmdk vhd vhdx vdi qcow2'))return tip('仮想マシンのディスク','仮想環境内のOSや作業データを含むため、仮想化アプリから確認してください。');
    if(mostly('dmg pkg msi msix msu appx appxbundle'))return tip('アプリのインストール用データ',setupNote);
    if(mostly('iso'))return tip('ディスクのイメージファイル',setupNote);
    if(mostly('pst ost mbox eml msg'))return tip('メールや添付ファイルの保管先','サーバーに残っていないメールがないか確認してください。');
    if(mostly('dmp crash ips'))return tip('クラッシュ時の診断レポート','障害の原因を調べる際に必要になる場合があります。');
    if(mostly('log etl'))return tip('アプリの動作ログ','不具合を調査中の場合は、該当する期間の記録を残してください。');
    if(mostly('crdownload part partial download'))return tip('ダウンロード途中のデータ','ダウンロードが完了しているか、再開する予定がないか確認してください。');
    if(mostly('bak bkp old')||/^(バックアップ|自動保存|autosaves?)$/.test(name))
      return tip('復元用のコピーや過去の版','最新のファイルが開けることと、必要な履歴がほかにも残っていることを確認してください。');

    if(balanced&&labels[primary]&&labels[secondary]){
      const key=[primary,secondary].sort().join(' ');
      const title=mixtures.get(key)||labels[primary]+'と'+labels[secondary];
      const info=labels[primary]+'が'+share+'%、'+labels[secondary]+'が'+mix+'%を占めます。';
      return tip(title,n.kind==='protect'||n.partial?null:info+'両方の用途を確認してから整理してください。');
    }
    const formatSizes=new Map();
    for(const [ext,bytes] of extensions){
      const title=formatIndex.get(ext);
      if(!title)continue;
      const total=(formatSizes.get(title)||0)+bytes;
      if(total>n.size*.5)return tip(title);
      formatSizes.set(title,total);
    }
    if(area==='downloads'||area==='desktop'||area==='pictures'||area==='videos'||area==='music'||area==='documents')return null;
    if(main('video')){
      if(mostly('mov'))return tip('QuickTime の映像ファイル',mediaNote);
      if(mostly('mp4 m4v'))return tip('MP4形式の動画',mediaNote);
      if(mostly('mkv'))return tip('MKV形式の動画',mediaNote);
    }
    if(main('photo')){
      if(mostly('jpg jpeg'))return tip('JPEG形式の写真・画像',mediaNote);
      if(mostly('png'))return tip('PNG形式の画像',mediaNote);
      if(mostly('webp avif'))return tip('Web向けの圧縮画像',mediaNote);
    }
    if(main('sound')){
      if(mostly('wav aiff aif'))return tip('WAV・AIFF形式の音源',mediaNote);
      if(mostly('mp3 aac m4a'))return tip('圧縮した音楽・音声');
    }
    if(mostly('pdf'))return tip('PDF形式の資料',docsNote);
    if(mostly('zip 7z rar tar gz xz bz2'))return tip('圧縮して保管したファイル','展開後のファイルが揃っているか、再入手できるか確認してください。');
    if(area==='programs'&&main('program'))return tip('アプリの実行ファイルと部品');
    if(area==='library'&&/\/application support\//.test(path))return tip('アプリ別の設定・保存データ');
    if(share>=50&&purposes[primary]&&!['apps','appdata','programs','protected','cache','source','cloud','archive','backup','hidden','library','browser'].includes(area))
      return tip(purposes[primary]);
    if(share>0&&share<50&&labels[primary]&&n.kind!=='protect')return tip(labels[primary]+'など複数の形式');
    return null;
  }
  return describe;
})();
