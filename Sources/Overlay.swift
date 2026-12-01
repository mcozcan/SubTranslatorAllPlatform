// On-screen pieces: the translation box, the red region frame, short notices and the region picker.
import AppKit
import SwiftUI
import ScreenCaptureKit

/// Floating, click-through panel that never takes focus and stays above full-screen apps.
final class PassivePanel: NSPanel {
    init() {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: true)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        level = .screenSaver
        ignoresMouseEvents = true
        sharingType = .none          // keep it out of screenshots and recordings
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        isReleasedWhenClosed = false
        hidesOnDeactivate = false
    }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

/// Converts ScreenCaptureKit / Quartz global coordinates (origin top-left of the main display) to Cocoa's.
func cocoaRect(_ r: CGRect) -> CGRect {
    let h = NSScreen.screens.first?.frame.height ?? 0
    return CGRect(x: r.minX, y: h - r.maxY, width: r.width, height: r.height)
}

// MARK: - Translation box

struct OverlayBox: View {
    let text: String
    let maxWidth: CGFloat
    @ObservedObject var s = Settings.shared

    var body: some View {
        Text(text)
            .font(.system(size: s.fontSize, weight: .semibold))
            .foregroundStyle(.white)
            .multilineTextAlignment(.center)
            .shadow(color: .black.opacity(0.6), radius: 1, y: 1)
            .padding(.horizontal, s.fontSize * 0.6)
            .padding(.vertical, s.fontSize * 0.3)
            .background(RoundedRectangle(cornerRadius: s.fontSize * 0.35, style: .continuous)
                .fill(Color(hexString: s.boxColor).opacity(s.boxOpacity)))
            .frame(maxWidth: maxWidth)
            .fixedSize(horizontal: false, vertical: true)
            .opacity(s.overlayOpacity)
    }
}

@MainActor
final class Overlay {
    static let shared = Overlay()
    private let panel = PassivePanel()
    private let host = NSHostingController(rootView: OverlayBox(text: "", maxWidth: 400))
    private var current = ""
    private var currentRegion = CGRect.zero

    private init() { panel.contentViewController = host }

    static func screen(containing globalRect: CGRect) -> NSScreen? {
        let r = cocoaRect(globalRect)
        return NSScreen.screens.first { $0.frame.intersects(r) } ?? NSScreen.main
    }

    /// `region`: the subtitle area in global top-left coordinates.
    func show(_ text: String, over region: CGRect) {
        guard !text.isEmpty else { hide(); return }
        if text == current, region == currentRegion, panel.isVisible { return }
        current = text
        currentRegion = region
        let maxWidth = max(260, region.width)
        host.rootView = OverlayBox(text: text, maxWidth: maxWidth)
        let size = host.sizeThatFits(in: CGSize(width: maxWidth, height: 2000))
        let r = cocoaRect(region)
        let x = r.midX - size.width / 2
        let y: CGFloat
        switch Settings.shared.position {
        case .over: y = size.height <= r.height ? r.midY - size.height / 2 : r.minY
        case .above: y = r.maxY + 6
        }
        panel.setFrame(CGRect(x: x, y: y, width: size.width, height: size.height), display: true)
        panel.orderFrontRegardless()
    }

    /// Redraws with the current settings (font size, colors) while something is shown.
    func refresh() {
        guard panel.isVisible else { return }
        let text = current, region = currentRegion
        current = ""
        show(text, over: region)
    }

    func hide() {
        current = ""
        panel.orderOut(nil)
    }
}

// MARK: - Red region frame (Ctrl+Option+R)

@MainActor
final class RegionFrame {
    static let shared = RegionFrame()
    private let panel = PassivePanel()

    private init() {
        let view = NSView()
        view.wantsLayer = true
        view.layer?.borderColor = NSColor.systemRed.cgColor
        view.layer?.borderWidth = 2
        view.layer?.cornerRadius = 3
        panel.contentView = view
    }

