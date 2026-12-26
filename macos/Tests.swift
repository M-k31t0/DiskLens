import AppKit
import CoreServices
import CryptoKit
import WebKit

@main
struct MacChecks {
    static func expect(_ ok: Bool,_ label: String) throws {
        guard ok else {throw Failure("FAILED: "+label)}
        print("PASS: "+label)
    }
    static func put(_ path: String,_ count: Int) throws {
        let url=URL(fileURLWithPath:path)
        try fm.createDirectory(at:url.deletingLastPathComponent(),withIntermediateDirectories:true)
        try Data(repeating:0,count:count).write(to:url)
    }
    static func compareScans(_ base: String) throws {
        let root=base+"/Speed", file=URL(fileURLWithPath:base+"/speed-cache")
        let key=SymmetricKey(size:.bits256)
        for i in 0..<600 {
            let dir=root+"/set\(i/30)/folder\(i)"
            try fm.createDirectory(atPath:dir,withIntermediateDirectories:true)
            for n in 0..<40 {
                try Data(repeating:1,count:n+1).write(to:URL(fileURLWithPath:dir+"/画像\(n).jpg"))
            }
        }
        Thread.sleep(forTimeInterval:0.8)
        func now()->Double { ProcessInfo.processInfo.systemUptime }
        let t=now()
        let original=Scan(root:root)
        original.cache=ListingCache(root,file,key,"bench",true)
        try original.build()
        let full=now()-t
        let save=now()
        try original.cache!.save()
        print("PERF 24000 files full \(Int(full*1000)) ms, save \(Int((now()-save)*1000)) ms")
        for n in 0..<2 {
            if n==1 {
                try put(root+"/set4/folder124/画像1.jpg",3999)
                Thread.sleep(forTimeInterval:0.8)
            }
            let start=now()
            let delta=Scan(root:root)
            delta.cache=ListingCache(root,file,key,"bench",false)
            let loaded=now()
            try delta.build()
            print("PERF delta \(n) reload \(Int((loaded-start)*1000)) ms, total \(Int((now()-start)*1000)) ms, reused \(delta.reused)")
            let reference=Scan(root:root)
            try reference.build()
            let memoryStart=now()
            let repeatScan=Scan(root:root)
            repeatScan.cache=ListingCache(root,file,key,"bench",false,original.cache!.current)
            try repeatScan.build()
            print("PERF refresh \(n) total \(Int((now()-memoryStart)*1000)) ms, reused \(repeatScan.reused)")
            try expect(repeatScan.items[0].bytes==reference.items[0].bytes &&
                repeatScan.items[0].count==reference.items[0].count,"memory refresh agrees with full scan")
            try expect(delta.items.count==reference.items.count && delta.items[0].bytes==492000+n*3997 &&
                zip(delta.items,reference.items).allSatisfy{ a,b in
                    a.record==b.record && a.parent==b.parent && a.bytes==b.bytes && a.count==b.count &&
                    a.kind==b.kind && a.reason==b.reason && a.category==b.category && a.share==b.share &&
                    a.secondary==b.secondary && a.secondShare==b.secondShare && a.children==b.children
                },"all cached records and totals match full scan, pass \(n)")
        }
    }
    static func suggestions(_ base:String) throws {
        let root=base+"/Candidates"
        for name in ["test.tmp","app.log","trace.ips","preview.cache","saved.zip","setup.pkg","volume.dmg","movie.part","report.pdf"] {
            try put(root+"/"+name,1024)
        }
        let tree=Scan(root:root)
        try tree.build()
        try expect(tree.candidates.isEmpty,"ordinary folders do not supply downloads or cache candidates")
        // Exercise both location policies without writing to real user directories.
        for node in tree.items.dropFirst() {
            let r=node.record, ext=(r.name as NSString).pathExtension
            let inCache=["tmp","log","ips","cache"].contains(ext)
            let area:Area=inCache ? .cache:.ordinary
            let fresh=Suggestion.classify(r,ext,area:area,downloads:!inCache,cutoff:r.modified)
            let protected=Suggestion.classify(r,ext,area:.cloud,downloads:true,cutoff:Int64.max)
            try expect(fresh == .none && protected == .none,"exclude recent and protected files: "+ext)
            node.reason=Suggestion.classify(r,ext,area:area,downloads:!inCache,cutoff:Int64.max)
            if node.reason != .none { tree.candidates.append(node.id) }
        }
        let browser=Browser(tree)
        let results=try browser.page(Query(action:"page",id:0,mode:"safe",group:3))
        let diagnostics=try browser.page(Query(action:"page",id:0,mode:"safe",group:2))
        try expect(tree.candidates.count==8 && results["total"] as? Int == 4 &&
            results["groupSize"] as? Int64 == 4096 && diagnostics["total"] as? Int == 2,"separate downloads and diagnostic totals")
        try browser.addPage(tree.candidates)
        try expect(browser.staged.count==1 && tree.items[browser.staged[0]].reason == .temporary,"batch staging excludes manual review")
    }
    static func mediaLibraries(_ base:String) throws {
        try expect(MediaLibrary.contains(home+"/Music/Music/Media") &&
                   MediaLibrary.contains(home+"/Music/iTunes/iTunes Media") &&
                   MediaLibrary.contains(home+"/Movies/TV/Media") &&
                   !MediaLibrary.contains(home+"/Music/Music Projects") &&
                   !MediaLibrary.contains(home+"/Movies/TV recordings"),"exclude managed media folders only")
        for path in ["Caches/com.apple.Music", "Caches/com.apple.iTunes","Caches/com.apple.TV",
                     "Caches/com.apple.MediaPlayer.RemotePlayerService","Application Support/Music",
                     "Containers/com.apple.Music","Group Containers/group.com.apple.TV"] {
            try expect(MediaLibrary.contains(home+"/Library/"+path+"/Data"),"skip managed media data: "+path)
        }
        try expect(!MediaLibrary.contains(home+"/Library/Caches/Other/sample.tmp"),"keep unrelated cache candidates")
        let root=base+"/Media", bundle="My Library.MusicLibrary"
        try put(root+"/"+bundle+"/Database/content",101)
        try put(root+"/Video.tvlibrary/content",102)
        try put(root+"/iTunes Library.itl",103)
        try put(root+"/song.m4a",4)
        try put(root+"/movie.mov",5)
        let tree=Scan(root:root)
        try tree.build()
        try expect(tree.items.count==3 && tree.items[0].bytes==9 && tree.skipped==3 && tree.permissionSkips==3 &&
                   tree.items[0].incomplete && tree.items.dropFirst().allSatisfy{$0.canStage},
                   "skip media libraries while counting ordinary audio and video")
        let child=Scan(root:root+"/"+bundle+"/Database")
        do {
            try child.build()
            throw Failure("FAILED: scanned a folder inside a media library")
        } catch let error as Failure where error.reason==MediaLibrary.message {
            try expect(child.items.isEmpty,"refuse a library subfolder as the scan root")
        }
        // Simulate a listing from a version that still indexed library contents.
        let folder=tree.items[0].record, record=Record.read(root+"/"+bundle,name:bundle)!
        let old=ListingCache.Store(root:root,boot:"test",cursor:FSEventsGetCurrentEventId(),created:Date(),
            pages:[root:ListingCache.Page(folder:folder,children:[record])])
        let cache=ListingCache(root,URL(fileURLWithPath:base+"/media-cache"),SymmetricKey(size:.bits256),"test",false,old)
        try expect(cache.listing(root,folder)==nil,"never reuse a pre-update listing containing a media library")
    }
    static func accessChecks(_ base:String) throws {
        let protected=["Desktop","Documents","Downloads","OneDrive - Company","Dropbox",
                       "Library/CloudStorage","Library/Mobile Documents","Library/Containers",
                       "Library/Group Containers","Library/iTunes","Library/Mail",
                       "Library/Application Support/MobileSync","Pictures/Test.photoslibrary"]
        for relative in protected {
            let parts=relative.split(separator:"/")
            let parent=parts.dropLast().reduce(home){childPath($0,String($1))}
            try expect(ScanAccess.excludes(String(parts.last!),in:parent) &&
                       ScanAccess.startupRoot(home+"/"+relative+"/saved")==home,"skip before access: "+relative)
        }
        try expect(ScanAccess.startupRoot("/Volumes/Archive/Photos")==home &&
                   ScanAccess.startupRoot("/")=="/" && ScanAccess.startupRoot(nil)==home &&
                   ScanAccess.startupRoot(home+"/../Other")==home,"do not restore external or invalid paths")
        try expect(!ScanAccess.excludes("Documents",in:home+"/Projects") &&
                   !ScanAccess.excludes("Downloads 2",in:home) &&
                   !ScanAccess.excludes("Developer",in:home+"/Library") &&
                   !ScanAccess.excludes("Caches",in:home+"/Library"),"preserve ordinary folders and local caches")
        let root=base+"/Downloads"
        try put(root+"/sample.zip",22)
        let selected=Scan(root:root)
        try selected.build()
        try expect(selected.items[0].bytes==22,"scan an explicitly selected folder")
        // Feed a previous home listing to the cache without accessing the real Downloads directory.
        let folder=Record.read(home,name:"")!
        let child=Record.read(root,name:"Downloads")!
        let old=ListingCache.Store(root:home,boot:"test",cursor:FSEventsGetCurrentEventId(),created:Date(),
                                   pages:[home:ListingCache.Page(folder:folder,children:[child])])
        let cache=ListingCache(home,URL(fileURLWithPath:base+"/old-cache"),SymmetricKey(size:.bits256),"test",false,old)
        try expect(cache.listing(home,folder)==nil,"reject a cached listing that would enter Downloads")
        try expect(volumes().compactMap{$0["id"] as? String}==[home,"/"],"external volumes require an explicit selection")
    }
    static func savedFolderChecks(_ base:String) throws {
        let root=base+"/Auto", extra=base+"/選んだフォルダ", nested=extra+"/Nested"
        try put(root+"/Included/ordinary.txt",10)
        try put(nested+"/new.txt",30)
        try put(extra+"/second.mov",20)
        try put(extra+"/Music.musiclibrary/private",400)
        try fm.createSymbolicLink(atPath:extra+"/Alias",withDestinationPath:root)
        let store=FolderStore(file:URL(fileURLWithPath:base+"/prefs/saved.plist"))
        func dir(_ path:String) -> URL {URL(fileURLWithPath:path,isDirectory:true)}
        let selection=try FolderStore.adding([dir(nested),dir(extra),dir(root+"/Included"),dir(extra)],to:[])
        try store.save(selection)
        let loaded=try store.load()
        try expect(loaded==selection && loaded.count==3,"persist multiple folder bookmarks and replace a repeat selection")
        let manual=Scan(root:root,saved:loaded)
        try manual.build()
        try expect(manual.items[0].bytes==10 && manual.folderStates.allSatisfy{$0=="idle"},"one-time scan ignores saved scopes")
        let tree=Scan(root:root,saved:loaded,includeSaved:true)
        tree.cache=ListingCache(root,dir(base+"/test-listings"),SymmetricKey(size:.bits256),"test",true)
        try tree.build()
        try expect(tree.items[0].bytes==60 && tree.items[0].count==3 && tree.extraRoots.count==1 &&
            tree.folderStates==["included","added","included"],"restore without double-counting nested, overlapping or excluded items")
        try expect(tree.cache!.current.pages.keys.allSatisfy{!within($0,extra)},"saved subtrees stay out of the ordinary listing cache")
        let savedInfo=Browser(tree).info["savedFolders"] as? [Payload]
        try expect(savedInfo?.compactMap{$0["bytes"] as? Int64}==[30,50,10] &&
                   savedInfo?.compactMap{$0["files"] as? Int}==[1,2,1] &&
                   savedInfo?.allSatisfy{$0["bookmark"]==nil}==true,"only folder paths, status and totals reach WebKit")
        let sub=tree.items.first{$0.record.name=="new.txt"}
        try expect(sub.map{tree.path($0.id)}==nested+"/new.txt" &&
            tree.items.filter{$0.readOnly}.count==4 && tree.items.allSatisfy{!$0.readOnly || !$0.canStage},"saved paths are real and read-only through descendants")
        let savedView=Browser(tree).describe(sub!.parent,0)
        let savedFacts=savedView["facts"] as? Payload
        try expect(savedView["readOnly"] as? Bool == true && savedView["can"] as? Bool == false &&
            savedView["kind"] as? String == "protect" && savedFacts?["primary"] as? String == "document" &&
            (savedFacts?["sample"] as? [[Any]])?.first?.first as? String == "new.txt",
            "read-only folders provide caption clues without granting Trash access")
        var rejected=false
        do {_=try tree.verifiedURL(sub!.id,check:StopFlag())} catch {rejected=true}
        try expect(rejected,"read-only scope cannot be used for Trash")
        try put(nested+"/new.txt",37)
        let update=Scan(root:root,saved:try store.load(),includeSaved:true)
        try update.build()
        try expect(update.items[0].bytes==67,"reload the saved scopes and read changed files on the next launch")
        try put(nested+"/new.txt",30)
        let bad=SavedFolder(path:extra,inode:loaded[1].inode,bookmark:Data("invalid".utf8))
        let wrong=SavedFolder(path:root+"/Included",inode:loaded[1].inode,bookmark:loaded[1].bookmark)
        let mixed=Scan(root:root,saved:[bad,wrong,loaded[0]],includeSaved:true)
        try mixed.build()
        try expect(mixed.folderStates==["missing","missing","added"] && mixed.items[0].bytes==40,
                   "unusable bookmarks skip only their own subtree without path fallback")
        let again=try FolderStore.adding([dir(extra)],to:[bad])
        try expect(again.count==1 && again[0].bookmark != bad.bookmark,"reselect replaces a broken bookmark")
        try fm.moveItem(atPath:extra,toPath:extra+"-moved")
        try put(extra+"/replacement",33)
        let replaced=Scan(root:root,saved:again,includeSaved:true)
        try replaced.build()
        try expect(replaced.folderStates==["missing"] && replaced.items[0].bytes==10,"never follow a moved bookmark or open its replacement")
        let media=base+"/Restricted.photoslibrary"
        try put(media+"/data",20)
        var refused=false
        do {_=try FolderStore.adding([dir(media)],to:loaded)} catch {refused=true}
        try expect(refused,"media libraries cannot be registered")
        try store.save([])
        let cleared=try store.load()
        try expect(cleared.isEmpty && fm.fileExists(atPath:extra+"/replacement"),"forgetting a folder removes only the saved registration")
    }
    static func exercise(_ base: String) throws -> String {
        try accessChecks(base)
        try savedFolderChecks(base)
        try mediaLibraries(base)
        try suggestions(base)
        try compareScans(base)
        let root=base+"/撮影データ"
        try put(root+"/街並み/朝の散歩.mov",2500000)
        try put(root+"/風景/森の写真.ARW",1900000)
        try put(root+"/料理/レシピ.pdf",1000000)
        try put(root+"/編集ツール.app/Contents/Info.plist",700000)
        try put(root+"/音声/収録.wav",570000)
        try put(root+"/夜景/展望台.heic",350000)
        let sample=base+"/検証"
        for i in 0..<75 {try put(sample+"/sample\(i).txt",128)}
        try put(sample+"/A & B.txt",1500)
        try fm.createSymbolicLink(atPath:sample+"/循環",withDestinationPath:sample)
        let scan=Scan(root:sample)
        try scan.build()
        try expect(scan.skipped==1 && scan.items[0].count==76 && scan.items[0].bytes==11100,"counts and sizes, symlinks excluded")
        let browser=Browser(scan)
        let page=try browser.page(Query(action:"page",id:0,mode:"list",page:1))
        try expect((page["rows"] as? [Payload])?.count==26,"pagination")
        let filtered=try browser.page(Query(action:"page",id:0,mode:"list",filter:"A & B"))
        try expect((filtered["total"] as? Int)==1,"filtering")
        let path=sample+"/A & B.txt"
        let id=scan.items.first{$0.record.name=="A & B.txt"}!.id
        _=try scan.verifiedURL(id,check:StopFlag())
        try put(path,2019)
        var refused=false
        do { _=try scan.verifiedURL(id,check:StopFlag()) } catch {refused=true}
        try expect(refused && fm.fileExists(atPath:path),"modified file refused before Trash")
        let stop=StopFlag()
        stop.cancel()
        do {try Scan(root:root,stop:stop).build();throw Failure("FAILED: scan cancellation")}catch is CancellationError {print("PASS: scan cancellation")}
        let before=Scan(root:root),key=SymmetricKey(size:.bits256),file=URL(fileURLWithPath:base+"/test-cache")
        before.cache=ListingCache(root,file,key,"boot",true)
        try before.build()
        try before.cache!.save()
        let bytes=try Data(contentsOf:file)
        try expect(bytes.range(of:Data("朝の散歩.mov".utf8))==nil,"cache does not store plaintext names")
        let photo=before.items.first{$0.record.name=="朝の散歩.mov"}!
        try expect(photo.category == .video && photo.canStage,"local captions and review status")
        let locked=before.items.first{$0.record.name=="編集ツール.app"}!
        try expect(locked.kind=="protect" && !locked.canStage,"application bundle protection")
        try expect(Area.forRoot(home+"/Pictures/Family.photoslibrary/originals") == .apps &&
            Area.forRoot(home+"/Library/CloudStorage/Shared") == .cloud &&
            Area.forRoot(home+"/Library/Caches/demo") == .cache,"photo library, cloud sync and local cache classification")
        let model=Browser(before)
        try model.toggle(photo.id)
        do {try model.toggle(photo.parent)}catch{}
        try expect(model.staged==[photo.id],"parent and child cannot be staged together")
        _=try before.verifiedURL(photo.parent,check:StopFlag())
        let dataPath=root+"/街並み/朝の散歩.mov"
        try put(dataPath,2500067)
        var blocked=false
        do {_=try before.verifiedURL(photo.parent,check:StopFlag())}catch{blocked=true}
        try expect(blocked,"modification in a subfolder blocks Trash")
        Thread.sleep(forTimeInterval:0.65)
        let after=Scan(root:root)
        after.cache=ListingCache(root,file,key,"boot",false)
        try after.build()
        let reference=Scan(root:root)
        try reference.build()
        print("FSEvents reuse: \(after.reused)")
        try expect(after.items[0].bytes==reference.items[0].bytes && after.items[0].bytes==before.items[0].bytes+67,"restart including deep modification agrees with full scan")
        var bad=bytes;bad[bad.count-1] ^= 1;try bad.write(to:file)
        try expect(!ListingCache(root,file,key,"boot",false).incremental,"corrupt cache rejected")
        try expect(MacUpdates.newer("v0.10.0",than:"0.9.0") && !MacUpdates.newer("v1.0.0-beta",than:"0.6.0"),"stable release ordering")
        return root
    }
    @MainActor static func checkInstaller(_ base: String) async throws {
        let target=URL(fileURLWithPath:base).appendingPathComponent("テスト DiskLens.app")
        let contents=target.appendingPathComponent("Contents")
        let info=contents.appendingPathComponent("Info.plist")
        let dmg=try Data(contentsOf:URL(fileURLWithPath:"build/"+MacUpdates.asset))
        let version=Bundle.main.infoDictionary!["CFBundleShortVersionString"] as! String
        var old=Bundle.main.infoDictionary!
        old["CFBundleShortVersionString"]="0.0.0"
        try fm.createDirectory(at:contents,withIntermediateDirectories:true)
        let original=try PropertyListSerialization.data(fromPropertyList:old,format:.xml,options:0)
        try original.write(to:info)
        var launches=0
        var assessments=0
        func apply(_ expected:String,approve:Bool=true,remove:Bool=false,fail:Bool=false) async throws {
            try await MacInstaller.install(dmg,version:expected,current:"0.0.0",at:target,assess:{ staged in
                guard staged != target, fm.isExecutableFile(atPath:staged.appendingPathComponent("Contents/MacOS/DiskLens").path),
                      (try? Data(contentsOf:info))==original else {return false}
                assessments+=1
                return approve
            }){ url in
                guard url == target, fm.isExecutableFile(atPath:url.appendingPathComponent("Contents/MacOS/DiskLens").path)
                    else {throw Failure("Unexpected relaunch target")}
                launches+=1
                if remove {try fm.moveItem(at:url,to:url.deletingLastPathComponent().appendingPathComponent("rejected.app"))}
                if fail {throw URLError(.cannotOpenFile)}
            }
        }
        do {try await apply("999.999.99999")} catch is Failure {}
        try expect(assessments==0 && launches==0 && (try? Data(contentsOf:info))==original,"mismatched DMG version leaves original intact")
        let before=Record.read(target.path,name:"")
        do {
            try await apply(version,approve:false)
            throw Failure("Rejected update unexpectedly succeeded")
        } catch is MacInstaller.LaunchPolicyError {}
        try expect(assessments==1 && launches==0 && Record.read(target.path,name:"")==before &&
                   (try? Data(contentsOf:info))==original,"Gatekeeper refusal leaves running bundle untouched without launching")
        for remove in [false,true] {
            do {try await apply(version,remove:remove,fail:true)} catch is Failure {}
            try expect(launches==(remove ? 2:1) && (try? Data(contentsOf:info))==original,
                       "restore previous app after failed launch, removed=\(remove)")
        }
        try await apply(version)
        try expect(launches==3 && (try? Data(contentsOf:info)) != original,"install verified app at original path before relaunch")
    }
    @MainActor static func checkUI(_ app: AppController) async throws {
        let window=app.window!
        try expect(!window.styleMask.contains(.resizable) && window.styleMask.contains(.miniaturizable)
            && window.contentMinSize==window.contentMaxSize && window.collectionBehavior.contains(.fullScreenNone)
            && window.standardWindowButton(.zoomButton)?.isEnabled != true,"fixed window with minimize and no fullscreen")
        // Public signature from the v0.6.0 Windows release. Verify the shared
        // signing key, then check that the exact same signature fails on a DMG.
        let digest="e23afeaee14201e6e9f6dec91a48914521a975a026e7fb589a20b91e9299b7c9"
        let signature=Data(base64Encoded:"K0qAeRtVdW6w1DUzeIJ6JDLLY+tG+e3JYvdHcryln/FaGeo3j9wIGcyyVpFKDizMT4pqjXfti7usgEWLI8hoLNIIkbnw7fCA0Ls+GX/NJBLVea5CbLQTN+0uYsEeTUL9LCSjiOnJG1nBR09o/+Lzblv9dS/yzFa9DeQtVSn/3/KHuJcTHWhMz7ClICefz6b89tEoRaVH8bZZv3PqweNqdR0t2IH+1ShIxTNRudDM2D8n6jLgLnrxoGZ3Fq2UdOPyuuSH8QJ+BIWIMGkWplWpjzfy7+tcRXJ5WTPzFc0pomTowfHYsAls2IhVoKBm3NyPUhfmVs5TXIUcYu3Y0lbbQ2VL8l1Ufycbd5PcrVe3lgpzv93o1GmK2ehMoJq+ND7sM6akdWGOweI9XLQUrLXpaKUHwQ81iZ4n2gmS0xHtdqsL88thb0KxvBtGJZbBkRq5G6SdaDHU0+a80yh/yS9Kh5flmXFGxqIv+N0Em8bPoyWkzQLqTpBeVZs1bOfuSdfp")!
        let payload=Data("DiskLens-Setup-x64.msi\nv0.6.0\n\(digest)\n".utf8)
        try expect(MacUpdates.verify(payload,signature:signature) &&
            !MacUpdates.authentic(version:"0.6.0",digest:digest,signature:signature),"pinned release key and platform binding")
        func js(_ code: String) async throws -> Any? {try await app.web.evaluateJavaScript(code)}
        func wait(_ code: String) async throws {
            for _ in 0..<100 {
                if try await js("Boolean("+code+")") as? Bool == true {return}
                try await Task.sleep(nanoseconds:70_000_000)
            }
            let detail=try? await js("document.body.innerText.substring(0,260)")
            throw Failure("FAILED: "+code+" "+String(describing:detail))
        }
        func click(_ selector: String) async throws {
            _=try await js("document.querySelector('\(selector)').dispatchEvent(new MouseEvent('click',{bubbles:true,detail:1}));true")
            try await Task.sleep(nanoseconds:250_000_000)
        }
        func shot(_ file: String) async throws {
            try await Task.sleep(nanoseconds:860_000_000)
            let image=try await app.web.takeSnapshot(configuration:nil)
            guard let tiff=image.tiffRepresentation,let png=NSBitmapImageRep(data:tiff)?.representation(using:.png,properties:[:]) else {throw Failure("FAILED: WebKit snapshot")}
            try png.write(to:URL(fileURLWithPath:"build/"+file+".png"))
        }
        try await wait("document.querySelectorAll('.dl-label').length===6")
        try await wait("document.querySelectorAll('[data-sector]').length===6")
        app.send(["type":"update","status":"current","current":"0.8.0","latest":"","installed":true,"percent":0,"bytes":0,"text":""])
        try await shot("mac-chart")
        try await wait("document.querySelector('#dl-info [data-act=saveFolders]')")
        try await click("#dl-info [data-act=stats]")
        try await wait("document.querySelector('.dl-saved [data-act=saveFolders]') && document.querySelector('.dl-saved').textContent.includes('自動スキャン')")
        try await click("#dl-info [data-act=stats]")
        try await wait("!document.querySelector('.dl-saved')")
        try expect(true,"Mac automatic folder setup and scan details")
        try await click(".dl-drive")
        try await wait("document.querySelectorAll('.dl-drivemenu [data-act=drive]').length===2 && document.querySelector('.dl-drivemenu [data-act=folder]').textContent.includes('外付け')")
        try await click(".dl-drive")
        try await wait("!document.querySelector('.dl-drivemenu')")
        app.updatePanel()
        try await wait("document.querySelector('#dl-updates').open && document.querySelector('#dl-update-message').hidden && !document.querySelector('#dl-update-message').textContent")
        try await shot("mac-updates")
        try await wait("(()=>{const [a,b]=document.querySelectorAll('.dl-update-actions button');return a.offsetWidth===b.offsetWidth&&a.offsetHeight===b.offsetHeight&&a.offsetHeight>=40})()")
        let sizes=try await js("JSON.stringify([...document.querySelectorAll('.dl-update-actions button')].map(b=>[b.offsetWidth,b.offsetHeight]))")
        print("PASS: equal update buttons \(sizes as? String ?? "")")
        try await click("#dl-update-later")
        try await click(".dl-view")
        try await wait("document.querySelectorAll('.dl-row').length===6 && document.querySelector('.dl-row .dl-protect')")
        try await wait("document.querySelectorAll('.dl-legend .dl-symbol').length===3 && [...document.querySelectorAll('.dl-row .dl-symbol')].every(el=>{const status=document.querySelector('.dl-legend .'+el.classList[1]);return status && el.querySelector('svg').isEqualNode(status.querySelector('svg')) && el.closest('button').getAttribute('aria-label').includes(status.parentElement.textContent)})")
        try await wait("!!document.querySelector('[aria-label=\"Finder で表示\"]')")
        try await wait("[...document.querySelectorAll('.dl-row .dl-caption')].map(el=>el.textContent).join('|')==='QuickTime の映像ファイル|カメラのRAW写真|料理のレシピ・手順書|Mac アプリの本体|マイクで録音した音声|夜景写真'")
        try await shot("mac-inspector")
        try await click(".dl-row .dl-tool")
        try await wait("document.querySelector('#dl-count').textContent==='1'")
        try await click(".dl-tray")
        try await wait("document.querySelector('[data-act=recycle]')")
        try await click("[data-act=clear]")
        try await wait("!document.querySelector('[data-act=recycle]')")
        try await click(".dl-view")
        try await wait("document.querySelector('.dl-label')")
        try await click(".dl-label")
        try await wait("document.querySelector('.dl-parent') && document.querySelector('.dl-address').textContent.includes('/')")
        try await wait("document.querySelector('#dl-core-status .dl-review') && document.querySelector('#dl-core-status').getAttribute('aria-label')==='要確認' && !document.querySelector('#dl-middle').innerText.includes('要確認')")
        try await shot("mac-center")
        try await click(".dl-parent")
        try await wait("document.querySelectorAll('.dl-label').length===6")
        try await click(".dl-label")
        try await wait("document.querySelector('.dl-parent')")
        _=try await js("document.dispatchEvent(new MouseEvent('mouseup',{button:3,bubbles:true}));true")
        try await wait("!document.querySelector('.dl-parent') && document.querySelectorAll('.dl-label').length===6")
        try await click(".dl-label")
        try await wait("document.querySelector('.dl-parent')")
        app.send(["type":"parent"])
        try await wait("!document.querySelector('.dl-parent') && document.querySelectorAll('.dl-label').length===6")
        try expect(true,"mouse and native back return to parent")
        app.send(["type":"update","status":"available","current":"0.8.0","latest":"0.9.0","installed":true,"percent":0,"bytes":500000,"text":""])
        try await wait("document.querySelector('.dl-update.dl-new')")
        app.updatePanel()
        try await wait("document.querySelector('#dl-updates').open && document.querySelector('#dl-update-go').textContent==='更新して再起動' && document.querySelector('#dl-update-message').textContent.includes('再起動')")
        let event:Payload=["type":"update","current":"0.8.0","latest":"0.9.0","installed":true,"percent":50,"bytes":500000,"text":""]
        for state in ["downloading","installing","blocked","error"] {
            app.send(event.merging(["status":state]){_,new in new})
            switch state {
            case "downloading":
                try await wait("!document.querySelector('#dl-update-progress').hidden && document.querySelector('#dl-update-later').textContent==='ダウンロードを中止'")
            case "installing":
                try await wait("document.querySelector('#dl-update-title').textContent==='アップデート中' && [...document.querySelectorAll('#dl-updates button')].every(b=>b.hidden)")
            case "blocked":
                try await wait("document.querySelector('#dl-update-title').textContent==='自動更新を中止しました' && document.querySelector('#dl-update-message').textContent.includes('0.8.0') && document.querySelector('#dl-update-message').textContent.includes('0.9.0') && document.querySelector('#dl-update-notes').textContent.includes('Apple') && !document.querySelector('#dl-update-later').hidden && !document.querySelector('#dl-update-go').disabled")
                try await shot("mac-update-blocked")
            default:
                try await wait("document.querySelector('#dl-update-go').textContent==='再確認' && !document.querySelector('#dl-update-later').hidden && document.querySelector('#dl-update-notes').textContent.includes('GitHub')")
            }
        }
        try await click("#dl-update-later")
        try await wait("!document.querySelector('#dl-updates').open")
        try expect(true,"Mac update notice, cancellation controls, installation lock and retry")
        try expect(try await js("document.documentElement.scrollWidth<=innerWidth+1") as? Bool == true,"macOS WebKit chart, inspector, basket, navigation")
    }
    @MainActor static func main(){
        let base=childPath(fm.currentDirectoryPath,"build/DiskLens-Test-"+UUID().uuidString.prefix(8))
        do {
            guard !fm.fileExists(atPath:base) else {throw Failure("unexpected test path")}
            try fm.createDirectory(atPath:base,withIntermediateDirectories:false)
            let target=try exercise(base)
            let app=NSApplication.shared,controller=AppController()
            app.setActivationPolicy(.regular)
            app.delegate=controller
            controller.testRoot=target
            controller.onReady={
                controller.onReady=nil
                Task { @MainActor in
                    do {
                        try await checkUI(controller)
                        try await checkInstaller(base)
                        try fm.removeItem(atPath:base)
                        print("ALL MAC CHECKS PASSED")
                        exit(0)
                    }catch{print(error);exit(1)}
                }
            }
            DispatchQueue.main.asyncAfter(deadline:.now()+80){print("FAILED: timed out waiting for WKWebView");exit(2)}
            withExtendedLifetime(controller){app.run()}
        }catch{print(error);exit(1)}
    }
}
