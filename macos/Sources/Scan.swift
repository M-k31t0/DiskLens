import Foundation
import Darwin

typealias Payload = [String: Any]
let fm = FileManager.default
let home = fm.homeDirectoryForCurrentUser.resolvingSymlinksInPath().path
private let userID=getuid()
private func suffix(_ name:String)->String {
    guard let dot=name.lastIndex(of:"."),dot != name.startIndex else {return ""}
    return name[name.index(after:dot)...].lowercased()
}
func childPath(_ folder: String, _ name: String) -> String {
    return folder == "/" ? "/" + name : folder + "/" + name
}
func within(_ path: String, _ root: String) -> Bool {
    path == root || path.hasPrefix(root == "/" ? "/" : root + "/")
}
func canonical(_ path: String) -> String {
    URL(fileURLWithPath: path).resolvingSymlinksInPath().standardizedFileURL.path
}

// Enumerating a managed library can trigger the system Media Library prompt.
// Decide from the path alone, before touching a child or reusing an old listing.
enum MediaLibrary {
    private static let music=home+"/Music", movies=home+"/Movies"
    private static let library=home+"/Library"
    private static let caches=library+"/Caches", support=library+"/Application Support"
    private static let containers=library+"/Containers", groups=library+"/Group Containers"
    private static let mediaPrefixes=["com.apple.music","com.apple.itunes","com.apple.tv",
        "com.apple.media","com.apple.applemediaservices","com.apple.amp","com.apple.podcasts",
        "com.apple.photos","group.com.apple.music","group.com.apple.tv","group.com.apple.podcasts"]
    static let message="メディアライブラリはスキャン対象外です。別のフォルダを選択してください。"

    static func excludes(_ name:String,in parent:String)->Bool {
        if parent==music && ["music","itunes"].contains(name.lowercased()) {return true}
        if parent==movies && name.lowercased()=="tv" {return true}
        // Music and TV caches can request the same access as the library itself.
        if parent==caches || parent==support || parent==library || parent==containers || parent==groups {
            let lower=name.lowercased()
            if ["music","itunes","tv","applemediaservices","mediaanalysis"].contains(lower) ||
                mediaPrefixes.contains(where:{lower.hasPrefix($0)}) {return true}
        }
        switch suffix(name) {
        case "musiclibrary","tvlibrary","ituneslibrary","itl","itdb","photoslibrary","photolibrary","aplibrary": return true
        default: return false
        }
    }

    static func contains(_ path:String)->Bool {
        var parent="/"
        for part in path.split(separator:"/") {
            let name=String(part)
            if excludes(name,in:parent) {return true}
            parent=childPath(parent,name)
        }
        return false
    }
}

// Automatic traversal never implies consent to read a protected location.
// An NSOpenPanel selection may start *at* a folder skipped by its parent.
// Inside the selection the same child exclusions still apply.
enum ScanAccess {
    private static let library=home+"/Library"
    private static let support=library+"/Application Support"
    private static let homeFolders:Set<String>=[
        "desktop","documents","downloads",".trash","icloud drive","dropbox","google drive","onedrive"
    ]
    private static let automaticLibraryFolders:Set<String>=[
        "application support","caches","developer","logs","fonts","frameworks","audio","java","screen savers"
    ]
    private static let privateSupport:Set<String>=[
        "addressbook","callhistorydb","callhistorytransactions","clouddocs","fileprovider",
        "icloud","knowledge","mobilesync","syncservices","tcc"
    ]

    static func excludes(_ name:String,in parent:String)->Bool {
        if MediaLibrary.excludes(name,in:parent) {return true}
        if parent==home {
            let lower=name.lowercased()
            return homeFolders.contains(lower) || lower.hasPrefix("onedrive - ") || lower.hasPrefix("dropbox (")
        }
        if parent==library {return !automaticLibraryFolders.contains(name.lowercased())}
        if parent==support {
            let lower=name.lowercased()
            return lower.hasPrefix("com.apple.") || privateSupport.contains(lower)
        }
        return false
    }

