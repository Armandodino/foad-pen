// =====================================================================
//  Foad Pen pour Mac : l'encre
//  Traits, formes, éléments posés, pages, annuler / rétablir, séances.
//  Mêmes outils et mêmes réglages que sous Windows (src/Overlay.cs).
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import SwiftUI

enum Niveau {                                                // ordre des fenêtres, du fond vers l'avant
    static var calque: NSWindow.Level { NSWindow.Level(rawValue: NSWindow.Level.screenSaver.rawValue - 2) }
    static var projecteur: NSWindow.Level { NSWindow.Level(rawValue: NSWindow.Level.screenSaver.rawValue - 1) }
    static var barre: NSWindow.Level { .screenSaver }
    static var volet: NSWindow.Level { NSWindow.Level(rawValue: NSWindow.Level.screenSaver.rawValue + 1) }
    static var bulle: NSWindow.Level { NSWindow.Level(rawValue: NSWindow.Level.screenSaver.rawValue + 2) }
}

enum Outil: String {
    case stylo, surligneur, laser, gomme, selection, texte
    case ligne, fleche, double, pointilles, rectangle, ellipse, triangle, repere
    var forme: Bool { switch self { case .stylo, .surligneur, .laser, .gomme, .selection, .texte: return false; default: return true } }
    var icone: String {
        switch self {
        case .stylo: return "pen"; case .surligneur: return "highlighter"; case .laser: return "laser"; case .gomme: return "eraser"
        case .selection: return "select"; case .texte: return "text"; case .ligne: return "line"; case .fleche: return "arrow"
        case .double: return "darrow"; case .pointilles: return "dashed"; case .rectangle: return "rect"; case .ellipse: return "ellipse"
        case .triangle: return "triangle"; case .repere: return "axes"
        }
    }
}

// ---------------------------------------------------------------- couleurs (0xAARRGGBB, comme dans les fichiers de cours)
typealias Teinte = UInt32
extension NSColor {
    convenience init(teinte t: Teinte) {
        self.init(srgbRed: CGFloat(t >> 16 & 255) / 255, green: CGFloat(t >> 8 & 255) / 255, blue: CGFloat(t & 255) / 255, alpha: CGFloat(t >> 24) / 255)
    }
}
extension Color { init(teinte t: Teinte) { self.init(nsColor: NSColor(teinte: t)) } }
func hexa(_ t: Teinte) -> String { String(format: "#%08X", t) }
func lireTeinte(_ s: String) -> Teinte {
    guard s.hasPrefix("#"), let v = UInt32(s.dropFirst(), radix: 16) else { return 0xFF000000 }
    return s.count == 7 ? v | 0xFF000000 : v
}

// ---------------------------------------------------------------- traits
struct P: Equatable {
    var x: CGFloat, y: CGFloat, p: CGFloat = 0.5             // p : pression, 0,5 à la souris
    var point: CGPoint { CGPoint(x: x, y: y) }
}
func distance(_ a: CGPoint, _ b: CGPoint) -> CGFloat { hypot(a.x - b.x, a.y - b.y) }

struct Trait: Identifiable {
    var id = UUID()
    var parties: [[P]]
    var teinte: Teinte
    var largeur: CGFloat, hauteur: CGFloat
    var surligneur = false, lisse = true

