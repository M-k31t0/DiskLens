import AppKit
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
    static func exercise(_ base: String) throws -> String {
        let root=base+"/撮影データ"
        try put(root+"/街並み/朝の散歩.mov",2500000)
        try put(root+"/風景/森の写真.jpg",1900000)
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
        let model=Browser(before)
        try model.toggle(photo.id)
        do {try model.toggle(photo.parent)}catch{}
        try expect(model.staged==[photo.id],"parent and child cannot be staged together")
        let dataPath=root+"/街並み/朝の散歩.mov"
        try put(dataPath,2500067)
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
    @MainActor static func checkUI(_ app: AppController) async throws {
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
        try await shot("mac-chart")
        try await click(".dl-view")
        try await wait("document.querySelectorAll('.dl-row').length===6 && document.querySelector('.dl-row .dl-protect')")
        try await wait("!!document.querySelector('[aria-label=\"Finder で表示\"]')")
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
        try await click(".dl-parent")
        try await wait("document.querySelectorAll('.dl-label').length===6")
        try expect(try await js("document.documentElement.scrollWidth<=innerWidth+1") as? Bool == true,"macOS WebKit chart, inspector, basket, navigation")
    }
    @MainActor static func main(){
        let base=childPath(home,"DiskLens-Test-"+UUID().uuidString.prefix(8))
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
                        try fm.removeItem(atPath:base)
                        print("ALL MAC CHECKS PASSED")
                        exit(0)
                    }catch{print(error);exit(1)}
                }
            }
            DispatchQueue.main.asyncAfter(deadline:.now()+40){print("FAILED: timed out waiting for WKWebView");exit(2)}
            withExtendedLifetime(controller){app.run()}
        }catch{print(error);exit(1)}
    }
}