    // Stored paths (including those from older builds) do not carry a fresh
    // user selection. Check each component before lstat, never following a link.
    static func startupRoot(_ saved:String?)->String {
        guard let path=saved else {return home}
        if path=="/" || path==home {return path}
        guard within(path,home), let device=Record.read(home,name:"")?.device else {return home}
        var parent=home
        for component in path.dropFirst(home.count).split(separator:"/") {
            let name=String(component)
            guard name != ".",name != "..",!excludes(name,in:parent) else {return home}
            parent=childPath(parent,name)
            guard let row=Record.read(parent,name:name),row.directory,!row.offline,row.device==device else {return home}
        }
        return parent
    }
}

struct Failure: LocalizedError {
    let reason: String
    init(_ reason: String) { self.reason = reason }
    var errorDescription: String? { reason }
}
final class StopFlag: @unchecked Sendable {
    private let lock = NSLock()
    private var stopped = false
    func cancel() { lock.lock(); stopped = true; lock.unlock() }
    func check() throws {
        lock.lock(); let cancelled = stopped; lock.unlock()
        if cancelled { throw CancellationError() }
    }
}

// Use lstat for every live entry, including trash verification. Do not open
// file contents or resolve links encountered while walking a directory.
struct Record: Codable, Equatable {
    let name: String
    let device: Int32
    let inode: UInt64
    let size: Int64
    let modified: Int64
    let changed: Int64
    let flags: UInt32
    let mode: UInt16
    let owner: UInt32
    let links: UInt16
    var directory: Bool { (mode & 0o170000) == 0o040000 }
    var file: Bool { (mode & 0o170000) == 0o100000 }
    var offline: Bool { (flags & 0x40000000) != 0 || name.hasSuffix(".icloud") }
    var locked: Bool { owner != userID || mode & 0o200 == 0 || (flags & 0x00068006) != 0 }
    static func read(_ path: String, name: String) -> Record? {
        var s = stat()
        guard lstat(path, &s) == 0 else { return nil }
        func nanos(_ t: timespec) -> Int64 { Int64(t.tv_sec) &* 1_000_000_000 &+ Int64(t.tv_nsec) }
        return Record(name: name, device: s.st_dev, inode: s.st_ino, size: s.st_size,
                      modified: nanos(s.st_mtimespec), changed: nanos(s.st_ctimespec),
                      flags: s.st_flags, mode: s.st_mode, owner: s.st_uid, links: s.st_nlink)
    }
}

enum Category: Int, CaseIterable {
    case other, video, photo, sound, document, archive, code, application, disk, design, model, data, temp
    var label: String {
        ["種類不明のファイル","動画","写真・画像","音声","文書","圧縮ファイル","ソースコード",
         "アプリの部品","ディスクイメージ","制作データ","AI モデル","データベース","一時ファイル"][rawValue]
    }
    static let lookup: [String:Category] = {
        let groups: [(Category,String)] = [
            (.video,"mov mp4 m4v avi mkv mpg mpeg webm mts m2ts 3gp braw r3d"),
            (.photo,"jpg jpeg heic heif png gif tiff tif webp bmp raw dng cr2 cr3 nef arw raf orf avif svg"),
            (.sound,"mp3 aac m4a wav flac aiff aif caf ogg opus alac"),
            (.document,"pdf txt rtf doc docx xls xlsx ppt pptx pages numbers key csv md epub"),
            (.archive,"zip rar 7z tar gz tgz bz2 xz zst"),(.code,"swift c m mm cpp h rs js py go java ts css html json xml rb sh"),
            (.application,"app dylib framework plist bundle pkg kext xpc plugin appex"),
            (.disk,"dmg iso sparseimage sparsebundle vmdk qcow2"),
            (.design,"psd ai indd blend prproj drp aep sketch fig fcpbundle logicx"),
            (.model,"gguf onnx pt safetensors mlmodel"),(.data,"db sqlite sqlite3 sql mbox"),
            (.temp,"tmp temp partial download crdownload")]
        var result: [String:Category] = [:]
        for (category, text) in groups { for ext in text.split(separator:" ") { result[String(ext)] = category } }
        return result
    }()
}