    var cadre: CGRect {
        var x1 = CGFloat.infinity, y1 = CGFloat.infinity, x2 = -CGFloat.infinity, y2 = -CGFloat.infinity
        for l in parties { for q in l { x1 = min(x1, q.x); y1 = min(y1, q.y); x2 = max(x2, q.x); y2 = max(y2, q.y) } }
        guard x1 <= x2 else { return .null }
        let mx = largeur * 0.8 + 1, my = hauteur * 0.8 + 1
        return CGRect(x: x1 - mx, y: y1 - my, width: x2 - x1 + 2 * mx, height: y2 - y1 + 2 * my)
    }
    mutating func deplacer(_ dx: CGFloat, _ dy: CGFloat) { for i in parties.indices { for j in parties[i].indices { parties[i][j].x += dx; parties[i][j].y += dy } } }
    mutating func agrandir(_ k: CGFloat, autour c: CGPoint) {
        for i in parties.indices { for j in parties[i].indices { parties[i][j].x = c.x + (parties[i][j].x - c.x) * k; parties[i][j].y = c.y + (parties[i][j].y - c.y) * k } }
    }
    /// Distance du point au trait (axe).
    func eloignement(_ c: CGPoint) -> CGFloat {
        var d = CGFloat.infinity
        for l in parties {
            if l.count == 1 { d = min(d, distance(l[0].point, c)) }
            for i in l.indices.dropFirst() { d = min(d, distanceSegment(c, l[i - 1].point, l[i].point)) }
        }
        return d
    }
    /// Efface ce qui se trouve dans le disque ; nil si rien n'est touché.
    func gomme(_ c: CGPoint, _ r: CGFloat) -> [[P]]? {
        guard cadre.insetBy(dx: -r, dy: -r).contains(c), eloignement(c) <= r else { return nil }
        var reste: [[P]] = []
        for l in parties {
            var dense: [P] = l.isEmpty ? [] : [l[0]]                                   // les segments longs (formes) sont découpés
            for i in l.indices.dropFirst() {
                let a = l[i - 1], b = l[i], n = distanceSegment(c, a.point, b.point) <= r ? max(1, Int(distance(a.point, b.point) / 3)) : 1
                let dx = b.x - a.x, dy = b.y - a.y, dp = b.p - a.p
                for k in 1...n { let t = CGFloat(k) / CGFloat(n); dense.append(P(x: a.x + dx * t, y: a.y + dy * t, p: a.p + dp * t)) }
            }
            var morceau: [P] = []
            for q in dense {
                if distance(q.point, c) <= r { if !morceau.isEmpty { reste.append(morceau); morceau = [] } } else { morceau.append(q) }
            }
            if !morceau.isEmpty { reste.append(morceau) }
        }
        return reste.filter { $0.count > 1 || (parties.count == 1 && parties[0].count == 1) }
    }

