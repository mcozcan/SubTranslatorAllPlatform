// The main window: the same cards as the Windows version.
import SwiftUI
import AppKit

enum Theme {
    static let bg = Color(hex: 0x12131C)
    static let card = Color(hex: 0x1B1C28)
    static let field = Color(hex: 0x232533)
    static let stroke = Color.white.opacity(0.07)
    static let accent = Color(hex: 0x7C83FF)
    static let green = Color(hex: 0x3DDC97)
    static let warn = Color(hex: 0xFFB347)
    static let text = Color.white.opacity(0.92)
    static let dim = Color.white.opacity(0.58)
    static let faint = Color.white.opacity(0.36)
    static let swatches = ["#000000", "#1C1D2A", "#13254A", "#123D33", "#3B1645", "#4A1515", "#4B4B55"]
}

/// View state that would normally be @State (this toolchain builds without the SwiftUI macros).
@MainActor
final class UIState: ObservableObject {
    static let shared = UIState()
    @Published var otherCode = ""
    @Published var otherFor: OtherTarget?
    enum OtherTarget { case source, target, favorite }
}

// MARK: - Building blocks

struct Card<Content: View, Trailing: View>: View {
    let icon: String
    let title: String
    let trailing: Trailing
    let content: Content

    init(_ icon: String, _ title: String, @ViewBuilder trailing: () -> Trailing, @ViewBuilder content: () -> Content) {
        self.icon = icon; self.title = title; self.trailing = trailing(); self.content = content()
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 10) {
                Image(systemName: icon)
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(Theme.accent)
                    .frame(width: 30, height: 30)
                    .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Theme.accent.opacity(0.14)))
                Text(title).font(.system(size: 15, weight: .semibold)).foregroundStyle(Theme.text)
                Spacer(minLength: 4)
                trailing
            }
            content
        }
        .padding(16)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .background(RoundedRectangle(cornerRadius: 14, style: .continuous).fill(Theme.card))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
    }
}

extension Card where Trailing == EmptyView {
    init(_ icon: String, _ title: String, @ViewBuilder content: () -> Content) {
        self.init(icon, title, trailing: { EmptyView() }, content: content)
    }
}

struct FieldLabel: View {
    let text: String
    var body: some View { Text(text).font(.system(size: 12)).foregroundStyle(Theme.dim) }
}

struct SliderRow: View {
    let title: String
    let value: Binding<Double>
    let range: ClosedRange<Double>
    let step: Double
    let format: (Double) -> String
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                FieldLabel(text: title)
                Spacer()
                Text(format(value.wrappedValue)).font(.system(size: 12, weight: .semibold)).monospacedDigit().foregroundStyle(Theme.text)
            }
            Slider(value: value, in: range, step: step).controlSize(.small).tint(Theme.accent)
        }
    }
}

struct Chip: View {
    let title: String
    let code: String
    let remove: () -> Void
    var body: some View {
        HStack(spacing: 6) {
            Text(title).font(.system(size: 12)).foregroundStyle(Theme.text)
            Text(code).font(.system(size: 10.5)).foregroundStyle(Theme.faint)
            Button(action: remove) { Image(systemName: "xmark").font(.system(size: 9, weight: .bold)) }
                .buttonStyle(.plain).foregroundStyle(Theme.dim)
        }
        .padding(.horizontal, 10).padding(.vertical, 6)
        .background(Capsule().fill(Theme.field))
        .overlay(Capsule().strokeBorder(Theme.stroke, lineWidth: 1))
    }
}

struct KeyCap: View {
    let text: String
    var body: some View {
        Text(text).font(.system(size: 11.5, weight: .semibold)).foregroundStyle(Theme.text)
            .frame(minWidth: 24, minHeight: 24)
            .padding(.horizontal, 4)
            .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(Theme.field))
            .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).strokeBorder(Color.white.opacity(0.12), lineWidth: 1))
    }
}