enum Area {
    case ordinary, system, apps, library, cloud, hidden, cache, archive
    static let packages: Set<String> = ["app","photoslibrary","photolibrary","musiclibrary","bundle","framework","xcodeproj","xcworkspace","sparsebundle","backupdb","fcpbundle","logicx","pages","numbers","key","rtfd","plugin","kext","appex","xpc","playground","band","imovielibrary","mailbox"]
    static let cloudRoots = ["icloud drive","dropbox","google drive","モバイルドキュメント","mobile documents","cloudstorage","onedrive"]
    static let protectedRoots = ["desktop","documents","pictures","movies","downloads","music","public","sites","applications","library"]
    static func classify(_ path: String, _ name: String, _ parent: Area, ext:String?=nil) -> Area {
        switch parent {
        case .cloud,.apps,.system,.hidden,.archive:return parent
        default:break
        }
        let lower = name.lowercased()
        if lower.hasPrefix(".") || ["node_modules","__pycache__"].contains(lower) { return .hidden }
        if cloudRoots.contains(lower) || lower.hasPrefix("onedrive - ") || lower.hasPrefix("dropbox (") { return .cloud }
        if lower == "applications" || packages.contains(ext ?? suffix(lower)) { return .apps }
        if parent == .library && path == home + "/Library/Caches" { return .cache }
        if parent == .library || parent == .cache { return parent }
        if lower == "library" { return .library }
        if ["backups.backupdb","backup","backups"].contains(lower) { return .archive }
        if ["/System","/private","/usr","/bin","/sbin","/opt","/cores"].contains(path) { return .system }
        return .ordinary
    }
    static func forRoot(_ path: String) -> Area {
        var area = Area.ordinary, partial = ""
        for part in path.split(separator:"/") {
            partial += "/" + part
            area = classify(partial,String(part),area)
        }
        return area
    }
}

enum Suggestion: String {
    case none, temporary, cache, log, crash, partial, installer, archive, image
    var group: Int {
        switch self {
        case .none: return 0
        case .temporary,.cache: return 1
        case .log,.crash: return 2
        case .partial,.installer,.archive,.image: return 3
        }
    }
    static func classify(_ r:Record, _ ext:String, area:Area, downloads:Bool, cutoff:Int64) -> Suggestion {
        guard r.file, r.size>0, r.links==1, r.modified>0, r.modified<cutoff, !r.locked, !r.offline else {return .none}
        if area == .cache {
            switch ext {
            case "tmp","temp":return .temporary
            case "cache":return .cache
            case "log":return .log
            case "crash","ips","dmp":return .crash
            default:return .none
            }
        }
        guard downloads, area == .ordinary else {return .none}
        switch ext {
        case "crdownload","part","partial","download":return .partial
        case "pkg":return .installer
        case "dmg":return .image
        case "zip","7z","rar","tgz":return .archive
        case "gz" where r.name.lowercased().hasSuffix(".tar.gz"):return .archive
        default:return .none
        }
    }
}