    func dessiner(_ c: CGContext, fondu: CGFloat = 1) {
        c.saveGState(); defer { c.restoreGState() }
        c.setAlpha(fondu)
        let nue = NSColor(teinte: teinte)
        if surligneur {
            c.setFillColor(nue.withAlphaComponent(0.42).cgColor)
            c.addPath(bandeau()); c.fillPath(using: .winding)
            return
        }
        c.setLineCap(.round); c.setLineJoin(.round)
        c.setStrokeColor(nue.cgColor); c.setFillColor(nue.cgColor)
        for l in parties {
            guard let d = l.first else { continue }
            if l.count == 1 { let r = largeur * (0.4 + 1.2 * d.p) / 2; c.fillEllipse(in: CGRect(x: d.x - r, y: d.y - r, width: 2 * r, height: 2 * r)); continue }
            if lisse, l.contains(where: { abs($0.p - 0.5) > 0.01 }) {                    // stylet : épaisseur selon la pression
                for i in l.indices.dropFirst() {
                    let a = l[i - 1], b = l[i], avant = i > 1 ? milieu(l[i - 2], a) : a.point, apres = i < l.count - 1 ? milieu(a, b) : b.point
                    c.setLineWidth(max(0.5, largeur * (0.4 + 0.6 * (a.p + b.p))))
                    c.move(to: avant); c.addQuadCurve(to: apres, control: a.point); c.strokePath()
                }
                continue
            }
            c.setLineWidth(largeur)
            c.move(to: d.point)
            if lisse && l.count > 2 {
                for i in 1..<(l.count - 1) { c.addQuadCurve(to: milieu(l[i], l[i + 1]), control: l[i].point) }
                c.addLine(to: l[l.count - 1].point)
            } else { for q in l.dropFirst() { c.addLine(to: q.point) } }
            c.strokePath()
        }
    }
    private func milieu(_ a: P, _ b: P) -> CGPoint { CGPoint(x: (a.x + b.x) / 2, y: (a.y + b.y) / 2) }
    /// Surligneur : pointe rectangulaire promenée le long du trait, sans surépaisseur.
    private func bandeau() -> CGPath {
        let chemin = CGMutablePath(), w = largeur / 2, h = hauteur / 2
        for l in parties {
            for i in l.indices {
                let a = l[max(0, i - 1)], b = l[i]
                if i > 0 && a.x == b.x && a.y == b.y { continue }
                if i == 0 && l.count > 1 { continue }
                var coins: [CGPoint] = []
                for q in [a, b] {
                    coins.append(CGPoint(x: q.x - w, y: q.y - h)); coins.append(CGPoint(x: q.x + w, y: q.y - h))
                    coins.append(CGPoint(x: q.x + w, y: q.y + h)); coins.append(CGPoint(x: q.x - w, y: q.y + h))
                }
                chemin.addLines(between: enveloppe(coins)); chemin.closeSubpath()
            }
        }
        return chemin
    }
}
func distanceSegment(_ p: CGPoint, _ a: CGPoint, _ b: CGPoint) -> CGFloat {
    let dx = b.x - a.x, dy = b.y - a.y, l = dx * dx + dy * dy
    guard l > 0 else { return distance(p, a) }
    let t = max(0, min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l))
    return distance(p, CGPoint(x: a.x + t * dx, y: a.y + t * dy))
}
/// Enveloppe convexe, toujours dans le même sens.
func enveloppe(_ pts: [CGPoint]) -> [CGPoint] {
    let s = pts.sorted { $0.x == $1.x ? $0.y < $1.y : $0.x < $1.x }
    func croix(_ o: CGPoint, _ a: CGPoint, _ b: CGPoint) -> CGFloat { (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x) }
    func demi(_ l: [CGPoint]) -> [CGPoint] {
        var h: [CGPoint] = []
        for p in l { while h.count >= 2 && croix(h[h.count - 2], h[h.count - 1], p) <= 0 { h.removeLast() }; h.append(p) }
        h.removeLast(); return h
    }
    return demi(s) + demi(s.reversed())
}

// ---------------------------------------------------------------- éléments posés : texte, formule, schéma, image
struct Element: Identifiable {
    var id = UUID()
    let genre: String, donnee: String
    var cadre: CGRect
    let rendu: Rendu