struct AccentButtonStyle: ButtonStyle {
    var filled = true
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 13, weight: .semibold))
            .foregroundStyle(filled ? Color(hex: 0x0E0F18) : Theme.text)
            .frame(maxWidth: .infinity, minHeight: 34)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous)
                .fill(filled ? Theme.accent.opacity(configuration.isPressed ? 0.8 : 1) : Theme.field))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(filled ? .clear : Theme.stroke, lineWidth: 1))
    }
}

// MARK: - Header and footer

struct HeaderView: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var engine = Engine.shared
    @ObservedObject var updater = Updater.shared

    var body: some View {
        HStack(spacing: 14) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 42, height: 42)
            VStack(alignment: .leading, spacing: 3) {
                Text(appName).font(.system(size: 19, weight: .bold)).foregroundStyle(.white)
                HStack(spacing: 6) {
                    Circle().fill(engine.enabled ? Theme.green : Theme.faint).frame(width: 7, height: 7)
                    Text(statusLine).font(.system(size: 12)).foregroundStyle(Theme.dim).lineLimit(1)
                }
            }
            Spacer()
            if let version = updater.availableVersion {
                Button { updater.installNow() } label: {
                    HStack(spacing: 6) {
                        if updater.busy { ProgressView().controlSize(.mini); Text(L("Updating…")) }
                        else { Image(systemName: "arrow.down.circle.fill"); Text(L("Update to %@", version)) }
                    }
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(Color(hex: 0x0E0F18))
                    .padding(.horizontal, 12).padding(.vertical, 7)
                    .background(Capsule().fill(Theme.green))
                }
                .buttonStyle(.plain)
                .disabled(updater.busy)
            }
            Picker("", selection: $s.uiLanguage) {
                Text("English").tag("en")
                Text("Türkçe").tag("tr")
            }
            .pickerStyle(.segmented).labelsHidden().frame(width: 170)
            HStack(spacing: 6) {
                Image(systemName: "character.bubble")
                Text(Languages.pair(s.sourceLanguage, s.targetLanguage))
            }
            .font(.system(size: 12.5, weight: .semibold))
            .foregroundStyle(Theme.text)
            .padding(.horizontal, 12).padding(.vertical, 7)
            .background(Capsule().fill(Theme.accent.opacity(0.18)))
            Toggle(isOn: $engine.enabled) {
                Text(engine.enabled ? L("On") : L("Off")).font(.system(size: 13, weight: .semibold)).foregroundStyle(Theme.text)
            }
            .toggleStyle(.switch).tint(Theme.accent)
        }
        .padding(.horizontal, 22).padding(.top, 30).padding(.bottom, 14)   // room for the window buttons
    }

    private var statusLine: String {
        guard engine.enabled else { return L("Translation is off") }
        let pair = Languages.pair(s.sourceLanguage, s.targetLanguage)
        let following = s.targetApp.isEmpty ? L("following the frontmost window")
                                            : L("reading %@", engine.appName(for: s.targetApp))
        return L("Translating %@ · %@", pair, following)
    }
}

struct FooterView: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var updater = Updater.shared

    var body: some View {
        HStack(spacing: 14) {
            Text(L("Version %@", appVersion)).foregroundStyle(Theme.dim)
            Text("·").foregroundStyle(Theme.faint)
            CreditLink()
            Text("·").foregroundStyle(Theme.faint)
            Link("GitHub", destination: repoURL).foregroundStyle(Theme.accent)
            Spacer()
            if let status = updateStatus {
                Text(status).foregroundStyle(Theme.dim).lineLimit(1)
            }
            Toggle(L("Install updates automatically"), isOn: $s.autoUpdate)
                .toggleStyle(.checkbox).foregroundStyle(Theme.dim)
            Button { updater.check() } label: {
                Label(L("Check for updates"), systemImage: "arrow.triangle.2.circlepath")
            }
            .buttonStyle(.plain).foregroundStyle(Theme.text)
            .disabled(updater.busy)
        }
        .font(.system(size: 12.5))
        .padding(.horizontal, 22).padding(.vertical, 14)
    }

    private var updateStatus: String? {
        switch updater.phase {
        case .idle, .available: return nil
        case .checking: return L("Checking for updates…")
        case .upToDate: return L("You have the latest version.")
        case .downloading(let v): return L("Downloading version %@…", v)
        case .installing(let v): return L("Installing version %@…", v)
        case .checkFailed: return L("Could not check for updates.")
        case .installFailed: return L("Could not install the update.")
        }
    }
}

