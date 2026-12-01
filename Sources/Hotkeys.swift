// Global hotkeys with Carbon (no Accessibility permission needed):
//   ⌃⌥T  translation on / off
//   ⌃⌥R  show / hide the red frame around the region
//   ⌃⌥L  next favourite target language
import Carbon
import AppKit

@MainActor
final class Hotkeys {
    static let shared = Hotkeys()
    private var refs: [EventHotKeyRef?] = []
    private(set) var failed: [String] = []

    static let list: [(key: String, code: UInt32, title: String)] = [
        ("T", UInt32(kVK_ANSI_T), "Translation on / off"),
        ("R", UInt32(kVK_ANSI_R), "Show the capture region"),
        ("L", UInt32(kVK_ANSI_L), "Next favourite language"),
    ]

    func register() {
        var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, event, _ in
            var id = EventHotKeyID()
            GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                              nil, MemoryLayout<EventHotKeyID>.size, nil, &id)
            let which = id.id
            DispatchQueue.main.async { MainActor.assumeIsolated { Hotkeys.fire(which) } }
            return noErr
        }, 1, &spec, nil, nil)

        for (i, item) in Self.list.enumerated() {
            var ref: EventHotKeyRef?
            let status = RegisterEventHotKey(item.code, UInt32(controlKey | optionKey),
                                             EventHotKeyID(signature: OSType(0x53_54_52_4C), id: UInt32(i)),
                                             GetApplicationEventTarget(), 0, &ref)
            if status != noErr { failed.append("⌃⌥" + item.key) }
            refs.append(ref)
        }
    }

    private static func fire(_ id: UInt32) {
        let s = Settings.shared
        switch id {
        case 0:
            Engine.shared.toggle()
        case 1:
            s.showFrame.toggle()
            if !s.showFrame { RegionFrame.shared.hide() }
            Toast.show(s.showFrame ? L("Capture region shown") : L("Capture region hidden"))
        case 2:
            s.nextFavorite()
            Toast.show(L("Translating into %@", Languages.name(s.targetLanguage)))
        default: break
        }
    }
}
