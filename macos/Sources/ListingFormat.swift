import Foundation

// A fixed-width metadata record and length-prefixed UTF-8 names avoid
// allocating a plist dictionary for every file. Only authenticated bytes
// reach Reader. The magic includes the format version.
enum ListingFormat {
    private static let magic: UInt32 = 0x324c5344
    static let maxCount = 1_200_000
    static let maxBytes = 128 * 1024 * 1024

    private struct Writer {
        var data = Data()
        mutating func put<T: FixedWidthInteger>(_ value:T) {
            var encoded=value.littleEndian
            withUnsafeBytes(of:&encoded){data.append(contentsOf:$0)}
        }
        mutating func string(_ value:String) {
            put(UInt32(value.utf8.count))
            data.append(contentsOf:value.utf8)
        }
        mutating func record(_ value:Record) {
            string(value.name)
            put(value.device); put(value.inode); put(value.size)
            put(value.modified); put(value.changed); put(value.flags)
            put(value.mode); put(value.owner); put(value.links)
        }
    }
    private struct Reader {
        let bytes:UnsafeRawBufferPointer
        var offset=0
        static let invalid=Failure("スキャン履歴を読み直します。")
        mutating func read<T:FixedWidthInteger>() throws -> T {
            let count=MemoryLayout<T>.size
            guard count<=bytes.count-offset else {throw Self.invalid}
            defer {offset+=count}
            return T(littleEndian:bytes.loadUnaligned(fromByteOffset:offset,as:T.self))
        }
        mutating func string() throws -> String {
            let count=Int(try read() as UInt32)
            guard count<=4096,count<=bytes.count-offset else {throw Self.invalid}
            defer {offset+=count}
            return String(decoding:bytes[offset..<(offset+count)],as:UTF8.self)
        }
        mutating func record() throws -> Record {
            let name=try string()
            guard !name.isEmpty,name != ".",name != "..",!name.utf8.contains(47),!name.utf8.contains(0) else {throw Self.invalid}
            return try Record(name:name,device:read(),inode:read(),size:read(),modified:read(),
                              changed:read(),flags:read(),mode:read(),owner:read(),links:read())
        }
    }
    static func encode(_ store:ListingCache.Store) throws -> Data {
        var out=Writer()
        out.put(magic);out.string(store.root);out.string(store.boot)
        out.put(store.cursor);out.put(store.created.timeIntervalSince1970.bitPattern)
        out.put(UInt32(store.pages.count))
        for (path,page) in store.pages {
            out.string(path);out.record(page.folder)
            out.put(UInt32(page.children.count))
            for row in page.children {out.record(row)}
            if out.data.count>maxBytes {throw Reader.invalid}
        }
        return out.data
    }
    static func decode(_ data:Data) throws -> ListingCache.Store {
        if data.starts(with:"bplist00".utf8) {
            // One-time import from 0.6.0.
            let old=try PropertyListDecoder().decode(ListingCache.Store.self,from:data)
            for page in old.pages.values {
                for row in page.children {
                    let name=row.name
                    guard !name.isEmpty,name != ".",name != "..",!name.utf8.contains(47),!name.utf8.contains(0) else {throw Reader.invalid}
                }
            }
            return old
        }
        return try data.withUnsafeBytes { (bytes:UnsafeRawBufferPointer) in
            var input=Reader(bytes:bytes)
            guard try input.read() == magic else {throw Reader.invalid}
            let root=try input.string(), boot=try input.string()
            let cursor:UInt64=try input.read()
            let created=Date(timeIntervalSince1970:Double(bitPattern:try input.read()))
            let count=Int(try input.read() as UInt32)
            guard count<=maxCount else {throw Reader.invalid}
            var remaining=maxCount-count
            var pages=[String:ListingCache.Page](minimumCapacity:count)
            for _ in 0..<count {
                let path=try input.string(), folder=try input.record()
                let n=Int(try input.read() as UInt32)
                guard folder.directory,n<=remaining,pages[path]==nil else {throw Reader.invalid}
                remaining-=n
                var records=[Record]()
                records.reserveCapacity(n)
                for _ in 0..<n {records.append(try input.record())}
                pages[path]=ListingCache.Page(folder:folder,children:records)
            }
            guard input.offset==bytes.count else {throw Reader.invalid}
            return ListingCache.Store(root:root,boot:boot,cursor:cursor,created:created,pages:pages)
        }
    }
}
