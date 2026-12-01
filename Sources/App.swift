// App entry: main window, menu bar menu, start-up, and the self-test / snapshot modes.
import SwiftUI
import AppKit

final class AppDelegate: NSObject, NSApplicationDelegate {
    // Closing the window keeps the translator running from the menu bar.
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    func applicationDidFinishLaunching(_ notification: Notification) {
        let env = ProcessInfo.processInfo.environment
        if env["SELFTEST"] != nil || CommandLine.arguments.contains("--test") {
            Task { @MainActor in await SelfTest.run() }
            return
        }
        MainActor.assumeIsolated {
            Hotkeys.shared.register()
            Engine.shared.start()
            if !demoMode, env["SNAPSHOT"] == nil { Updater.shared.start() }
        }
        if let path = env["SNAPSHOT"] {
            // Debug: also draw the translation box over a sample region.
            MainActor.assumeIsolated {
                Overlay.shared.show(L("Meet me at the station.") + " " + "Gece yarısı eski tren istasyonunda buluşalım.",
                                    over: CGRect(x: 200, y: 600, width: 900, height: 120))
            }
            DispatchQueue.main.asyncAfter(deadline: .now() + 4.5) {
                if let v = NSApp.windows.first(where: { $0 is PassivePanel && $0.isVisible })?.contentView,
                   let r = v.bitmapImageRepForCachingDisplay(in: v.bounds) {
                    v.cacheDisplay(in: v.bounds, to: r)
                    try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path + ".overlay.png"))
                }
            }
            DispatchQueue.main.asyncAfter(deadline: .now() + 5) {
                guard let view = NSApp.windows.first(where: { $0.title == appName })?.contentView,
                      let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { exit(1) }
                view.cacheDisplay(in: view.bounds, to: rep)
                try? rep.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path))
                exit(0)
            }
        }
    }

    // Clicking the Dock icon brings the window back.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        if !hasVisibleWindows { NSApp.windows.first { $0.title == appName }?.makeKeyAndOrderFront(nil) }
        return true
    }
}

/// Reads three sample subtitles drawn on a noisy scene and translates them. Exit code 0 = all passed.
@MainActor
enum SelfTest {
    static func run() async {
        let s = Settings.shared
        let samples = ["Meet me at the old train station at midnight.",
                       "We have to leave before the storm arrives.",
                       "Did you see where the captain went?"]
        let translator = Translator()
        var ok = 0
        for (i, line) in samples.enumerated() {
            let image = SampleImages.subtitle(line, width: 1400, height: 220, seed: UInt64(i + 3))
            let read = SubtitleReader.read(image, threshold: Int(s.textBrightness), language: Languages.visionLanguage(s.sourceLanguage), keepMask: false)
            let translated = await translator.translate(read.text, from: s.sourceLanguage, to: s.targetLanguage) ?? ""
            let good = Engine.similar(read.text, line) && !translated.isEmpty
            if good { ok += 1 }
            print("[\(good ? "OK" : "FAIL")] read: \(read.text)\n       \(Languages.short(s.targetLanguage)): \(translated)")
        }
        print("\(ok)/\(samples.count) passed")
        exit(ok == samples.count ? 0 : 1)
    }
}

struct MenuBarMenu: View {
    @ObservedObject var s = Settings.shared
    @ObservedObject var engine = Engine.shared
    @ObservedObject var updater = Updater.shared
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        if let version = updater.availableVersion {
            Button(L("Update to %@", version)) { updater.installNow() }
            Divider()
        }
        Toggle(L("Translation on") + "  ⌃⌥T", isOn: $engine.enabled)
        Text(Languages.pair(s.sourceLanguage, s.targetLanguage))
        Menu(L("Translate to")) {
            ForEach(Languages.common, id: \.code) { l in
                Toggle(l.name, isOn: Binding(get: { s.targetLanguage == l.code }, set: { if $0 { s.targetLanguage = l.code } }))
            }
        }
        Menu(L("Translate from")) {
            Toggle(L("Auto-detect"), isOn: Binding(get: { Languages.isAuto(s.sourceLanguage) }, set: { if $0 { s.sourceLanguage = "auto" } }))
            Divider()
            ForEach(Languages.common, id: \.code) { l in
                Toggle(l.name, isOn: Binding(get: { s.sourceLanguage == l.code }, set: { if $0 { s.sourceLanguage = l.code } }))
            }
        }
        Toggle(L("Show the capture region") + "  ⌃⌥R", isOn: $s.showFrame)
        Button(L("Pick region")) { Task { await RegionPicker.shared.pick() } }
        Divider()
        Button(L("Settings…")) {
            openWindow(id: "main")
            NSApp.activate(ignoringOtherApps: true)
        }
        Button(L("Check for updates")) { updater.check() }
        Divider()
        Button(L("Made by %@", creditName)) { NSWorkspace.shared.open(creditURL) }
        Button(L("Windows version")) { NSWorkspace.shared.open(windowsURL) }
        Divider()
        Button(L("Quit")) { NSApp.terminate(nil) }
    }
}

@main
struct SubtitleTranslatorApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var delegate

    var body: some Scene {
        Window(appName, id: "main") {
            MainView().preferredColorScheme(.dark)
        }
        .windowStyle(.hiddenTitleBar)
        .defaultSize(width: 1200, height: 900)

        MenuBarExtra {
            MenuBarMenu()
        } label: {
            Image(systemName: "captions.bubble")
        }
        .menuBarExtraStyle(.menu)
    }
}
