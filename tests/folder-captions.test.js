'use strict';
const assert=require('node:assert/strict');
const fs=require('node:fs');
const vm=require('node:vm');
const path=require('node:path');
const source=['caption-catalog.js','folder-captions.js'].map(file=>
  fs.readFileSync(path.join(__dirname,'../src',file),'utf8')).join('\n');
const [describe,catalog]=vm.runInNewContext(source+'\n[folderCaption,folderCaptionCatalog]');
let checks=0;
function check(expected,name,primary,sample=[],changes={}){
  const {area='ordinary',share=100,secondary='other',mix=0,...attributes}=changes;
  const node={name,dir:true,path:'/sample/'+name,count:2,size:100,kind:'review',can:true,
    detail:'元の注意事項です。',facts:{area,share,primary,secondary,mix,sample},...attributes};
  const before=JSON.stringify(node);
  const result=describe(node);
  assert.equal(result?.tip??null,expected,name);
  assert.deepEqual(describe(node),result);
  assert.equal(JSON.stringify(node),before,'never change protection, eligibility or source metadata');
  if(node.kind==='protect'||node.partial)assert.ok(!result||result.detail.includes(node.detail));
  checks++;
  return result?.detail;
}
const protect={kind:'protect',can:false};
check('Windows の中核機能','System32','Program',[],{area:'Windows',...protect});
check(null,'System32','Other');
check('Chrome の利用者データ','Chrome','other',[],{area:'AppData',...protect});
check(null,'Chrome','other');
check('描画を速めるキャッシュ','GPUCache','other',[],{area:'Browser',...protect});
check('Mac アプリの本体','編集.app','application',[],{area:'apps',...protect});
check('写真アプリのライブラリ','写真.photoslibrary','photo',[],{area:'apps',...protect});
check('アプリ別の専用保存領域','Containers','other',[],{area:'library',...protect});
check('Steam で導入したゲーム本体','common','other',[],{path:'D:\\Games\\steamapps\\common',area:'Programs',...protect});
check('Git の変更履歴・ブランチ','.git','other',[],{area:'Source',...protect});
check('OneDrive の同期データ','OneDrive','photo',[],{area:'Cloud',...protect});
check('RAW写真と現像設定','原本','Photo',[['DSC001.NEF',99],['DSC001.xmp',1]]);
check('RAW写真とJPEG画像','原本','Photo',[['a.ARW',84],['a.jpg',16]]);
check('カメラのRAW写真','撮影','other',[['a.rw2',100]]);
check('書き出した画像','書き出し','Photo',[['a.png',100]]);
check('画面のスクリーンショット','説明用','photo',[['Screen Shot 1.png',100]]);
check('風景写真','説明用','photo',[['Screen Shot 1.png',1],['風景.jpg',99]]);
check('料理のレシピ・手順書','料理','document',[['レシピ.pdf',100]]);
check('料理のレシピ・手順書','料理','document',[['レシピ.pdf'.normalize('NFD'),100]]);
check('画面のスクリーンショット','キャプチャ','photo',[['画面キャプチャ1.png'.normalize('NFD'),100]]);
check('マイクで録音した音声','音声','sound',[['収録.wav',100]]);
check('契約や同意に関する書類','2025','Document',[['契約書01.pdf',80],['memo.txt',20]]);
check('MP4形式の動画','スクリーンショット','Video',[['a.mp4',100]]);
check('パソコンの画面録画','画面収録','video',[['a.mov',100]]);
check('Premiere Pro の編集プロジェクト','作業中','video',[['a.mp4',99],['作品.prproj',1]]);
check('動画と字幕ファイル','動画','video',[['a.mp4',99],['a.srt',1]]);
check('BGM・伴奏用の音源','ＢＧＭ','sound',[['a.wav',100]]);
check('マイクで録音した音声','収録','sound',[['a.m4a',100]]);
check('表計算シートと集計表','試算','Document',[['a.xlsx',100]]);
check('PDF形式の資料','資料','document',[['a.pdf',100]],{partial:true,...protect});
check('請求書・領収書の控え','領収書','document',[['a.pdf',100]]);
check('Photoshop の編集用原稿','チラシ','design',[['a.psd',100]]);
check('JavaScript の開発プロジェクト','作業','code',[['package.json',2],['src',-1]]);
check('Unity の制作プロジェクト','作業','other',[['Assets',-1],['ProjectSettings',-1]]);
check('仮想マシンのディスク','VM','disk',[['a.vmdk',100]]);
check('ローカル実行用のAIモデル','LLM','model',[['a.gguf',100]]);
const children=[['映像',-1],['音声',-1]];
const mixed=check('映像と音声の素材','素材','Video',children,{share:60,secondary:'Sound',mix:40});
assert.match(mixed,/動画が60%、音声が40%/);
check('映像と音声の素材','素材','sound',children,{share:65,secondary:'video',mix:35,...protect});
check('写真や画像のコレクション','いろいろ','photo',[['a.jpg',2],['旅行',-1]],{share:90,secondary:'video',mix:10});
check('空のサブフォルダのみ','空','other',[['空',-1]],{count:0,size:0});
check(null,'読み取り不可','other',[],{count:0,partial:true,...protect});
check(null,'不明','other',[['.jpg',100]]);
check(null,'その他','video',[],{more:true});
check(null,'a.mp4','video',[],{dir:false});
check('旅行先の写真','2025_旅行','photo',[['img001.jpg',95],['zoom.mp4',5]],{share:95,mix:5,secondary:'video'});
check('旅行の記録映像','旅の記録','video',[['1.mov',100]]);
check('旅行先の写真と動画','２月_ＴＲＡＶＥＬ','photo',children,{share:61,mix:39,secondary:'video'});
check('旅程表・旅行の資料','Travel','Document',[['行程.pdf',100]]);
check('旅行先の写真','冬','Photo',[['Trip-1.jpg',30],['旅行２.jpg',32],['other.png',38]]);
check('JPEG形式の写真・画像','いろいろ','Photo',[['Trip.jpg',50],['dog.jpg',50]]);
check('JPEG形式の写真・画像','education','photo',[['catalog.jpg',97],['cat.jpg',3]]);
check('MP4形式の動画','請求書','Video',[['main.mp4',99],['請求書.pdf',1]]);
check('PDF形式の資料','automatically','Document',[['counterproposal.pdf',99],['請求書.pdf',1]]);
check('PDF形式の資料','記録','document',[['旅行',-1],['01.pdf',100]]);
check('写真や画像のコレクション','いろいろ','photo',[['旅行.jpg',1],['その他',-1]]);
check(null,'旅行','other',[['doc.bin',100]]);
check(null,'旅行','Photo',[['a.jpg',100]],{area:'System',...protect});
check(null,'旅行','other',[],{count:0,size:0});
check('見積書・費用の試算','見積','Document',[['見積書.xlsx',100]]);
check('ナレーションの音声','収録','Sound',[['ナレーション.wav',100]]);
check('Zoom の会議録画','2025-11-20 Zoom Meeting','video',[['zoom_0.mp4',100]]);
check('ゲーム画面のキャプチャ','Media','Photo',[['Steam Screenshots 001.JPG',100]]);
check('LINEスタンプ用の画像','ＬＩＮＥスタンプ'.normalize('NFD'),'Photo',[['01.png',100]]);
check('LINEスタンプの制作原稿','LINE-Stickers','Design',[['01.psd',100]]);
check('追加学習で作った差分モデル','LoRA','Model',[['01.safetensors',100]]);
check('Hugging Face の取得済みモデル・データ','hub','other',[],{path:'/home/example/.cache/huggingface/hub/'});
check('Apple端末のシミュレータ別データ','Devices','other',[],{area:'library',path:'/Library/Developer/CoreSimulator/Devices',...protect});
check('Xcode の配布・提出用ビルド','Archives','other',[],{area:'library',path:'/Library/Developer/Xcode/Archives',...protect});
check(null,'Archives','other',[],{path:'/projects/notXcode/Archives'});
check('Office の設定・作業データ','Microsoft Office','other',[],{area:'AppData',...protect});
check('Office アプリの本体','Microsoft Office','other',[],{area:'Programs',...protect});
check('Parallels の仮想マシン保管場所','Parallels','other',[['sample.pvm',-1]]);
check('Parallels の仮想マシン','example.pvm','other');
check(null,'Parallels','other');
check('Minecraft のワールドデータ','World','other',[['level.dat',4],['region',-1]]);
check('Xcode のアプリ開発プロジェクト','作業','code',[['Sample.xcodeproj',-1],['src',-1]]);
check('Next.js のWebプロジェクト','サイト','Code',[['package.json',1],['src',-1],['next.config.mjs',1]]);
check('画像の拡大・高解像度化モデル','upscale_models','Other',[['a.safetensors',100]]);
check('AI の学習済みモデル','推論','Model',[['LoRA.safetensors',3],['データ',-1]]);
check('データベースのバックアップ','backup','Data',[['nightly.sqlite',100]]);
check('圧縮したバックアップ','Backup','Archive',[['nightly.zip',100]]);
check('バックアップの実行記録','Backup','Other',[['nightly.log',100]]);
check('分析・集計の結果','分析結果','Document',[['results.csv',100]]);
check('画像の符号化・復元用モデル','vae','Model',[['a.safetensors',100]],{partial:true,...protect});
check('3Dモデルと材質の設定','作業','Other',[['item.obj',99],['item.mtl',1]]);
check(null,'作業','Other',[['item.obj',100]]);
check(null,'無関係','Other',[['foo.bin',98],['item.ics',2]]);
check('Python のソースコード','ファイル','Code',[['a.py',30],['b.pyw',40],['c.unknown',30]]);
const readOnly=check('夜景写真（読み取り専用）','Documents/夜景','Photo',[['a.heic',100]],
  {readOnly:true,detail:'整理するには ⌘O でフォルダを直接開いてください。',...protect});
