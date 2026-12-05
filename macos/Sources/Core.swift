// Localization, languages and settings.
import SwiftUI
import AppKit

let appName = "SubTranslator"
let appVersion = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? ""
/// One repository holds the Windows, macOS and Linux versions and their releases. Change the name here only.
let repoSlug = "mcozcan/SubTranslatorAllPlatform"
let repoURL = URL(string: "https://github.com/\(repoSlug)")!
let creditName = "mcozcan.com"
let creditURL = URL(string: "https://mcozcan.com")!
/// DEMO=1 fills the preview with a sample subtitle, for README screenshots.
let demoMode = ProcessInfo.processInfo.environment["DEMO"] != nil

// MARK: - Localization

/// Looks up `key` (the English text) in the selected interface language.
func L(_ key: String) -> String { langBundle.localizedString(forKey: key, value: key, table: nil) }
func L(_ key: String, _ args: CVarArg...) -> String { String(format: L(key), arguments: args) }

private var langBundle = bundle(for: UserDefaults.standard.string(forKey: "ui.language") ?? "")
private(set) var langLocale = locale(for: UserDefaults.standard.string(forKey: "ui.language") ?? "")

private func bundle(for code: String) -> Bundle {
    let wanted = code.isEmpty ? (Locale.preferredLanguages.first?.hasPrefix("tr") == true ? "tr" : "en") : code
    guard let path = Bundle.main.path(forResource: wanted, ofType: "lproj"), let b = Bundle(path: path) else { return .main }
    return b
}
private func locale(for code: String) -> Locale { code.isEmpty ? .current : Locale(identifier: code) }

func setInterfaceLanguage(_ code: String) {
    langBundle = bundle(for: code)
    langLocale = locale(for: code)
}

/// The interface language actually in use ("en" or "tr").
var interfaceLanguage: String {
    let code = UserDefaults.standard.string(forKey: "ui.language") ?? ""
    if !code.isEmpty { return code }
    return Locale.preferredLanguages.first?.hasPrefix("tr") == true ? "tr" : "en"
}

func upper(_ s: String) -> String { s.uppercased(with: langLocale) }

// MARK: - Languages

enum Languages {
    /// Shown in menus. Any other Google Translate code can be typed in.
    static let common: [(code: String, name: String)] = [
        ("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
        ("it", "Italiano"), ("pt", "Português"), ("ru", "Русский"), ("ar", "العربية"), ("ja", "日本語"),
        ("ko", "한국어"), ("zh-CN", "中文 (简体)"), ("pl", "Polski"), ("nl", "Nederlands"), ("uk", "Українська"),
        ("az", "Azərbaycanca"), ("el", "Ελληνικά"), ("hi", "हिन्दी"), ("id", "Bahasa Indonesia"), ("vi", "Tiếng Việt"),
    ]

    static func isAuto(_ code: String) -> Bool { code.isEmpty || code.lowercased() == "auto" }

    static func name(_ code: String) -> String {
        if isAuto(code) { return L("Auto-detect") }
        return common.first { $0.code.lowercased() == code.lowercased() }?.name
            ?? Locale(identifier: interfaceLanguage).localizedString(forIdentifier: code)?.capitalized(with: langLocale)
            ?? code
    }

    static func short(_ code: String) -> String { isAuto(code) ? "Auto" : code.uppercased() }
    static func pair(_ source: String, _ target: String) -> String { "\(short(source)) → \(short(target))" }

    /// Google codes look like "de", "haw", "zh-CN", "zh-TW", "mni-Mtei", "iw".
    static func isValid(_ code: String) -> Bool {
        code.range(of: "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?$", options: .regularExpression) != nil
    }

    /// Vision text-recognition language for a Google code (nil: let Vision detect it).
    static func visionLanguage(_ code: String) -> String? {
        if isAuto(code) { return nil }
        let map: [String: String] = [
            "en": "en-US", "tr": "tr-TR", "de": "de-DE", "fr": "fr-FR", "es": "es-ES", "it": "it-IT",
            "pt": "pt-BR", "ru": "ru-RU", "uk": "uk-UA", "ja": "ja-JP", "ko": "ko-KR", "zh-CN": "zh-Hans",
            "zh-TW": "zh-Hant", "ar": "ar-SA", "pl": "pl-PL", "nl": "nl-NL", "vi": "vi-VT", "id": "id-ID",
        ]
        return map[code] ?? code
    }
}

// MARK: - Settings

enum OverlayPosition: String { case over, above }

/// Everything in the window, saved to UserDefaults as it changes.
@MainActor
final class Settings: ObservableObject {
    static let shared = Settings()
    private let d = UserDefaults.standard

