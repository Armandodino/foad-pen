// =====================================================================
//  Foad Pen pour Mac : le calque transparent posé sur l'écran
//  Dessin à la souris, au pavé tactile ou au stylet, sélection, texte,
//  tableau de 16 pages, captures et enregistrement des cours.
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import SwiftUI

final class FenetreCalque: NSPanel {
    var clavier = false
    override var canBecomeKey: Bool { clavier }                                   // le clavier reste au diaporama, sauf pour taper un texte
    override func constrainFrameRect(_ r: NSRect, to s: NSScreen?) -> NSRect { r }   // recouvre aussi la barre des menus
}

final class Calque: ObservableObject {
    static let pages = 16
    // réglages visibles dans la barre
    @Published private(set) var outil = Outil.stylo
    @Published private(set) var derniereForme = Outil.fleche
    @Published private(set) var souris = true
    @Published private(set) var tableau = false
    @Published private(set) var page = 0
    @Published private(set) var masque = false
    @Published private(set) var halo = false
    @Published private(set) var projecteur = false
    @Published private(set) var teinte: Teinte = 0xFF000000                       // noir au lancement
    @Published private(set) var taille: CGFloat = 5
    @Published private(set) var selection = Set<UUID>()
    @Published private(set) var saisie = false
    @Published var annonce = ""

    private var ecran = Page()
    private var feuilles = [Page](repeating: Page(), count: Calque.pages)
    let fenetre: FenetreCalque
    let encre = VueEncre(), vive = VueVive()
    private var navigation: NSHostingView<NavigationTableau>!
    private var effacement: DispatchWorkItem?
    private var suiveur: Timer?, fenetreHalo: NSPanel?, fenetreProjecteur: NSPanel?
    private var derniereInsertion = Date.distantPast, cascade = 0
    private(set) var change = false
    var fermerVolets: () -> Void = {}, montrerPages: () -> Void = {}, cacherBarre: (Bool) -> Void = { _ in }, modifierFormule: (Element) -> Void = { _ in }

    var p: Page { get { tableau ? feuilles[page] : ecran } set { if tableau { feuilles[page] = newValue } else { ecran = newValue } } }
    var contenu: Contenu { get { p.c } set { if tableau { feuilles[page].c = newValue } else { ecran.c = newValue }; change = true } }

    init() {
        let e = NSScreen.main ?? NSScreen.screens[0]
        fenetre = FenetreCalque(contentRect: e.frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        fenetre.isOpaque = false; fenetre.backgroundColor = .clear; fenetre.hasShadow = false; fenetre.hidesOnDeactivate = false; fenetre.isReleasedWhenClosed = false
        fenetre.level = Niveau.calque; fenetre.ignoresMouseEvents = true; fenetre.acceptsMouseMovedEvents = true
        fenetre.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        fenetre.title = "Foad Pen"
        let racine = NSView(frame: NSRect(origin: .zero, size: e.frame.size)); racine.wantsLayer = true
        fenetre.contentView = racine
        for v in [encre, vive] as [NSView] { v.frame = racine.bounds; v.autoresizingMask = [.width, .height]; v.wantsLayer = true; v.layerContentsRedrawPolicy = .onSetNeedsDisplay; racine.addSubview(v) }
        encre.k = self; vive.k = self
        navigation = NSHostingView(rootView: NavigationTableau(k: self))
        navigation.isHidden = true
        racine.addSubview(navigation)
        Calque.curseurPartout()
        NSEvent.isMouseCoalescingEnabled = false                                  // traits fidèles, même rapides
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in
            guard let s = self else { return }; s.placer(sur: s.fenetre.screen ?? NSScreen.screens[0]) }
    }

    /// Permet de montrer la pointe du stylo sans prendre le clavier au diaporama. Sans cette fonction du système, la flèche ordinaire reste affichée.
    private static func curseurPartout() {
        typealias Lien = @convention(c) () -> Int32
        typealias Regler = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
        guard let h = dlopen(nil, RTLD_LAZY), let a = dlsym(h, "_CGSDefaultConnection"), let b = dlsym(h, "CGSSetConnectionProperty") else { return }
        let c = unsafeBitCast(a, to: Lien.self)()
        _ = unsafeBitCast(b, to: Regler.self)(c, c, "SetsCursorInBackground" as CFString, kCFBooleanTrue)
    }

    func placer(sur e: NSScreen) {
        if fenetre.frame != e.frame { validerTexte(); fenetre.setFrame(e.frame, display: true); toutRedessiner() }
        placerNavigation()
    }
    var ecranCourant: NSScreen { fenetre.screen ?? NSScreen.main ?? NSScreen.screens[0] }
    func montrer() { fenetre.orderFrontRegardless(); toutRedessiner() }
    func toutRedessiner() { encre.needsDisplay = true; vive.needsDisplay = true }
    func dire(_ s: String) {
        annonce = s; effacement?.cancel()
        let w = DispatchWorkItem { [weak self] in self?.annonce = "" }
        effacement = w; DispatchQueue.main.asyncAfter(deadline: .now() + 4, execute: w)
    }

    // ------------------------------------------------ outils
    func modeSouris(_ oui: Bool) {
        validerTexte(); vive.abandonner()
        if oui && tableau { allerA(tableau: false, page) }
        souris = oui
        if oui { selection = [] } else if masque { masque = false }
        appliquer()
    }
    func choisir(_ o: Outil) {
        validerTexte(); vive.abandonner()
        if o.forme { derniereForme = o }
        outil = o
        if o != .selection { selection = [] }
        if souris { modeSouris(false) } else { masque = false; appliquer() }
    }
    func choisir(teinte t: Teinte) {
        teinte = t
        if saisie { vive.restyler(); return }
        if [.gomme, .laser, .selection].contains(outil) { outil = .stylo; selection = [] }
        if souris { modeSouris(false) } else { appliquer() }
    }
    func choisir(taille t: CGFloat) {
        taille = t
        if saisie { vive.restyler(); return }
        if souris { modeSouris(false) } else { appliquer() }
    }
    private func appliquer() {
        fenetre.ignoresMouseEvents = souris
        fenetre.clavier = !souris && (outil == .selection || outil == .texte)
        if fenetre.clavier { fenetre.makeKey(); fenetre.makeFirstResponder(vive) }
        else if fenetre.isKeyWindow { fenetre.resignKey(); fenetre.orderFrontRegardless() }
        vive.choisirCurseur()
        toutRedessiner(); placerNavigation()
    }
    func basculerMasque() { validerTexte(); masque.toggle(); selection = []; toutRedessiner() }

