// Update check: runs at every launch and from Settings. A newer GitHub release is
// downloaded, swapped in place of the running app, and the app reopens.
import AppKit
import Foundation

@MainActor
final class Updater: ObservableObject {
    static let shared = Updater()

    enum Phase: Equatable {
        case idle
        case checking
        case upToDate
        case downloading(String)
        case installing(String)
        /// Newer version exists but this copy can't replace itself (read-only or translocated).
        case available(String)
        case checkFailed
        case installFailed
    }

    @Published private(set) var phase: Phase = .idle

    private let latestAPI = URL(string: "https://api.github.com/repos/\(repoSlug)/releases/latest")!
    let releasePage = URL(string: "https://github.com/\(repoSlug)/releases/latest")!

    var busy: Bool {
        switch phase {
        case .checking, .downloading, .installing: return true
        default: return false
        }
    }

    /// The newer release found by the last check, if any.
    private var pending: Release?
    private var timer: Timer?

    /// Version waiting to be installed: drives the update button in the window and the menu bar mark.
    var availableVersion: String? {
        switch phase {
        case .available(let v), .downloading(let v), .installing(let v): return v
        case .installFailed: return pending?.version
        default: return nil
        }
    }

    /// Checks at launch (installing by itself when automatic updates are on) and then every 6 hours.
    func start() {
        check(userInitiated: false, autoInstall: true)
        // Later checks only show the Update button: no restart in the middle of a video.
        let t = Timer(timeInterval: 6 * 3600, repeats: true) { _ in
            Task { @MainActor in Updater.shared.check(userInitiated: false, autoInstall: false) }
        }
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    /// `userInitiated`: the Settings button. Background checks install by themselves only when
    /// automatic updates are on; otherwise they just show the update button.
    func check(userInitiated: Bool = true, autoInstall: Bool = false) {
        guard !busy, !appVersion.isEmpty else { return }
        if !userInitiated, availableVersion != nil { return }   // already showing an update
        let previous = phase
        if userInitiated { phase = .checking }
        Task {
            let release: Release
            do {
                release = try await fetchLatest()
            } catch {
                phase = userInitiated ? .checkFailed : previous
                return
            }
            guard isNewer(release.version, than: appVersion) else {
                pending = nil
                phase = userInitiated ? .upToDate : previous
                return
            }
            pending = release
            if userInitiated || (autoInstall && Settings.shared.autoUpdate) {
                await installPending()
            } else {
                phase = .available(release.version)
            }
        }
    }

    /// The update button: installs the waiting version, or opens the download page when this copy
    /// can't replace itself.
    func installNow() {
        guard !busy else { return }
        guard pending != nil else { NSWorkspace.shared.open(releasePage); return }
        if case .available = phase, !canReplaceSelf { NSWorkspace.shared.open(releasePage); return }
        Task { await installPending() }
    }

    private func installPending() async {
        guard let release = pending else { return }
        do {
            try await install(release)
        } catch {
            phase = .installFailed
        }
    }

    /// Running from the DMG, from a translocated copy, or from a folder we can't write to.
    private var canReplaceSelf: Bool {
        let target = Bundle.main.bundleURL
        return target.pathExtension == "app"
            && !target.path.contains("/AppTranslocation/")
            && !target.path.hasPrefix("/Volumes/")
            && FileManager.default.isWritableFile(atPath: target.deletingLastPathComponent().path)
    }

    // MARK: - GitHub

    private struct Release: Decodable, Sendable {
        let tagName: String
        let assets: [Asset]
        struct Asset: Decodable, Sendable {
            let name: String
            let browserDownloadUrl: URL
        }
        var version: String { tagName.hasPrefix("v") ? String(tagName.dropFirst()) : tagName }
    }

    private enum UpdateError: Error { case badResponse, noDMG, noApp, wrongApp, step(String) }

    private func fetchLatest() async throws -> Release {
        var request = URLRequest(url: latestAPI)
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        request.setValue("SubtitleTranslator/\(appVersion)", forHTTPHeaderField: "User-Agent")
        request.cachePolicy = .reloadIgnoringLocalCacheData
        let (data, response) = try await URLSession.shared.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw UpdateError.badResponse }
        let decoder = JSONDecoder()
        decoder.keyDecodingStrategy = .convertFromSnakeCase
        return try decoder.decode(Release.self, from: data)
    }