struct CreditLink: View {
    @ObservedObject private var s = Settings.shared
    var body: some View {
        Link(destination: creditURL) {
            // "Made by mcozcan.com" / "mcozcan.com tarafından yapılmıştır": the name keeps the link colour.
            let parts = L("Made by %@").components(separatedBy: "%@")
            (Text(parts.first ?? "").foregroundColor(Theme.dim)
             + Text(creditName).foregroundColor(Theme.accent)
             + Text(parts.count > 1 ? parts[1] : "").foregroundColor(Theme.dim))
        }
        .id(s.uiLanguage)
        .help(creditURL.absoluteString)
    }
}

// MARK: - Cards

struct LanguagesCard: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var ui = UIState.shared

    var body: some View {
        Card("globe", L("Languages")) {
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: L("Translate from"))
                languageMenu(selection: s.sourceLanguage, includeAuto: true) { s.sourceLanguage = $0 } other: { ui.otherFor = .source }
            }
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: L("Translate to"))
                languageMenu(selection: s.targetLanguage, includeAuto: false) { s.targetLanguage = $0 } other: { ui.otherFor = .target }
            }
            if ui.otherFor != nil {
                HStack(spacing: 8) {
                    TextField(L("Language code, e.g. sv, fi, zh-TW"), text: $ui.otherCode)
                        .textFieldStyle(.roundedBorder)
                        .onSubmit(applyOther)
                    Button(L("Use"), action: applyOther).disabled(!Languages.isValid(ui.otherCode))
                    Button(L("Cancel")) { ui.otherFor = nil; ui.otherCode = "" }
                }
                .controlSize(.small)
            }
            VStack(alignment: .leading, spacing: 8) {
                FieldLabel(text: L("Favourites · ⌃⌥L switches between them"))
                FlowRow(spacing: 8) {
                    ForEach(s.favorites, id: \.self) { code in
                        Chip(title: Languages.name(code), code: code) { s.favorites.removeAll { $0 == code } }
                    }
                    Menu {
                        ForEach(Languages.common.filter { l in !s.favorites.contains(l.code) }, id: \.code) { l in
                            Button(l.name) { s.favorites.append(l.code) }
                        }
                        Divider()
                        Button(L("Other code…")) { ui.otherFor = .favorite }
                    } label: {
                        Text(L("+ Add")).font(.system(size: 12, weight: .medium)).foregroundStyle(Theme.accent)
                    }
                    .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
                    .padding(.horizontal, 12).padding(.vertical, 6)
                    .overlay(Capsule().strokeBorder(Theme.accent.opacity(0.6), style: StrokeStyle(lineWidth: 1, dash: [3, 3])))
                }
            }
        }
    }

    private func applyOther() {
        let code = ui.otherCode.trimmingCharacters(in: .whitespaces)
        guard Languages.isValid(code) else { return }
        switch ui.otherFor {
        case .source: s.sourceLanguage = code
        case .target: s.targetLanguage = code
        case .favorite: if !s.favorites.contains(code) { s.favorites.append(code) }
        case nil: break
        }
        ui.otherFor = nil
        ui.otherCode = ""
    }

    private func languageMenu(selection: String, includeAuto: Bool, set: @escaping (String) -> Void,
                              other: @escaping () -> Void) -> some View {
        Menu {
            if includeAuto { Button(L("Auto-detect")) { set("auto") }; Divider() }
            ForEach(Languages.common, id: \.code) { l in Button(l.name) { set(l.code) } }
            Divider()
            Button(L("Other code…"), action: other)
        } label: {
            HStack {
                Text(Languages.name(selection)).foregroundStyle(Theme.text)
                Spacer()
                Text(Languages.isAuto(selection) ? "auto" : selection).foregroundStyle(Theme.faint)
                Image(systemName: "chevron.down").font(.system(size: 10, weight: .semibold)).foregroundStyle(Theme.dim)
            }
            .font(.system(size: 13))
            .padding(.horizontal, 12).frame(height: 36)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(Theme.field))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
            .contentShape(Rectangle())
        }
        .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden)
    }
}

