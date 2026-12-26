import Foundation

struct Query: Decodable {
    let action: String
    var token: String? = nil
    var id: Int? = nil
    var drive: String? = nil
    var mode: String? = nil
    var filter: String? = nil
    var page: Int? = nil
    var group: Int? = nil
    var sort: Int? = nil
    var ids: [Int]? = nil
}

func capacity(_ path: String) -> (Int64,Int64) {
    let meta=try? fm.attributesOfFileSystem(forPath:path)
    return ((meta?[.systemSize] as? NSNumber)?.int64Value ?? 0,
            (meta?[.systemFreeSize] as? NSNumber)?.int64Value ?? 0)
}

func volumes() -> [Payload] {
    // Querying mounted disks can itself require consent. External volumes
    // remain available through the system folder picker.
    return [home,"/"].map{ path in
        let bytes=capacity(path)
        let name=path==home ? "ホーム" : (try? URL(fileURLWithPath:path).resourceValues(forKeys:[.volumeLocalizedNameKey]))?.volumeLocalizedName ?? "Macintosh HD"
        return ["id":path,"name":name,"capacity":bytes.0,"free":bytes.1]
    }
}

final class Browser {
    let scan: Scan
    private(set) var staged=[Int]()
    private let date=DateFormatter()
    private let capacityInfo: (Int64,Int64)
    init(_ scan: Scan) {
        self.scan=scan
        date.locale=Locale(identifier:"ja_JP")
        date.dateFormat="yyyy/MM/dd"
        capacityInfo=capacity(scan.root)
    }
    func item(_ id: Int?) throws -> Item {
        guard let id=id,scan.items.indices.contains(id) else {throw Failure("項目を選び直してください。")}
        return scan.items[id]
    }
    func ancestor(_ parent: Int, of child: Int) -> Bool {
        var n=child
        while n>=0 {
            if n==parent {return true}
            n=scan.items[n].parent
        }
        return false
    }
    func toggle(_ id: Int) throws {
        if let pos=staged.firstIndex(of:id) {staged.remove(at:pos);return}
        guard try item(id).canStage else {throw Failure("この項目は保護されています。")}
        guard !staged.contains(where:{ancestor(id,of:$0) || ancestor($0,of:id)}) else {
            throw Failure("親フォルダか中の項目がすでに追加されています。")
        }
        guard staged.count<500 else {throw Failure("一度に整理できるのは500項目までです。")}
        staged.append(id)
    }
    func addPage(_ ids: [Int]) throws {
        guard ids.count<=50 else {throw Failure("項目を選び直してください。")}
        let old=staged
        do {
            for id in ids {
                if try item(id).canBatch && !staged.contains(where:{ancestor($0,of:id)}) { try toggle(id) }
            }
        } catch {staged=old;throw error}
    }
    func clear(){ staged.removeAll() }
    var info: Payload {
        let total=scan.items[0]
        let states=scan.folderStates
        let folders:[Payload]=scan.savedFolders.indices.map { i in
            var value:Payload=["path":scan.savedFolders[i].path,"status":states[i]]
            if let id=scan.savedNodes[i] {
                value["bytes"]=scan.items[id].bytes
                value["files"]=scan.items[id].count
            }
            return value
        }
        return ["savedFolders":folders,"token":scan.token,"root":scan.root,"skipped":scan.skipped,"permissionSkips":scan.permissionSkips,
                "downloadsScanned":scan.root==home+"/Downloads","files":total.count,"bytes":total.bytes,
                "free":capacityInfo.1,"capacity":capacityInfo.0,"reused":scan.reused,
                "candidateCount":scan.candidates.count,"candidateSize":scan.candidates.reduce(Int64(0)){$0+scan.items[$1].bytes},
                "staged":staged,"stagedSize":staged.reduce(Int64(0)){$0+scan.items[$1].bytes}]
    }
    func describe(_ id: Int,_ depth: Int) -> Payload {
        let node=scan.items[id],r=node.record
        let (tip,detail)=node.caption
        let dateText=date.string(from:Date(timeIntervalSince1970:Double(r.modified)/1e9))
        var result: Payload=["id":id,"name":r.name,"size":node.bytes,"dir":r.directory,"kind":node.kind,"can":node.canStage,
            "tip":tip,"detail":detail,"count":node.count,"path":scan.path(id),"parent":node.parent,"date":dateText,"partial":node.incomplete]
        if node.reason != .none { result["reason"]=node.reason.rawValue }
        if let extra=scan.extraRoots[id] {
            result["name"]=within(extra,home) ? String(extra.dropFirst(home.count+1)) : extra
        }
        if r.directory {
            if node.readOnly { result["readOnly"]=true }
            // Same bounded sample as the Windows view, from the sorted snapshot.
            let total=node.children.count,limit=min(32,total)
            let sample:[[Any]]=(0..<limit).map { i in
                let item=scan.items[node.children[i<24 ? i:total-limit+i]]
                return [item.record.name,item.record.directory ? Int64(-1):item.bytes]
            }
            let facts:Payload=["area":String(describing:node.area),"primary":String(describing:node.category),
                "share":node.share,"secondary":String(describing:node.secondary),"mix":Int(node.secondShare),"sample":sample]
            result["facts"]=facts
        }
        if depth>0 && r.directory {
            let list=node.children,limit=list.count>6 ? 5 : list.count
            var children=list.prefix(limit).map{describe($0,depth-1)}
            if limit<list.count {
                let size=node.bytes-list.prefix(limit).reduce(Int64(0)){$0+scan.items[$1].bytes}
                let extra: Payload=["id":"more\(id)","more":true,"owner":id,"size":size,"name":"その他",
                    "tip":"\(list.count-limit) 項目","kind":"review","dir":false,"can":false]
                children.append(extra)
            }
            result["children"]=children
        }
        return result
    }
    func view(_ id: Int) throws -> Payload {
        let n=try item(id)
        guard n.record.directory else {throw Failure("フォルダを選択してください。")}
        var trail=[Payload](),parent=n.parent
        while parent>=0 {
            let a=scan.items[parent]
            trail.append(["id":parent,"name":a.record.name]); parent=a.parent
        }
        return ["type":"view","info":info,"node":describe(id,2),"ancestors":trail]
    }
    func page(_ q: Query) throws -> Payload {
        let owner=try item(q.id)
        let mode=q.mode ?? "list"
        var ids: [Int]
        switch mode {
        case "basket": ids=staged
        case "safe":
            let group=q.group ?? 0
            ids=group==0 ? scan.candidates:scan.candidates.filter{scan.items[$0].reason.group==group}
        case "other" where owner.children.count>6: ids=Array(owner.children.dropFirst(5))
        default: ids=owner.children
        }
        if let filter=q.filter?.trimmingCharacters(in:.whitespacesAndNewlines),!filter.isEmpty {
            ids=ids.filter{scan.items[$0].record.name.localizedCaseInsensitiveContains(filter)}
        }
        if q.sort==1 {
            ids.sort{scan.items[$0].record.name.localizedStandardCompare(scan.items[$1].record.name) == .orderedAscending}
        } else if q.sort==2 {
            let order=["safe":0,"review":1,"protect":2]
            ids.sort{a,b in
                let x=order[scan.items[a].kind]!,y=order[scan.items[b].kind]!
                return x==y ? scan.larger(a,b) : x<y
            }
        }
        let pages=(ids.count+49)/50, page=max(0,min(q.page ?? 0,pages-1))
        let rows=ids.dropFirst(page*50).prefix(50).map{describe($0,0)}
        let groupSize=mode=="safe" ? ids.reduce(Int64(0)){$0+scan.items[$1].bytes}:0
        return ["type":"page","mode":mode,"rows":rows,"page":page,"pages":pages,"total":ids.count,"info":info,
                "group":q.group ?? 0,"groupSize":groupSize]
    }
}

// No cache is consulted during the final verification. Validate every ancestor
// and every directory member again. Never fall back to permanent removal.
extension Scan {
    func verifiedURL(_ id: Int, check: StopFlag) throws -> URL {
        let changed=Failure("項目が変わったか、読み取れなくなりました。再スキャンしてください。")
        guard items.indices.contains(id),items[id].canStage else {throw changed}
        let location=path(id)
        guard within(location,home),location != home,canonical(location)==location else {throw changed}
        var parent=items[id].parent
        while parent>=0 {
            let r=items[parent].record
            guard let live=Record.read(path(parent),name:r.name),live.directory,live.device==r.device,live.inode==r.inode else {throw changed}
            parent=items[parent].parent
        }
        func verify(_ index: Int,_ p: String) throws {
            try check.check()
            let node=items[index]
            guard node.canStage,Record.read(p,name:node.record.name)==node.record else {throw changed}
            if node.record.directory {
                let live=try fm.contentsOfDirectory(atPath:p)
                guard live.count==node.children.count else {throw changed}
                for c in node.children {try verify(c,childPath(p,items[c].record.name))}
            }
        }
        try verify(id,location)
        return URL(fileURLWithPath:location,isDirectory:items[id].record.directory)
    }
}