assert.match(readOnly,/⌘O/);
check(null,'Documents/不明','Other',[],{readOnly:true,...protect});
console.log('PASS: '+checks+' offline caption examples');
// Exercise every alias through the actual matcher, not just a catalog lookup.
const examples={document:'pdf',photo:'jpg',video:'mp4',sound:'wav',design:'psd',model:'safetensors',archive:'zip',code:'py',data:'db',font:'ttf',log:'log',setup:'msi'};
const catalogTitles=new Set();
const start=checks;
for(const [group,rows] of Object.entries(catalog)){
  const seen=new Set();
  for(const [keys,title,videoTitle,mixedTitle] of rows){
    catalogTitles.add(title);
    if(group==='events'){catalogTitles.add(videoTitle);catalogTitles.add(mixedTitle)}
    for(const key of keys.split(group==='formats'||group==='projectExtensions'?' ':'|')){
      assert.ok(key&&!seen.has(key),group+' duplicate/empty alias '+key);
      seen.add(key);
      const name='2025_'+key.replaceAll(' ','-')+'_02';
      if(group==='events'){
        check(title,name,'Photo',[['a.jpg',100]]);
        check(videoTitle,name,'Video',[['a.mp4',100]]);
        check(mixedTitle,name,'Video',[['a.mov',56],['a.jpg',44]],{share:56,secondary:'Photo',mix:44});
      }else if(group==='projects'){
        check(title,'作業','other',[[key,1],['assets.bin',99]]);
      }else if(group==='paths'){
        check(title,key.split('/').pop(),'other',[],{path:'C:\\Root\\'+key.replaceAll('/','\\'),...protect});
      }else if(group==='formats'||group==='projectExtensions'){
        check(title,'作業','other',[['item.'+key.toUpperCase(),100]]);
      }else{
        check(title,name,group,[['a.'+examples[group],100]]);
      }
    }
  }
}
console.log('PASS: '+(checks-start)+' catalog examples covering '+catalogTitles.size+' distinct titles');