    init?(_ genre: String, _ donnee: String, _ cadre: CGRect = .zero) {
        guard let r = Rendu(genre, donnee) else { return nil }
        self.genre = genre; self.donnee = donnee; self.rendu = r
        self.cadre = cadre.width > 0 ? cadre : CGRect(origin: cadre.origin, size: r.taille)
    }
    var champs: [String] { donnee.components(separatedBy: "\u{1F}") }
    var modifiable: Bool { genre == "text" || genre == "math" }
    func dessiner() {
        let n = rendu.taille; guard n.width > 0, n.height > 0 else { return }
        let k = min(cadre.width / n.width, cadre.height / n.height), t = CGSize(width: n.width * k, height: n.height * k)
        let r = CGRect(x: cadre.midX - t.width / 2, y: cadre.midY - t.height / 2, width: t.width, height: t.height)
        if let i = rendu.image { i.draw(in: r, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: [.interpolation: NSImageInterpolation.high.rawValue]) }
        else if let s = rendu.texte, let c = NSGraphicsContext.current?.cgContext {
            c.saveGState(); c.translateBy(x: r.minX, y: r.minY); c.scaleBy(x: k, y: k)
            s.draw(with: CGRect(origin: CGPoint(x: Rendu.marge, y: Rendu.marge), size: CGSize(width: n.width, height: n.height)), options: [.usesLineFragmentOrigin])
            c.restoreGState()
        }
    }
}
final class Rendu {
    static let marge: CGFloat = 2
    let taille: CGSize
    var image: NSImage?, texte: NSAttributedString?
    init?(_ genre: String, _ donnee: String) {
        let f = donnee.components(separatedBy: "\u{1F}")
        switch genre {
        case "text":
            guard f.count > 2 else { return nil }
            let s = NSAttributedString(string: f[2...].joined(separator: "\u{1F}"), attributes: Rendu.style(lireTeinte(f[0]), CGFloat(Double(f[1]) ?? 32)))
            texte = s
            let t = s.boundingRect(with: CGSize(width: 1e5, height: 1e5), options: [.usesLineFragmentOrigin])
            taille = CGSize(width: ceil(t.width) + 2 * Rendu.marge, height: ceil(t.height) + 2 * Rendu.marge)
        case "math":
            guard f.count > 1, case .success(let i) = Formules.image(f[1], lireTeinte(f[0])) else { return nil }
            image = i; taille = i.size
        case "svg":
            guard let i = Schemas.image(donnee) else { return nil }
            image = i; taille = i.size
        case "img":
            guard let d = Data(base64Encoded: donnee), let r = NSBitmapImageRep(data: d) else { return nil }
            let i = NSImage(size: NSSize(width: r.pixelsWide, height: r.pixelsHigh)); i.addRepresentation(r); r.size = i.size
            image = i; taille = i.size
        default: return nil
        }
    }
    static func style(_ t: Teinte, _ corps: CGFloat) -> [NSAttributedString.Key: Any] { [.font: NSFont.systemFont(ofSize: corps), .foregroundColor: NSColor(teinte: t)] }
}

// ---------------------------------------------------------------- pages
struct Contenu { var traits: [Trait] = [], elements: [Element] = [], fond = 0; var vide: Bool { traits.isEmpty && elements.isEmpty } }
struct Page { var c = Contenu(); var avant: [Contenu] = [], apres: [Contenu] = [] }

enum Fond {
    static let noms = ["Blanc", "Quadrillé", "Ligné", "Millimétré", "Pointillé", "Ardoise", "Noir"]
    static func dessiner(_ n: Int, _ r: CGRect, _ c: CGContext) {
        func plein(_ t: Teinte) { c.setFillColor(NSColor(teinte: t).cgColor); c.fill(r) }
        func lignes(_ pas: CGFloat, _ t: Teinte, _ e: CGFloat, verticales: Bool = true, horizontales: Bool = true, decal: CGFloat = 0) {
            c.setStrokeColor(NSColor(teinte: t).cgColor); c.setLineWidth(e)
            if verticales { var x = (r.minX / pas).rounded(.down) * pas + decal; while x <= r.maxX { c.move(to: CGPoint(x: x, y: r.minY)); c.addLine(to: CGPoint(x: x, y: r.maxY)); x += pas } }
            if horizontales { var y = (r.minY / pas).rounded(.down) * pas + decal; while y <= r.maxY { c.move(to: CGPoint(x: r.minX, y: y)); c.addLine(to: CGPoint(x: r.maxX, y: y)); y += pas } }
            c.strokePath()
        }
        c.saveGState(); defer { c.restoreGState() }
        c.clip(to: r)
        switch n {
        case 1: plein(0xFFFFFFFF); lignes(24, 0xFFC9DDF2, 1, decal: 0.5)
        case 2: plein(0xFFFFFFFF); lignes(32, 0xFFB3CDE8, 1, verticales: false, decal: 31.5)
        case 3: plein(0xFFFFFFFF); lignes(5, 0xFFFFD9C7, 0.6); lignes(25, 0xFFF4A582, 1)
        case 4:
            plein(0xFFFFFFFF); c.setFillColor(NSColor(teinte: 0xFF9FB0BC).cgColor)
            var y = (r.minY / 24).rounded(.down) * 24 + 12
            while y <= r.maxY + 2 { var x = (r.minX / 24).rounded(.down) * 24 + 12; while x <= r.maxX + 2 { c.fillEllipse(in: CGRect(x: x - 1.4, y: y - 1.4, width: 2.8, height: 2.8)); x += 24 }; y += 24 }
        case 5: plein(0xFF1F3B2D)
        case 6: plein(0xFF1A1C20)
        default: plein(0xFFFFFFFF)
        }
    }
}
extension Contenu {
    /// Même ordre que sous Windows : éléments, surligneur, encre.
    func dessiner(_ c: CGContext, _ zone: CGRect, sauf: UUID? = nil) {
        for e in elements where e.id != sauf && e.cadre.intersects(zone) { e.dessiner() }
        for t in traits where t.surligneur && t.cadre.intersects(zone) { t.dessiner(c) }
        for t in traits where !t.surligneur && t.cadre.intersects(zone) { t.dessiner(c) }
    }
}