/// State of the "Translation service" card (no @State in this toolchain).
@MainActor
final class ServiceUIState: ObservableObject {
    static let shared = ServiceUIState()
    @Published var ollamaModels: [String] = []
    @Published var testing = false
    @Published var testResult = ""
    @Published var testOK = false
}

struct ServiceCard: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var ui = ServiceUIState.shared

    var body: some View {
        Card("character.bubble", L("Translation service")) {
            serviceMenu
            switch s.translationService {
            case .google:
                EmptyView()
            case .deepl:
                secret(L("DeepL API key"), $s.deeplKey)
            case .deepseek:
                secret(L("DeepSeek API key"), $s.deepseekKey)
                plain(L("Model"), $s.deepseekModel)
            case .ollama:
                plain(L("Ollama address"), $s.ollamaURL)
                VStack(alignment: .leading, spacing: 6) {
                    FieldLabel(text: L("Model"))
                    HStack(spacing: 8) {
                        ollamaModelMenu
                        Button { Task { await loadModels() } } label: { Image(systemName: "arrow.clockwise") }
                            .buttonStyle(.plain).foregroundStyle(Theme.text)
                            .help(L("Look for installed Ollama models"))
                    }
                }
            case .openai:
                plain(L("Server address"), $s.aiURL)
                secret(L("API key (optional for local servers)"), $s.aiKey)
                plain(L("Model"), $s.aiModel)
            }
            Text(hint).font(.system(size: 12)).foregroundStyle(Theme.dim).fixedSize(horizontal: false, vertical: true)
            if s.translationService != .google {
                Button(ui.testing ? L("Testing…") : L("Test the service")) { Task { await test() } }
                    .buttonStyle(AccentButtonStyle(filled: false)).disabled(ui.testing)
                if !ui.testResult.isEmpty {
                    Text(ui.testResult).font(.system(size: 12)).foregroundStyle(ui.testOK ? Theme.green : Theme.warn)
                        .fixedSize(horizontal: false, vertical: true).textSelection(.enabled)
                }
            }
        }
        .onChange(of: s.translationService) { _ in
            ui.testResult = ""
            if s.translationService == .ollama { Task { await loadModels() } }
        }
        .onAppear { if s.translationService == .ollama && ui.ollamaModels.isEmpty { Task { await loadModels() } } }
    }

    private var hint: String {
        switch s.translationService {
        case .google: return L("No account or key needed. Fast, but the quality is plain machine translation.")
        case .deepl: return L("Free and Pro keys both work (get one at deepl.com/pro-api). The free plan allows 500,000 characters a month.")
        case .deepseek: return L("AI translation with DeepSeek. Get a key at platform.deepseek.com. Model: deepseek-chat.")
        case .ollama: return L("Runs on your own computer, free and offline. Install Ollama, then for example: ollama pull qwen2.5:7b")
        case .openai: return L("Works with OpenAI, OpenRouter, Groq, LM Studio and any server with an OpenAI-style API.")
        }
    }

    private var serviceMenu: some View {
        Menu {
            ForEach(TranslationService.allCases, id: \.self) { svc in
                Button(svc.displayName) { s.translationService = svc }
            }
        } label: {
            HStack {
                Text(s.translationService.displayName).foregroundStyle(Theme.text)
                Spacer()
                Image(systemName: "chevron.down").font(.system(size: 10, weight: .semibold)).foregroundStyle(Theme.dim)
            }
            .font(.system(size: 13))
            .padding(.horizontal, 12).frame(height: 36)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(Theme.field))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
            .contentShape(Rectangle())
        }
        .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden)
    }

    private var ollamaModelMenu: some View {
        Menu {
            if ui.ollamaModels.isEmpty {
                Text(L("No models found — is Ollama running?"))
            } else {
                ForEach(ui.ollamaModels, id: \.self) { m in Button(m) { s.ollamaModel = m } }
            }
        } label: {
            HStack {
                Text(s.ollamaModel.isEmpty ? L("Choose a model") : s.ollamaModel).foregroundStyle(Theme.text).lineLimit(1)
                Spacer()
                Image(systemName: "chevron.down").font(.system(size: 10, weight: .semibold)).foregroundStyle(Theme.dim)
            }
            .font(.system(size: 13))
            .padding(.horizontal, 12).frame(height: 36)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(Theme.field))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
            .contentShape(Rectangle())
        }
        .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden)
    }

    private func plain(_ title: String, _ binding: Binding<String>) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            FieldLabel(text: title)
            TextField("", text: binding).textFieldStyle(.roundedBorder).disableAutocorrection(true)
        }
    }

    private func secret(_ title: String, _ binding: Binding<String>) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            FieldLabel(text: title)
            SecureField("", text: binding).textFieldStyle(.roundedBorder)
        }
    }

    private func loadModels() async {
        let found = await TranslationLogic.ollamaModels(baseURL: s.ollamaURL)
        ui.ollamaModels = found
        if s.ollamaModel.isEmpty, let first = found.first { s.ollamaModel = first }
    }

    private func test() async {
        ui.testing = true
        ui.testResult = L("Testing…")
        ui.testOK = false
        let target = Languages.isAuto(s.targetLanguage) || s.targetLanguage.lowercased() == "en" ? "tr" : s.targetLanguage
        do {
            let result = try await TranslationLogic.translate("Meet me at the old train station at midnight.",
                                                              from: "en", to: target, config: s.serviceConfig)
            ui.testOK = true
            ui.testResult = "✓ " + result
        } catch let e as ServiceError {
            ui.testResult = e.message
        } catch {
            ui.testResult = error.localizedDescription
        }
        ui.testing = false
    }
}