    // Subtitle region as fractions of the target window.
    @Published var regionLeft: Double { didSet { d.set(regionLeft, forKey: "region.left") } }
    @Published var regionTop: Double { didSet { d.set(regionTop, forKey: "region.top") } }
    @Published var regionWidth: Double { didSet { d.set(regionWidth, forKey: "region.width") } }
    @Published var regionHeight: Double { didSet { d.set(regionHeight, forKey: "region.height") } }

    @Published var textBrightness: Double { didSet { d.set(textBrightness, forKey: "ocr.brightness") } }
    @Published var intervalMs: Double { didSet { d.set(intervalMs, forKey: "ocr.interval") } }

    @Published var fontSize: Double { didSet { d.set(fontSize, forKey: "box.fontSize") } }
    @Published var overlayOpacity: Double { didSet { d.set(overlayOpacity, forKey: "box.opacity") } }
    @Published var boxColor: String { didSet { d.set(boxColor, forKey: "box.color") } }
    @Published var boxOpacity: Double { didSet { d.set(boxOpacity, forKey: "box.bgOpacity") } }
    @Published var position: OverlayPosition { didSet { d.set(position.rawValue, forKey: "box.position") } }

    @Published var sourceLanguage: String { didSet { d.set(sourceLanguage, forKey: "lang.source"); Engine.shared.languagesChanged() } }
    @Published var targetLanguage: String { didSet { d.set(targetLanguage, forKey: "lang.target"); Engine.shared.languagesChanged() } }
    @Published var favorites: [String] { didSet { d.set(favorites, forKey: "lang.favorites") } }

    /// Empty: follow the frontmost app. Otherwise the bundle identifier of the app to watch.
    @Published var targetApp: String { didSet { d.set(targetApp, forKey: "target.app") } }

    @Published var uiLanguage: String {
        didSet {
            d.set(uiLanguage, forKey: "ui.language")
            setInterfaceLanguage(uiLanguage)
            objectWillChange.send()
        }
    }
    @Published var autoUpdate: Bool { didSet { d.set(autoUpdate, forKey: "update.auto") } }

    // Translation service and its settings. Any change resets the cache and what is on screen.
    @Published var translationService: TranslationService { didSet { d.set(translationService.rawValue, forKey: "translation.service"); Engine.shared.languagesChanged() } }
    @Published var deeplKey: String { didSet { d.set(deeplKey, forKey: "translation.deeplKey"); Engine.shared.languagesChanged() } }
    @Published var deepseekKey: String { didSet { d.set(deepseekKey, forKey: "translation.deepseekKey"); Engine.shared.languagesChanged() } }
    @Published var deepseekModel: String { didSet { d.set(deepseekModel, forKey: "translation.deepseekModel"); Engine.shared.languagesChanged() } }
    @Published var ollamaURL: String { didSet { d.set(ollamaURL, forKey: "translation.ollamaURL"); Engine.shared.languagesChanged() } }
    @Published var ollamaModel: String { didSet { d.set(ollamaModel, forKey: "translation.ollamaModel"); Engine.shared.languagesChanged() } }
    @Published var aiURL: String { didSet { d.set(aiURL, forKey: "translation.aiURL"); Engine.shared.languagesChanged() } }
    @Published var aiKey: String { didSet { d.set(aiKey, forKey: "translation.aiKey"); Engine.shared.languagesChanged() } }
    @Published var aiModel: String { didSet { d.set(aiModel, forKey: "translation.aiModel"); Engine.shared.languagesChanged() } }

    var serviceConfig: ServiceConfig {
        ServiceConfig(service: translationService, deeplKey: deeplKey, deepseekKey: deepseekKey, deepseekModel: deepseekModel,
                      ollamaURL: ollamaURL, ollamaModel: ollamaModel, aiURL: aiURL, aiKey: aiKey, aiModel: aiModel)
    }
    @Published var showFrame = false