    // ------------------------------------------------ halo et projecteur
    func basculerHalo() {
        halo.toggle()
        if halo {
            let f = fenetreHalo ?? flottante(Niveau.projecteur, NSSize(width: 60, height: 60)); fenetreHalo = f
            f.contentView = NSHostingView(rootView: Circle().fill(Color(teinte: 0x60FFEB3B)).overlay(Circle().strokeBorder(Color(teinte: 0xD0FFB300), lineWidth: 2)).padding(2))
            f.orderFrontRegardless()
        } else { fenetreHalo?.orderOut(nil) }
        suivre()
    }
    func basculerProjecteur() {
        projecteur.toggle()
        if projecteur {
            let e = ecranCourant, f = fenetreProjecteur ?? flottante(Niveau.projecteur, e.frame.size); fenetreProjecteur = f
            f.setFrame(e.frame, display: false)
            if !(f.contentView is VueProjecteur) { f.contentView = VueProjecteur(frame: NSRect(origin: .zero, size: e.frame.size)) }
            f.orderFrontRegardless()
        } else { fenetreProjecteur?.orderOut(nil) }
        suivre()
    }
    private func flottante(_ n: NSWindow.Level, _ t: NSSize) -> NSPanel {
        let f = NSPanel(contentRect: NSRect(origin: .zero, size: t), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        f.isOpaque = false; f.backgroundColor = .clear; f.hasShadow = false; f.ignoresMouseEvents = true; f.level = n; f.hidesOnDeactivate = false; f.isReleasedWhenClosed = false
        f.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        return f
    }
    private func suivre() {
        suiveur?.invalidate(); suiveur = nil
        guard halo || projecteur else { return }
        let t = Timer(timeInterval: 1.0 / 60, repeats: true) { [weak self] _ in
            guard let s = self else { return }
            let m = NSEvent.mouseLocation
            if s.halo { s.fenetreHalo?.setFrameOrigin(NSPoint(x: m.x - 30, y: m.y - 30)) }
            if s.projecteur, let f = s.fenetreProjecteur, let v = f.contentView as? VueProjecteur { v.centre = CGPoint(x: m.x - f.frame.minX, y: m.y - f.frame.minY) }
        }
        RunLoop.main.add(t, forMode: .common); suiveur = t; t.fire()
    }

    // ------------------------------------------------ tableau
    func allerA(tableau t: Bool, _ i: Int) {
        guard (0..<Calque.pages).contains(i) else { return }
        validerTexte(); vive.abandonner(); selection = []
        tableau = t; page = i
        toutRedessiner(); placerNavigation()
    }
    func basculerTableau() {
        if tableau { allerA(tableau: false, page) } else { allerA(tableau: true, page); if souris { souris = false } }
        appliquer()
    }
    func allerPage(_ i: Int) { guard (0..<Calque.pages).contains(i) else { return }; allerA(tableau: true, i); souris = false; appliquer() }
    func fond(_ n: Int) { if !tableau { basculerTableau() }; memoriser(); contenu.fond = n; toutRedessiner(); placerNavigation(); objectWillChange.send() }
    var fondCourant: Int { tableau ? feuilles[page].c.fond : 0 }
    func pleine(_ i: Int) -> Bool { !feuilles[i].c.vide }
    private func placerNavigation() {
        navigation.isHidden = !tableau
        guard tableau else { return }
        let t = navigation.fittingSize, b = fenetre.contentView!.bounds
        navigation.frame = NSRect(x: (b.width - t.width) / 2, y: 22, width: t.width, height: t.height)
    }

    // ------------------------------------------------ annuler, rétablir, effacer
    func memoriser(_ c: Contenu? = nil) { var q = p; q.avant.append(c ?? q.c); if q.avant.count > 200 { q.avant.removeFirst() }; q.apres = []; p = q; change = true }
    func annuler() {
        if saisie { vive.annulerTexte(); return }
        var q = p; guard let d = q.avant.popLast() else { return }
        q.apres.append(q.c); q.c = d; p = q; selection = []; change = true; toutRedessiner(); placerNavigation()
    }
    func retablir() {
        validerTexte(); var q = p; guard let d = q.apres.popLast() else { return }
        q.avant.append(q.c); q.c = d; p = q; selection = []; change = true; toutRedessiner(); placerNavigation()
    }
    func effacer() {
        validerTexte()
        if !selection.isEmpty { supprimerSelection(); return }
        guard !contenu.vide else { return }
        memoriser(); contenu.traits = []; contenu.elements = []; toutRedessiner()
    }
    func supprimerSelection() {
        guard !selection.isEmpty else { return }
        memoriser(); let s = selection
        contenu.traits.removeAll { s.contains($0.id) }; contenu.elements.removeAll { s.contains($0.id) }
        selection = []; toutRedessiner()
    }

    // ------------------------------------------------ sélection
    func choisir(selection s: Set<UUID>) { selection = s; toutRedessiner() }
    var cadreSelection: CGRect {
        var r = CGRect.null
        for t in contenu.traits where selection.contains(t.id) { r = r.union(t.cadre) }
        for e in contenu.elements where selection.contains(e.id) { r = r.union(e.cadre) }
        return r
    }
    /// Texte ou formule seul dans la sélection : proposé à la modification.
    var elementModifiable: Element? { selection.count == 1 ? contenu.elements.first { selection.contains($0.id) && $0.modifiable } : nil }
    func deplacerSelection(_ dx: CGFloat, _ dy: CGFloat) {
        for i in contenu.traits.indices where selection.contains(contenu.traits[i].id) { contenu.traits[i].deplacer(dx, dy) }
        for i in contenu.elements.indices where selection.contains(contenu.elements[i].id) { contenu.elements[i].cadre = contenu.elements[i].cadre.offsetBy(dx: dx, dy: dy) }
    }
    func agrandirSelection(_ k: CGFloat, autour c: CGPoint) {
        for i in contenu.traits.indices where selection.contains(contenu.traits[i].id) { contenu.traits[i].agrandir(k, autour: c) }
        for i in contenu.elements.indices where selection.contains(contenu.elements[i].id) {
            let r = contenu.elements[i].cadre
            contenu.elements[i].cadre = CGRect(x: c.x + (r.minX - c.x) * k, y: c.y + (r.minY - c.y) * k, width: r.width * k, height: r.height * k)
        }
    }
    func toucher(_ q: CGPoint) -> UUID? {
        if let t = contenu.traits.last(where: { $0.cadre.insetBy(dx: -8, dy: -8).contains(q) && $0.eloignement(q) <= max($0.largeur, $0.hauteur) / 2 + 8 }) { return t.id }
        return contenu.elements.last { $0.cadre.contains(q) }?.id
    }

    // ------------------------------------------------ insertion
    func inserer(_ genre: String, _ donnee: String, largeur: CGFloat = 0) {
        validerTexte()
        guard var e = Element(genre, donnee) else { dire("Impossible d'insérer cet élément"); return }
        if souris { modeSouris(false) }
        masque = false
        let b = vive.bounds, n = e.rendu.taille
        var w = largeur > 0 ? largeur : n.width, h = w * n.height / max(1, n.width)
        if w > b.width * 0.7 { h *= b.width * 0.7 / w; w = b.width * 0.7 }
        if h > b.height * 0.7 { w *= b.height * 0.7 / h; h = b.height * 0.7 }
        cascade = Date().timeIntervalSince(derniereInsertion) < 8 && cascade < 8 ? cascade + 1 : 0; derniereInsertion = Date()
        let d = CGFloat(cascade) * 30
        e.cadre = CGRect(x: b.midX - w / 2 + d, y: b.midY - h / 2 + d, width: w, height: h)
        memoriser(); contenu.elements.append(e)
        outil = .selection; selection = [e.id]; appliquer()
        dire(genre == "math" ? "Faites glisser la formule, ou touchez « Modifier »" : "Faites glisser l'élément ou ses coins, puis choisissez un outil")
    }
    func remplacer(_ id: UUID, _ genre: String, _ donnee: String) {
        guard let i = contenu.elements.firstIndex(where: { $0.id == id }), var n = Element(genre, donnee) else { return }
        let v = contenu.elements[i], k = v.cadre.height / max(1, v.rendu.taille.height)
        n.cadre = CGRect(origin: v.cadre.origin, size: CGSize(width: n.rendu.taille.width * k, height: n.rendu.taille.height * k))
        memoriser(); contenu.elements[i] = n; selection = [n.id]; toutRedessiner()
    }
    func insererImage(_ u: URL) {
        guard let d = try? Data(contentsOf: u) else { dire("Image illisible"); return }
        if u.pathExtension.lowercased() == "svg", let s = String(data: d, encoding: .utf8) { inserer("svg", s, largeur: 640); return }
        guard let r = NSBitmapImageRep(data: d) else { dire("Image illisible"); return }
        // photos très lourdes : réduites pour garder des cours légers
        let k = min(1, 2400 / CGFloat(max(r.pixelsWide, r.pixelsHigh, 1)))
        if k < 1 || !["png", "jpg", "jpeg", "bmp", "gif"].contains(u.pathExtension.lowercased()),
           let p = Image2.reduire(r, k) { inserer("img", p.base64EncodedString()) } else { inserer("img", d.base64EncodedString()) }
    }
    func symbole(_ s: String) { if saisie { vive.ajouter(s) } else { inserer("text", [hexa(teinte), "48", s].joined(separator: "\u{1F}")) } }

    // ------------------------------------------------ texte
    var corps: CGFloat { 12 + taille * 4 }
    func debutTexte(_ oui: Bool) { saisie = oui }
    func validerTexte() { if saisie { vive.validerTexte() } }

    // ------------------------------------------------ capture et export
    func image(_ c: Contenu, fond: Bool) -> NSBitmapImageRep? {
        let b = vive.bounds.size, e = fenetre.backingScaleFactor
        guard let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(b.width * e), pixelsHigh: Int(b.height * e), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0),
              let g = NSGraphicsContext(bitmapImageRep: r) else { return nil }
        r.size = b
        let c2 = NSGraphicsContext(cgContext: g.cgContext, flipped: true)
        NSGraphicsContext.saveGraphicsState(); defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current = c2
        let ctx = c2.cgContext; ctx.translateBy(x: 0, y: b.height); ctx.scaleBy(x: 1, y: -1)
        if fond { Fond.dessiner(c.fond, CGRect(origin: .zero, size: b), ctx) }
        c.dessiner(ctx, CGRect(origin: .zero, size: b))
        return r
    }
    func capturer() {
        validerTexte(); selection = []
        guard let d = Dossiers.captures else { dire("Le dossier « Foad Pen » du Bureau n'est pas accessible"); return }
        let f = d.appendingPathComponent("capture_" + Dossiers.date("yyyy-MM-dd_HH-mm-ss") + ".png")
        func fini(_ ok: Bool) {
            guard ok, let i = NSImage(contentsOf: f) else { dire("Échec de la capture"); return }
            NSPasteboard.general.clearContents(); NSPasteboard.general.writeObjects([i])
            dire("Capture enregistrée : Bureau, dossier Foad Pen, Captures (et copiée)")
        }
        if tableau { fini((try? image(contenu, fond: true)?.representation(using: .png, properties: [:])?.write(to: f)) != nil); return }
        if !CGPreflightScreenCaptureAccess() && env["FOAD_CLASSE_VISIBLE"] == nil {
            CGRequestScreenCaptureAccess()
            dire("Autorisez Foad Pen dans Réglages Système, Confidentialité et sécurité, Enregistrement de l'écran, puis relancez-le"); return
        }
        cacherBarre(true)
        let n = (NSScreen.screens.firstIndex(of: ecranCourant) ?? 0) + 1
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) { [weak self] in
            let t = Process(); t.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture"); t.arguments = ["-x", "-D", "\(n)", f.path]
            t.terminationHandler = { q in DispatchQueue.main.async { self?.cacherBarre(false); fini(q.terminationStatus == 0) } }
            do { try t.run() } catch { self?.cacherBarre(false); fini(false) }
        }
    }
    func exporter() -> URL? {
        validerTexte()
        guard feuilles.contains(where: { !$0.c.vide }) else { dire("Aucune page du tableau n'a de contenu"); return nil }
        guard let d = Dossiers.cours?.appendingPathComponent("Pages_" + Dossiers.date("yyyy-MM-dd_HH'h'mm")), (try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)) != nil else { dire("Dossier inaccessible"); return nil }
        var n = 0
        for (i, f) in feuilles.enumerated() where !f.c.vide {
            if let r = image(f.c, fond: true)?.representation(using: .png, properties: [:]), (try? r.write(to: d.appendingPathComponent(String(format: "page_%02d.png", i + 1)))) != nil { n += 1 }
        }
        dire("\(n) page\(n > 1 ? "s" : "") exportée\(n > 1 ? "s" : "") en images"); return d
    }

    // ------------------------------------------------ cours
    var quelqueChose: Bool { !ecran.c.vide || feuilles.contains { !$0.c.vide } }
    func enregistrer(_ u: URL) -> Bool {
        validerTexte()
        try? FileManager.default.createDirectory(at: u.deletingLastPathComponent(), withIntermediateDirectories: true)
        do { try Seance.ecrire(ecran.c, feuilles.map(\.c)).write(to: u, atomically: true, encoding: .utf8); change = false; return true } catch { NSLog("Foad Pen, enregistrement : \(error)"); return false }
    }
    @discardableResult func ouvrir(_ u: URL, tableauSeul: Bool = false) -> Bool {
        guard let s = try? String(contentsOf: u, encoding: .utf8), let c = Seance.lire(s) else { return false }
        validerTexte(); selection = []
        ecran = Page(c: tableauSeul ? Contenu() : c.ecran); feuilles = c.tableau.map { Page(c: $0) }
        toutRedessiner(); placerNavigation(); objectWillChange.send()
        if c.encreWindows { dire("L'écriture de ce cours vient d'une ancienne version Windows : ouvrez-le et réenregistrez-le avec Foad Pen 2.6 sous Windows") }
        return true
    }
    func nouveau() { validerTexte(); selection = []; ecran = Page(); feuilles = [Page](repeating: Page(), count: Calque.pages); page = 0; change = true; toutRedessiner(); placerNavigation(); objectWillChange.send() }
}

