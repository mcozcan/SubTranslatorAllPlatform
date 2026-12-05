// The translation loop: find the window, capture the subtitle region, read it (Vision),
// translate it (Google) and show the result over the original subtitle.
import AppKit
import ScreenCaptureKit
import Vision

// MARK: - Reading text (Vision OCR)

struct ReadResult {
    let text: String
    let mask: CGImage?
    let brightFraction: Double
}

enum SubtitleReader {
    /// Keeps only pixels whose R, G and B are all ≥ `threshold` (subtitles are usually white with a dark
    /// outline), then reads the black-on-white result. `threshold` 0 reads the image as it is.
    static func read(_ image: CGImage, threshold: Int, language: String?, keepMask: Bool) -> ReadResult {
        var input = image
        var fraction = 1.0
        if threshold > 0, let (mask, f) = binarize(image, threshold: threshold) {
            fraction = f
            // Almost nothing bright (no subtitle), or a bright scene / menu: skip OCR.
            if f < 0.0008 || f > 0.55 { return ReadResult(text: "", mask: keepMask ? mask : nil, brightFraction: f) }
            input = mask
        }
        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.usesLanguageCorrection = true
        if let language, (try? request.supportedRecognitionLanguages())?.contains(language) == true {
            request.recognitionLanguages = [language]
        } else {
            request.automaticallyDetectsLanguage = true
        }
        try? VNImageRequestHandler(cgImage: input, options: [:]).perform([request])
        let lines = (request.results ?? [])
            .filter { ($0.topCandidates(1).first?.confidence ?? 0) >= 0.3 }
            .sorted {   // top to bottom, then left to right (Vision's origin is bottom-left)
                abs($0.boundingBox.midY - $1.boundingBox.midY) > 0.08
                    ? $0.boundingBox.midY > $1.boundingBox.midY
                    : $0.boundingBox.minX < $1.boundingBox.minX
            }
            .compactMap { $0.topCandidates(1).first?.string.trimmingCharacters(in: .whitespaces) }
        let text = lines.joined(separator: " ").replacingOccurrences(of: "  ", with: " ")
        return ReadResult(text: text, mask: keepMask && threshold > 0 ? input : nil, brightFraction: fraction)
    }

    private static func binarize(_ image: CGImage, threshold: Int) -> (CGImage, Double)? {
        let w = image.width, h = image.height
        guard w > 0, h > 0,
              let src = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                  space: CGColorSpaceCreateDeviceRGB(),
                                  bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue),
              let dst = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w,
                                  space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue),
              let sp = src.data?.assumingMemoryBound(to: UInt8.self),
              let dp = dst.data?.assumingMemoryBound(to: UInt8.self) else { return nil }
        src.draw(image, in: CGRect(x: 0, y: 0, width: w, height: h))
        let t = UInt8(clamping: threshold)
        var bright = 0
        for i in 0..<(w * h) {
            let p = i * 4
            if sp[p] >= t && sp[p + 1] >= t && sp[p + 2] >= t { dp[i] = 0; bright += 1 } else { dp[i] = 255 }
        }
        guard let out = dst.makeImage() else { return nil }
        return (out, Double(bright) / Double(w * h))
    }
}

// MARK: - Translation (Google, unofficial free endpoints, same as the Windows version)