final class Item {
    let record: Record
    let id: Int, parent: Int
    let area: Area
    var children = [Int]()
    var bytes: Int64 = 0
    var count = 0
    var category = Category.other
    var share = 0
    var secondary = Category.other
    var secondShare:UInt8 = 0
    var incomplete = false, protected = false, guarded = false
    var readOnly = false
    var reason = Suggestion.none
    var canBatch: Bool { reason == .temporary && canStage }
    var canStage: Bool { parent >= 0 && !readOnly && !incomplete && !protected && !guarded }
    var kind: String { canStage ? (canBatch ? "safe":"review") : "protect" }
    init(_ r: Record, _ id: Int, _ parent: Int, _ area: Area) {
        record=r; self.id=id; self.parent=parent; self.area=area
    }
    var caption: (String,String) {
        if readOnly {return ("自動スキャン・読み取り専用","整理するには ⌘O でフォルダを直接開いてください。")}
        if canBatch { return ("30日以上前の一時ファイル","キャッシュ内にある古い一時ファイルです。使用中でないか確認してください。") }
        switch area {
        case .system: return ("macOS のシステム領域","起動や動作に必要なファイルが含まれます。")
        case .apps: return ("アプリとパッケージ","アプリ本体やライブラリが含まれます。対応するアプリや Finder で管理してください。")
        case .library: return ("設定やアプリの保存データ","設定やメールなどを失う可能性があります。アプリ側で管理してください。")
        case .cache: return ("アプリのキャッシュ","アプリが使用している可能性があるため、保護しています。")
        case .archive: return ("バックアップ","復元に必要な可能性があります。")
        case .cloud: return ("クラウドと同期するデータ","ほかの端末にも変更が反映される可能性があるため保護しています。")
        case .hidden: return ("非表示の項目・開発環境","設定や作業履歴、依存ファイルを含む可能性があります。")
        case .ordinary: break
        }
        let tip = !record.directory ? category.label : count == 0 ? (incomplete ? "一部を読み取れないフォルダ" : "ファイルのないフォルダ") :
            share >= 50 && category != .other ? "\(category.label)が容量の\(share)%" : "複数の形式または不明な用途"
        if incomplete { return (tip,"読み取れない項目、リンク、または未取得の項目を含むため、フォルダ全体は保護しています。") }
        if guarded { return (tip,"保護された項目を含みます。中身を個別に確認してください。") }
        if protected { return (tip,"スキャンの起点や標準フォルダ、ホーム外の項目、書き込み不可の項目は保護しています。") }
        let note: String
        switch category {
        case .photo,.video,.sound,.design: note="編集素材や原本の可能性があります。バックアップと参照先を確認してください。"
        case .archive,.disk: note="展開済みか、再取得や復元に必要なデータを含まないか確認してください。"
        case .code,.data,.model: note="開発やアプリで使用している可能性があります。参照元を確認してください。"
        default: note="必要なデータが含まれていないか、内容とバックアップを確認してください。"
        }
        return (tip,note)
    }
}