/// Wraps its children onto new lines (favourite chips).
struct FlowRow: Layout {
    var spacing: CGFloat = 8
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let width = proposal.width ?? 300
        var x: CGFloat = 0, y: CGFloat = 0, row: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x + s.width > width, x > 0 { x = 0; y += row + spacing; row = 0 }
            x += s.width + spacing; row = max(row, s.height)
        }
        return CGSize(width: width, height: y + row)
    }
    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var x = bounds.minX, y = bounds.minY, row: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x + s.width > bounds.maxX, x > bounds.minX { x = bounds.minX; y += row + spacing; row = 0 }
            v.place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(s))
            x += s.width + spacing; row = max(row, s.height)
        }
    }
}

struct TargetCard: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var engine = Engine.shared

    var body: some View {
        Card("macwindow", L("Target window")) {
            HStack(spacing: 8) {
                Menu {
                    Button(L("Follow the frontmost window")) { s.targetApp = "" }
                    Divider()
                    ForEach(engine.apps) { app in Button(app.name) { s.targetApp = app.bundleID } }
                } label: {
                    HStack {
                        Image(systemName: s.targetApp.isEmpty ? "macwindow.on.rectangle" : "app")
                            .foregroundStyle(Theme.dim)
                        Text(currentName).foregroundStyle(Theme.text).lineLimit(1)
                        Spacer()
                        Image(systemName: "chevron.down").font(.system(size: 10, weight: .semibold)).foregroundStyle(Theme.dim)
                    }
                    .font(.system(size: 13))
                    .padding(.horizontal, 12).frame(height: 36)
                    .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(Theme.field))
                    .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
                    .contentShape(Rectangle())
                }
                .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden)
                Button { Task { await engine.refreshApps() } } label: {
                    Image(systemName: "arrow.clockwise").frame(width: 36, height: 36)
                        .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(Theme.field))
                }
                .buttonStyle(.plain).foregroundStyle(Theme.text).help(L("Refresh the list"))
            }
            Text(s.targetApp.isEmpty
                 ? L("Reads whichever window is in front: a video player, a browser or a game. While this window is in front, the last one is used.")
                 : L("Reads this app even when it is behind other windows. Minimized windows can't be read."))
                .font(.system(size: 12)).foregroundStyle(Theme.dim).fixedSize(horizontal: false, vertical: true)
        }
        .task { await engine.refreshApps() }
    }

    private var currentName: String {
        if s.targetApp.isEmpty { return L("Follow the frontmost window") }
        return engine.appName(for: s.targetApp)
    }
}