enum Image2 {
    static func reduire(_ r: NSBitmapImageRep, _ k: CGFloat) -> Data? {
        let w = Int(CGFloat(r.pixelsWide) * k), h = Int(CGFloat(r.pixelsHigh) * k)
        guard let n = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0) else { return nil }
        NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: n); NSGraphicsContext.current?.imageInterpolation = .high
        r.draw(in: NSRect(x: 0, y: 0, width: w, height: h)); NSGraphicsContext.restoreGraphicsState()
        return r.hasAlpha ? n.representation(using: .png, properties: [:]) : n.representation(using: .jpeg, properties: [.compressionFactor: 0.88])
    }
}

// ---------------------------------------------------------------- dossiers du Bureau
enum Dossiers {
    static let interne = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("FoadPen")
    static var seance: URL { interne.appendingPathComponent("derniere_seance.foadpen") }
    static var racine: URL { env["FOAD_PEN_DOSSIER"].map { URL(fileURLWithPath: $0) } ?? FileManager.default.urls(for: .desktopDirectory, in: .userDomainMask)[0].appendingPathComponent("Foad Pen") }
    private static func pret(_ n: String) -> URL? { let u = racine.appendingPathComponent(n); return (try? FileManager.default.createDirectory(at: u, withIntermediateDirectories: true)) != nil ? u : nil }
    static var captures: URL? { pret("Captures") }
    static var cours: URL? { pret("Cours") }
    static var schemas: URL? { pret("Mes schémas") }
    static func date(_ f: String) -> String { let d = DateFormatter(); d.locale = Locale(identifier: "fr_FR_POSIX"); d.dateFormat = f; return d.string(from: Date()) }
}

