import AppKit
import JavaScriptCore
import WebKit
_ = NSApplication.shared
let dossier = CommandLine.arguments[1], racine = CommandLine.arguments[2]
let js = JSContext()!; let t0 = Date()
js.evaluateScript(try! String(contentsOfFile: racine + "/mac/formules.js", encoding: .utf8))
print("moteur prêt en", Date().timeIntervalSince(t0))
let tex = ["\\sigma = \\sqrt{\\frac{1}{n-1}\\sum_{i=1}^{n}(x_i - \\bar{x})^2}", "\\text{débit moyen} = \\sqrt[3]{x}", "L = \\frac{K_G\\sqrt{A}}{1,12}\\left(1 + \\sqrt{1 - \\left(\\frac{1,12}{K_G}\\right)^2}\\right)", "\\left( \\frac{\\frac{a}{b}}{\\frac{c}{d}} \\right)\\overrightarrow{AB}"]
var svgs: [String] = tex.map { let r = js.objectForKeyedSubscript("formule")!.call(withArguments: [$0, "#0D3B66"])!.toString()!; return r.split(separator: "|", maxSplits: 2).dropFirst(2).joined() }
print("4 formules en", Date().timeIntervalSince(t0))
let sch = try! FileManager.default.contentsOfDirectory(atPath: racine + "/assets/schemas").sorted()
svgs += sch.map { try! String(contentsOfFile: racine + "/assets/schemas/" + $0, encoding: .utf8) }
func planche(_ nom: String, _ images: [NSImage?]) {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 1600, pixelsHigh: 1300, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    NSColor(white: 0.93, alpha: 1).setFill(); NSRect(x: 0, y: 0, width: 1600, height: 1300).fill()
    for (i, im) in images.enumerated() { guard let im = im, im.size.width > 0 else { print("vide", i); continue }
        let k = min(380 / im.size.width, 240 / im.size.height)
        im.draw(in: NSRect(x: CGFloat(i % 4) * 400 + 10, y: 1300 - CGFloat(i / 4 + 1) * 258, width: im.size.width * k, height: im.size.height * k)) }
    try! r.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: dossier + "/" + nom))
}
planche("coresvg.png", svgs.map { NSImage(data: $0.data(using: .utf8)!) })
print("CoreSVG fini")
final class Web: NSObject, WKNavigationDelegate {
    let v = WKWebView(frame: NSRect(x: 0, y: 0, width: 800, height: 600)); var i = 0; var ims: [NSImage?] = []
    func go() { v.navigationDelegate = self; v.setValue(false, forKey: "drawsBackground"); suite() }
    func suite() { if i == svgs.count { planche("webkit.png", ims); print("WebKit fini en", Date().timeIntervalSince(t0)); exit(0) }
        v.loadHTMLString("<!doctype html><style>*{margin:0}svg{display:block}</style>" + svgs[i], baseURL: nil) }
    func webView(_ w: WKWebView, didFinish n: WKNavigation!) {
        w.evaluateJavaScript("(()=>{const r=document.querySelector('svg').getBoundingClientRect();return [r.width,r.height]})()") { r, _ in
            let a = r as! [Double]; let c = WKPDFConfiguration(); c.rect = CGRect(x: 0, y: 0, width: a[0], height: a[1])
            if #available(macOS 14.0, *) { c.allowTransparentBackground = true }
            w.createPDF(configuration: c) { res in switch res { case .success(let d): self.ims.append(NSImage(data: d)); case .failure(let e): print(e); self.ims.append(nil) }; self.i += 1; self.suite() } } }
}
let w = Web(); w.go()
DispatchQueue.main.asyncAfter(deadline: .now() + 60) { print("trop long", w.i); exit(1) }
NSApplication.shared.run()