struct HotkeysCard: View {
    @ObservedObject var s = Settings.shared
    var body: some View {
        Card("keyboard", L("Hotkeys")) {
            ForEach(Hotkeys.list, id: \.key) { item in
                HStack(spacing: 6) {
                    KeyCap(text: "⌃"); KeyCap(text: "⌥"); KeyCap(text: item.key)
                    Text(L(item.title)).font(.system(size: 12.5)).foregroundStyle(Theme.dim).padding(.leading, 10)
                    Spacer()
                }
            }
            if !Hotkeys.shared.failed.isEmpty {
                Text(L("Another app already uses %@. Use the menu bar icon instead.", Hotkeys.shared.failed.joined(separator: ", ")))
                    .font(.system(size: 11.5)).foregroundStyle(Theme.warn)
            }
        }
        .id(s.uiLanguage)
    }
}

struct PreviewCard: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var engine = Engine.shared

    var body: some View {
        Card("eye", L("Live preview"), trailing: {
            Picker("", selection: $engine.showMask) {
                Text(L("Capture")).tag(false)
                Text(L("OCR view")).tag(true)
            }
            .pickerStyle(.segmented).labelsHidden().fixedSize()
        }) {
            ZStack(alignment: .topLeading) {
                RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Color.black.opacity(0.45))
                if let image = engine.showMask ? (engine.previewMask ?? engine.previewImage) : engine.previewImage {
                    Image(nsImage: image).resizable().interpolation(.high).aspectRatio(contentMode: .fit)
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    Text(engine.status.text).font(.system(size: 12)).foregroundStyle(Theme.faint)
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                }
                if engine.enabled && engine.status != .noPermission && engine.status != .noTarget {
                    HStack(spacing: 5) { Circle().fill(Theme.green).frame(width: 6, height: 6); Text("LIVE") }
                        .font(.system(size: 10, weight: .bold)).foregroundStyle(.white)
                        .padding(.horizontal, 8).padding(.vertical, 4)
                        .background(Capsule().fill(Color.black.opacity(0.7)))
                        .padding(8)
                }
            }
            .frame(height: 104)
            .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))

            VStack(alignment: .leading, spacing: 5) {
                Text(upper(L("Read (OCR)"))).font(.system(size: 10.5, weight: .semibold)).tracking(0.8).foregroundStyle(Theme.faint)
                Text(engine.readText.isEmpty ? "—" : engine.readText).font(.system(size: 13)).foregroundStyle(Theme.text)
                    .lineLimit(3).textSelection(.enabled)
            }
            VStack(alignment: .leading, spacing: 5) {
                Text(upper(L("Translation"))).font(.system(size: 10.5, weight: .semibold)).tracking(0.8).foregroundStyle(Theme.faint)
                Text(engine.translation.isEmpty ? "—" : engine.translation).font(.system(size: 13.5, weight: .semibold)).foregroundStyle(.white)
                    .lineLimit(3).textSelection(.enabled)
            }
            Text(statusDetail).font(.system(size: 12)).foregroundStyle(statusColor)
            SliderRow(title: L("Text brightness threshold"), value: $s.textBrightness, range: 0...255, step: 1) {
                $0 == 0 ? L("Off") : String(Int($0))
            }
        }
    }

    private var statusDetail: String {
        var parts = [engine.status == .translationFailed && !engine.translationError.isEmpty
                     ? engine.translationError : engine.status.text]
        if !engine.targetName.isEmpty, engine.status != .noTarget {
            parts.append(engine.targetName)
            if engine.targetSize != .zero { parts.append("\(Int(engine.targetSize.width))×\(Int(engine.targetSize.height))") }
        }
        return parts.joined(separator: " · ")
    }

    private var statusColor: Color {
        switch engine.status {
        case .translated: return Theme.green
        case .noPermission, .translationFailed: return Theme.warn
        default: return Theme.dim
        }
    }
}

