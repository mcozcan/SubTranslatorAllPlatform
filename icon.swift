// App icon: indigo rounded square with a subtitle bubble and "A→文".
// Usage: swift icon.swift <out-dir>   ->  <out-dir>/icon_1024.png
import AppKit

let size = 1024
let ctx = CGContext(data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0,
                    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
func rgb(_ hex: UInt32, _ a: CGFloat = 1) -> CGColor {
    CGColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255, blue: CGFloat(hex & 0xFF) / 255, alpha: a)
}
let body = CGRect(x: 100, y: 100, width: 824, height: 824)
let shape = CGPath(roundedRect: body, cornerWidth: 185, cornerHeight: 185, transform: nil)
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: -12), blur: 30, color: rgb(0, 0.45))
ctx.addPath(shape); ctx.setFillColor(rgb(0x2A2E7A)); ctx.fillPath()
ctx.restoreGState()
ctx.saveGState()
ctx.addPath(shape); ctx.clip()
let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [rgb(0x8B90FF), rgb(0x4B4FD8)] as CFArray, locations: nil)!
ctx.drawLinearGradient(g, start: CGPoint(x: 512, y: 924), end: CGPoint(x: 512, y: 100), options: [])
let glow = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [rgb(0xFFFFFF, 0.25), rgb(0xFFFFFF, 0)] as CFArray, locations: nil)!
ctx.drawRadialGradient(glow, startCenter: CGPoint(x: 300, y: 860), startRadius: 0, endCenter: CGPoint(x: 300, y: 860), endRadius: 600, options: [])

// Speech bubble
let bubble = CGRect(x: 220, y: 330, width: 584, height: 400)
ctx.addPath(CGPath(roundedRect: bubble, cornerWidth: 90, cornerHeight: 90, transform: nil))
ctx.move(to: CGPoint(x: 330, y: 340)); ctx.addLine(to: CGPoint(x: 290, y: 230)); ctx.addLine(to: CGPoint(x: 450, y: 340))
ctx.setFillColor(rgb(0xFFFFFF, 0.97)); ctx.fillPath()

// "A → 文"
NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
let a = NSAttributedString(string: "A", attributes: [.font: NSFont.systemFont(ofSize: 210, weight: .heavy), .foregroundColor: NSColor(cgColor: rgb(0x4B4FD8))!])
a.draw(at: CGPoint(x: 278, y: 405))
let arrow = NSAttributedString(string: "→", attributes: [.font: NSFont.systemFont(ofSize: 120, weight: .bold), .foregroundColor: NSColor(cgColor: rgb(0x8B90FF))!])
arrow.draw(at: CGPoint(x: 452, y: 455))
let zh = NSAttributedString(string: "文", attributes: [.font: NSFont.systemFont(ofSize: 190, weight: .bold), .foregroundColor: NSColor(cgColor: rgb(0x2A2E7A))!])
zh.draw(at: CGPoint(x: 572, y: 415))

// Subtitle lines under the bubble
ctx.setFillColor(rgb(0xFFFFFF, 0.9))
ctx.addPath(CGPath(roundedRect: CGRect(x: 300, y: 170, width: 424, height: 34), cornerWidth: 17, cornerHeight: 17, transform: nil))
ctx.fillPath()
ctx.setFillColor(rgb(0xFFFFFF, 0.55))
ctx.addPath(CGPath(roundedRect: CGRect(x: 380, y: 120, width: 264, height: 26), cornerWidth: 13, cornerHeight: 13, transform: nil))
ctx.fillPath()
ctx.restoreGState()

let out = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "."
let rep = NSBitmapImageRep(cgImage: ctx.makeImage()!)
try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: out + "/icon_1024.png"))
print("ok")