actor Translator {
    private var cache: [String: String] = [:]
    private var pairKey = ""
    /// Why the last translation failed (empty after a success).
    private(set) var lastError = ""

    /// Translates with the chosen service. A new language pair or new service settings clear the cache.
    func translate(_ text: String, from: String, to: String, config: ServiceConfig) async -> String? {
        let key = from + ">" + to + "|" + Self.fingerprint(config)
        if key != pairKey { cache.removeAll(); pairKey = key; lastError = "" }
        if let hit = cache[text] { return hit }
        let result: String?
        if config.service == .google {
            result = await google(text, from: from, to: to)
            if result == nil { lastError = L("Translation failed. Check your internet connection.") }
        } else {
            do {
                result = try await TranslationLogic.translate(text, from: from, to: to, config: config)
            } catch let e as ServiceError {
                lastError = e.message
                return nil
            } catch {
                lastError = error.localizedDescription
                return nil
            }
        }
        // The pair or the service may have been changed while the request was running.
        guard let result, !result.isEmpty, key == pairKey else { return nil }
        lastError = ""
        if cache.count > 5000 { cache.removeAll() }
        cache[text] = result
        return result
    }

    private static func fingerprint(_ c: ServiceConfig) -> String {
        switch c.service {
        case .google: return "google"
        case .deepl: return "deepl|" + c.deeplKey
        case .deepseek: return "deepseek|" + c.deepseekKey + "|" + c.deepseekModel
        case .ollama: return "ollama|" + c.ollamaURL + "|" + c.ollamaModel
        case .openai: return "openai|" + c.aiURL + "|" + c.aiKey + "|" + c.aiModel
        }
    }

    private func google(_ text: String, from: String, to: String) async -> String? {
        let allowed = CharacterSet.alphanumerics.union(CharacterSet(charactersIn: "-._~"))
        guard let q = text.addingPercentEncoding(withAllowedCharacters: allowed) else { return nil }
        let sl = Languages.isAuto(from) ? "auto" : from, tl = to
        let urls = [
            "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=\(sl)&tl=\(tl)&q=\(q)",
            "https://translate.googleapis.com/translate_a/single?client=gtx&sl=\(sl)&tl=\(tl)&dt=t&q=\(q)",
        ]
        for string in urls {
            guard let url = URL(string: string) else { continue }
            var request = URLRequest(url: url, timeoutInterval: 6)
            request.setValue("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)", forHTTPHeaderField: "User-Agent")
            guard let (data, response) = try? await URLSession.shared.data(for: request),
                  (response as? HTTPURLResponse)?.statusCode == 200,
                  let result = Self.parse(data), !result.isEmpty else { continue }
            return result
        }
        return nil
    }

    /// Known response shapes:
    ///   clients5, fixed source: ["text", ...]
    ///   clients5, sl=auto:      [["text","detected-lang"], ...]
    ///   clients5, older form:   {"sentences":[{"trans":"text"},...],"src":"lang"}
    ///   gtx:                    [[["text","source",..],..], null, "lang", ...]
    static func parse(_ data: Data) -> String? {
        guard let root = try? JSONSerialization.jsonObject(with: data) else { return nil }
        var out = ""
        if let obj = root as? [String: Any] {
            for s in obj["sentences"] as? [[String: Any]] ?? [] { out += s["trans"] as? String ?? "" }
            return out.trimmingCharacters(in: .whitespacesAndNewlines)
        }
        guard let arr = root as? [Any], let first = arr.first else { return nil }
        if first is String {
            for e in arr { out += e as? String ?? "" }
        } else if let firstArr = first as? [Any], firstArr.first is String {
            for e in arr { if let a = e as? [Any], let s = a.first as? String { out += s } }
        } else if let parts = first as? [Any] {
            for p in parts { if let a = p as? [Any], let s = a.first as? String { out += s } }
        }
        return out.trimmingCharacters(in: .whitespacesAndNewlines)
    }
}

// MARK: - Engine

enum EngineStatus: Equatable {
    case off, noPermission, noTarget, noText, reading, translated, translationFailed

    var text: String {
        switch self {
        case .off: return L("Translation is off")
        case .noPermission: return L("Screen Recording permission is needed")
        case .noTarget: return L("No window to read")
        case .noText: return L("Waiting for subtitles…")
        case .reading: return L("Reading…")
        case .translated: return L("Translated")
        case .translationFailed: return L("Translation failed. Check your internet connection.")
        }
    }
}

struct TargetApp: Identifiable, Hashable {
    var id: String { bundleID }
    let bundleID: String
    let name: String
}

@MainActor
final class Engine: ObservableObject {
    static let shared = Engine()