// ---------------------------------------------------------------- formes
enum Formes {
    static func construire(_ o: Outil, _ a: CGPoint, _ b: CGPoint, _ e: CGFloat) -> [[P]] {
        func q(_ x: CGFloat, _ y: CGFloat) -> P { P(x: x, y: y) }
        func pointe(_ de: CGPoint, _ vers: CGPoint) -> [P] {
            let dx = vers.x - de.x, dy = vers.y - de.y, l = hypot(dx, dy); guard l >= 2 else { return [] }
            let t = min(max(16, e * 4), l * 0.6), g = atan2(dy, dx), o = CGFloat.pi / 7
            let p1 = q(vers.x - t * cos(g - o), vers.y - t * sin(g - o)), p2 = q(vers.x - t * cos(g + o), vers.y - t * sin(g + o))
            return [p1, q(vers.x, vers.y), p2]
        }
        let x1 = min(a.x, b.x), x2 = max(a.x, b.x), y1 = min(a.y, b.y), y2 = max(a.y, b.y), A = q(a.x, a.y), B = q(b.x, b.y)
        switch o {
        case .ligne: return [[A, B]]
        case .fleche: return [[A, B], pointe(a, b)].filter { !$0.isEmpty }
        case .double: return [[A, B], pointe(a, b), pointe(b, a)].filter { !$0.isEmpty }
        case .pointilles:
            let l = distance(a, b), trait = 4 * e + 8, vide = 3 * e + 6; guard l >= 1 else { return [[A, B]] }
            let ux = (b.x - a.x) / l, uy = (b.y - a.y) / l
            var tirets: [[P]] = []
            for t in stride(from: CGFloat(0), to: l, by: trait + vide) {
                let f = min(l, t + trait)
                tirets.append([q(a.x + ux * t, a.y + uy * t), q(a.x + ux * f, a.y + uy * f)])
            }
            return tirets
        case .rectangle: return [[q(x1, y1), q(x2, y1), q(x2, y2), q(x1, y2), q(x1, y1)]]
        case .triangle: return [[q((x1 + x2) / 2, y1), q(x2, y2), q(x1, y2), q((x1 + x2) / 2, y1)]]
        case .repere:                                                              // origine : point de départ
            let ox = CGPoint(x: b.x, y: a.y), oy = CGPoint(x: a.x, y: b.y), g = 6 + e
            var p: [[P]] = [[A, q(ox.x, ox.y)], [A, q(oy.x, oy.y)]]
            for f in [pointe(a, ox), pointe(a, oy)] where !f.isEmpty { p.append(f) }
            for d in stride(from: CGFloat(40), to: max(40, abs(b.x - a.x) - 30), by: 40) { let x = a.x + (b.x > a.x ? d : -d); p.append([q(x, a.y - g / 2), q(x, a.y + g / 2)]) }
            for d in stride(from: CGFloat(40), to: max(40, abs(b.y - a.y) - 30), by: 40) { let y = a.y + (b.y > a.y ? d : -d); p.append([q(a.x - g / 2, y), q(a.x + g / 2, y)]) }
            return p
        default:
            let cx = (x1 + x2) / 2, cy = (y1 + y2) / 2, rx = (x2 - x1) / 2, ry = (y2 - y1) / 2
            var tour: [P] = []
            for i in 0...72 { let t = CGFloat(i) * CGFloat.pi / 36; tour.append(q(cx + rx * cos(t), cy + ry * sin(t))) }
            return [tour]
        }
    }
}