    func show(_ region: CGRect) {
        let r = cocoaRect(region).insetBy(dx: -2, dy: -2)
        if panel.frame != r { panel.setFrame(r, display: true) }
        if !panel.isVisible { panel.orderFrontRegardless() }
    }

    func hide() { if panel.isVisible { panel.orderOut(nil) } }
}

// MARK: - Short notices (hotkeys)

@MainActor
enum Toast {
    private static let panel = PassivePanel()
    private static var hideTask: Task<Void, Never>?

    static func show(_ text: String) {
        let host = NSHostingView(rootView:
            Text(text)
                .font(.system(size: 14, weight: .semibold))
                .foregroundStyle(.white)
                .padding(.horizontal, 18).padding(.vertical, 10)
                .background(Capsule().fill(Color(hex: 0x1B1D2A).opacity(0.94)))
                .overlay(Capsule().strokeBorder(Color(hex: 0x7C83FF).opacity(0.6), lineWidth: 1))
                .fixedSize())
        let size = host.fittingSize
        panel.contentView = host
        let screen = NSScreen.main?.visibleFrame ?? .zero
        panel.setFrame(CGRect(x: screen.midX - size.width / 2, y: screen.maxY - size.height - 40,
                              width: size.width, height: size.height), display: true)
        panel.orderFrontRegardless()
        hideTask?.cancel()
        hideTask = Task {
            try? await Task.sleep(nanoseconds: 1_800_000_000)
            if !Task.isCancelled { panel.orderOut(nil) }
        }
    }
}

// MARK: - Region picker

/// Freezes the target window (a screenshot of it, dimmed) and lets the user draw the subtitle area.
@MainActor
final class RegionPicker {
    static let shared = RegionPicker()
    private var panel: NSPanel?

    final class KeyPanel: NSPanel {
        override var canBecomeKey: Bool { true }
        override var canBecomeMain: Bool { true }
    }

    func pick() async {
        let engine = Engine.shared
        guard let window = engine.targetWindow else {
            let alert = NSAlert()
            alert.messageText = L("No window to read")
            alert.informativeText = L("Click the window with the subtitles (a video player, browser or game) once, then come back and press Pick region. Or choose the app in Target window.")
            alert.runModal()
            return
        }
        let config = SCStreamConfiguration()
        let scale = Overlay.screen(containing: window.frame)?.backingScaleFactor ?? 2
        config.width = Int(window.frame.width * scale)
        config.height = Int(window.frame.height * scale)
        config.showsCursor = false
        guard let image = try? await SCScreenshotManager.captureImage(
            contentFilter: SCContentFilter(desktopIndependentWindow: window), configuration: config) else { return }

        engine.hideAll()
        let frame = cocoaRect(window.frame)
        let p = KeyPanel(contentRect: frame, styleMask: [.borderless], backing: .buffered, defer: false)
        p.level = .screenSaver
        p.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        p.isReleasedWhenClosed = false
        let view = PickerView(image: image, initial: Settings.shared.region) { [weak self] result in
            if let result { Settings.shared.region = result }
            self?.panel?.orderOut(nil)
            self?.panel = nil
        }
        p.contentView = view
        panel = p
        NSApp.activate(ignoringOtherApps: true)
        p.makeKeyAndOrderFront(nil)
        p.makeFirstResponder(view)
    }
}

/// AppKit view: draw a new rectangle, drag it to move, drag a corner to resize. Enter saves, Esc cancels.
final class PickerView: NSView {
    private let image: CGImage
    private var sel: CGRect          // fractions, origin top-left
    private let done: (CGRect?) -> Void
    private enum Drag { case none, new(CGPoint), move(CGPoint, CGRect), corner(Int, CGRect) }
    private var drag = Drag.none

    init(image: CGImage, initial: CGRect, done: @escaping (CGRect?) -> Void) {
        self.image = image
        self.sel = initial
        self.done = done
        super.init(frame: .zero)
    }
    required init?(coder: NSCoder) { nil }

    override var acceptsFirstResponder: Bool { true }
    override var isFlipped: Bool { true }