    @Published var enabled = true { didSet { UserDefaults.standard.set(enabled, forKey: "engine.enabled"); if !enabled { hideAll() } } }
    @Published private(set) var status: EngineStatus = .noText
    @Published private(set) var previewImage: NSImage?
    @Published private(set) var previewMask: NSImage?
    @Published var showMask = false
    @Published private(set) var readText = ""
    @Published private(set) var translation = ""
    /// The real reason the last translation failed (shown instead of the generic message).
    @Published private(set) var translationError = ""
    @Published private(set) var targetName = ""
    @Published private(set) var targetSize = CGSize.zero
    @Published private(set) var apps: [TargetApp] = []
    @Published private(set) var hasPermission = CGPreflightScreenCaptureAccess()

    private let settings = Settings.shared
    private let translator = Translator()
    private var loop: Task<Void, Never>?
    private var lastFrontPID: pid_t = 0
    private var windows: [SCWindow] = []
    private var windowsFetched = Date.distantPast
    /// The window being read, in global top-left coordinates (ScreenCaptureKit's).
    private(set) var targetWindow: SCWindow?

    private var stableCandidate = "", stableCount = 0
    private var shownSource = ""
    private var lastSeen = Date.distantPast
    private var generation = 0

    private init() {
        UserDefaults.standard.register(defaults: ["engine.enabled": true])
        enabled = UserDefaults.standard.bool(forKey: "engine.enabled")
        lastFrontPID = NSWorkspace.shared.frontmostApplication?.processIdentifier ?? 0
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didActivateApplicationNotification,
                                                          object: nil, queue: .main) { note in
            let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
            MainActor.assumeIsolated {
                guard let app, app.processIdentifier != ProcessInfo.processInfo.processIdentifier else { return }
                Engine.shared.lastFrontPID = app.processIdentifier
                Engine.shared.windowsFetched = .distantPast
            }
        }
        if demoMode { loadDemo() }
    }

    func start() {
        guard loop == nil, !demoMode else { return }
        loop = Task { [weak self] in
            while !Task.isCancelled {
                guard let self else { return }
                await self.tick()
                let ms = max(100, self.settings.intervalMs)
                try? await Task.sleep(nanoseconds: UInt64(ms * 1_000_000))
            }
        }
    }

    func requestPermission() {
        if !CGRequestScreenCaptureAccess(),
           let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture") {
            NSWorkspace.shared.open(url)
        }
        hasPermission = CGPreflightScreenCaptureAccess()
    }

    /// Forget what is shown so the next stable line is translated into the new language.
    func languagesChanged() {
        generation += 1
        translationError = ""
        shownSource = ""
        stableCandidate = ""; stableCount = 0
        Overlay.shared.hide()
    }

    func hideAll() {
        Overlay.shared.hide()
        RegionFrame.shared.hide()
    }

    func toggle() {
        enabled.toggle()
        Toast.show(enabled ? L("Translation on · %@", Languages.pair(settings.sourceLanguage, settings.targetLanguage))
                           : L("Translation off"))
    }

    // MARK: Targets

    /// Running apps with a Dock icon, for the Target window picker (no permission needed).
    func refreshApps() async {
        let own = Bundle.main.bundleIdentifier
        var seen = Set<String>()
        apps = NSWorkspace.shared.runningApplications
            .filter { $0.activationPolicy == .regular }
            .compactMap { app -> TargetApp? in
                guard let id = app.bundleIdentifier, id != own, seen.insert(id).inserted else { return nil }
                return TargetApp(bundleID: id, name: app.localizedName ?? id)
            }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    /// Display name for a bundle identifier, even when the app is not running.
    func appName(for bundleID: String) -> String {
        if let app = apps.first(where: { $0.bundleID == bundleID }) { return app.name }
        if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) {
            return FileManager.default.displayName(atPath: url.path).replacingOccurrences(of: ".app", with: "")
        }
        return bundleID
    }

    private func findTarget() async -> SCWindow? {
        if Date().timeIntervalSince(windowsFetched) > 1 {
            guard let content = try? await SCShareableContent.excludingDesktopWindows(true, onScreenWindowsOnly: true) else {
                hasPermission = CGPreflightScreenCaptureAccess()
                return nil
            }
            windows = content.windows
            windowsFetched = Date()
            hasPermission = true
        }
        let candidates = windows.filter { w in
            guard w.windowLayer == 0, w.frame.width > 200, w.frame.height > 150, let app = w.owningApplication else { return false }
            if settings.targetApp.isEmpty { return app.processID == lastFrontPID }
            return app.bundleIdentifier == settings.targetApp
        }
        return candidates.max { $0.frame.width * $0.frame.height < $1.frame.width * $1.frame.height }
    }

    /// The subtitle region in global top-left coordinates.
    func regionRect(in window: SCWindow) -> CGRect {
        let f = window.frame, r = settings.region
        return CGRect(x: f.minX + f.width * r.minX, y: f.minY + f.height * r.minY,
                      width: f.width * r.width, height: f.height * r.height)
    }

    // MARK: Loop

    private func tick() async {
        guard enabled else { status = .off; return }
        guard hasPermission || CGPreflightScreenCaptureAccess() else {
            status = .noPermission
            hideAll()
            return
        }
        guard let window = await findTarget() else {
            targetWindow = nil
            targetName = ""
            Overlay.shared.hide()
            RegionFrame.shared.hide()
            status = hasPermission ? .noTarget : .noPermission
            return
        }
        targetWindow = window
        targetName = window.owningApplication?.applicationName ?? ""
        targetSize = window.frame.size
        let region = regionRect(in: window)
        if settings.showFrame { RegionFrame.shared.show(region) } else { RegionFrame.shared.hide() }

        // Capture only the region, from the window itself (works even when other windows cover it).
        let config = SCStreamConfiguration()
        let scale = Overlay.screen(containing: region)?.backingScaleFactor ?? 2
        let f = window.frame, r = settings.region
        config.sourceRect = CGRect(x: f.width * r.minX, y: f.height * r.minY, width: f.width * r.width, height: f.height * r.height)
        config.width = max(16, Int(region.width * scale))
        config.height = max(16, Int(region.height * scale))
        config.showsCursor = false
        let filter = SCContentFilter(desktopIndependentWindow: window)
        guard let shot = try? await SCScreenshotManager.captureImage(contentFilter: filter, configuration: config) else {
            status = .noTarget
            return
        }

        let threshold = Int(settings.textBrightness)
        let language = Languages.visionLanguage(settings.sourceLanguage)
        let keepMask = showMask
        let result = await Task.detached(priority: .userInitiated) {
            SubtitleReader.read(shot, threshold: threshold, language: language, keepMask: keepMask)
        }.value
        previewImage = NSImage(cgImage: shot, size: NSSize(width: shot.width, height: shot.height))
        previewMask = result.mask.map { NSImage(cgImage: $0, size: NSSize(width: $0.width, height: $0.height)) }

        let text = result.text
        if text.count < 3 {
            if Date().timeIntervalSince(lastSeen) > 0.7 { Overlay.shared.hide() }
            stableCandidate = ""; stableCount = 0
            readText = ""
            status = .noText
            return
        }
        lastSeen = Date()
        readText = text

        // Translate only after the same text was read twice in a row (skips lines still fading in).
        if Self.similar(text, stableCandidate) { stableCount += 1 } else { stableCandidate = text; stableCount = 1 }
        if Self.similar(text, shownSource) {
            if !translation.isEmpty { Overlay.shared.show(translation, over: region) }
            status = .translated
            return
        }
        guard stableCount >= 2 else { status = .reading; return }

        let gen = generation
        let translated = await translator.translate(text, from: settings.sourceLanguage, to: settings.targetLanguage,
                                                   config: settings.serviceConfig)
        guard gen == generation else { return }
        guard let translated, !translated.isEmpty else {
            translationError = await translator.lastError
            status = .translationFailed
            return
        }
        translationError = ""
        shownSource = text
        translation = translated
        status = .translated
        Overlay.shared.show(translated, over: region)
    }

    static func similar(_ a: String, _ b: String) -> Bool {
        if a.isEmpty || b.isEmpty { return false }
        if a == b { return true }
        let x = Array(a), y = Array(b)
        if abs(x.count - y.count) > 40 { return false }
        var prev = Array(0...y.count), cur = [Int](repeating: 0, count: y.count + 1)
        for i in 1...x.count {
            cur[0] = i
            for j in 1...max(1, y.count) where j <= y.count {
                cur[j] = min(cur[j - 1] + 1, prev[j] + 1, prev[j - 1] + (x[i - 1] == y[j - 1] ? 0 : 1))
            }
            swap(&prev, &cur)
        }
        return prev[y.count] <= max(2, max(x.count, y.count) / 10)
    }

    // MARK: Demo (README screenshots)

    private func loadDemo() {
        let sample = SampleImages.subtitle("Meet me at the old train station at midnight.", width: 1100, height: 210)
        previewImage = NSImage(cgImage: sample, size: NSSize(width: sample.width, height: sample.height))
        if let (mask, _) = SubtitleReader.readMaskForDemo(sample) {
            previewMask = NSImage(cgImage: mask, size: NSSize(width: mask.width, height: mask.height))
        }
        readText = "Meet me at the old train station at midnight."
        translation = Settings.shared.targetLanguage == "de" ? "Triff mich um Mitternacht am alten Bahnhof."
                                                             : "Gece yarısı eski tren istasyonunda buluşalım."
        targetName = "IINA"
        targetSize = CGSize(width: 1920, height: 1080)
        status = .translated
        hasPermission = true
    }
}