// ---------------------------------------------------------------- vues
/// Fond, éléments et traits posés. Seule la zone modifiée est redessinée.
final class VueEncre: NSView {
    weak var k: Calque?
    override var isFlipped: Bool { true }
    override var isOpaque: Bool { false }
    override func hitTest(_ p: NSPoint) -> NSView? { nil }
    override func draw(_ zone: NSRect) {
        guard let k = k, let c = NSGraphicsContext.current?.cgContext else { return }
        let r = zone.intersection(bounds)
        c.clear(r)
        if k.tableau { Fond.dessiner(k.contenu.fond, r, c) }
        else if !k.souris { c.setFillColor(CGColor(gray: 1, alpha: 0.01)); c.fill(r) }     // reçoit la souris sans se voir
        if !k.masque { k.contenu.dessiner(c, r, sauf: k.vive.elementEnSaisie) }
    }
}
final class VueProjecteur: NSView {
    private let ombre = CAShapeLayer()
    var centre = CGPoint.zero { didSet { if centre != oldValue { tracer() } } }
    override init(frame f: NSRect) { super.init(frame: f); wantsLayer = true; ombre.fillRule = .evenOdd; ombre.fillColor = CGColor(gray: 0, alpha: 0.71); layer?.addSublayer(ombre) }
    required init?(coder: NSCoder) { nil }
    private func tracer() {
        let c = CGMutablePath(); c.addRect(bounds); c.addEllipse(in: CGRect(x: centre.x - 170, y: centre.y - 170, width: 340, height: 340))
        CATransaction.begin(); CATransaction.setDisableActions(true); ombre.path = c; CATransaction.commit()
    }
}