// Only the serial scan worker mutates the tree. From publication until the
// next scan the UI and pre-trash validator both use it as a read-only snapshot.
final class Scan: @unchecked Sendable {
    let root: String
    let token=UUID().uuidString
    let stop: StopFlag
    var items=[Item](), candidates=[Int]()
    var skipped=0, reused=0
    private var excludedPaths=Set<String>()
    var permissionSkips:Int {excludedPaths.count}
    private(set) var savedFolders:[SavedFolder]
    private(set) var savedNodes:[Int?]
    var folderStates:[String] {
        savedNodes.map { id in
            guard let id=id else {return includeSaved ? "missing":"idle"}
            return extraRoots[id] == nil ? "included":"added"
        }
    }
    private(set) var extraRoots=[Int:String]()
    let includeSaved:Bool
    private var processed: Int64=0
    private let start=ProcessInfo.processInfo.systemUptime
    private var last: Double=0
    private let cutoff=Int64(Date().addingTimeInterval(-30*86400).timeIntervalSince1970)*1_000_000_000
    var cache: ListingCache?
    var progress: ((Payload)->Void)?
    private let homeDevice=Record.read(home,name:"")?.device
    init(root: String, stop: StopFlag=StopFlag(), saved:[SavedFolder]=[], includeSaved:Bool=false) {
        savedFolders=saved
        self.includeSaved=includeSaved
        savedNodes=Array(repeating:nil,count:saved.count)
        self.root=MediaLibrary.contains(root) ? root : canonical(root); self.stop=stop
    }
    func path(_ id: Int) -> String {
        var parts=[String](), i=id
        while i > 0 {
            if let base=extraRoots[i] {return parts.reversed().reduce(base,childPath)}
            parts.append(items[i].record.name); i=items[i].parent
        }
        return parts.reversed().reduce(root,childPath)
    }
    func build() throws {
        try stop.check()
        guard !MediaLibrary.contains(root) else {throw Failure(MediaLibrary.message)}
        guard let info=Record.read(root,name:root == "/" ? "Macintosh HD" : (root as NSString).lastPathComponent),info.directory,!info.offline
            else { throw Failure("フォルダを読み取れません。アクセス権を確認してください。") }
        let top=Item(info,0,-1,Area.forRoot(root))
        top.protected=true; items=[top]
        _ = try walk(top,root,0,0,1)
        try stop.check()
        if top.incomplete && top.children.isEmpty { throw Failure("このフォルダを読み取れません。別のフォルダを選択してください。") }
        candidates.sort(by:larger)
        progress=nil
    }
    func larger(_ a: Int, _ b: Int) -> Bool {
        let x=items[a],y=items[b]
        if x.bytes != y.bytes { return x.bytes > y.bytes }
        return x.record.name.utf8.lexicographicallyPrecedes(y.record.name.utf8)
    }
    private func skip(_ node: Item) { skipped += 1; node.incomplete=true }
    private func notify(_ fraction: Double) {
        let now=ProcessInfo.processInfo.systemUptime
        if now-last < 0.20 { return }
        last=now
        let elapsed=now-start
        var estimated: Any=NSNull()
        if elapsed>1 && fraction>0.01 && fraction<1 {
            estimated=Int(min(604800,max(1,elapsed*(1-fraction)/fraction)))
        }
        progress?(["type":"progress","count":items.count-1,"bytes":processed,"seconds":estimated])
    }
    // Never enumerate the parents of a selected subfolder. Add only the
    // approved subtree if the ordinary walk or a saved parent didn't cover it.
    private func covered(_ path:String, _ row:Record) -> Int? {
        func matches(_ start:Int,_ base:String) -> Int? {
            guard within(path,base) else {return nil}
            var node=items[start]
            for part in path.dropFirst(base.count).split(separator:"/") {
                guard let id=node.children.first(where:{extraRoots[$0]==nil && items[$0].record.name==part}) else {return nil}
                node=items[id]
            }
            return node.record.device==row.device && node.record.inode==row.inode ? node.id : nil
        }
        if let found=matches(0,root) {return found}
        for (id,base) in extraRoots {
            if let found=matches(id,base) {return found}
        }
        return nil
    }

    private func appendSaved(_ top:Item, _ sizes:inout [Int64]) throws {
        let indices=savedFolders.indices.sorted{savedFolders[$0].path.utf8.count < savedFolders[$1].path.utf8.count}
        for i in indices {
            try stop.check()
            let folder=savedFolders[i]
            do {
                try folder.withAccess { row, renewed in
                    savedFolders[i]=renewed
                    if let existing=covered(folder.path,row) {savedNodes[i]=existing;return}
                    let node=Item(row,items.count,top.id,Area.forRoot(folder.path))
                    node.readOnly=true
                    items.append(node)
                    extraRoots[node.id]=folder.path
                    guard let sub=try walk(node,folder.path,1,1,0) else {
                        extraRoots.removeValue(forKey:node.id)
                        items.removeLast()
                        return
                    }
                    if excludedPaths.remove(folder.path) != nil {skipped-=1}
                    savedNodes[i]=node.id
                    top.children.append(node.id)
                    top.bytes+=node.bytes;top.count+=node.count
                    top.incomplete = top.incomplete || node.incomplete
                    top.guarded=true
                    for j in sizes.indices {sizes[j]+=sub[j]}
                }
            } catch is CancellationError {throw CancellationError()}
              catch {continue} // A disconnected volume or invalid bookmark must not block the rest.
        }
    }