extension SubtitleReader {
    static func readMaskForDemo(_ image: CGImage) -> (CGImage, Double)? {
        let r = read(image, threshold: 200, language: "en-US", keepMask: true)
        return r.mask.map { ($0, r.brightFraction) }
    }
}

// MARK: - Sample images (self-test, demo, region preview)

enum SampleImages {
    /// White subtitle text with a dark outline on a busy, noisy scene.
    static func subtitle(_ text: String, width: Int, height: Int, seed: UInt64 = 7) -> CGImage {
        let ctx = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
                            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        // Scene: dusky gradient, hills and random specks.
        let colors = [CGColor(srgbRed: 0.16, green: 0.22, blue: 0.30, alpha: 1), CGColor(srgbRed: 0.33, green: 0.38, blue: 0.30, alpha: 1)]
        let g = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: colors as CFArray, locations: nil)!
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: CGFloat(height)), end: .zero, options: [])
        var rng = seed
        func next() -> Double { rng = rng &* 6364136223846793005 &+ 1442695040888963407; return Double(rng >> 33) / Double(1 << 31) }
        for _ in 0..<(width * height / 60) {
            let v = CGFloat(0.2 + next() * 0.45)
            ctx.setFillColor(CGColor(srgbRed: v, green: v * 0.95, blue: v * 0.8, alpha: 1))
            ctx.fill(CGRect(x: next() * Double(width), y: next() * Double(height), width: 2, height: 2))
        }
        // Subtitle.
        let font = NSFont.systemFont(ofSize: CGFloat(height) * 0.2, weight: .semibold)
        let ns = NSGraphicsContext(cgContext: ctx, flipped: false)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = ns
        let para = NSMutableParagraphStyle(); para.alignment = .center
        let outline = NSAttributedString(string: text, attributes: [.font: font, .foregroundColor: NSColor.black,
                                                                     .strokeColor: NSColor.black, .strokeWidth: 12,
                                                                     .paragraphStyle: para])
        let fill = NSAttributedString(string: text, attributes: [.font: font, .foregroundColor: NSColor.white, .paragraphStyle: para])
        let rect = CGRect(x: 10, y: CGFloat(height) * 0.32, width: CGFloat(width) - 20, height: CGFloat(height) * 0.4)
        outline.draw(in: rect)
        fill.draw(in: rect)
        NSGraphicsContext.restoreGraphicsState()
        return ctx.makeImage()!
    }
}
