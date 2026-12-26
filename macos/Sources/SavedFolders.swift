import Foundation

// Only a URL returned by the system picker can add a folder. The saved path
// is for display and identity checks, never a fallback for a failed bookmark.
struct SavedFolder: Codable, Equatable {
    let path: String
    let inode: UInt64
    let bookmark: Data

    static func make(_ url: URL) throws -> SavedFolder {
        let path = url.path
        guard url.isFileURL, path.hasPrefix("/"), !within(home,path),
              !MediaLibrary.contains(path), !path.split(separator:"/").contains(where: { $0 == ".Trash" || $0 == ".Trashes" }),
              let row = Record.read(path,name:""), row.directory, !row.offline, canonical(path) == path else {
            throw Failure("この場所は登録できません。ホーム内のフォルダや外付けディスクを選択してください。")
        }
        let data = try url.bookmarkData(options:[.withSecurityScope,.securityScopeAllowOnlyReadAccess],
                                        includingResourceValuesForKeys:nil,relativeTo:nil)
        return SavedFolder(path:path,inode:row.inode,bookmark:data)
    }

    // Keep the scope alive only for this scan, including on cancellation.
    func withAccess(_ body: (Record, SavedFolder) throws -> Void) throws {
        var stale = false
        let url = try URL(resolvingBookmarkData:bookmark,options:[.withSecurityScope,.withoutUI,.withoutMounting],
                          relativeTo:nil,bookmarkDataIsStale:&stale)
        guard url.isFileURL, url.path == path, !within(home,path), !MediaLibrary.contains(path),
              url.startAccessingSecurityScopedResource() else {throw Failure("再選択が必要です。")}
        defer {url.stopAccessingSecurityScopedResource()}
        guard let row = Record.read(path,name:url.lastPathComponent), row.directory, !row.offline,
              row.inode == inode, canonical(path) == path else {throw Failure("フォルダが変更されました。")}
        let renewed = stale ? (try? Self.make(url)) : nil
        try body(row,renewed ?? self)
    }
}

struct FolderStore {
    let file: URL
    static var local: FolderStore {
        let base = fm.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0]
        let id = Bundle.main.bundleIdentifier ?? "io.github.M-k31t0.DiskLens"
        return FolderStore(file:base.appendingPathComponent(id+"/scan-folders-v1.plist"))
    }

    func load() throws -> [SavedFolder] {
        guard fm.fileExists(atPath:file.path) else {return []}
        return try PropertyListDecoder().decode([SavedFolder].self,from:Data(contentsOf:file))
    }

    func save(_ folders: [SavedFolder]) throws {
        if folders.isEmpty {
            if fm.fileExists(atPath:file.path) {try fm.removeItem(at:file)}
            return
        }
        try fm.createDirectory(at:file.deletingLastPathComponent(),withIntermediateDirectories:true,
                               attributes:[.posixPermissions:0o700])
        let encoder = PropertyListEncoder()
        encoder.outputFormat = .binary
        try encoder.encode(folders).write(to:file,options:.atomic)
    }

    static func adding(_ urls: [URL], to folders: [SavedFolder]) throws -> [SavedFolder] {
        var result = folders
        for url in urls {
            let entry = try SavedFolder.make(url)
            if let i = result.firstIndex(where:{$0.path == entry.path}) {result[i] = entry}
            else {result.append(entry)}
        }
        return result
    }
}