    private func walk(_ dir: Item,_ path: String,_ depth: Int,_ base: Double,_ span: Double) throws -> [Int64]? {
        try stop.check()
        var sizes=[Int64](repeating:0,count:Category.allCases.count)
        guard depth<160 && path.utf8.count<1018,
              let live=Record.read(path,name:dir.record.name),live.directory,!live.offline,
              live.device==dir.record.device,live.inode==dir.record.inode else { skip(dir); return nil }
        var listing=[Record]()
        if !dir.readOnly,let saved=cache?.listing(path,live) {
            listing=saved; reused += 1
        } else {
            let names: [String]
            do { names=try fm.contentsOfDirectory(atPath:path) } catch { skip(dir); return nil }
            for name in names {
                try stop.check()
                if ScanAccess.excludes(name,in:path) {excludedPaths.insert(childPath(path,name));skip(dir);continue}
                let p=childPath(path,name)
                if ["/dev","/Volumes","/System/Volumes","/net","/home","/automount"].contains(p) || name==".Trash" || name==".Trashes" ||
                    name.unicodeScalars.contains(where:{ CharacterSet.controlCharacters.contains($0) || CharacterSet.newlines.contains($0) ||
                        (0x202a...0x202e).contains($0.value) || (0x2066...0x2069).contains($0.value) }) {
                    skip(dir); continue
                }
                guard let r=Record.read(p,name:name), (r.directory || r.file), !r.offline,
                      r.device==dir.record.device || path=="/" else { skip(dir); continue }
                listing.append(r)
            }
            if !dir.readOnly && !dir.incomplete { cache?.remember(path,live,listing) }
        }
        let part=span/Double(max(1,listing.count))
        let inHome=within(path,home), atHome=path==home, downloads=path==home+"/Downloads"
        dir.children.reserveCapacity(listing.count)
        for (position,r) in listing.enumerated() {
            try stop.check()
            // Only folders need a full path. Files inherit their location.
            let p=r.directory ? childPath(path,r.name):""
            let fraction=base+part*Double(position)
            if items.count % 64 == 0 { notify(fraction) }
            let id=items.count
            let ext=suffix(r.name)
            let area=Area.classify(p,r.name,dir.area,ext:ext)
            let node=Item(r,id,dir.id,area)
            node.readOnly=dir.readOnly
            let allowed=(!dir.readOnly) && inHome && r.device==homeDevice && !r.locked
            let special=(atHome && Area.protectedRoots.contains(r.name.lowercased()))
            if allowed && (area == .cache || downloads) {
                node.reason=Suggestion.classify(r,ext,area:area,downloads:downloads,cutoff:cutoff)
            }
            node.protected = !allowed || special || (area != .ordinary && node.reason == .none) ||
                (!r.directory && (r.links>1 || ["pem","p12","mobileprovision","dylib","keychain-db","cer"].contains(ext)))
            dir.children.append(id); items.append(node)
            if r.directory {
                if let sub=try walk(node,p,depth+1,fraction,part) {
                    for i in sizes.indices { sizes[i]+=sub[i] }
                }
            } else {
                node.category=Category.lookup[ext] ?? .other
                node.bytes=max(0,r.size); node.count=1
                sizes[node.category.rawValue]+=node.bytes
                processed+=node.bytes
                if node.reason != .none && node.canStage { candidates.append(id) }
            }
            dir.count+=node.count; dir.bytes+=node.bytes
            dir.incomplete = dir.incomplete || node.incomplete
            dir.guarded = dir.guarded || !node.canStage
        }
        if depth==0 && includeSaved && !savedFolders.isEmpty {try appendSaved(dir,&sizes)}
        if dir.bytes>0,let high=sizes.max(),let pos=sizes.firstIndex(of:high) {
            dir.category=Category(rawValue:pos) ?? .other
            dir.share=Int((Double(high)*100/Double(dir.bytes)).rounded())
            var second=pos==0 ? 1:0
            for i in sizes.indices where i != pos && sizes[i]>sizes[second] {second=i}
            dir.secondary=Category(rawValue:second) ?? .other
            dir.secondShare=UInt8((Double(sizes[second])*100/Double(dir.bytes)).rounded())
        }
        dir.children.sort(by:larger)
        return sizes
    }
}