/// Le geste en cours : trait vivant, lasso, poignées, laser, texte en cours de saisie.
final class VueVive: NSView, NSTextViewDelegate {
    weak var k: Calque?
    private enum Geste { case rien, trait, gomme, lasso, deplacer, agrandir(CGPoint, CGFloat) }
    private var geste = Geste.rien, trait: Trait?, depart = CGPoint.zero, dernier = CGPoint.zero
    private var lasso: [CGPoint] = [], avant: Contenu?, touche = false, gommeStylet = false
    private var lasers: [(t: Trait, fin: Date)] = [], minuterieLaser: Timer?
    private var champ: ChampTexte?, original: Element?, curseur = NSCursor.arrow, survol: CGPoint?
    var elementEnSaisie: UUID? { original?.id }
    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }
    override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true }
    override func hitTest(_ p: NSPoint) -> NSView? { k?.souris == true ? nil : super.hitTest(p) }

    // ------------------------------------------------ curseur
    override func updateTrackingAreas() {
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: .zero, options: [.activeAlways, .mouseMoved, .cursorUpdate, .mouseEnteredAndExited, .inVisibleRect], owner: self))
        super.updateTrackingAreas()
    }
    override func resetCursorRects() { if k?.souris == false { addCursorRect(bounds, cursor: curseur) } }
    override func cursorUpdate(with e: NSEvent) { if k?.souris == false { curseur.set() } }
    override func mouseMoved(with e: NSEvent) { if k?.souris == false && champ?.frame.contains(pos(e)) != true { curseur.set() }; bougerGomme(pos(e)) }
    override func mouseExited(with e: NSEvent) { bougerGomme(nil) }
    func choisirCurseur() {
        guard let k = k else { return }
        switch k.outil {
        case .stylo: curseur = pointe(k.teinte, k.taille, k.taille, true)
        case .surligneur: curseur = pointe(k.teinte, k.taille * 1.6, k.taille * 4 + 6, false)
        case .laser: curseur = pointe(0xFFFF1E1E, 8, 8, true)
        case .texte: curseur = .iBeam
        default: curseur = .crosshair
        }
        window?.invalidateCursorRects(for: self)
        if !k.souris { curseur.set() } else { NSCursor.arrow.set() }
        if k.outil != .gomme { bougerGomme(nil) }
    }
    private func pointe(_ t: Teinte, _ w: CGFloat, _ h: CGFloat, _ rond: Bool) -> NSCursor {
        let w = max(6, w), h = max(6, h), s = NSSize(width: w + 4, height: h + 4)
        let i = NSImage(size: s, flipped: false) { r in
            let b = rond ? NSBezierPath(ovalIn: r.insetBy(dx: 2, dy: 2)) : NSBezierPath(rect: r.insetBy(dx: 2, dy: 2))
            NSColor(teinte: t).withAlphaComponent(rond ? 1 : 0.6).setFill(); b.fill()
            b.lineWidth = 2.4; NSColor.white.withAlphaComponent(0.9).setStroke(); b.stroke(); b.lineWidth = 0.9; NSColor(white: 0.25, alpha: 1).setStroke(); b.stroke(); return true
        }
        return NSCursor(image: VueVive.essaiCurseur == 2 ? i : VueVive.bitmap(i, VueVive.essaiCurseur == 1), hotSpot: NSPoint(x: s.width / 2, y: s.height / 2))
    }
    static var essaiCurseur = 0
    /// Image du curseur au format natif de l'écran (BGRA), nette aussi sur les écrans Retina.
    private static func bitmap(_ i: NSImage, _ rgba: Bool) -> NSImage {
        let k: CGFloat = 2, w = Int(ceil(i.size.width * k)), h = Int(ceil(i.size.height * k))
        let f = rgba ? CGImageAlphaInfo.premultipliedLast.rawValue : CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue
        guard let s = CGColorSpace(name: CGColorSpace.sRGB), let c = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: s, bitmapInfo: f) else { return i }
        c.scaleBy(x: k, y: k)
        NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(cgContext: c, flipped: false)
        i.draw(in: NSRect(origin: .zero, size: i.size)); NSGraphicsContext.restoreGraphicsState()
        return c.makeImage().map { NSImage(cgImage: $0, size: i.size) } ?? i
    }
    private var rayonGomme: CGFloat { ((k?.taille ?? 5) * 5 + 14) / 2 }
    private func bougerGomme(_ q: CGPoint?) {
        let q = k?.outil == .gomme && k?.souris == false ? q : nil
        for c in [survol, q] { if let c = c { setNeedsDisplay(CGRect(x: c.x, y: c.y, width: 0, height: 0).insetBy(dx: -rayonGomme - 4, dy: -rayonGomme - 4)) } }
        survol = q
    }

    // ------------------------------------------------ souris, pavé tactile, stylet
    private func pos(_ e: NSEvent) -> CGPoint { convert(e.locationInWindow, from: nil) }
    private func pression(_ e: NSEvent) -> CGFloat { e.subtype == .tabletPoint ? max(0.05, CGFloat(e.pressure)) : 0.5 }
    override func tabletProximity(with e: NSEvent) { gommeStylet = e.isEnteringProximity && e.pointingDeviceType == .eraser }

    override func mouseDown(with e: NSEvent) {
        guard let k = k, !k.souris else { return }
        k.fermerVolets()
        let q = pos(e), saisissait = champ != nil
        k.validerTexte()
        depart = q; dernier = q; touche = false; avant = k.contenu
        switch gommeStylet ? .gomme : k.outil {
        case .stylo: trait = Trait(parties: [[P(x: q.x, y: q.y, p: pression(e))]], teinte: k.teinte, largeur: k.taille, hauteur: k.taille); geste = .trait
        case .surligneur: trait = Trait(parties: [[P(x: q.x, y: q.y)]], teinte: k.teinte, largeur: k.taille * 1.6, hauteur: k.taille * 4 + 6, surligneur: true); geste = .trait
        case .laser: trait = Trait(parties: [[P(x: q.x, y: q.y)]], teinte: 0xFFFF1E1E, largeur: 6, hauteur: 6); geste = .trait
        case .gomme:
            geste = .gomme
            if let i = k.contenu.elements.lastIndex(where: { $0.cadre.contains(q) }), k.contenu.traits.allSatisfy({ $0.eloignement(q) > rayonGomme }) {
                let r = k.contenu.elements[i].cadre; k.contenu.elements.remove(at: i); touche = true; k.encre.setNeedsDisplay(r.insetBy(dx: -2, dy: -2))
            } else { gommer(q) }
        case .selection: commencerSelection(q)
        case .texte:
            if let el = k.contenu.elements.last(where: { $0.genre == "text" && $0.cadre.contains(q) }) { modifierTexte(el) }
            else if !saisissait { ouvrirTexte(q, "", k.teinte, k.corps) }
        default: trait = Trait(parties: [[P(x: q.x, y: q.y)]], teinte: k.teinte, largeur: k.taille, hauteur: k.taille, lisse: false); geste = .trait
        }
        if let t = trait { setNeedsDisplay(t.cadre) }
    }
    override func mouseDragged(with e: NSEvent) {
        guard let k = k else { return }
        let q = pos(e)
        switch geste {
        case .trait:
            guard var t = trait else { return }
            if k.outil.forme && !gommeStylet {
                setNeedsDisplay(t.cadre); t.parties = Formes.construire(k.outil, depart, q, k.taille); trait = t; setNeedsDisplay(t.cadre)
            } else {
                let d = t.parties[0].last!.point; if distance(d, q) < 1.2 { return }
                t.parties[0].append(P(x: q.x, y: q.y, p: t.surligneur || k.outil == .laser ? 0.5 : pression(e)))
                trait = t
                let m = max(t.largeur, t.hauteur) + 6, l = t.parties[0].suffix(4)
                setNeedsDisplay(l.reduce(CGRect.null) { $0.union(CGRect(x: $1.x, y: $1.y, width: 0.1, height: 0.1)) }.insetBy(dx: -m, dy: -m))
            }
        case .gomme:
            let n = max(1, Int(distance(dernier, q) / (rayonGomme * 0.6)))
            for i in 1...n { let t = CGFloat(i) / CGFloat(n); gommer(CGPoint(x: dernier.x + (q.x - dernier.x) * t, y: dernier.y + (q.y - dernier.y) * t)) }
            bougerGomme(q)
        case .lasso:
            lasso.append(q); needsDisplay = true
            // boucle refermée : on déplace tout de suite, sans lever le doigt
            if lasso.count > 12, distance(q, lasso[0]) < 24, longueur(lasso) > 160 { let s = dansLeLasso(); if !s.isEmpty { lasso = []; k.choisir(selection: s); avant = k.contenu; geste = .deplacer } }
        case .deplacer:
            if !touche && distance(q, depart) < 3 { return }
            if !touche { touche = true }
            let r = k.cadreSelection; k.deplacerSelection(q.x - dernier.x, q.y - dernier.y); redessiner(r.union(k.cadreSelection))
        case .agrandir(let ancre, let d0):
            guard let a = avant else { return }
            let r = k.cadreSelection, f = max(0.08, distance(q, ancre) / max(1, d0)); touche = true
            k.contenu = a; k.agrandirSelection(f, autour: ancre); redessiner(r.union(k.cadreSelection))
        case .rien: break
        }
        dernier = q
    }
    override func mouseUp(with e: NSEvent) {
        guard let k = k else { return }
        defer { geste = .rien; trait = nil; avant = nil }
        switch geste {
        case .trait:
            guard let t = trait else { return }
            setNeedsDisplay(t.cadre.insetBy(dx: -4, dy: -4))
            if k.outil == .laser { lasers.append((t, Date().addingTimeInterval(1.4))); animerLaser(); return }
            if k.outil.forme && distance(depart, dernier) < 4 { return }
            k.memoriser(); k.contenu.traits.append(t); k.encre.setNeedsDisplay(t.cadre.insetBy(dx: -4, dy: -4))
        case .gomme: if touche, let a = avant { k.memoriser(a) }
        case .deplacer, .agrandir: if touche, let a = avant { k.memoriser(a) }; needsDisplay = true; k.choisir(selection: k.selection)
        case .lasso:
            let s = dansLeLasso(); lasso = []
            k.choisir(selection: s)
        case .rien: break
        }
    }
    func abandonner() { geste = .rien; trait = nil; lasso = []; avant = nil; needsDisplay = true }
    private func redessiner(_ r: CGRect) { k?.encre.setNeedsDisplay(r.insetBy(dx: -4, dy: -4)); needsDisplay = true }

    private func gommer(_ c: CGPoint) {
        guard let k = k else { return }
        let r = rayonGomme; var i = 0, zone = CGRect.null
        while i < k.contenu.traits.count {
            let t = k.contenu.traits[i]
            guard let reste = t.gomme(c, r) else { i += 1; continue }
            zone = zone.union(t.cadre); touche = true
            if reste.isEmpty { k.contenu.traits.remove(at: i) } else { k.contenu.traits[i].parties = reste; i += 1 }
        }
        if !zone.isNull { k.encre.setNeedsDisplay(zone.insetBy(dx: -4, dy: -4)) }
    }
    private func animerLaser() {
        guard minuterieLaser == nil else { return }
        let t = Timer(timeInterval: 1.0 / 30, repeats: true) { [weak self] _ in
            guard let s = self else { return }
            s.lasers.forEach { s.setNeedsDisplay($0.t.cadre.insetBy(dx: -4, dy: -4)) }
            s.lasers.removeAll { $0.fin < Date() }
            if s.lasers.isEmpty { s.minuterieLaser?.invalidate(); s.minuterieLaser = nil }
        }
        RunLoop.main.add(t, forMode: .common); minuterieLaser = t
    }

    // ------------------------------------------------ sélection
    private let poignee: CGFloat = 11
    private func coins(_ r: CGRect) -> [CGPoint] { [CGPoint(x: r.minX, y: r.minY), CGPoint(x: r.maxX, y: r.minY), CGPoint(x: r.maxX, y: r.maxY), CGPoint(x: r.minX, y: r.maxY)] }
    private var cadreSel: CGRect { (k?.cadreSelection ?? .null).insetBy(dx: -7, dy: -7) }
    private func puce(_ r: CGRect) -> CGRect {
        let l: CGFloat = 118, h: CGFloat = 32; var y = r.minY - h - 14; if y < 40 { y = r.maxY + 14 }
        return CGRect(x: max(4, r.midX - l / 2), y: y, width: l, height: h)
    }
    private func commencerSelection(_ q: CGPoint) {
        guard let k = k else { return }
        if !k.selection.isEmpty {
            let r = cadreSel
            if let e = k.elementModifiable, puce(r).contains(q) { geste = .rien; if e.genre == "math" { k.modifierFormule(e) } else { modifierTexte(e) }; return }
            if let i = coins(r).firstIndex(where: { distance($0, q) < 16 }) { let a = coins(r)[(i + 2) % 4]; geste = .agrandir(a, distance(a, q)); return }
            if r.contains(q) { geste = .deplacer; return }
        }
        if let id = k.toucher(q) { k.choisir(selection: [id]); avant = k.contenu; geste = .deplacer; return }
        k.choisir(selection: []); lasso = [q]; geste = .lasso
    }
    private func longueur(_ l: [CGPoint]) -> CGFloat { zip(l, l.dropFirst()).reduce(0) { $0 + distance($1.0, $1.1) } }
    private func dansLeLasso() -> Set<UUID> {
        guard let k = k, lasso.count > 3 else { return [] }
        let c = CGMutablePath(); c.addLines(between: lasso); c.closeSubpath()
        var s = Set<UUID>()
        for t in k.contenu.traits { let pts = t.parties.flatMap { $0 }; if pts.filter({ c.contains($0.point) }).count * 10 >= pts.count * 6 { s.insert(t.id) } }
        for e in k.contenu.elements where c.contains(CGPoint(x: e.cadre.midX, y: e.cadre.midY)) { s.insert(e.id) }
        return s
    }

    // ------------------------------------------------ texte
    private func ouvrirTexte(_ q: CGPoint, _ s: String, _ t: Teinte, _ corps: CGFloat) {
        guard let k = k else { return }
        let c = ChampTexte(frame: CGRect(x: q.x, y: s.isEmpty ? q.y - corps * 0.6 : q.y, width: 120, height: corps * 1.3))
        c.isRichText = false; c.drawsBackground = false; c.textContainerInset = NSSize(width: Rendu.marge, height: Rendu.marge); c.textContainer?.lineFragmentPadding = 0
        c.isHorizontallyResizable = true; c.isVerticallyResizable = true; c.textContainer?.widthTracksTextView = false
        c.textContainer?.containerSize = NSSize(width: 1e5, height: 1e5); c.maxSize = NSSize(width: 1e5, height: 1e5); c.minSize = NSSize(width: 80, height: corps * 1.2)
        c.isAutomaticQuoteSubstitutionEnabled = false; c.isAutomaticDashSubstitutionEnabled = false; c.isAutomaticTextReplacementEnabled = false; c.isAutomaticSpellingCorrectionEnabled = false; c.isContinuousSpellCheckingEnabled = false
        c.allowsUndo = true; c.delegate = self
        c.valider = { [weak self] in self?.validerTexte() }; c.annuler = { [weak self] in self?.annulerTexte() }
        c.teinte = t; c.corps = corps; c.string = s; c.habiller()
        addSubview(c); champ = c; k.debutTexte(true)
        fenetreClavier(); window?.makeFirstResponder(c); c.setSelectedRange(NSRange(location: (s as NSString).length, length: 0))
    }
    private func fenetreClavier() { if let f = window as? FenetreCalque { f.clavier = true; f.makeKey() } }
    private func modifierTexte(_ e: Element) {
        let f = e.champs; guard f.count > 2 else { return }
        let s = f[2...].joined(separator: "\u{1F}"), echelle = e.cadre.height / max(1, e.rendu.taille.height)
        original = e; k?.choisir(selection: []); k?.encre.setNeedsDisplay(e.cadre.insetBy(dx: -4, dy: -4))
        ouvrirTexte(e.cadre.origin, s, lireTeinte(f[0]), CGFloat(Double(f[1]) ?? 32) * echelle)
    }
    func restyler() { guard let c = champ, let k = k else { return }; c.teinte = k.teinte; c.corps = k.corps; c.habiller() }
    func ajouter(_ s: String) { champ?.insertText(s, replacementRange: champ!.selectedRange()) }
    func annulerTexte() { let o = original; fermerTexte(); if let o = o { k?.encre.setNeedsDisplay(o.cadre.insetBy(dx: -4, dy: -4)) } }
    private func fermerTexte() { champ?.removeFromSuperview(); champ = nil; original = nil; k?.debutTexte(false); if let f = window as? FenetreCalque { f.makeFirstResponder(self) } }
    func validerTexte() {
        guard let c = champ, let k = k else { return }
        let s = c.string.trimmingCharacters(in: .whitespacesAndNewlines), o = original, lieu = c.frame.origin
        fermerTexte()
        var n: Element?
        if !s.isEmpty { n = Element("text", [hexa(c.teinte), String(Double((c.corps * 10).rounded() / 10)), s].joined(separator: "\u{1F}"), CGRect(origin: lieu, size: .zero)) }
        if o == nil && n == nil { return }
        k.memoriser()
        if let o = o, let i = k.contenu.elements.firstIndex(where: { $0.id == o.id }) { if let n = n { k.contenu.elements[i] = n } else { k.contenu.elements.remove(at: i) } }
        else if let n = n { k.contenu.elements.append(n) }
        k.toutRedessiner()
    }
    override func keyDown(with e: NSEvent) {
        guard let k = k else { return }
        switch e.keyCode {
        case 51, 117: k.supprimerSelection()                                       // effacement
        case 53: k.choisir(selection: [])
        case 123...126 where !k.selection.isEmpty:
            let d: CGFloat = e.modifierFlags.contains(.shift) ? 10 : 1; k.memoriser()
            k.deplacerSelection(e.keyCode == 123 ? -d : e.keyCode == 124 ? d : 0, e.keyCode == 126 ? -d : e.keyCode == 125 ? d : 0); k.toutRedessiner()
        default: if e.modifierFlags.contains(.command), let c = e.charactersIgnoringModifiers?.lowercased(), c == "z" { if e.modifierFlags.contains(.shift) { k.retablir() } else { k.annuler() } }
        }
    }

    // ------------------------------------------------ dessin du geste en cours
    override func draw(_ zone: NSRect) {
        guard let k = k, let c = NSGraphicsContext.current?.cgContext else { return }
        c.clear(zone.intersection(bounds))
        for l in lasers { l.t.dessiner(c, fondu: max(0, min(1, l.fin.timeIntervalSinceNow / 0.6))) }
        trait?.dessiner(c)
        if lasso.count > 1 {
            let b = CGMutablePath(); b.addLines(between: lasso)
            c.addPath(b); c.setFillColor(NSColor(teinte: 0x181E88E5).cgColor); c.fillPath()
            c.addPath(b); c.setStrokeColor(NSColor(teinte: 0xFF1E88E5).cgColor); c.setLineWidth(1.6); c.setLineDash(phase: 0, lengths: [6, 4]); c.strokePath(); c.setLineDash(phase: 0, lengths: [])
        }
        if !k.selection.isEmpty && !k.masque {
            let r = cadreSel
            c.setStrokeColor(NSColor(teinte: 0xFF1E88E5).cgColor); c.setLineWidth(1.4); c.setLineDash(phase: 0, lengths: [5, 4]); c.stroke(r); c.setLineDash(phase: 0, lengths: [])
            for q in coins(r) { let b = CGRect(x: q.x - poignee / 2, y: q.y - poignee / 2, width: poignee, height: poignee); c.setFillColor(.white); c.fillEllipse(in: b); c.strokeEllipse(in: b) }
            if k.elementModifiable != nil {
                let b = puce(r); c.addPath(CGPath(roundedRect: b, cornerWidth: 16, cornerHeight: 16, transform: nil)); c.setFillColor(NSColor(teinte: 0xFF1E88E5).cgColor); c.fillPath()
                let s = NSAttributedString(string: "Modifier", attributes: [.font: NSFont.systemFont(ofSize: 14, weight: .semibold), .foregroundColor: NSColor.white]), t = s.size()
                Icone.image("edit", 16, .white)?.draw(in: CGRect(x: b.midX - (t.width + 23) / 2, y: b.midY - 8, width: 16, height: 16), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
                s.draw(at: CGPoint(x: b.midX - (t.width + 23) / 2 + 23, y: b.midY - t.height / 2))
            }
        }
        if let s = survol {
            let r = CGRect(x: s.x - rayonGomme, y: s.y - rayonGomme, width: 2 * rayonGomme, height: 2 * rayonGomme)
            c.setFillColor(CGColor(gray: 1, alpha: 0.35)); c.fillEllipse(in: r); c.setStrokeColor(CGColor(gray: 0.35, alpha: 0.9)); c.setLineWidth(1.2); c.strokeEllipse(in: r)
        }
    }
}