// ---------------------------------------------------------------- fichiers de cours (.foadpen, lisibles sous Windows et sur Mac)
enum Seance {
    static let entete = "FOADPEN|2"
    private static func n(_ d: CGFloat) -> String { let v = (Double(d) * 100).rounded() / 100; return v == v.rounded() ? String(Int(v)) : String(v) }
    static func ecrire(_ ecran: Contenu, _ tableau: [Contenu]) -> String {
        var l = [entete]
        for (i, c) in ([ecran] + tableau).enumerated() where !c.vide || c.fond != 0 {
            l.append("PAGE|\(i == 0 ? "ecran" : String(i))|\(c.fond)")
            for t in c.traits {
                let pts = t.parties.map { $0.map { "\(n($0.x)),\(n($0.y)),\(n($0.p))" }.joined(separator: " ") }.joined(separator: ";")
                l.append(["TR", t.surligneur ? "s" : (t.lisse ? "e" : "f"), hexa(t.teinte), n(t.largeur), n(t.hauteur), pts].joined(separator: "|"))
            }
            for e in c.elements { l.append(["EL", e.genre, n(e.cadre.minX), n(e.cadre.minY), n(e.cadre.width), n(e.cadre.height), Data(e.donnee.utf8).base64EncodedString()].joined(separator: "|")) }
        }
        return l.joined(separator: "\r\n") + "\r\n"
    }
    /// Lit un cours ; `encreWindows` vaut vrai si des traits n'existent qu'au format de Windows (ancienne version).
    static func lire(_ s: String) -> (ecran: Contenu, tableau: [Contenu], encreWindows: Bool)? {
        let s = s.hasPrefix("\u{FEFF}") ? String(s.dropFirst()) : s
        guard s.hasPrefix("FOADPEN") else { return nil }
        var pages = [Contenu](repeating: Contenu(), count: 17), i: Int?, isf = Set<Int>(), neutre = Set<Int>()
        for ligne in s.split(whereSeparator: \.isNewline) {
            let f = ligne.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
            if f[0] == "PAGE", f.count >= 3 {
                i = f[1] == "ecran" ? 0 : Int(f[1]).flatMap { (1...16).contains($0) ? $0 : nil }
                if let k = i { pages[k].fond = max(0, min(6, Int(f[2]) ?? 0)) }
            } else if f[0] == "INK", let k = i { isf.insert(k) }
            else if f[0] == "TR", let k = i, f.count >= 6 {
                neutre.insert(k)
                let parties: [[P]] = f[5].split(separator: ";").map { $0.split(separator: " ").compactMap { q in
                    let v = q.split(separator: ",").compactMap { Double($0) }; return v.count >= 2 && v.allSatisfy(\.isFinite) ? P(x: v[0], y: v[1], p: v.count > 2 ? v[2] : 0.5) : nil } }.filter { !$0.isEmpty }
                if !parties.isEmpty { pages[k].traits.append(Trait(parties: parties, teinte: lireTeinte(f[2]), largeur: Double(f[3]) ?? 5, hauteur: Double(f[4]) ?? 5, surligneur: f[1] == "s", lisse: f[1] != "f")) }
            } else if f[0] == "EL", let k = i, f.count >= 7, let d = Data(base64Encoded: f[6]), let t = String(data: d, encoding: .utf8) {
                let v = f[2...5].map { Double($0) ?? 0 }
                if let e = Element(f[1], t, CGRect(x: v[0], y: v[1], width: v[2].isFinite ? v[2] : 0, height: v[3].isFinite ? v[3] : 0)) { pages[k].elements.append(e) }
            }
        }
        return (pages[0], Array(pages[1...]), !isf.subtracting(neutre).isEmpty)
    }
}