    static let defaultRegion = (left: 0.12, top: 0.76, width: 0.76, height: 0.20)
    static let defaultBrightness = 200.0
    static let defaultInterval = 250.0

    private init() {
        d.register(defaults: [
            "region.left": Self.defaultRegion.left, "region.top": Self.defaultRegion.top,
            "region.width": Self.defaultRegion.width, "region.height": Self.defaultRegion.height,
            "ocr.brightness": Self.defaultBrightness, "ocr.interval": Self.defaultInterval,
            "box.fontSize": 24.0, "box.opacity": 1.0, "box.color": "#000000", "box.bgOpacity": 0.8,
            "box.position": "over", "lang.source": "auto", "lang.target": "tr",
            "lang.favorites": ["tr", "en", "de"], "target.app": "", "ui.language": "", "update.auto": true,
        ])
        regionLeft = d.double(forKey: "region.left"); regionTop = d.double(forKey: "region.top")
        regionWidth = d.double(forKey: "region.width"); regionHeight = d.double(forKey: "region.height")
        textBrightness = d.double(forKey: "ocr.brightness"); intervalMs = d.double(forKey: "ocr.interval")
        fontSize = d.double(forKey: "box.fontSize"); overlayOpacity = d.double(forKey: "box.opacity")
        boxColor = d.string(forKey: "box.color") ?? "#000000"; boxOpacity = d.double(forKey: "box.bgOpacity")
        position = OverlayPosition(rawValue: d.string(forKey: "box.position") ?? "") ?? .over
        sourceLanguage = d.string(forKey: "lang.source") ?? "auto"
        targetLanguage = d.string(forKey: "lang.target") ?? "tr"
        favorites = d.stringArray(forKey: "lang.favorites") ?? ["tr", "en", "de"]
        targetApp = d.string(forKey: "target.app") ?? ""
        uiLanguage = d.string(forKey: "ui.language") ?? ""
        autoUpdate = d.bool(forKey: "update.auto")
        translationService = TranslationService(rawValue: d.string(forKey: "translation.service") ?? "") ?? .google
        deeplKey = d.string(forKey: "translation.deeplKey") ?? ""
        deepseekKey = d.string(forKey: "translation.deepseekKey") ?? ""
        deepseekModel = d.string(forKey: "translation.deepseekModel") ?? TranslationService.defaultDeepSeekModel
        ollamaURL = d.string(forKey: "translation.ollamaURL") ?? TranslationService.defaultOllamaURL
        ollamaModel = d.string(forKey: "translation.ollamaModel") ?? ""
        aiURL = d.string(forKey: "translation.aiURL") ?? TranslationService.defaultAIURL
        aiKey = d.string(forKey: "translation.aiKey") ?? ""
        aiModel = d.string(forKey: "translation.aiModel") ?? TranslationService.defaultAIModel
    }

    var region: CGRect {
        get { CGRect(x: regionLeft, y: regionTop, width: regionWidth, height: regionHeight) }
        set {
            regionLeft = newValue.minX; regionTop = newValue.minY
            regionWidth = newValue.width; regionHeight = newValue.height
        }
    }

    func resetRegion() {
        region = CGRect(x: Self.defaultRegion.left, y: Self.defaultRegion.top,
                        width: Self.defaultRegion.width, height: Self.defaultRegion.height)
    }

    func resetTuning() {
        textBrightness = Self.defaultBrightness
        intervalMs = Self.defaultInterval
    }

    /// Ctrl+Option+L: the next favourite target language.
    func nextFavorite() {
        guard !favorites.isEmpty else { return }
        let i = favorites.firstIndex(of: targetLanguage).map { ($0 + 1) % favorites.count } ?? 0
        targetLanguage = favorites[i]
    }
}

// MARK: - Colors

extension Color {
    init(hex: UInt32, alpha: Double = 1) {
        self.init(.sRGB, red: Double((hex >> 16) & 0xFF) / 255, green: Double((hex >> 8) & 0xFF) / 255,
                  blue: Double(hex & 0xFF) / 255, opacity: alpha)
    }
    init(hexString: String) {
        let v = UInt32(hexString.trimmingCharacters(in: CharacterSet(charactersIn: "#")), radix: 16) ?? 0
        self.init(hex: v)
    }
}