    private var selRect: CGRect {
        CGRect(x: sel.minX * bounds.width, y: sel.minY * bounds.height, width: sel.width * bounds.width, height: sel.height * bounds.height)
    }
    private func corners(_ r: CGRect) -> [CGPoint] {
        [CGPoint(x: r.minX, y: r.minY), CGPoint(x: r.maxX, y: r.minY), CGPoint(x: r.minX, y: r.maxY), CGPoint(x: r.maxX, y: r.maxY)]
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.saveGState()
        ctx.translateBy(x: 0, y: bounds.height); ctx.scaleBy(x: 1, y: -1)
        ctx.draw(image, in: bounds)
        ctx.restoreGState()
        let r = selRect
        // Dim everything but the selection.
        NSColor.black.withAlphaComponent(0.55).setFill()
        let dim = NSBezierPath(rect: bounds); dim.append(NSBezierPath(rect: r)); dim.windingRule = .evenOdd; dim.fill()
        NSColor(red: 0.49, green: 0.51, blue: 1, alpha: 1).setStroke()
        let border = NSBezierPath(rect: r); border.lineWidth = 2; border.stroke()
        NSColor.white.setFill()
        for c in corners(r) { NSBezierPath(ovalIn: CGRect(x: c.x - 6, y: c.y - 6, width: 12, height: 12)).fill() }

        let hint = L("Draw the area where the subtitles appear · drag to move · Enter saves · Esc cancels")
        let attrs: [NSAttributedString.Key: Any] = [.font: NSFont.systemFont(ofSize: 14, weight: .semibold), .foregroundColor: NSColor.white]
        let size = (hint as NSString).size(withAttributes: attrs)
        let box = CGRect(x: bounds.midX - size.width / 2 - 16, y: 24, width: size.width + 32, height: size.height + 16)
        NSColor(red: 0.07, green: 0.08, blue: 0.12, alpha: 0.92).setFill()
        NSBezierPath(roundedRect: box, xRadius: box.height / 2, yRadius: box.height / 2).fill()
        (hint as NSString).draw(at: CGPoint(x: box.minX + 16, y: box.minY + 8), withAttributes: attrs)
    }

    override func mouseDown(with event: NSEvent) {
        let p = convert(event.locationInWindow, from: nil)
        let r = selRect
        if let i = corners(r).firstIndex(where: { hypot($0.x - p.x, $0.y - p.y) < 14 }) {
            drag = .corner(i, r)
        } else if r.contains(p) {
            drag = .move(p, r)
        } else {
            drag = .new(p)
        }
    }

    override func mouseDragged(with event: NSEvent) {
        let p = convert(event.locationInWindow, from: nil)
        var r: CGRect
        switch drag {
        case .none: return
        case .new(let start):
            r = CGRect(x: min(start.x, p.x), y: min(start.y, p.y), width: abs(p.x - start.x), height: abs(p.y - start.y))
        case .move(let start, let orig):
            r = orig.offsetBy(dx: p.x - start.x, dy: p.y - start.y)
            r.origin.x = min(max(0, r.minX), bounds.width - r.width)
            r.origin.y = min(max(0, r.minY), bounds.height - r.height)
        case .corner(let i, let orig):
            let fixed = corners(orig)[3 - i]
            r = CGRect(x: min(fixed.x, p.x), y: min(fixed.y, p.y), width: abs(p.x - fixed.x), height: abs(p.y - fixed.y))
        }
        r = r.intersection(bounds)
        guard r.width > 4, r.height > 4 else { return }
        sel = CGRect(x: r.minX / bounds.width, y: r.minY / bounds.height, width: r.width / bounds.width, height: r.height / bounds.height)
        needsDisplay = true
    }

    override func mouseUp(with event: NSEvent) { drag = .none }

    override func keyDown(with event: NSEvent) {
        switch event.keyCode {
        case 36, 76: done(sel.width > 0.02 && sel.height > 0.02 ? sel : nil)   // Return, Enter
        case 53: done(nil)                                                       // Esc
        default: super.keyDown(with: event)
        }
    }
}
