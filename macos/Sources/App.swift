import AppKit
import WebKit

#if !TESTING
@main
struct DiskLensMain {
    @MainActor static func main() {
        let app=NSApplication.shared, controller=AppController()
        app.setActivationPolicy(.regular)
        app.delegate=controller
        withExtendedLifetime(controller){app.run()}
    }
}
#endif

@MainActor final class AppController: NSObject, NSApplicationDelegate, NSWindowDelegate, WKScriptMessageHandler, WKNavigationDelegate {
    var window: NSWindow!
    var web: WKWebView!
    var model: Browser?
    var activity: StopFlag?
    var moving=false
    var ready=false
    var testRoot: String?
    var onReady: (() -> Void)?
    private let worker=DispatchQueue(label:"DiskLens.Scan",qos:.userInitiated)
    private var lastListings:ListingCache.Store?
    private var folders=[SavedFolder]()
    private var folderStoreError=false
    private let folderStore=FolderStore.local
    private var sideButtonMonitor:Any?
    lazy var updates=MacUpdates { [weak self] event in self?.send(event) }

    func applicationDidFinishLaunching(_ notification: Notification) {
        configureMenus()
        let config=WKWebViewConfiguration()
        config.websiteDataStore = .nonPersistent()
        config.userContentController.add(self,name:"disklens")
        config.preferences.javaScriptCanOpenWindowsAutomatically=false
        let style:NSWindow.StyleMask=[.titled,.closable,.miniaturizable]
        var area=NSRect(x:0,y:0,width:1120,height:760)
        if let frame=NSScreen.main?.visibleFrame {
            let available=NSWindow.contentRect(forFrameRect:frame,styleMask:style)
            area.size.width=min(area.width,available.width)
            area.size.height=min(area.height,available.height)
        }
        window=NSWindow(contentRect:area,styleMask:style,backing:.buffered,defer:false)
        window.delegate=self
        window.title="DiskLens"
        window.contentMinSize=area.size
        window.contentMaxSize=area.size
        window.collectionBehavior=[.fullScreenNone]
        window.standardWindowButton(.zoomButton)?.isEnabled=false
        window.isRestorable=false
        window.isReleasedWhenClosed=false
        web=WKWebView(frame:area,configuration:config)
        web.navigationDelegate=self
        web.allowsBackForwardNavigationGestures=false
        window.contentView=web
        sideButtonMonitor=NSEvent.addLocalMonitorForEvents(matching:.otherMouseUp){ [weak self] event in
            guard let self=self,event.window===self.window,event.buttonNumber==3 else {return event}
            if self.window.attachedSheet==nil && self.activity==nil && !self.moving {
                self.send(["type":"parent"])
            }
            return nil
        }
        window.center()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps:true)
        guard let file=Bundle.main.url(forResource:"interface",withExtension:"html"),
              let page=try? String(contentsOf:file,encoding:.utf8) else {fail("画面を読み込めません。アプリを入れ直してください。"); return}
        web.loadHTMLString(page,baseURL:nil)
    }
    func windowShouldClose(_ sender:NSWindow)->Bool {!updates.installing}
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {true}
    func applicationWillTerminate(_ notification:Notification) {
        if let monitor=sideButtonMonitor {NSEvent.removeMonitor(monitor)}
    }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if moving || updates.installing {return .terminateCancel}
        activity?.cancel()
        return .terminateNow
    }
    func applicationShouldHandleReopen(_ sender: NSApplication,hasVisibleWindows flag: Bool) -> Bool {
        window.makeKeyAndOrderFront(nil); return true
    }
    func webView(_ webView: WKWebView,decidePolicyFor action: WKNavigationAction,decisionHandler: @escaping (WKNavigationActionPolicy)->Void) {
        decisionHandler(action.request.url?.absoluteString=="about:blank" && !ready ? .allow:.cancel)
    }
    func send(_ event: Payload) {
        web.callAsyncJavaScript("window.dispatchEvent(new MessageEvent('disklens',{data:payload}));",
            arguments:["payload":event],in:nil,in:.page,completionHandler:nil)
    }
    func fail(_ message: String) {
        let a=NSAlert();a.messageText=message;a.runModal()
    }
    func userContentController(_ userContentController: WKUserContentController,didReceive message: WKScriptMessage) {
        guard message.webView===web,message.frameInfo.isMainFrame,
              let string=message.body as? String,string.utf8.count<16384,
              let q=try? JSONDecoder().decode(Query.self,from:Data(string.utf8)) else {return}
        handle(q)
    }
    func handle(_ q: Query) {
        if q.action=="ready" {
            if ready {return}
            ready=true
            send(["type":"ready","drives":volumes(),"system":home,"startup":true])
            if let test=testRoot {scan(test);return}
            updates.start()
            do {folders=try folderStore.load()} catch {folderStoreError=true}
            scan(folders.isEmpty ? ScanAccess.startupRoot(UserDefaults.standard.string(forKey:"ScanRoot")) : home)
            return
        }
        if q.action=="cancel" {if !moving {activity?.cancel()};return}
        if q.action=="updateNotes" {updates.showNotes();return}
        if q.action=="updateLaunchHelp" {updates.showLaunchHelp();return}
        if q.action=="updateCheck" {updates.check();return}
        if q.action=="updateCancel" {updates.cancel();return}
        guard ready,activity==nil,!moving,!updates.applying else {return}
        if q.action=="updateApply" {
            if model?.staged.isEmpty != false,window.attachedSheet==nil {updates.fetch(q.mode)}
            return
        }
        if q.action=="drives" {send(["type":"drives","system":home,"drives":volumes()]);return}
        if q.action=="folder" {chooseFolder();return}
        if q.action=="saveFolders" {chooseSavedFolders();return}
        if q.action=="scan" {
            guard let path=q.drive,volumes().contains(where:{$0["id"] as? String == path}) else {return}
            if confirmScan(){scan(path)}
            return
        }
        guard let browser=model,q.token==browser.scan.token else {return}
        do {
            switch q.action {
            case "forgetFolder": if let index=q.id {forgetFolder(index)}
            case "refresh": if confirmScan(){scan(browser.scan.root,force:q.mode=="full")}
            case "page": send(try browser.page(q))
            case "view": send(try browser.view(try browser.item(q.id).id))
            case "reveal":
                let item=try browser.item(q.id)
                NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath:browser.scan.path(item.id))])
            case "toggle","clear","addPage":
                if q.action=="toggle" {try browser.toggle(try browser.item(q.id).id)}
                else if q.action=="clear" {browser.clear()}
                else {try browser.addPage(q.ids ?? [])}
                send(["type":"staged","info":browser.info])
            case "recycle": recycle(browser)
            default: break
            }
        }catch{send(["type":"error","text":error.localizedDescription])}
    }
    func confirmScan()->Bool {
        guard let current=model,!current.staged.isEmpty else {return true}
        let alert=NSAlert()
        alert.messageText="再スキャンしますか？"
        alert.informativeText="整理リストは空になります。元のファイルは変更されません。"
        alert.addButton(withTitle:"キャンセル")
        alert.addButton(withTitle:"再スキャン")
        return alert.runModal() == .alertSecondButtonReturn
    }
    @objc func chooseFolder(){
        guard ready,activity==nil,!moving,!updates.applying,window.attachedSheet==nil else {return}
        let panel=NSOpenPanel()
        panel.canChooseFiles=false;panel.canChooseDirectories=true;panel.allowsMultipleSelection=false
        panel.prompt="スキャン"
        panel.beginSheetModal(for:window){ [weak self] result in
            guard let self=self,result == .OK,let url=panel.url,self.confirmScan() else {return}
            self.scan(url.path)
        }
    }
    @objc func chooseSavedFolders(){
        guard ready,activity==nil,!moving,!updates.applying,window.attachedSheet==nil else {return}
        let panel=NSOpenPanel()
        panel.canChooseFiles=false;panel.canChooseDirectories=true;panel.allowsMultipleSelection=true
        panel.directoryURL=URL(fileURLWithPath:home,isDirectory:true)
        panel.prompt="自動スキャンに追加"
        panel.message="⌘を押しながら複数選択できます。選んだフォルダをこのMacに記憶し、次回からもホームに読み取り専用で追加します。"
        panel.beginSheetModal(for:window){ [weak self] result in
            guard let self=self,result == .OK,!panel.urls.isEmpty else {return}
            do {
                let next=try FolderStore.adding(panel.urls,to:self.folders)
                if self.folderStoreError {
                    let alert=NSAlert()
                    alert.messageText="以前のフォルダ登録を読み込めませんでした。"
                    alert.informativeText="選んだフォルダで登録を作り直しますか？ ファイルは削除されません。"
                    alert.addButton(withTitle:"キャンセル");alert.addButton(withTitle:"作り直す")
                    guard alert.runModal() == .alertSecondButtonReturn else {return}
                }
                self.replaceFolders(next)
            } catch {self.fail("登録できませんでした。"+error.localizedDescription)}
        }
    }
    private func forgetFolder(_ index:Int){
        guard folders.indices.contains(index),window.attachedSheet==nil else {return}
        let alert=NSAlert()
        alert.messageText="自動スキャンの登録を解除しますか？"
        alert.informativeText=folders[index].path+"\n\nフォルダやファイルは削除されません。通常のスキャン範囲にある項目は引き続き集計します。"
        alert.addButton(withTitle:"キャンセル");alert.addButton(withTitle:"登録を解除")
        guard alert.runModal() == .alertSecondButtonReturn else {return}
        var next=folders
        next.remove(at:index)
        replaceFolders(next)
    }
    private func replaceFolders(_ next:[SavedFolder]){
        guard activity==nil,!moving,!updates.applying,confirmScan() else {return}
        do {try folderStore.save(next)}
        catch {fail("フォルダの登録を保存できませんでした。");return}
        folders=next;folderStoreError=false
        model=nil
        send(["type":"invalidate"])
        scan(home)
    }
    func scan(_ path: String,force: Bool=false){
        guard activity==nil,!moving else {return}
        guard !MediaLibrary.contains(path) else {send(["type":"error","text":MediaLibrary.message]);return}
        let job=StopFlag(), target=canonical(path)
        guard !MediaLibrary.contains(target) else {send(["type":"error","text":MediaLibrary.message]);return}
        activity=job
        send(["type":"scanning","path":target,"incremental":false])
        let useCache=testRoot==nil
        let memory=force ? nil:lastListings
        let saved=folders
        worker.async {
            let result=Scan(root:target,stop:job,saved:saved,includeSaved:target==home)
            do{
                if useCache {result.cache=ListingCache.open(target,force:force,memory:memory)}
                if result.cache?.incremental==true {
                    DispatchQueue.main.async {if self.activity===job {self.send(["type":"incremental"])}}
                }
                result.progress={ report in
                    DispatchQueue.main.async {if self.activity===job {self.send(report)}}
                }
                try result.build()
                let cache=result.cache;result.cache=nil
                let snapshot=cache?.current
                let model=Browser(result)
                let initial=try model.view(0)
                DispatchQueue.main.async {
                    guard self.activity===job else {return}
                    self.activity=nil
                    if (try? job.check())==nil {self.send(["type":"cancelled"]);return}
                    if useCache && result.savedFolders != saved {
                        do {try self.folderStore.save(result.savedFolders);self.folders=result.savedFolders}
                        catch {self.send(["type":"notice","text":"フォルダのアクセス情報を更新できませんでした。"])}
                    }
                    self.model=model
                    self.lastListings=snapshot
                    if useCache {UserDefaults.standard.set(target,forKey:"ScanRoot")}
                    self.send(initial)
                    if self.folderStoreError {self.send(["type":"notice","text":"登録を読み込めませんでした。⇧⌘O でフォルダを選び直せます。"])}
                    self.onReady?()
                }
                if (try? job.check()) != nil {try? cache?.save()}
            }catch{
                DispatchQueue.main.async {
                    self.activity=nil
                    if error is CancellationError {self.send(["type":"cancelled"])}
                    else {self.send(["type":"error","text":error.localizedDescription])}
                }
            }
        }
    }

    func recycle(_ browser: Browser) {
        let ids=browser.staged, tree=browser.scan
        guard !ids.isEmpty else {return}
        let alert=NSAlert()
        alert.alertStyle = .warning
        alert.messageText="\(ids.count) 項目をゴミ箱に移動しますか？"
        alert.informativeText="フォルダ内のファイルも移動します。同期中の場所では、ほかの端末にも変更が反映されることがあります。"
        let area=NSScrollView(frame:NSRect(x:0,y:0,width:384,height:145))
        let list=NSTextView(frame:area.bounds)
        list.isEditable=false;list.isSelectable=true;list.font=NSFont.systemFont(ofSize:12)
        list.string=ids.map{tree.path($0)}.joined(separator:"\n\n")
        list.autoresizingMask=[.width];list.isVerticallyResizable=true
        area.documentView=list;area.hasVerticalScroller=true
        alert.accessoryView=area
        alert.addButton(withTitle:"キャンセル")
        let ok=alert.addButton(withTitle:"ゴミ箱に移動")
        ok.hasDestructiveAction=true
        guard alert.runModal() == .alertSecondButtonReturn else {return}
        let check=StopFlag()
        activity=check
        send(["type":"checking"])
        worker.async {
            do {
                for id in ids {_ = try tree.verifiedURL(id,check:check)}
                DispatchQueue.main.async {
                    guard (try? check.check()) != nil else {self.activity=nil;self.send(["type":"cancelled"]);return}
                    self.moving=true
                    self.send(["type":"moving"])
                    self.worker.async {
                        var completed=0
                        for id in ids {
                            do {
                                let url=try tree.verifiedURL(id,check:check)
                                try fm.trashItem(at:url,resultingItemURL:nil)
                                completed+=1
                            }catch{break}
                        }
                        let count=completed
                        DispatchQueue.main.async {
                            self.moving=false; self.activity=nil; self.model=nil
                            self.send(["type":"invalidate"])
                            self.scan(tree.root,force:true)
                            self.send(["type":"notice","text":count==ids.count ? "ゴミ箱に移動しました。" : "\(count) 件を移動しました。未処理の項目を確認してください。"])
                        }
                    }
                }
            }catch{
                DispatchQueue.main.async {
                    self.activity=nil
                    if error is CancellationError {self.send(["type":"cancelled"])}
                    else {self.send(["type":"error","text":"変更やアクセス制限を検出しました。移動を中止しました。"])}
                }
            }
        }
    }

    @objc func rescan(_ sender: NSMenuItem) {
        guard let m=model,activity==nil,!moving,!updates.applying,window.attachedSheet==nil,confirmScan() else {return}
        scan(m.scan.root,force:sender.tag==1)
    }
    @objc func updatePanel(){
        web.evaluateJavaScript("if(!document.querySelector('#dl-updates').open) document.querySelector('.dl-update').click()")
    }
    func configureMenus(){
        let bar=NSMenu()
        func section(_ title: String)->NSMenu {
            let item=NSMenuItem()
            let menu=NSMenu(title:title)
            item.submenu=menu;bar.addItem(item);return menu
        }
        let app=section("DiskLens")
        app.addItem(withTitle:"DiskLens について",action:#selector(NSApplication.orderFrontStandardAboutPanel(_:)),keyEquivalent:"")
        app.addItem(withTitle:"アップデートを確認…",action:#selector(updatePanel),keyEquivalent:",").target=self
        app.addItem(.separator())
        app.addItem(withTitle:"DiskLens を隠す",action:#selector(NSApplication.hide(_:)),keyEquivalent:"h")
        app.addItem(withTitle:"DiskLens を終了",action:#selector(NSApplication.terminate(_:)),keyEquivalent:"q")
        let file=section("ファイル")
        file.addItem(withTitle:"フォルダを選択…",action:#selector(chooseFolder),keyEquivalent:"o").target=self
        let remember=file.addItem(withTitle:"自動スキャンにフォルダを追加…",action:#selector(chooseSavedFolders),keyEquivalent:"o")
        remember.target=self;remember.keyEquivalentModifierMask=[.shift,.command]
        file.addItem(withTitle:"再スキャン",action:#selector(rescan(_:)),keyEquivalent:"r").target=self
        let full=file.addItem(withTitle:"全件スキャン",action:#selector(rescan(_:)),keyEquivalent:"r")
        full.target=self;full.tag=1;full.keyEquivalentModifierMask=[.shift,.command]
        file.addItem(withTitle:"ウインドウを閉じる",action:#selector(NSWindow.performClose(_:)),keyEquivalent:"w")
        let edit=section("編集")
        for (title,action,key) in [("カット","cut:","x"),("コピー","copy:","c"),("ペースト","paste:","v"),("すべてを選択","selectAll:","a")] {
            edit.addItem(withTitle:title,action:Selector(action),keyEquivalent:key)
        }
        let win=section("ウインドウ")
        win.addItem(withTitle:"しまう",action:#selector(NSWindow.performMiniaturize(_:)),keyEquivalent:"m")
        NSApp.windowsMenu=win;NSApp.mainMenu=bar
    }
}