struct RegionCard: View {
    @ObservedObject var s = Settings.shared

    var body: some View {
        Card("viewfinder", L("Subtitle region")) {
            HStack(alignment: .top, spacing: 16) {
                GeometryReader { geo in
                    ZStack(alignment: .topLeading) {
                        RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Color.black.opacity(0.45))
                        let r = s.region
                        RoundedRectangle(cornerRadius: 3)
                            .fill(Theme.accent.opacity(0.25))
                            .overlay(RoundedRectangle(cornerRadius: 3).strokeBorder(Theme.accent, lineWidth: 1.5))
                            .frame(width: geo.size.width * r.width, height: geo.size.height * r.height)
                            .offset(x: geo.size.width * r.minX, y: geo.size.height * r.minY)
                    }
                }
                .aspectRatio(16 / 9, contentMode: .fit)
                .frame(width: 150)
                .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).strokeBorder(Theme.stroke, lineWidth: 1))
                LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], alignment: .leading, spacing: 10) {
                    stat(L("Left"), s.regionLeft); stat(L("Top"), s.regionTop)
                    stat(L("Width"), s.regionWidth); stat(L("Height"), s.regionHeight)
                }
            }
            Toggle(isOn: $s.showFrame) {
                Text(L("Show the red frame on screen (⌃⌥R)")).font(.system(size: 12.5)).foregroundStyle(Theme.text)
            }
            .toggleStyle(.switch).controlSize(.small).tint(Theme.accent)
            .onChange(of: s.showFrame) { _, on in if !on { RegionFrame.shared.hide() } }
            HStack(spacing: 10) {
                Button { Task { await RegionPicker.shared.pick() } } label: {
                    Label(L("Pick region"), systemImage: "crop")
                }
                .buttonStyle(AccentButtonStyle())
                Button { s.resetRegion() } label: { Label(L("Default"), systemImage: "arrow.uturn.backward") }
                    .buttonStyle(AccentButtonStyle(filled: false)).frame(width: 120)
            }
        }
    }

    private func stat(_ title: String, _ value: Double) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(upper(title)).font(.system(size: 10, weight: .semibold)).tracking(0.6).foregroundStyle(Theme.faint)
            Text("\(Int((value * 100).rounded()))%").font(.system(size: 14, weight: .semibold)).foregroundStyle(Theme.text)
        }
    }
}

struct BoxCard: View {
    @ObservedObject var s = Settings.shared

    var body: some View {
        Card("paintpalette", L("Translation box")) {
            ZStack {
                LinearGradient(colors: [Color(hex: 0x5C6B84), Color(hex: 0x8A93A0), Color(hex: 0x3E4E3A)],
                               startPoint: .top, endPoint: .bottom)
                OverlayBox(text: L("Meet me at the station."), maxWidth: 320)
            }
            .frame(height: 96)
            .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
            SliderRow(title: L("Font size"), value: $s.fontSize, range: 12...48, step: 1) { "\(Int($0)) pt" }
            SliderRow(title: L("Overlay opacity"), value: $s.overlayOpacity, range: 0.2...1, step: 0.05) { "\(Int(($0 * 100).rounded()))%" }
            VStack(alignment: .leading, spacing: 8) {
                FieldLabel(text: L("Background colour"))
                HStack(spacing: 10) {
                    ForEach(Theme.swatches, id: \.self) { hex in
                        Button { s.boxColor = hex } label: {
                            Circle().fill(Color(hexString: hex)).frame(width: 26, height: 26)
                                .overlay(Circle().strokeBorder(s.boxColor == hex ? Theme.accent : Color.white.opacity(0.15),
                                                               lineWidth: s.boxColor == hex ? 2.5 : 1))
                        }
                        .buttonStyle(.plain)
                    }
                }
            }
            SliderRow(title: L("Background opacity"), value: $s.boxOpacity, range: 0...1, step: 0.05) { "\(Int(($0 * 100).rounded()))%" }
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: L("Position"))
                Picker("", selection: $s.position) {
                    Text(L("Over the subtitle")).tag(OverlayPosition.over)
                    Text(L("Above the subtitle")).tag(OverlayPosition.above)
                }
                .pickerStyle(.segmented).labelsHidden()
            }
        }
        .onChange(of: s.fontSize) { _, _ in Overlay.shared.refresh() }
        .onChange(of: s.boxColor) { _, _ in Overlay.shared.refresh() }
        .onChange(of: s.boxOpacity) { _, _ in Overlay.shared.refresh() }
        .onChange(of: s.overlayOpacity) { _, _ in Overlay.shared.refresh() }
        .onChange(of: s.position) { _, _ in Overlay.shared.refresh() }
    }
}

