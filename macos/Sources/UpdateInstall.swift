import AppKit
import Darwin

enum MacInstaller {
    struct LaunchPolicyError: Error {}
    private static let bundleID = "io.github.M-k31t0.DiskLens"
    private static let locationError = Failure("この場所では自動更新できません。DiskLens をアプリケーションフォルダに移し、書き込み権限を確認してください。")

    // Read from disk, not Bundle(url:), which can return cached metadata after a swap.
    private static func matches(_ app: URL, version: String) -> Bool {
        guard Record.read(app.path,name:"")?.directory == true,
              let data = try? Data(contentsOf:app.appendingPathComponent("Contents/Info.plist")),
              let info = try? PropertyListSerialization.propertyList(from:data,format:nil) as? [String:Any] else {return false}
        return info["CFBundleIdentifier"] as? String == bundleID &&
            info["CFBundleExecutable"] as? String == "DiskLens" &&
            info["CFBundlePackageType"] as? String == "APPL" &&
            info["CFBundleShortVersionString"] as? String == version
    }

    private static func run(_ executable: String, _ arguments: [String]) throws {
        let process = Process()
        process.executableURL = URL(fileURLWithPath:executable)
        process.arguments = arguments
        process.standardInput = FileHandle.nullDevice
        try process.run()
        process.waitUntilExit()
        guard process.terminationReason == .exit, process.terminationStatus == 0 else {
            throw Failure("更新ファイルを展開または検証できませんでした。")
        }
    }

    // A valid code signature can be ad-hoc. Check the system's execution policy
    // on the actual staged copy before replacing the running app.
    static func approvedForLaunch(_ app: URL) -> Bool {
        do {
            try run("/usr/sbin/spctl",["--assess","--type","execute",app.path])
            return true
        } catch {return false}
    }

    // Called off the main actor, only after signature and digest verification.
    static func install(_ data: Data, version: String, current: String, at target: URL,
                        assess: (URL) -> Bool = approvedForLaunch,
                        launch: @MainActor (URL) async throws -> Void) async throws {
        guard MacUpdates.newer("v"+version,than:current),
              target.pathExtension == "app", !target.pathComponents.contains("AppTranslocation"),
              let original = Record.read(target.path,name:""), original.directory,
              matches(target,version:current), fm.isWritableFile(atPath:target.deletingLastPathComponent().path),
              let directory = try? fm.url(for:.itemReplacementDirectory,in:.userDomainMask,
                                          appropriateFor:target,create:true) else {throw locationError}

        let image = directory.appendingPathComponent("DiskLens.dmg")
        let mount = directory.appendingPathComponent("volume")
        let staged = directory.appendingPathComponent("DiskLens.app")
        var mounted = false, keepBackup = false
        defer {
            if mounted, (try? run("/usr/bin/hdiutil",["detach","-quiet",mount.path])) != nil {mounted = false}
            if !mounted && !keepBackup {try? fm.removeItem(at:directory)}
        }

        try data.write(to:image,options:.withoutOverwriting)
        try fm.createDirectory(at:mount,withIntermediateDirectories:false)
        try run("/usr/bin/hdiutil",["attach","-quiet","-readonly","-nobrowse","-noautoopen","-mountpoint",mount.path,image.path])
        mounted = true
        let source = mount.appendingPathComponent("DiskLens.app")
        guard matches(source,version:version) else {throw Failure("更新ファイルのアプリまたはバージョンが一致しません。")}
        try fm.copyItem(at:source,to:staged)
        try run("/usr/bin/hdiutil",["detach","-quiet",mount.path])
        mounted = false
        guard let replacement = Record.read(staged.path,name:""), matches(staged,version:version) else {throw locationError}
        try run("/usr/bin/codesign",["--verify","--deep","--strict","--all-architectures",staged.path])
        guard assess(staged) else {throw LaunchPolicyError()}

        // A same-volume exchange never leaves an empty installation path. Keep
        // the running bundle intact until its successor finishes launching.
        guard Record.read(staged.path,name:"") == replacement,
              Record.read(target.path,name:"") == original,
              renamex_np(staged.path,target.path,UInt32(RENAME_SWAP)) == 0 else {throw locationError}
        do {
            try await launch(target)
        } catch {
            // The system's launch alert can also move the rejected app to Trash.
            // Restore into an empty path, but never overwrite a third-party replacement.
            let live = Record.read(target.path,name:"")
            let ours = live?.device == replacement.device && live?.inode == replacement.inode
            guard (live == nil || ours),
                  renamex_np(staged.path,target.path,UInt32(ours ? RENAME_SWAP : RENAME_EXCL)) == 0 else {
                keepBackup = true
                throw Failure("旧版を元に戻せませんでした。旧版の保存先は \(staged.path) です。")
            }
            throw Failure("新版を起動できなかったため旧版に戻しました。GitHub のリリースから手動で更新してください。")
        }
    }

    @MainActor static func relaunch(_ target: URL) async throws {
        let configuration = NSWorkspace.OpenConfiguration()
        configuration.createsNewApplicationInstance = true
        let app = try await NSWorkspace.shared.openApplication(at:target,configuration:configuration)
        // Launch Services can return a pending process while macOS is still
        // deciding whether it may start. Wait for AppKit to finish launching.
        guard app != NSRunningApplication.current else {throw URLError(.cannotOpenFile)}
        for _ in 0..<300 {
            if app.isTerminated {break}
            if app.isFinishedLaunching && app.bundleIdentifier == bundleID {return}
            try await Task.sleep(nanoseconds:100_000_000)
        }
        throw URLError(.cannotOpenFile)
    }
}
