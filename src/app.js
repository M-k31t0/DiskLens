(()=>{
  const app=document.getElementById('disklens-win');
  const $=s=>app.querySelector(s), all=s=>[...app.querySelectorAll(s)];
  const side=$('#dl-pane'), locationBox=$('#dl-location'), chart=$('#dl-map'), mid=$('#dl-middle');
  const glyphs={
    download:'<circle cx="12" cy="12" r="9.5"/><path d="M12 6.7v10.4m-4.1-4.2L12 17.1l4.1-4.2"/>',
    external:'<path d="M5 19 19 5M6.5 5H19v12.5"/>',
    copy:'<rect x="8" y="8" width="12.5" height="13" rx="2.4"/><path d="M5.5 16H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v.5"/>',
    folder:'<path d="M2.5 6.7a2.2 2.2 0 0 1 2.2-2.2h4.1c1.7 0 2 2.6 3.8 2.6h6.7a2.2 2.2 0 0 1 2.2 2.2v8.2a2.2 2.2 0 0 1-2.2 2.2H4.7a2.2 2.2 0 0 1-2.2-2.2zM2.5 10h19"/>',
    drive:'<path d="M2.8 14.5 5.3 6a2 2 0 0 1 2-1.5h9.4a2 2 0 0 1 2 1.5l2.5 8.5"/><rect x="2.5" y="13" width="19" height="6.5" rx="2.5"/><path d="M17.5 16.2h.1"/>',
    refresh:'<path d="M12.8 2.5 16.5 6l-3.7 3.5M16 6h-4a7.4 7.4 0 1 0 7.4 7.4"/>',
    stop:'<rect x="4" y="4" width="16" height="16" rx="3.4" stroke="none" fill="currentColor"/>',
    scan:'<circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>',
    trash:'<path d="M3 6h18M9 6V3h6v3M6 6l1 15h10l1-15M10 10v7m4-7v7"/>',
    home:'<path d="M3 10 12 3l9 7m-16-1v11h5v-7h4v7h5V9"/>',
    list:'<path d="M8 5.5h13M8 12h13M8 18.5h13"/><path stroke-width="2.8" d="M3 5.5h.1M3 12h.1M3 18.5h.1"/>',
    broom:'<path d="m14.2 9.8 6.5-7.1M7.1 11.4l3-3.2a2 2 0 0 1 2.8-.1l3.6 3.3a2 2 0 0 1 .1 2.8l-2.9 3.2M7.1 11.4l6.6 6-2.1 4c-4.2-.8-7.7-3.5-9.6-7.8 2.1.1 3.9-.6 5.1-2.2ZM8.5 16.2l-2.1 2.6M16.1 21.4H22"/>',
    add:'<circle cx="12" cy="12" r="9.2"/><path d="M7.8 12h8.4m-4.2-4.2v8.4"/>',
    added:'<circle cx="12" cy="12" r="9.2"/><path d="m7.8 12 2.9 3 5.9-6.1"/>',
    addAll:'<rect x="6.3" y="2.7" width="15" height="15" rx="3"/><path d="M17.5 21.3H6a3.3 3.3 0 0 1-3.3-3.4V6.6M10 10.2h7.6M13.8 6.4V14"/>',
    clearAll:'<rect x="6.3" y="2.7" width="15" height="15" rx="3"/><path d="M17.5 21.3H6a3.3 3.3 0 0 1-3.3-3.4V6.6M10 10.2h7.6"/>',
    pie:'<path d="M10 3a9 9 0 1 0 11 11H10zM13 2a10 10 0 0 1 9 9h-9z"/>',
    tray:'<path d="m2.5 13 3-7A2 2 0 0 1 7.4 4.8h9.2A2 2 0 0 1 18.5 6l3 7v4.4a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2zM2.5 13h5.3c1.7 0 .8 2.5 2.9 2.5h2.6c2.1 0 1.2-2.5 2.9-2.5h5.3"/>',
    help:'<circle cx="12" cy="12" r="9.3"/><path d="M9.4 9a2.7 2.7 0 1 1 4.3 2.2c-1.2.8-1.7 1.1-1.7 2.5m0 3h.01"/>',
    arrow:'<path d="M4 12h15m-6-6 6 6-6 6"/>',
    back:'<path d="M15.5 4 7.5 12l8 8"/>',
    next:'<path d="m9 5 7 7-7 7"/>',
    down:'<path d="m6 9 6 6 6-6"/>',
    sort:'<path d="M6 4v16m-3.5-4L6 20l3.5-4M11 5h10m-10 5h7m-7 5h4"/>',
    plus:'<path d="M12 5v14M5 12h14"/>',close:'<path d="m6 6 12 12M6 18 18 6"/>',
    check:'<path d="m4 12 5 5L20 6"/>',
    candidate:'<path d="M4.4 12.15 9.4 17.2 19.75 6.8" stroke-width="2.8"/>',
    eye:'<path d="M2.2 11.3C4 8.1 7.85 5.55 12 5.55s8 2.55 9.8 5.75a1.42 1.42 0 0 1 0 1.4C20 15.9 16.15 18.45 12 18.45S4 15.9 2.2 12.7a1.42 1.42 0 0 1 0-1.4Z" stroke-width="1.95"/><circle cx="12" cy="12" r="3.45" fill="currentColor" stroke="none"/>',
    locked:'<path d="M7.4 10V7.25a4.6 4.6 0 1 1 9.2 0V10" stroke-width="2.15"/><rect x="4.4" y="9.3" width="15.2" height="12" rx="3.1" stroke="none" fill="currentColor"/>',
    info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v5m0-9h.01"/>'
  };
  const icon=(name,size=18)=>'<svg viewBox="0 0 24 24" width="'+size+'" height="'+size+'" fill="none" stroke="currentColor" stroke-width="'+(size<=14?'2.15':'1.8')+'" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+glyphs[name]+'</svg>';
  all('[data-icon]').forEach(el=>el.innerHTML=icon(el.dataset.icon,21));
  const labels={safe:'削除候補',review:'要確認',protect:'削除不可'};
  const symbols={safe:'candidate',review:'eye',protect:'locked'};
  const tips={safe:'削除候補です。使用中でないか確認してください。',review:'要確認です。内容やバックアップを確認してください。',protect:'削除不可です。整理リストには追加できません。'};
  const candidateGroups=['すべて','一時','ログ・診断','ダウンロード'];
  const reasons={
    cache:['アプリのキャッシュ','オフラインで使うデータや作業内容が残っていないか、アプリで確認してください。'],
    log:['動作ログ','不具合を調査中の場合は、該当する期間の記録を残してください。'],
    crash:['障害の診断記録','クラッシュの原因調査やサポートへの提出に必要か確認してください。'],
    partial:['ダウンロード途中のファイル','ダウンロード中のものや再開予定のものは残してください。'],
    installer:['インストーラーの可能性','導入済みか、同じバージョンを再入手できるか確認してください。'],
    archive:['ダウンロードした圧縮ファイル','必要なファイルをすべて展開済みか確認してください。唯一の原本やバックアップは残してください。'],
    image:['ダウンロードしたディスクイメージ','マウント中のものや、バックアップ、再取得できない原本は残してください。']
  };
  const symbol=kind=>'<span class="dl-symbol dl-'+kind+'">'+icon(symbols[kind])+'</span>';
  const badge=kind=>'<span class="dl-status">'+symbol(kind)+labels[kind]+'</span>';
  const legend='<div class="dl-legend">'+Object.keys(labels).map(badge).join('')+'</div>';
  const choices={theme:'auto',palette:'calm',layers:'2',motion:true};
  const palettes={calm:['#3487f5','#6867dc','#ac88dc','#adb3c0','#43bda9','#54bce5'],ocean:['#237ada','#4c65c9','#7487b7','#9ca5b1','#58aeb1','#64c3db'],warm:['#3683e6','#7269d2','#ef9967','#a6abb7','#52b494','#5bb8df']};
  const color=i=>palettes[choices.palette][i%6];
  const pi=Math.PI, tau=pi*2;
  function arc(r,R,s,e,gap){
    const g=Math.min(gap/2,r*(e-s)*.16),a=s+g/r,b=e-g/r,c=s+g/R,d=e-g/R;
    const k=Math.max(0,Math.min(2.6,(R-r)*.18,r*(b-a)*.19));
    const pt=(x,t)=>(x*Math.sin(t)).toFixed(3)+' '+(-x*Math.cos(t)).toFixed(3);
    const move=(rad,t)=>pt(rad,t);
    const line=(rad,t)=>'L'+move(rad,t);
    const bend=(rad,t,rad2,t2)=>'Q'+pt(rad,t)+' '+pt(rad2,t2);
    const sweep=(rad,x,y,f)=>'A'+rad+' '+rad+' 0 '+(Math.abs(y-x)>pi?'1':'0')+' '+f+' '+pt(rad,y);
    return 'M'+move(r+k,a)+line(R-k,c)+bend(R,c,R,c+k/R)+sweep(R,c+k/R,d-k/R,1)+bend(R,d,R-k,d)+line(r+k,b)+bend(r,b,r,b-k/r)+sweep(r,b-k/r,a+k/r,0)+bend(r,a,r+k,a)+'Z';
  }
  const spacer='<span class="dl-spacer"></span>';
  const doBtn=(type,text,cl='',extra='')=>'<button type="button" class="'+cl+'" data-act="'+type+'" '+extra+'>'+text+'</button>';
  const tool=(action,glyph,name,extra='',style='')=>doBtn(action,icon(glyph,21),'dl-tool '+style,'aria-label="'+name+'" data-tooltip="'+name+'" '+extra);
  function topLine(name,after=''){
    const nested=panel==='help'||(picked&&panel!=='map');
    const close=doBtn('back',icon(nested?'back':'close',17),'dl-iconbtn dl-dismiss','aria-label="'+(nested?'戻る':'パネルを閉じる')+'"');
    return '<div class="dl-panelhead">'+close+'<h2 dir="auto">'+name+'</h2>'+spacer+after+'</div>';
  }
  const note=s=>'<div class="dl-note">'+s+'</div>';
  const names=$('#dl-names'),dial=$('#dl-disk'),view=$('.dl-view');
  const reduce=matchMedia('(prefers-reduced-motion: reduce)');
  const motion=()=>choices.motion&&!reduce.matches&&typeof dial.animate==='function';
  const openNow=()=>!busy&&!!info&&(!!picked||panel!=='map');
  const timing='cubic-bezier(.22,.75,.18,1)';
  const clamp=(x,l=0,h=1)=>Math.max(l,Math.min(x,h));
  const lerp=(x,y,t)=>x+(y-x)*t;
  let hoverId='',lastScene=null,frame=0,finishMotion=null;
  function play(el,keys,duration=260,delay=0){
    if(!el||!motion())return;
    el.getAnimations().filter(a=>!a.transitionProperty&&!a.animationName).forEach(a=>a.cancel());
    el.animate(keys,{duration,delay,easing:timing,fill:'backwards'});
  }
  function moveDisk(before,after){
    if(!before.width||!after.width)return;
    const dx=before.left+before.width/2-after.left-after.width/2;
    const dy=before.top+before.height/2-after.top-after.height/2;
    play(dial,[{transform:'translate('+dx+'px,'+dy+'px) scale('+before.width/after.width+')'},{transform:'none'}],400);
  }
  // Keep the old content inert during the short fade back to the chart.
  function leavePanel(){
    if(!motion()||!side.clientWidth)return;
    const old=document.createElement('div');
    old.className='dl-side dl-exit';
    old.inert=true;
    const rect=side.getBoundingClientRect(),origin=app.getBoundingClientRect();
    Object.assign(old.style,{left:rect.left-origin.left+'px',top:rect.top-origin.top+'px',width:rect.width+'px',height:rect.height+'px'});
    const list=side.querySelector('.dl-scroll'),top=list?.scrollTop,scroll=side.scrollTop;
    old.append(...side.childNodes);
    old.querySelectorAll('[id]').forEach(el=>el.removeAttribute('id'));
    app.append(old);
    old.scrollTop=scroll;
    if(list)list.scrollTop=top;
    const exit=old.animate([{opacity:1,transform:'none'},{opacity:0,transform:'translateX(14px)'}],{duration:145,easing:'ease-out'});
    exit.onfinish=exit.oncancel=()=>old.remove();
  }
  function enterPanel(previous,next){
    side.scrollTop=0;
    if(!previous){
      play(side,[{opacity:0,transform:'translateX(20px)'},{opacity:1,transform:'none'}],300,dial.clientWidth?75:0);
      return;
    }
    const forward=next==='detail'||next==='help';
    const backward=previous==='detail'||previous==='help';
    const delta=forward?20:backward?-20:0;
    for(const child of side.children){
      if(child.classList.contains('dl-panelhead'))continue;
      play(child,[{opacity:0,transform:'translateX('+delta+'px)'},{opacity:1,transform:'none'}],delta?240:170);
    }
  }
  function channels(hex){
    return [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16));
  }
  function rgb(c){return 'rgb('+c.map(Math.round).join(',')+')'}
  function mix(a,b,t){return a.map((v,i)=>lerp(v,b[i],t))}
  function layout(parent){
    const n=parent.children.length;
    const pattern=[null,[[0],[]],[[0],[1]],[[0],[2,1]],[[3,0],[2,1]],[[3,0,4],[1,2]],[[5,0,4],[2,1,3]]][n];
    const sequence=pattern?pattern.flat():parent.children.map((_,j)=>j);
    const order=sequence.map(i=>parent.children[i]);
    const right=pattern?pattern[0].length:Math.ceil(n/2);
    const fraction=total(order.slice(0,right))/parent.size;
    const spare=i=>order[i].size/parent.size*pi*.89;
    const offset=right===n?0:clamp((.5-fraction)*pi,-Math.min(spare(0),spare(right-1)),Math.min(spare(right),spare(n-1)));
    return {order,right,start:offset};
  }
  function model(parent){
    const depthOf=n=>n.children?.length?1+Math.max(...n.children.map(depthOf)):0;
    const levels=Math.min(Number(choices.layers),depthOf(parent));
    const rad=[[],[151,242],[151,211,242],[151,198,225,242],[151,192,217,232,242]][levels];
    const layout0=layout(parent),start=layout0.start;
    const parts=[],main=[];
    function branch(node,a,b,l,idx,group){
      const col=channels(color(group));
      const paint=l?mix(col,[255,255,255],[0,.3,.46,.64][l]+[.06,-.04,.08,-.07,.01][idx%5]):col;
      const expanded=node.children?.length&&l+1<levels;
      const shape={node,id:node.id,level:l,group:parent.children[group].id,a,b,r:rad[l]+1,R:(expanded?rad[l+1]:242)-1,paint,gap:l?2:2.85};
      parts.push(shape);
      if(!l)main.push(shape);
      if(!expanded)return;
      let from=a;
      layout(node).order.forEach((c,j)=>{
        const to=from+(b-a)*c.size/node.size;
        branch(c,from,to,l+1,j,group);
        from=to;
      });
    }
    let a=start;
    layout0.order.forEach((child,i)=>{
      const b=a+tau*child.size/parent.size;
      branch(child,a,b,0,i,parent.children.indexOf(child));
      a=b;
    });
    return {parent,parts,main,start,right:layout0.right};
  }
  function labelsFor(m){
    const specs=new Map();
    let scattered=false;
    for(const sign of [1,-1]){
      const marks=sign>0?m.main.slice(0,m.right):m.main.slice(m.right).reverse();
      const ideal=[[0],[90],[45,135],[32,90,148],[24,68,112,156]][marks.length];
      let prev=-.66;
      marks.forEach((p,i)=>{
        const target=(ideal?.[i]||90)*pi/180;
        const a=sign===1?p.a:tau-p.b,b=sign===1?p.b:tau-p.a;
        const inset=Math.min((b-a)*.36,.18);
        const theta=clamp(target,a+inset,b-inset);
        const raw=-Math.cos(theta)*.498;
        const dy=clamp(raw,Math.max(prev+.145,-.496),.496-(marks.length-i-1)*.145);
        prev=dy;
        const dx=Math.sqrt(.498*.498-dy*dy);
        const line=Math.acos(-dy/.498);
        if(line<a||line>b||Math.abs(dy-raw)>.052||p.b-p.a<.045)scattered=true;
        specs.set(p.id,{sign,dx,dy,slot:(i-(marks.length-1)/2)*.32});
      });
    }
    names.classList.toggle('dl-scattered',scattered);
    return m.parent.children.map(n=>{
      let {sign,dx,dy,slot}=specs.get(n.id);
      if(scattered){dy=slot;dx=Math.sqrt(.555*.555-dy*dy)}
      const style='--dx:'+dx.toFixed(5)+';--dy:'+dy.toFixed(5)+';--rule:clamp(26px,'+(3.8+Math.abs(dy)*7.6)+'cqw,73px);--dl-color:'+color(m.parent.children.indexOf(n));
      const text='<span class="dl-leader" aria-hidden="true"></span><span class="dl-dot" aria-hidden="true"></span><span class="dl-captiontext"><span class="dl-setname">'+esc(n.name)+'</span><span class="dl-setsize">'+pretty(n.size)+'</span></span>';
      return doBtn('open',text,'dl-label '+(sign===1?'right':'left'),'data-id="'+n.id+'" data-row="'+n.id+'" data-full="'+esc(n.name)+'" style="'+style+'" aria-label="'+esc(n.name+'、'+pretty(n.size)+'。'+n.tip+(n.more?'':'、'+labels[n.kind]))+'"');
    }).join('');
  }
  function drawStill(m){
    let html='';
    for(const [i,p] of m.parts.entries()){
      if(!p.level)html+='<g data-sector="'+p.id+'">';
      html+='<path data-node="'+p.id+'" d="'+arc(p.r,p.R,p.a,p.b,p.gap)+'" fill="'+rgb(p.paint)+'"/>';
      if(!m.parts[i+1]?.level)html+='</g>';
    }
    chart.innerHTML=html;
  }
  function transition(m,previous){
    const inward=previous&&previous.parts.some(s=>s.id===m.parent.id);
    const outward=previous&&m.parts.some(s=>s.id===previous.parent.id);
    const src=outward?m:previous,dest=outward?previous:m;
    const focus=(inward||outward)&&src.parts.find(p=>p.id===dest.parent.id);
    if(!motion()||!dial.clientWidth||(previous&&!focus&&previous.parent.id===m.parent.id)){
      drawStill(m);return;
    }
    const tracks=[];
    const direct=(p,extra={})=>({id:p.id,a:p.a,b:p.b,r:p.r,R:p.R,gap:p.gap,paint:p.paint,opacity:1,...extra});
    if(focus){
      const origin=dest.start+tau*Math.round(((focus.a+focus.b)/2-pi-dest.start)/tau);
      const project=angle=>focus.a+(angle-dest.start)/tau*(focus.b-focus.a);
      const common=new Set(dest.parts.map(p=>p.id));
      for(const p of src.parts){
        if(common.has(p.id))continue;
        const ancestor=p===focus||focus.group===p.id;
        const seam=p.b<=focus.a+.00001?origin:origin+tau;
        const end=ancestor?{a:origin,b:origin+tau,r:150,R:151,opacity:0}:{a:seam,b:seam,opacity:0};
        tracks.push([direct(p),direct(p,end)]);
      }
      for(const p of dest.parts){
        const old=src.parts.find(q=>q.id===p.id);
        const from=old?direct(old):direct(p,{a:project(p.a),b:project(p.b),r:241,R:241,opacity:0,paint:focus.paint});
        tracks.push([from,direct(p,{a:p.a+origin-dest.start,b:p.b+origin-dest.start})]);
      }
    }else{
      for(const p of m.parts)tracks.push([direct(p,{a:m.start+.08*(p.a-m.start),b:m.start+.08*(p.b-m.start),r:149,R:167,opacity:.28}),direct(p)]);
    }
    const targets=new Set(m.parts.map(p=>p.id));
    chart.innerHTML=tracks.map(([a,b])=>{
      const id=outward&&focus?a.id:b.id;
      return targets.has(id)?'<path data-node="'+id+'"/>':'<path pointer-events="none"/>';
    }).join('');
    const paths=[...chart.children],duration=focus?430:640;
    const finish=()=>{
      cancelAnimationFrame(frame);
      frame=0;finishMotion=null;
      drawStill(m);
      mark(picked);
    };
    finishMotion=finish;
    const start=performance.now();
    function tick(now){
      const time=clamp((now-start)/duration);
      if(time>=1){finish();return}
      const ease=focus?1-Math.pow(1-time,3)*(1+1.8*time):1-Math.pow(1-time,3.7);
      const t=outward&&focus?1-ease:ease;
      tracks.forEach(([a,b],i)=>{
        const val=k=>lerp(a[k],b[k],t);
        const path=paths[i],from=val('a'),to=val('b'),r=val('r'),R=val('R');
        if(to-from<.001||R-r<.2){path.setAttribute('opacity','0');return}
        path.setAttribute('opacity',val('opacity'));
        path.setAttribute('d',arc(r,R,from,to,val('gap')));
        path.setAttribute('fill',rgb(mix(a.paint,b.paint,t)));
      });
      frame=requestAnimationFrame(tick);
    }
    tick(start);
  }

  const mac=!!window.webkit?.messageHandlers?.disklens;
  const web=mac?{
    postMessage:msg=>window.webkit.messageHandlers.disklens.postMessage(JSON.stringify(msg)),
    addEventListener:(_,handler)=>window.addEventListener('disklens',handler)
  }:window.chrome.webview;
  const revealLabel=mac?'Finder で表示':'エクスプローラーで表示';
  if(mac){
    $('.dl-refresh').setAttribute('aria-keyshortcuts','Meta+R Meta+Shift+R');
    $('.dl-refresh').dataset.tooltip='再スキャン（⌘R・全件は ⇧⌘R）';
    $('.dl-pick').setAttribute('aria-keyshortcuts','Meta+O');
  }
  const esc=v=>String(v??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
  const fmt=new Intl.NumberFormat('ja-JP',{maximumFractionDigits:1});
  const formatted=x=>fmt.format(x);
  function parts(x){
    let k=0;
    while(x>=1024&&k<5){x/=1024;k++}
    return [formatted(x),['B','KB','MB','GB','TB','PB'][k]];
  }
  const pretty=x=>parts(x).join(' ');
  const total=arr=>arr.reduce((s,x)=>s+x.size,0);
  const post=(action,args={})=>web.postMessage({action,token:info?.token,...args});
  const actionBtn=(act,glyph,title,extra='',cl='dl-iconbtn')=>doBtn(act,icon(glyph,20),cl,'aria-label="'+esc(title)+'" '+extra);
  const count=x=>x.toLocaleString('ja-JP');
  const idAttr=n=>'data-id="'+n.id+'"';
  const groupOf=n=>current?.children?.find(x=>x.id===n?.id||x.children?.some(y=>y.id===n?.id))||
    (String(n?.parent)===current?.id?current.children.find(x=>x.more):null);
  const fraction=(n,d)=>formatted(d?100*n/d:0)+'%';
  let info=null,current=null,picked=null,drives=[],selected=null,busy=false,scanning=false;
  let estimateTimeout,lastEstimateAt=0,stopping=false;
  let panel='map',menu='',pageData=null,sort=0,filter='',pageIndex=0,dict=new Map(),waitSearch,helpOrigin='list';
  let candidateGroup=0;
  let noticeTimer,tipTimer,lastTip=null,stamp=0,lastPanel='',pendingFocus=null;
  const foot=$('#dl-foot'),status=$('#dl-info'),toast=$('#dl-notice'),tooltip=document.getElementById('tip');
  const chosen=n=>info.staged.includes(Number(n.id));
  const prevChild=()=>current?.parent>=0;
  const diskLabel=()=>drives.find(x=>x.id===info?.root)?.name;
  const rootName=()=>diskLabel()||current?.name||selected?.name||'DiskLens';
  const slash=mac?'/':String.fromCharCode(92);
  let ancestors=[],visiblePath='',activeScanPath='';
  function parentButton(content,style){
    const name=ancestors[0]?.name;
    const label=name?'「'+name+'」に戻る':'親フォルダーに戻る';
    return doBtn('parent',content,style,'aria-label="'+esc(label)+'" aria-keyshortcuts="'+(mac?'Meta':'Alt')+'+ArrowUp"');
  }
  const pathMeasure=document.createElement('canvas').getContext('2d');
  const graphemes=new Intl.Segmenter('ja',{granularity:'grapheme'});
  // Preserve whole components and the drive. Split a long last component
  // only at grapheme boundaries, keeping both its beginning and its end.
  function compactPath(path,width,font){
    pathMeasure.font=font;
    const fits=s=>pathMeasure.measureText(s).width<=width-2;
    if(fits(path))return path;
    const root=mac?'/':path.slice(0,3);
    const segments=path.slice(root.length).split(slash);
    const last=segments.pop()||'';
    const prefix=root+(segments.length?'…'+slash:'');
    if(!fits(prefix+last)){
      const letters=Array.from(graphemes.segment(last),part=>part.segment);
      let lo=0,hi=letters.length,best=root+'…';
      while(lo<=hi){
        const keep=(lo+hi)>>1,first=Math.ceil(keep*.45);
        const text=prefix+letters.slice(0,first).join('')+'…'+letters.slice(letters.length-keep+first).join('');
        if(fits(text)){best=text;lo=keep+1}else hi=keep-1;
      }
      return best;
    }
    let tail=last;
    while(segments.length>1){
      const piece=segments[segments.length-1]+slash+tail;
      if(!fits(prefix+piece))break;
      tail=piece;segments.pop();
    }
    const first=segments.length>1?root+segments[0]+slash+'…'+slash+tail:'';
    return first&&fits(first)?first:prefix+tail;
  }
  function fitPath(){
    const host=$('.dl-address-space'),btn=$('.dl-address');
    if(!host||!btn)return;
    const style=getComputedStyle(btn);
    const font=style.fontWeight+' '+style.fontSize+' '+style.fontFamily;
    const space=host.clientWidth-parseFloat(getComputedStyle(host).paddingLeft);
    const short=compactPath(visiblePath,space-parseFloat(style.paddingLeft)-parseFloat(style.paddingRight),font);
    if(btn.textContent!==short)btn.textContent=short;
    btn.dataset.tooltip=visiblePath.length>200?'クリックでフルパスを表示':visiblePath;
  }
  const pathObserver=new ResizeObserver(fitPath);
  function pathSheet(){
    const jumps=(busy||!info?[]:ancestors).map(n=>{
      const name=n.id===0?'スキャンの起点に戻る':'このフォルダーに戻る';
      const token=n.id===0?'home':'folder';
      return doBtn('ancestor',icon(token,16)+'<bdi>'+esc(n.name)+'</bdi>',
        'dl-jump','data-id="'+n.id+'" aria-label="'+esc(name+'　'+n.name)+'"');
    }).join('');
    return '<section class="dl-address-popup" id="dl-address-popup" aria-label="現在地">'+
      '<div class="dl-complete"><textarea aria-label="絶対パス" dir="ltr" rows="1" spellcheck="false" readonly>'+esc(visiblePath)+'</textarea>'+
      actionBtn('copy-path','copy','パスをコピー')+'</div>'+
      (jumps?'<nav aria-label="親フォルダー">'+jumps+'</nav>':'')+'</section>';
  }
  function drawAddress(label,path,up){
    pathObserver.disconnect();
    visiblePath=path||'';
    const goUp=up?parentButton(icon('back',20),'dl-parent'):'';
    const address=path?'<div class="dl-address-space">'+doBtn('path',esc(path),'dl-address',
      'dir="ltr" aria-expanded="'+(menu==='path')+'" aria-label="絶対パスを表示　'+esc(path)+'"'+(menu==='path'?' aria-controls="dl-address-popup"':''))+'</div>':'';
    locationBox.innerHTML=goUp+'<div class="dl-destination">'+label+address+'</div>'+(menu==='path'?pathSheet():'');
    if(path){
      const el=$('.dl-address-space');
      fitPath();pathObserver.observe(el);
      const full=$('.dl-complete textarea');
      if(full)full.style.height=full.scrollHeight+'px';
    }
  }
  function copyPath(){
    const field=$('.dl-complete textarea');
    if(!field)return;
    field.focus();field.select();
    let ok=false;
    try{ok=document.execCommand('copy')}catch{}
    if(ok){dismissPath(true);message('パスをコピーしました')}
    else message(mac?'⌘C でコピーできます':'Ctrl + C でコピーできます');
  }
  function dismissPath(focus=false){
    if(menu!=='path')return;
    menu='';hideTip();showLocation();
    if(focus)$('.dl-address')?.focus({preventScroll:true});
  }
  function message(text){
    toast.textContent=text;toast.hidden=false;
    clearTimeout(noticeTimer);
    noticeTimer=setTimeout(()=>toast.hidden=true,6200);
  }
  function hideTip(){clearTimeout(tipTimer);tooltip.hidden=true;lastTip=null}
  function showTip(el,keyboard=false){
    if(el===lastTip)return;
    hideTip();
    if(!el||menu==='path'&&el.dataset.act==='path')return;
    const clipped=el.querySelector('.dl-setname,.dl-name');
    const value=el.dataset.tooltip||el.getAttribute('aria-label')||'';
    const txt=el.dataset.full?(clipped&&clipped.scrollHeight>clipped.clientHeight+1?el.dataset.full:''):value;
    if(!txt||(el.dataset.act==='open'&&!el.dataset.full)||el.classList.contains('dl-start'))return;
    lastTip=el;
    tipTimer=setTimeout(()=>{
      if(!el.isConnected||el!==lastTip)return;
      tooltip.textContent=txt;tooltip.hidden=false;
      const mark=el.querySelector('.dl-return');
      const rect=(mark||el).getBoundingClientRect();
      tooltip.style.left=clamp(rect.left+(rect.width-tooltip.offsetWidth)/2,6,innerWidth-tooltip.offsetWidth-6)+'px';
      const bottom=el.classList.contains('dl-parent')?el.closest('.dl-place').getBoundingClientRect().bottom:rect.bottom;
      const below=bottom+7,above=rect.top-tooltip.offsetHeight-6;
      tooltip.style.top=(above>=4&&(!mark||below+tooltip.offsetHeight>innerHeight-4)?above:below)+'px';
    },keyboard?160:400);
  }
  const addFolders=()=>doBtn('saveFolders',icon('add',16)+'自動スキャンに追加','dl-autofolders','aria-keyshortcuts="Meta+Shift+O" data-tooltip="複数のフォルダを登録（⇧⌘O）"');
  function driveMenu(){
    const rows=drives.map((d,i)=>{
      const used=d.capacity?clamp(1-d.free/d.capacity):0;
      const selectedDrive=selected?.id===d.id;
      return doBtn('drive',icon('drive',23)+'<span class="dl-volume"><b>'+esc(d.name)+'</b>'+
        '<span class="dl-volume-track" aria-hidden="true"><i style="width:'+used*100+'%"></i></span>'+
        '<small>空き '+pretty(d.free)+' / '+pretty(d.capacity)+'</small></span>'+
        (selectedDrive?icon('check',16):''),'','data-id="'+i+'" aria-pressed="'+selectedDrive+'"');
    });
    return '<div class="dl-menu dl-drivemenu">'+rows.join('')+doBtn('folder',icon('folder',19)+(mac?'フォルダ・外付けディスクを選択':'フォルダーを選択'))+(mac?addFolders():'')+'</div>';
  }
  function showLocation(){
    const up=!busy&&info&&prevChild();
    const path=busy&&activeScanPath?activeScanPath:current?.path||selected?.id||'';
    const title=busy&&activeScanPath?(drives.find(x=>x.id===path)?.name||path.split(slash).filter(Boolean).pop())
        :prevChild()?current.name:info?rootName():selected?.name||'DiskLens';
    const label=up||busy?'<h2 dir="auto">'+esc(title)+'</h2>':
        doBtn('drives','<b>'+esc(title)+'</b><span>'+icon('down',15)+'</span>','dl-drive','aria-label="ドライブを選択" aria-expanded="'+(menu==='drives')+'"');
    drawAddress(label,path,up);
    if(menu==='drives')locationBox.insertAdjacentHTML('beforeend',driveMenu());
    const opened=openNow();
    $('.dl-pick').hidden=busy;
    all('.dl-tray,.dl-clean,.dl-view,.dl-refresh').forEach(el=>el.hidden=busy||!info);
    renderUpdate();
    view.innerHTML=icon(opened?'pie':'list',21);
    view.classList.toggle('dl-current',opened&&panel!=='safe'&&panel!=='basket');
    view.setAttribute('aria-label',opened?'円グラフに戻る':'内訳を表示');
    view.setAttribute('aria-expanded',String(opened));
    $('#dl-count').textContent=info?.staged.length||'';
    const tray=$('.dl-tray'),clean=$('.dl-clean');
    clean.setAttribute('aria-pressed',String(panel==='safe'));
    clean.setAttribute('aria-label',panel==='safe'&&!picked?'円グラフに戻る':'削除候補を見る（'+pretty(info?.candidateSize||0)+'）');
    tray.setAttribute('aria-pressed',String(panel==='basket'));
    tray.setAttribute('aria-label',panel==='basket'&&!picked?'円グラフに戻る':'整理リスト（'+(info?.staged.length||0)+'件）');
    status.innerHTML=info&&!busy?doBtn('stats',icon('info',14)+count(current.count)+' ファイル'+(info.skipped&&!up?' ・ 未集計 '+count(info.skipped):''),'','aria-label="スキャン全体の集計を表示"'):'';
    if(mac&&info&&!busy&&!up){
      const saved=info.savedFolders||[],missing=saved.filter(f=>f.status==='missing').length;
      status.innerHTML+=saved.length?doBtn('stats',icon('folder',14)+(missing?'要確認 '+count(missing)+' 件':'自動スキャン '+count(saved.length)+' 件'),'dl-autofolders','aria-label="自動スキャンの登録を管理"'):addFolders();
    }
  }
  function center(node=null,animate=true){
    if(busy||!info)return;
    const item=node||current,root=!node&&!prevChild(),back=!node&&!root&&!openNow();
    const [size,unit]=parts(item.size);
    const big='<span class="dl-big '+(size.length>5?'long':'')+'">'+size+' <small>'+unit+'</small></span>';
    let html;
    if(root){
      const title=(mac?info.root==='/':info.root.length===3)?'集計済み':'合計';
      html='<span class="dl-corename">'+title+'</span>'+big+'<span class="dl-meta">空き '+pretty(info.free)+'</span>';
    }else{
      const label=node?item.name:item.tip;
      const indicator=item.more?'':'<span id="dl-core-status" role="img" aria-label="'+labels[item.kind]+'" data-tooltip="'+tips[item.kind]+'">'+symbol(item.kind)+'</span>';
      html=indicator+'<span class="dl-corename">'+esc(label)+'</span>'+big;
      if(node)html+='<span class="dl-meta">'+esc(item.tip)+'</span><span class="dl-meta">'+fraction(item.size,current.size)+'</span>';
      if(back)html+='<span class="dl-return">'+icon('back',17)+'</span>';
    }
    mid.innerHTML=back?parentButton(html,'dl-core dl-hoverinfo'):'<div class="dl-core '+(root?'':'dl-hoverinfo')+'">'+html+'</div>';
    if(back)mid.firstElementChild.setAttribute('aria-describedby','dl-core-status');
    if(animate)play(mid.firstElementChild,[{opacity:.4,transform:'translateY(4px)'},{opacity:1,transform:'none'}],170);
  }
  function remainingText(value){
    if(!Number.isFinite(value)||value<0)return '残り時間を計算中…';
    if(value<5)return '残り数秒';
    const step=value<10?1:value<60?5:value<300?10:value<600?30:value<3600?60:300;
    const s=Math.max(1,Math.round(value/step)*step);
    const units=[[Math.floor(s/3600),'時間'],[Math.floor(s/60)%60,'分'],[s%60,'秒']];
    return '<span class="dl-approx">残り約</span>'+units.filter(([n])=>n).map(([n,unit])=>
      '<span class="dl-duration">'+n+'<small>'+unit+'</small></span>').join('');
  }
  function updateProgress(r){
    const eta=$('#dl-eta');
    if(!eta||stopping||!busy)return;
    $('#scanned').textContent=count(r.count)+' 項目';
    $('#measured').textContent=pretty(r.bytes);
    const now=performance.now();
    if(!lastEstimateAt||now-lastEstimateAt>=950){
      const text=remainingText(r.seconds);
      if(text!==eta.innerHTML)eta.innerHTML=text;
      if(r.seconds!=null)lastEstimateAt=now;
    }
    clearTimeout(estimateTimeout);
    estimateTimeout=setTimeout(()=>{
      if(eta.isConnected&&!stopping){eta.textContent='残り時間を再計算中…';lastEstimateAt=0}
    },5500);
  }
  function cancelWork(){
    if(!busy||!scanning||stopping)return;
    stopping=true;
    clearTimeout(estimateTimeout);hideTip();
    const button=$('.dl-cancel');
    if(button){button.disabled=true;button.textContent='中止中…'}
    const eta=$('#dl-eta');
    if(eta)eta.textContent='中止しています…';
    post('cancel');
  }
  function progressScreen(phase,incremental,meter){
    const isScan=phase==='scanning';
    const title=isScan?(incremental?'差分スキャン中':'スキャン中'):phase==='checking'?'変更を確認中':'ごみ箱へ移動中';
    const label=isScan?'スキャンを中止':'確認を中止';
    clearTimeout(estimateTimeout);
    lastEstimateAt=0;stopping=false;
    chart.setAttribute('aria-label',title);
    chart.innerHTML='<g fill="none" stroke-width="23"><circle r="202" class="dl-scan-track"/>'+
      '<circle r="202" pathLength="100" stroke-dasharray="27 100" stroke-linecap="round" class="dl-scan"/></g>';
    const stats=isScan?'<div class="dl-eta" id="dl-eta" role="timer">残り時間を計算中…</div>'+
      '<div class="dl-metrics"><span id="scanned">0 項目</span><i aria-hidden="true"></i><span id="measured">0 B</span></div>':'';
    const cancel=scanning?doBtn('cancel',icon('stop',16)+label,'dl-cancel','aria-keyshortcuts="Escape"'):'';
    mid.innerHTML='<div class="dl-progress"><div class="dl-phase">'+title+'</div>'+stats+cancel+'</div>';
    if(meter){
      moveDisk(meter.rect,dial.getBoundingClientRect());
      play(chart.firstElementChild,[{strokeWidth:56},{strokeWidth:23}],390);
      play($('.dl-scan'),[{strokeDasharray:meter.arc},{strokeDasharray:'27 100'}],390);
    }
    if(isScan)play(mid.firstElementChild,[{opacity:0,transform:'translateY(5px)'},{opacity:1,transform:'none'}],230);
    $('#dl-announce').textContent=title;
  }
  function startScreen(progress,path,incremental){
    if(finishMotion)finishMotion();
    $('.dl-exit')?.remove();
    const usage=$('.dl-meter');
    const meter=usage&&motion()?{rect:dial.getBoundingClientRect(),arc:getComputedStyle(usage).strokeDasharray}:null;
    // A cancelled or very short scan can finish before the ring has settled.
    dial.getAnimations().forEach(a=>a.cancel());
    menu='';activeScanPath=progress==='scanning'?path||'':'';
    delete side.dataset.view;
    lastScene=null;hoverId='';app.classList.remove('dl-open');side.innerHTML=names.innerHTML=foot.innerHTML='';
    hideTip();
    showLocation();
    chart.setAttribute('viewBox','-250 -250 500 500');
    if(progress){progressScreen(progress,incremental,meter);return}
    const drive=selected,used=drive?drive.capacity-drive.free:0;
    const arcSize=100*clamp(drive?.capacity?used/drive.capacity:0)+' 100';
    chart.innerHTML='<defs><linearGradient id="used" x1="1" y1="0" x2="0" y2="0"><stop stop-color="#409cff"/><stop offset="1" stop-color="#1874ed"/></linearGradient></defs>'+
      '<g fill="none" stroke-width="56"><circle r="194" class="dl-scan-track"/>'+
      '<circle r="194" pathLength="100" class="dl-meter" transform="rotate(-90)" stroke="url(#used)" stroke-dasharray="'+arcSize+'"/></g>';
    const [value,unit]=parts(used);
    const content=(drive?'<span class="dl-corename">使用中 '+fraction(used,drive.capacity)+'</span><span class="dl-big">'+value+' <small>'+unit+'</small></span><span class="dl-meta">空き '+pretty(drive.free)+' / '+pretty(drive.capacity)+'</span>':'')+'<span class="dl-launch">'+icon(drive?'scan':'folder',20)+(drive?'スキャン':'フォルダーを選択')+'</span>';
    mid.innerHTML=doBtn(drive?'start':'folder',content,'dl-core dl-start','aria-label="'+(drive?'ドライブをスキャン':'フォルダーを選択')+'"');
    chart.setAttribute('aria-label','スキャン開始前のドライブ使用量');
    play($('.dl-meter'),[{strokeDasharray:meter?.arc||'0 100'},{strokeDasharray:arcSize}],meter?320:620);
    play(mid.firstElementChild,[{opacity:.25,transform:'translateY(5px)'},{opacity:1,transform:'none'}],280);
  }
  function explain(n){
    return '<div class="dl-callout">'+badge(n.kind)+'<p>'+esc(n.detail)+'</p></div>';
  }
  function stageBtn(n){
    if(!n.can)return '';
    const done=chosen(n);
    return tool('toggle',done?'added':'add',done?'整理リストから外す':'整理リストに追加',idAttr(n)+' aria-pressed="'+done+'"',done?'dl-done':'');
  }
  function itemIcon(n){
    const i=current.children.indexOf(groupOf(n));
    const tone=i<0?'var(--faint)':color(i);
    const paths=n.dir?
      '<path fill="currentColor" d="M1.5 6a3 3 0 0 1 3-3h5c2 0 2.7 3.2 5.1 3.2h8.9a3 3 0 0 1 3 3V21H1.5z"/>'+
      '<path d="M3 9h22" stroke="white" opacity=".82" stroke-width="1.6"/>'+
      '<rect x="1.5" y="9.2" width="25" height="14.8" rx="3" fill="currentColor"/>'+
      '<rect x="1.5" y="9.2" width="25" height="14.8" rx="3" fill="white" opacity=".20"/>':
      '<path d="M7.5 2h9L23 8.5v15a2.5 2.5 0 0 1-2.5 2.5h-13A2.5 2.5 0 0 1 5 23.5v-19A2.5 2.5 0 0 1 7.5 2z" fill="currentColor" fill-opacity=".13" stroke="currentColor" stroke-width="1.5"/>'+
      '<path d="M16.5 2v5a1.5 1.5 0 0 0 1.5 1.5h5M9.5 14h9m-9 4h6" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" fill="none"/>';
    return '<svg class="dl-itemicon" aria-hidden="true" viewBox="0 0 28 28" width="28" height="28" style="color:'+tone+'">'+paths+'</svg>';
  }
  function detail(n){
    const controls=actionBtn('reveal','folder',revealLabel,idAttr(n))+stageBtn(n);
    const title='<div class="dl-filetitle">'+itemIcon(n)+'<div><h3 dir="auto">'+esc(n.name)+'</h3><div class="dl-caption">'+esc(n.tip)+'</div></div></div>';
    return topLine('情報',controls)+'<div class="dl-details">'+title+
      '<dl class="dl-dl"><dt>サイズ</dt><dd>'+pretty(n.size)+'<span>（'+count(n.size)+' バイト）</span></dd>'+
      (n.dir?'<dt>ファイル</dt><dd>'+count(n.count)+' 件</dd>':'')+
      (n.date?'<dt>更新日</dt><dd>'+n.date+'</dd>':'')+
      '<dt>場所</dt><dd dir="ltr">'+esc(n.path)+'</dd></dl>'+explain(n)+'</div>';
  }
  function savedFolderDetails(){
    const labels={added:'追加集計・読み取り専用',included:'スキャン範囲に含まれています',missing:'未集計・接続を確認するか再選択してください',idle:'次回のホームスキャンで集計'};
    const rows=(info.savedFolders||[]).map(({path,status,bytes,files},i)=>
      '<div class="dl-saved-row"><div><bdi>'+esc(path)+'</bdi><small class="'+(status==='missing'?'dl-red':'')+'">'+(bytes!=null?pretty(bytes)+' ・ '+count(files)+' ファイル<br>':'')+esc(labels[status])+'</small></div>'+
      doBtn('forgetFolder','登録解除','','data-id="'+i+'" aria-label="'+esc(path)+' の登録を解除"')+'</div>').join('');
    return '<section class="dl-saved"><h3>自動スキャン</h3><p>選んだフォルダは次回からもホームに追加します。空き容量はホームのドライブの値です。</p>'+
      rows+addFolders()+'</section>';
  }
  function stats(){
    const reused=info.reused?'<dt>前回の集計を再利用</dt><dd>'+count(info.reused)+' フォルダー</dd>':'';
    return topLine('集計の詳細')+'<div class="dl-details"><dl class="dl-dl"><dt>スキャン範囲</dt><dd>'+esc(info.root)+'</dd><dt>合計</dt><dd>'+pretty(info.bytes)+'</dd><dt>ファイル</dt><dd>'+count(info.files)+'</dd><dt>未集計</dt><dd>'+count(info.skipped)+' 項目</dd>'+reused+'<dt>ドライブ容量</dt><dd>'+pretty(info.capacity)+'</dd><dt>空き</dt><dd>'+pretty(info.free)+'</dd></dl>'+
    (mac?savedFolderDetails():'')+
    (mac&&info.permissionSkips?'<p>アクセス確認を避けるため '+count(info.permissionSkips)+' 項目を除外しました。今回だけスキャンするには ⌘O で選択してください。</p>':'')+
    '<p>'+(mac?'⇧⌘R':'Shift + F5')+' で前回の集計を使わずに全件スキャンできます。</p>'+
    '<p>グラフは読み取れたファイルの論理サイズです。圧縮、ハードリンク、システム領域などにより実際の使用量と異なる場合があります。1 GB は 1,024³ バイトとして表示します。</p><p>アクセスできない場所、リンク、オンライン専用項目などは集計から外しています。</p></div>';
  }
  function help(){
    return topLine('使い方')+'<div class="dl-details"><p>円の領域か名前を選ぶと中身を開きます。左上の戻るボタン、円の中央、'+(mac?'⌘↑':'Alt + ↑')+' で親フォルダーに戻れます。左上のパスを押すと、上位の階層を選べます。</p><p>保存場所・フォルダー名・拡張子・容量の内訳から用途を推定します。ファイルの中身は読みません。</p></div>'+
     [['safe',(mac?'ホームの Library/Caches':'ユーザーの一時フォルダー')+'内で、更新から30日以上経った .tmp と .temp だけをまとめて追加できます。使用中のものは残してください。'],['review','更新から30日以上経ったログやキャッシュ、ダウンロード直下のインストーラーや圧縮ファイルなども候補に表示します。必要性を確認し、1件ずつ追加してください。'],['protect','システム領域やアプリ設定、保護項目を含むフォルダーなどは整理できません。']].map(([k,v])=>'<div class="dl-explain">'+badge(k)+'<div class="dl-caption">'+v+'</div></div>').join('')+
     note('＋ でリストに追加。トレイで確認してからごみ箱へ移します。'+(mac?'ホーム外は閲覧専用です。':'外付けのリムーバブルドライブは閲覧専用です。'));
  }

  function row(n){
    const label='<span class="dl-rowtext"><span class="dl-name">'+esc(n.name)+'</span><span class="dl-caption">'+esc(n.tip)+'</span></span>';
    const end='<span class="dl-size">'+pretty(n.size)+'</span>'+
      '<span class="dl-verdict" data-tooltip="'+tips[n.kind]+'" aria-hidden="true">'+symbol(n.kind)+'</span>';
    const text=itemIcon(n)+label+end;
    const button=doBtn('open',text,'dl-rowmain',idAttr(n)+' data-full="'+esc(n.name)+'" aria-label="'+esc(n.name+'、'+n.tip+'、'+pretty(n.size)+'、'+labels[n.kind])+'"');
    const extra=panel==='basket'?tool('toggle','close','整理リストから外す',idAttr(n),'dl-remove'):stageBtn(n);
    return '<div class="dl-row" data-row="'+n.id+'">'+button+extra+'</div>';
  }
  const pageMode=()=>['list','other','basket','safe'].includes(panel);
  const sendPage=()=>post('page',{id:Number(current.id),mode:panel,sort,page:pageIndex,filter,group:panel==='safe'?candidateGroup:0});
  const batchIds=rows=>rows.filter(n=>n.kind==='safe'&&n.can&&!chosen(n)).map(n=>Number(n.id));
  function groupPicker(){
    return '<div class="dl-groups" role="group" aria-label="候補の種類">'+candidateGroups.map((name,i)=>
      doBtn('group',name,'','data-id="'+i+'" aria-pressed="'+(i===candidateGroup)+'"')).join('')+'</div>';
  }
  function showSide(){
    if(picked){side.innerHTML=detail(picked);return}
    if(panel==='map'){side.innerHTML='';return}
    if(panel==='stats'){side.innerHTML=stats();return}
    if(panel==='help'){side.innerHTML=help();return}
    if(!pageData||pageData.mode!==panel){side.innerHTML='';return}
    const p=pageData;
    const pos=$('.dl-scroll')?.scrollTop||0;
    const search=document.activeElement?.id==='filter';
    const selection=search?document.activeElement.selectionStart:0;
    let buttons='',intro='',title='',empty='項目なし';
    const sorter=actionBtn('sort','sort','並べ替え','aria-expanded="'+(menu==='sort')+'"')+(menu==='sort'?'<div class="dl-menu dl-sortmenu">'+['容量順','名前順','削除候補を優先'].map((x,i)=>doBtn('order',x+spacer+(i===sort?icon('check',15):''),'','data-id="'+i+'"')).join('')+'</div>':'');
    if(panel==='basket'){
      title='整理リスト';
      empty='＋ で項目を追加できます';
      if(info.staged.length){
        buttons=tool('clear','clearAll','リストからすべて外す','','dl-remove')+tool('recycle','trash','確認してごみ箱へ移動','','dl-red');
        intro='<div class="dl-overview">'+count(p.total)+' 件'+spacer+'<strong>'+pretty(info.stagedSize)+'</strong></div>';
      }
    }else if(panel==='safe'){
      title='削除候補';
      empty=candidateGroup?'この種類の候補はありません。':'更新から30日以上経った候補はありません。';
      if(mac&&!info.downloadsScanned&&candidateGroup===3)empty='ダウンロードを調べるには、⌘O で「ダウンロード」を選択してください。';
      buttons=actionBtn('help','help','判定の基準')+(batchIds(p.rows).length?tool('addPage','addAll','このページの緑のチェックだけを追加'):'');
      if(info.candidateCount)intro=groupPicker()+'<div class="dl-overview" aria-live="polite">更新から30日以上 ・ '+count(p.total)+' 件'+spacer+'<strong>'+pretty(p.groupSize)+'</strong></div>';
    }else{
      title=panel==='list'?'内訳':'その他';
      buttons=sorter+actionBtn('help','help','使い方と判定基準')+actionBtn('reveal','folder',revealLabel,idAttr(current))+stageBtn(current);
      if(panel==='list'&&prevChild())intro+=explain(current);
      if(p.total>9||filter)intro+='<label class="dl-search">'+icon('scan',17)+'<input id="filter" type="search" maxlength="255" placeholder="この階層を検索" aria-label="この階層を検索" value="'+esc(filter)+'"></label>';
    }
    const list=p.rows.length?'<div class="dl-scroll dl-detailrows">'+p.rows.map(row).join('')+'</div>':'<div class="dl-empty">'+icon(panel==='basket'?'tray':'folder',30)+'<span>'+(filter?'該当なし':empty)+'</span></div>';
    const pager=p.pages<=1?'':'<div class="dl-pager">'+actionBtn('prev','back','前のページ',p.page===0?'disabled':'')+(p.page+1)+' / '+count(p.pages)+actionBtn('next','next','次のページ',p.page===p.pages-1?'disabled':'')+'</div>';
    const key=(panel==='list'||panel==='other')&&p.rows.length?legend:'';
    side.innerHTML=topLine(title,buttons)+intro+list+pager+key+(panel==='basket'&&info.staged.length?note('移動前に対象を確認します。ごみ箱を空にするまで空き容量は増えません。'):'');
    if($('.dl-scroll'))$('.dl-scroll').scrollTop=pos;
    if(search&&$('#filter')){$('#filter').focus();$('#filter').setSelectionRange(selection,selection)}
  }
  function showFoot(){
    const change=info.stagedSize;
    const after=pretty(Math.min(info.free+change,info.capacity));
    const prefix='選択分';
    const same=after===pretty(info.free);
    const shownInPanel=!picked&&panel==='basket';
    foot.innerHTML=!change||(same&&shownInPanel)?'':same?'<span>'+prefix+'の容量</span><b>'+pretty(change)+'</b>':'<span>'+prefix+'を整理後の空き容量（概算）</span><span>'+pretty(info.free)+'</span>'+icon('arrow',15)+'<b>'+after+'</b>';
  }
  function mark(n){
    const match=groupOf(n);
    all('[data-sector]').forEach(g=>{
      const hit=!!match&&g.dataset.sector===match.id;
      g.classList.toggle('dl-hit',hit);
      g.classList.toggle('dl-fade',!!match&&!hit);
      [...g.children].forEach(p=>p.classList.toggle('dl-subfade',hit&&n.id!==match.id&&p.dataset.node!==n.id&&p.dataset.node!==match.id));
    });
    all('[data-row]').forEach(r=>{
      const hit=!!n&&(r.dataset.row===n.id||r.dataset.row===match?.id);
      r.classList.toggle('dl-lit',hit);r.classList.toggle('dl-quiet',!!match&&!hit);
    });
  }
  function light(n){
    if(!info||busy||finishMotion)return;
    n=n||picked;
    if(hoverId===(n?.id||''))return;
    hoverId=n?.id||'';mark(n);center(n);
  }
  let savedListTop=0;
  function render(){
    hideTip();
    $('.dl-exit')?.remove();
    if(!info){startScreen();return}
    const wasOpen=app.classList.contains('dl-open'),before=dial.getBoundingClientRect();
    const changed=!lastScene||lastScene.parent.id!==current.id;
    const scene=current.children.length?model(current):null,opened=openNow();
    if(finishMotion)finishMotion();
    if(wasOpen&&!opened)leavePanel();
    if(wasOpen!==opened||busy||!lastScene)dial.getAnimations().forEach(a=>a.cancel());
    if(picked&&side.dataset.view!=='detail')savedListTop=side.querySelector('.dl-scroll')?.scrollTop||0;
    app.classList.toggle('dl-open',opened);
    showLocation();showSide();showFoot();
    if(!picked&&side.dataset.view==='detail'&&side.querySelector('.dl-scroll'))side.querySelector('.dl-scroll').scrollTop=savedListTop;
    const after=dial.getBoundingClientRect();
    hoverId=picked?.id||'';
    chart.setAttribute('viewBox','-250 -250 500 500');
    chart.setAttribute('aria-label',current.name+' '+pretty(current.size));
    names.innerHTML=opened||!scene?'':labelsFor(scene);
    center(picked,false);
    if(!scene)chart.innerHTML='<circle r="192" fill="none" stroke="var(--soft)" stroke-width="62"/>';
    else if(changed)transition(scene,lastScene);else drawStill(scene);
    if(!finishMotion)mark(picked);
    if(changed||wasOpen!==opened){
      if(!opened)play(names,[{opacity:0},{opacity:1}],330,changed?320:215);
      play(mid.firstElementChild,[{opacity:0,transform:'translateY(6px)'},{opacity:1,transform:'none'}],345,changed?95:0);
    }
    if(wasOpen!==opened)moveDisk(before,after);
    const shown=opened?(picked?'detail':panel):'';
    if(shown&&side.dataset.view!==shown)enterPanel(side.dataset.view,shown);
    side.dataset.view=shown;
    lastScene=scene;
    $('#dl-announce').textContent=(picked?.name||side.querySelector('h2')?.textContent||current.name)+' '+pretty((picked||current).size);
    if(pendingFocus){
      const target=all('[data-act="'+pendingFocus+'"]').find(el=>el.offsetWidth);
      (target||view).focus({preventScroll:true});pendingFocus=null;
    }
  }
  function normalize(n,deep=false){
    if(n.kind==='review'&&reasons[n.reason]){
      const [tip,note]=reasons[n.reason];
      n.tip=tip;
      n.detail='最終更新から30日以上経っています。'+note;
    }
    if(n.dir&&n.facts){
      const caption=folderCaption(n);
      if(caption){n.tip=caption.tip;n.detail=caption.detail}
      delete n.facts;
    }
    n.id=String(n.id);dict.set(n.id,n);
    if(deep&&n.children){
      const arr=n.children.filter(child=>child.size>0);
      n.children=arr;
      arr.forEach(x=>normalize(x,true));
    }
    return n;
  }
  function setPanel(name){
    if(name==='safe'&&panel!=='help')candidateGroup=0;
    picked=null;panel=name;menu='';pageIndex=0;pageData=null;
    clearTimeout(waitSearch);filter='';sort=0;
    if(pageMode())sendPage();else render();
  }
  function goTo(id,mode='map'){
    clearTimeout(waitSearch);lastPanel=mode;
    post('view',{id:Number(id)});
  }
  // A driver can deliver both a browser command and a side-button release.
  // Coalesce the second signal but allow fast repeated clicks of one kind.
  let lastBackSource='',lastBackAt=-Infinity;
  function parentFromInput(source){
    if(sheet.open||busy||!info||!prevChild())return;
    const now=performance.now();
    if(source!==lastBackSource&&now-lastBackAt<120)return;
    lastBackSource=source;lastBackAt=now;
    menu='';hideTip();goTo(current.parent);
  }
  function back(){
    if(picked){picked=null;render();return}
    if(panel==='help'){setPanel(helpOrigin);return}
    if(panel!=='map'){setPanel('map');return}
    if(prevChild())goTo(current.parent);
  }
  const updateButton=$('.dl-update'),sheet=$('#dl-updates'),updateGo=$('#dl-update-go');
  const updateClose=$('#dl-update-close'),updateLater=$('#dl-update-later'),updateNotes=$('#dl-update-notes');
  let update=null,announced='';
  function renderUpdate(){
    if(!update)return;
    const {status,current,latest,bytes,installed,text,percent}=update;
    const available=status==='available',downloading=status==='downloading',installing=status==='installing';
    const blocked=mac&&status==='blocked';
    const working=downloading||installing,ready=available&&!busy&&!info?.staged?.length;
    updateButton.hidden=false;
    updateButton.classList.toggle('dl-new',available);
    updateButton.setAttribute('aria-label',available?'DiskLens '+latest+' に更新できます':'ソフトウェアアップデート');
    if(available&&announced!==latest&&!busy&&!sheet.open){
      announced=latest;
      message('DiskLens '+latest+' に更新できます。右上の更新アイコンをご確認ください。');
    }
    $('#dl-version').textContent='DiskLens '+current;
    let title='',body=text;
    if(available){
      title='DiskLens '+latest+' が利用できます';
      if(busy)body='スキャンや整理が完了してから更新できます。';
      else if(info?.staged?.length)body='整理リストを空にしてから更新してください。';
      else if(!body)body=mac||installed?'更新をダウンロードして、DiskLens を再起動します。':
          'インストール版に切り替えて起動します。現在のポータブル版はそのまま残ります。';
    }else if(status==='current'){
      title='最新バージョンです';
      body='';
    }else if(downloading){
      title=percent===100?'更新ファイルを確認中':'ダウンロード中';
      body=percent+'%  ·  '+pretty(bytes);
    }else if(installing){
      title=mac?'アップデート中':'アップデートを開始します';
      body='完了後に DiskLens を再起動します。';
    }else if(blocked){
      title='自動更新を中止しました';
      body='macOS が DiskLens '+latest+' の安全性を確認できませんでした。今のバージョン（'+current+'）を引き続き使えます。';
    }else if(status==='error'){
      title=mac&&latest?'アップデートできませんでした':'更新を確認できませんでした';
    }else{
      title='アップデートを確認中…';
      body='GitHub の最新リリースを確認しています。';
    }
    $('#dl-update-title').textContent=title;
    $('#dl-update-message').textContent=body;
    $('#dl-update-message').hidden=!body;
    const bar=$('#dl-update-progress');
    bar.hidden=!downloading;
    bar.value=percent||0;
    updateClose.hidden=working;
    updateNotes.hidden=working;
    if(mac)updateNotes.firstChild.textContent=blocked?'Apple の案内を見る':'GitHub で詳細を見る';
    updateLater.hidden=installing;
    updateLater.textContent=downloading?'ダウンロードを中止':available?'後で':'閉じる';
    updateGo.hidden=working||status==='checking';
    updateGo.disabled=available&&!ready;
    updateGo.textContent=available?(mac||installed?'更新して再起動':'インストール版に更新'):'再確認';
  }
  sheet.addEventListener('click',e=>{
    e.stopPropagation();
    const b=e.target.closest('button');
    if(!b||b.disabled)return;
    if(b===updateGo){
      const apply=update.status==='available';
      updateGo.disabled=true;
      post(apply?'updateApply':'updateCheck',{mode:update.latest});
    }else if(b===updateNotes)post(mac&&update.status==='blocked'?'updateLaunchHelp':'updateNotes');
    else if(update.status==='downloading')post('updateCancel');
    else if(update.status!=='installing')sheet.close();
  });
  sheet.addEventListener('cancel',e=>{
    if(update.status==='downloading'||update.status==='installing')e.preventDefault();
  });
  sheet.addEventListener('close',()=>{hideTip();updateButton.focus({preventScroll:true})});
  web.addEventListener('message',ev=>{
    const r=ev.data;
    if(r.type==='parent'){
      parentFromInput('native');
    }else if(r.type==='update'){
      update=r;renderUpdate();
    }else if(r.type==='ready'||r.type==='drives'){
      drives=r.drives;selected=drives.find(x=>x.id===(selected?.id||r.system))||drives[0]||null;
      if(r.type==='ready'&&!r.startup)startScreen();else showLocation();
    }else if(['scanning','checking','moving'].includes(r.type)){
      toast.hidden=true;busy=true;scanning=r.type!=='moving';
      startScreen(r.type,r.path,r.incremental);
    }else if(r.type==='incremental'&&scanning){
      const phase=$('.dl-phase');
      if(phase&&!stopping)phase.textContent=$('#dl-announce').textContent='差分スキャン中';
    }else if(r.type==='progress'){
      updateProgress(r);
    }else if(r.type==='view'){
      clearTimeout(estimateTimeout);
      const reset=info?.token!==r.info.token;
      busy=false;scanning=false;info=r.info;dict.clear();
      if(reset){
        lastScene=null;lastPanel='map';
        selected=drives.find(x=>x.id===(mac?info.root:info.root.slice(0,3)))||selected;
      }
      current=normalize(r.node,true);
      ancestors=r.ancestors||[];
      setPanel(!current.children.length?'list':lastPanel||'map');lastPanel='map';
    }else if(r.type==='page'){
      if(panel!==r.mode||r.info.token!==info?.token||(panel==='safe'&&r.group!==candidateGroup))return;
      const focusGroup=document.activeElement?.dataset.act==='group';
      info=r.info;pageData=r;pageIndex=r.page;
      r.rows.forEach(n=>normalize(n));
      if(side.dataset.view===panel&&!picked&&lastScene?.parent===current){
        showSide();showLocation();showFoot();light(null);
      }else render();
      if(focusGroup)$('.dl-groups [aria-pressed=true]')?.focus({preventScroll:true});
    }else if(r.type==='staged'){
      info=r.info;
      if(picked&&panel==='basket'&&!chosen(picked))picked=null;
      if(pageMode()&&!picked)sendPage();else render();
      play($('.dl-tray'),[{transform:'scale(1)'},{transform:'scale(1.12)'},{transform:'scale(1)'}],260);
    }else if(r.type==='invalidate'){
      info=current=picked=null;panel='map';lastScene=null;dict.clear();pageData=null;
    }else if(r.type==='error'||r.type==='cancelled'){
      clearTimeout(estimateTimeout);
      busy=false;scanning=false;render();message(r.type==='error'?r.text:'中止しました');
    }else if(r.type==='notice')message(r.text);
  });

  function onSearch(e){
    if(e.target.id!=='filter'||e.isComposing)return;
    filter=e.target.value;pageIndex=0;
    clearTimeout(waitSearch);waitSearch=setTimeout(()=>{if(pageMode()&&!picked)sendPage()},220);
  }
  app.addEventListener('input',onSearch);
  app.addEventListener('compositionend',onSearch);
  app.addEventListener('click',e=>{
    hideTip();
    if(e.target.closest('.dl-address-popup')&&!e.target.closest('button'))return;
    const b=e.target.closest('[data-act],[data-node]');
    if(!b){
      if(menu==='path'){dismissPath();return}
      if(menu){menu='';showLocation();showSide()}
      return;
    }
    const {act='open',id=b.dataset.node}=b.dataset, n=dict.get(id);
    if(act==='path'){
      if(menu==='path'){dismissPath(!e.detail);return}
      if(menu==='sort'){menu='';showSide()}
      menu='path';showLocation();
      if(!e.detail)$('.dl-complete textarea')?.focus({preventScroll:true});
      return;
    }
    if(act==='copy-path'){copyPath();return}
    if(menu==='path')dismissPath();
    if(act==='updates'&&update){
      if(menu){menu='';showLocation();showSide()}
      toast.hidden=true;announced=update.latest;
      renderUpdate();
      sheet.showModal();
      updateLater.focus({preventScroll:true});
      play(sheet,[{opacity:0,transform:'scale(.97)'},{opacity:1,transform:'none'}],180);
      return;
    }
    if(busy){if(act==='cancel')cancelWork();return}
    const old=menu;menu='';
    if(old){showLocation();if(old==='sort')showSide()}
    if(act==='drives'){if(old!=='drives'){menu='drives';post('drives')}return}
    if(act==='drive'){
      const d=drives[Number(id)];
      if(!d)return;
      if(!info){selected=d;startScreen()}else post('scan',{drive:d.id});
      return;
    }
    if(mac&&act==='saveFolders'){post('saveFolders');return}
    if(mac&&act==='forgetFolder'){post('forgetFolder',{id:Number(id)});return}
    if(act==='folder'){post('folder');return}
    if(act==='start'){if(selected)post('scan',{drive:selected.id});return}
    if(!info)return;
    switch(act){
      case 'rescan':post('refresh',{mode:e.shiftKey?'full':'auto'});break;
      case 'ancestor':
        if(ancestors.some(x=>String(x.id)===id))goTo(id);
        break;
      case 'parent':if(prevChild())goTo(current.parent);break;
      case 'help':helpOrigin=panel;setPanel('help');break;
      case 'stats':case 'safe':case 'basket':
        setPanel(panel===act&&!picked?'map':act);break;
      case 'list':setPanel(openNow()?'map':'list');break;
      case 'open':
        if(!n)return;
        if(n.more){goTo(n.owner,'other');return}
        if(e.detail===0)pendingFocus=n.dir?'parent':'back';
        if(n.dir&&panel!=='basket')goTo(n.id);
        else{picked=n;render()}
        break;
      case 'back':back();break;
      case 'sort':menu=old==='sort'?'':'sort';showSide();break;
      case 'order':sort=Number(id);pageIndex=0;sendPage();break;
      case 'group':
        if(panel!=='safe'||candidateGroup===Number(id))return;
        candidateGroup=Number(id);pageIndex=0;
        if($('.dl-scroll'))$('.dl-scroll').scrollTop=0;
        sendPage();break;
      case 'prev':case 'next':
        pageIndex+=act==='next'?1:-1;
        if($('.dl-scroll'))$('.dl-scroll').scrollTop=0;
        sendPage();break;
      case 'toggle':post('toggle',{id:Number(id)});break;
      case 'reveal':post('reveal',{id:Number(id)});break;
      case 'addPage':if(panel==='safe'&&pageData?.group===candidateGroup)post('addPage',{ids:batchIds(pageData.rows)});break;
      case 'clear':if(panel==='basket')post('clear');break;
      case 'recycle':if(panel==='basket'&&!picked)post('recycle');break;
    }
  });
  app.addEventListener('pointermove',e=>{
    if(e.pointerType==='touch')return;
    if(sheet.open)return;
    const button=e.target.closest('#dl-core-status,.dl-verdict,button');
    showTip(button?.classList.contains('dl-core')&&!e.target.closest('.dl-return')?null:button);
    if(menu||busy||!info||button?.id==='dl-core-status')return;
    const m=e.target.closest('[data-node],[data-row]');
    light(m?dict.get(m.dataset.node||m.dataset.row):null);
  });
  app.addEventListener('pointerleave',()=>{light(null);hideTip()});
  app.addEventListener('focusin',e=>{
    if(sheet.open)return;
    if(!e.target.matches(':focus-visible'))return;
    showTip(e.target.closest('button'),true);
    const r=e.target.closest('[data-row]');
    if(r)light(dict.get(r.dataset.row));
  });
  app.addEventListener('focusout',e=>{if(e.target.closest('[data-row]'))light(null);hideTip()});
  app.addEventListener('focusin',e=>{
    if(menu==='path'&&!locationBox.contains(e.target))dismissPath();
  });
  document.addEventListener('scroll',hideTip,true);
  document.addEventListener('mouseup',e=>{
    if(e.button!==3)return;
    e.preventDefault();parentFromInput('mouse');
  },true);
  document.addEventListener('auxclick',e=>{if(e.button===3)e.preventDefault()},true);
  document.addEventListener('keydown',e=>{
    const backKey=e.key==='BrowserBack'||(e.altKey&&e.key==='ArrowLeft')||
      (mac&&e.metaKey&&(e.code==='BracketLeft'||e.key==='['||
        (e.key==='ArrowLeft'&&!e.target.matches?.('input,textarea'))));
    if(backKey&&!e.isComposing){
      e.preventDefault();
      if(!e.repeat)parentFromInput('key');
      return;
    }
    if(sheet.open){if(e.key==='F5'||e.key==='Backspace')e.preventDefault();return}
    if((mac?e.metaKey:e.altKey)&&e.key==='ArrowUp'&&!e.isComposing&&!busy&&info&&prevChild()){
      e.preventDefault();menu='';hideTip();
      if(!e.repeat)goTo(current.parent);
      return;
    }
    if(e.key==='Escape'){
      hideTip();
      if(menu==='path'){dismissPath(true);return}
      if(busy){cancelWork();return}
      if(menu){menu='';showLocation();showSide();return}
      if(e.target.id==='filter'&&e.target.value)return;
      if(info)back();
    }else if(e.key==='Backspace'&&!e.target.matches?.('input,textarea')&&!busy&&info){e.preventDefault();back()}
    else if(e.key==='F5'&&!busy&&info){e.preventDefault();post('refresh',{mode:e.shiftKey?'full':'auto'})}
  });
  reduce.addEventListener('change',()=>{
    if(reduce.matches){finishMotion?.();app.getAnimations({subtree:true}).forEach(a=>a.cancel())}
  });
  post('ready');
})();