    /// "1.10.0" > "1.9.2"; missing parts count as 0.
    private func isNewer(_ a: String, than b: String) -> Bool {
        let parse = { (s: String) in s.split(separator: ".").map { Int($0) ?? 0 } }
        let x = parse(a), y = parse(b)
        for i in 0..<max(x.count, y.count) {
            let l = i < x.count ? x[i] : 0
            let r = i < y.count ? y[i] : 0
            if l != r { return l > r }
        }
        return false
    }

    // MARK: - Install

    private func install(_ release: Release) async throws {
        guard let dmg = release.assets.first(where: { $0.name.lowercased().hasPrefix("subtitletranslator-") && $0.name.lowercased().hasSuffix(".dmg") })
                ?? release.assets.first(where: { $0.name.lowercased().hasSuffix(".dmg") }) else {
            throw UpdateError.noDMG
        }
        let target = Bundle.main.bundleURL
        // Can't replace this copy: show the update button, which opens the download page.
        guard canReplaceSelf else {
            phase = .available(release.version)
            return
        }

        phase = .downloading(release.version)
        let work = FileManager.default.temporaryDirectory
            .appendingPathComponent("SubtitleTranslator-update-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: work, withIntermediateDirectories: true)
        let (downloaded, response) = try await URLSession.shared.download(from: dmg.browserDownloadUrl)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw UpdateError.badResponse }
        let dmgPath = work.appendingPathComponent("update.dmg")
        try FileManager.default.moveItem(at: downloaded, to: dmgPath)

        phase = .installing(release.version)
        let bundleId = Bundle.main.bundleIdentifier ?? ""
        let staged = try await Task.detached {
            try Self.stage(dmg: dmgPath, work: work, bundleID: bundleId)
        }.value

        try Self.swapAndRelaunch(staged: staged, target: target, work: work)
        NSApp.terminate(nil)
    }

    /// Mounts the DMG and copies the app out of it into `work`.
    nonisolated private static func stage(dmg: URL, work: URL, bundleID: String) throws -> URL {
        let mount = work.appendingPathComponent("mnt", isDirectory: true)
        try FileManager.default.createDirectory(at: mount, withIntermediateDirectories: true)
        try run("/usr/bin/hdiutil", ["attach", dmg.path, "-nobrowse", "-readonly", "-noautoopen", "-mountpoint", mount.path])
        defer { try? run("/usr/bin/hdiutil", ["detach", mount.path, "-force"]) }

        let items = try FileManager.default.contentsOfDirectory(atPath: mount.path)
        guard let appFile = items.first(where: { $0.hasSuffix(".app") }) else { throw UpdateError.noApp }
        let staged = work.appendingPathComponent(appFile)
        try run("/usr/bin/ditto", [mount.appendingPathComponent(appFile).path, staged.path])
        try? run("/usr/bin/xattr", ["-dr", "com.apple.quarantine", staged.path])

        // Only ever replace ourselves with the same app.
        let newId = Bundle(url: staged)?.bundleIdentifier ?? ""
        guard !bundleID.isEmpty, newId == bundleID else { throw UpdateError.wrongApp }
        return staged
    }

    /// Starts a helper that waits for this process to quit, puts the new app in place
    /// (restoring the old one if that fails), and opens it.
    private static func swapAndRelaunch(staged: URL, target: URL, work: URL) throws {
        let script = """
        while kill -0 "$1" 2>/dev/null; do sleep 0.2; done
        if mv "$3" "$4/old.app"; then
            if ! mv "$2" "$3"; then mv "$4/old.app" "$3"; fi
        fi
        open "$3"
        rm -rf "$4"
        """
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/sh")
        p.arguments = ["-c", script, "sh", "\(ProcessInfo.processInfo.processIdentifier)",
                       staged.path, target.path, work.path]
        p.standardOutput = FileHandle.nullDevice
        p.standardError = FileHandle.nullDevice
        try p.run()
    }

    nonisolated private static func run(_ tool: String, _ args: [String]) throws {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: tool)
        p.arguments = args
        p.standardOutput = FileHandle.nullDevice
        p.standardError = FileHandle.nullDevice
        try p.run()
        p.waitUntilExit()
        guard p.terminationStatus == 0 else { throw UpdateError.step(tool) }
    }
}