struct SpeedCard: View {
    @ObservedObject var s = Settings.shared
    var body: some View {
        Card("timer", L("Reading speed")) {
            SliderRow(title: L("Read interval"), value: $s.intervalMs, range: 100...1000, step: 50) { "\(Int($0)) ms" }
            Text(L("Lower reacts faster; higher uses less CPU and waits longer for a line to settle."))
                .font(.system(size: 12)).foregroundStyle(Theme.dim).fixedSize(horizontal: false, vertical: true)
            Button { s.resetTuning() } label: { Label(L("Reset tuning to defaults"), systemImage: "arrow.uturn.backward") }
                .buttonStyle(AccentButtonStyle(filled: false))
        }
    }
}

struct PermissionBanner: View {
    @ObservedObject var engine = Engine.shared
    var body: some View {
        if !engine.hasPermission && !demoMode {
            HStack(spacing: 12) {
                Image(systemName: "rectangle.dashed.badge.record").font(.system(size: 18)).foregroundStyle(Theme.warn)
                VStack(alignment: .leading, spacing: 2) {
                    Text(L("Allow Screen Recording")).font(.system(size: 13, weight: .semibold)).foregroundStyle(Theme.text)
                    Text(L("SubTranslator needs it to read the subtitle area. Turn it on in System Settings → Privacy & Security → Screen & System Audio Recording, then reopen the app."))
                        .font(.system(size: 12)).foregroundStyle(Theme.dim).fixedSize(horizontal: false, vertical: true)
                }
                Spacer()
                Button(L("Open System Settings")) { engine.requestPermission() }
            }
            .padding(14)
            .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(Theme.warn.opacity(0.12)))
            .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Theme.warn.opacity(0.4), lineWidth: 1))
            .padding(.horizontal, 22).padding(.bottom, 12)
        }
    }
}

struct MainView: View {
    @ObservedObject var s = Settings.shared

    var body: some View {
        VStack(spacing: 0) {
            HeaderView()
            Divider().overlay(Theme.stroke)
            ScrollView {
                VStack(spacing: 0) {
                    PermissionBanner().padding(.top, 14)
                    HStack(alignment: .top, spacing: 16) {
                        VStack(spacing: 16) { LanguagesCard(); ServiceCard(); TargetCard(); HotkeysCard() }
                        VStack(spacing: 16) { PreviewCard(); RegionCard() }
                        VStack(spacing: 16) { BoxCard(); SpeedCard() }
                    }
                    .padding(.horizontal, 22).padding(.vertical, 6)
                    Text(L("Works with any window that shows subtitles as text on screen: video players, browsers (YouTube and similar), games. Streaming services that block screen recording (Netflix, Disney+, Prime Video, Apple TV+) can't be read."))
                        .font(.system(size: 11.5)).foregroundStyle(Theme.faint)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(.horizontal, 24).padding(.vertical, 12)
                }
            }
            Divider().overlay(Theme.stroke)
            FooterView()
        }
        .background(Theme.bg)
        .id(s.uiLanguage)
        .frame(minWidth: 1160, minHeight: 820)
    }
}