final class ChampTexte: NSTextView {
    var teinte: Teinte = 0xFF000000, corps: CGFloat = 32
    var valider: () -> Void = {}, annuler: () -> Void = {}
    func habiller() {
        let s = Rendu.style(teinte, corps); typingAttributes = s; insertionPointColor = NSColor(teinte: teinte)
        textStorage?.setAttributes(s, range: NSRange(location: 0, length: (string as NSString).length)); sizeToFit(); needsDisplay = true
    }
    override func draw(_ r: NSRect) {
        super.draw(r)
        NSColor(teinte: teinte).withAlphaComponent(0.6).setStroke(); let b = NSBezierPath(rect: bounds.insetBy(dx: 0.5, dy: 0.5)); b.lineWidth = 1; b.stroke()
    }
    override func keyDown(with e: NSEvent) {
        if e.keyCode == 36 || e.keyCode == 76, !hasMarkedText() { if e.modifierFlags.contains(.shift) { insertNewline(nil) } else { valider() }; return }
        if e.keyCode == 53 { annuler(); return }
        super.keyDown(with: e)
    }
}

struct NavigationTableau: View {
    @ObservedObject var k: Calque
    var body: some View {
        let sombre = k.fondCourant >= 5, encre = sombre ? Color.white : Color(hex: "#37474F")
        HStack(spacing: 0) {
            fleche("left", "Page précédente", k.page > 0, encre) { k.allerPage(k.page - 1) }
            Text("\(k.page + 1) / \(Calque.pages)").font(.system(size: 15, weight: .semibold)).foregroundColor(encre).frame(minWidth: 78, minHeight: 40).contentShape(Rectangle()).onTapGesture { k.montrerPages() }.help("Voir toutes les pages")
            fleche("right", "Page suivante", k.page < Calque.pages - 1, encre) { k.allerPage(k.page + 1) }
        }.padding(4).background(Capsule().fill(sombre ? Color.white.opacity(0.18) : Color.white.opacity(0.96)).shadow(color: .black.opacity(0.16), radius: 7, y: 1))
            .overlay(Capsule().strokeBorder(sombre ? Color.white.opacity(0.25) : Color(hex: "#DCE3E7"))).padding(10).fixedSize()
    }
    private func fleche(_ i: String, _ t: String, _ actif: Bool, _ c: Color, _ a: @escaping () -> Void) -> some View {
        Button(action: a) { Icone(nom: i, taille: 20).foregroundColor(c).frame(width: 46, height: 40).contentShape(Rectangle()) }.buttonStyle(.plain).opacity(actif ? 1 : 0.3).disabled(!actif).help(t)
    }
}
