import Foundation
import CoreServices
import CryptoKit
import Security
import LocalAuthentication

private final class History {
    let done = DispatchSemaphore(value:0)
    var dirty=Set<String>()
    var complete=false, uncertain=false
    func replay(_ root: String, since: UInt64) -> Set<String>? {
        let queue=DispatchQueue(label:"DiskLens.History")
        var context=FSEventStreamContext(version:0,info:Unmanaged.passUnretained(self).toOpaque(),retain:nil,release:nil,copyDescription:nil)
        let callback: FSEventStreamCallback = { _, pointer, count, paths, flags, _ in
            guard let pointer=pointer else { return }
            let h=Unmanaged<History>.fromOpaque(pointer).takeUnretainedValue()
            let strings=paths.assumingMemoryBound(to:UnsafePointer<CChar>.self)
            for i in 0..<count {
                let f=flags[i]
                if f & UInt32(kFSEventStreamEventFlagMustScanSubDirs | kFSEventStreamEventFlagUserDropped |
                    kFSEventStreamEventFlagKernelDropped | kFSEventStreamEventFlagEventIdsWrapped |
                    kFSEventStreamEventFlagRootChanged | kFSEventStreamEventFlagUnmount | kFSEventStreamEventFlagMount) != 0 {
                    h.uncertain=true
                }
                if f & UInt32(kFSEventStreamEventFlagHistoryDone) != 0 { h.complete=true; h.done.signal(); continue }
                guard h.dirty.count<50000, let path=String(validatingUTF8:strings[i]) else {h.uncertain=true; continue}
                let normalized=(path as NSString).standardizingPath
                h.dirty.insert(normalized)
                h.dirty.insert((normalized as NSString).deletingLastPathComponent)
            }
        }
        let flags=UInt32(kFSEventStreamCreateFlagFileEvents | kFSEventStreamCreateFlagNoDefer | kFSEventStreamCreateFlagWatchRoot)
        guard let stream=FSEventStreamCreate(nil,callback,&context,[root] as CFArray,since,0.05,flags) else {return nil}
        FSEventStreamSetDispatchQueue(stream,queue)
        if FSEventStreamStart(stream) {
            _ = done.wait(timeout:.now()+1.25)
            FSEventStreamStop(stream)
        }
        FSEventStreamInvalidate(stream)
        FSEventStreamRelease(stream)
        queue.sync {}
        guard complete && !uncertain && dirty.allSatisfy({ within($0,root) || $0 == (root as NSString).deletingLastPathComponent }) else {return nil}
        return dirty
    }
}

// Never reuse a listing from a different boot, root, volume or generation.
// The cursor precedes the walk, so events concurrent with it are replayed.
final class ListingCache {
    struct Page: Codable { let folder: Record; let children: [Record] }
    struct Store: Codable {
        let root: String
        let boot: String
        let cursor: UInt64
        let created: Date
        var pages: [String:Page]
    }
    private(set) var current: Store
    private var previous=[String:Page]()
    private var dirty=Set<String>()
    private var remaining=ListingFormat.maxCount
    private var budget=ListingFormat.maxBytes-16384
    private let key: SymmetricKey
    private let location: URL
    private(set) var incremental=false
    static func bootID() -> String? {
        var bytes=[CChar](repeating:0,count:128)
        var len=bytes.count
        guard sysctlbyname("kern.bootsessionuuid",&bytes,&len,nil,0)==0 else {return nil}
        return String(cString:bytes)
    }
    private static func secret() -> SymmetricKey? {
        let id: [String:Any] = [kSecClass as String:kSecClassGenericPassword,
            kSecAttrService as String:"io.github.M-k31t0.DiskLens",
            kSecAttrAccount as String:"scan-cache-v1"]
        var query=id, stored: CFTypeRef?
        query[kSecReturnData as String]=true
        let context=LAContext()
        context.interactionNotAllowed=true
        query[kSecUseAuthenticationContext as String]=context
        // Ad-hoc updates change the code identity. The file-based macOS
        // keychain can prompt for the previous build's key despite LAContext.
        // Cache lookups run on the serial scan queue and must never wait for UI.
        var previous=DarwinBoolean(false)
        guard SecKeychainGetUserInteractionAllowed(&previous)==errSecSuccess,
              SecKeychainSetUserInteractionAllowed(false)==errSecSuccess else {return nil}
        defer {SecKeychainSetUserInteractionAllowed(previous.boolValue)}
        let result=SecItemCopyMatching(query as CFDictionary,&stored)
        if result==errSecSuccess,let bytes=stored as? Data,bytes.count==32 {return SymmetricKey(data:bytes)}
        guard result==errSecItemNotFound else {return nil}
        let key=SymmetricKey(size:.bits256)
        var add=id
        add[kSecValueData as String]=key.withUnsafeBytes{Data($0)}
        add[kSecAttrAccessible as String]=kSecAttrAccessibleWhenUnlockedThisDeviceOnly
        return SecItemAdd(add as CFDictionary,nil)==errSecSuccess ? key:nil
    }
    static func open(_ path: String, force: Bool, memory:Store?=nil) -> ListingCache? {
        guard within(path,home), let device=Record.read(home,name:"")?.device,
              Record.read(path,name:"")?.device==device, let key=secret(),
              let base=fm.urls(for:.cachesDirectory,in:.userDomainMask).first,
              let boot=bootID() else {return nil}
        return ListingCache(path,base.appendingPathComponent("io.github.M-k31t0.DiskLens/scan-v1"),key,boot,force,memory)
    }
    init(_ root: String,_ file: URL,_ key: SymmetricKey,_ boot: String,_ force: Bool,_ memory:Store?=nil) {
        self.key=key; location=file
        let now=FSEventsGetCurrentEventId()
        current=Store(root:root,boot:boot,cursor:now,created:Date(),pages:[:])
        func readDisk()->Store? {
            guard let data=try? Data(contentsOf:file,options:.mappedIfSafe),data.count<=ListingFormat.maxBytes+64,
                  let box=try? AES.GCM.SealedBox(combined:data),let plain=try? AES.GCM.open(box,using:key) else { return nil }
            return try? ListingFormat.decode(plain)
        }
        guard !force,now>0,let old=(memory?.root == root ? memory : readDisk()),
              old.root==root,old.boot==boot,old.cursor>0,old.cursor<=now,
              Date().timeIntervalSince(old.created)<86400,
              let changes=History().replay(root,since:old.cursor) else {return}
        previous=old.pages
        dirty=changes
        incremental=true
    }
    func listing(_ path: String,_ folder: Record) -> [Record]? {
        guard !dirty.contains(path),let page=previous[path],page.folder==folder,
              !page.children.contains(where:{MediaLibrary.excludes($0.name,in:path)}) else {
            return nil
        }
        remember(path,folder,page.children)
        return page.children
    }
    func remember(_ path: String,_ folder: Record,_ contents: [Record]) {
        if contents.count>=remaining || budget<=0 {return}
        var length=path.utf8.count+folder.name.utf8.count+64
        for item in contents {
            if !item.directory && item.links>1 {return}
            length+=56+item.name.utf8.count
        }
        if length>budget {return}
        budget-=length
        remaining-=contents.count+1
        current.pages[path]=Page(folder:folder,children:contents)
    }
    func save() throws {
        previous.removeAll()
        let plain=try ListingFormat.encode(current)
        guard let bytes=try AES.GCM.seal(plain,using:key).combined else {return}
        try fm.createDirectory(at:location.deletingLastPathComponent(),withIntermediateDirectories:true,attributes:[.posixPermissions:0o700])
        try bytes.write(to:location,options:.atomic)
    }
}
