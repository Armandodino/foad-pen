// =====================================================================
//  Foad Pen pour Mac
//  Le stylo, le tableau et la bulle de la classe virtuelle dans une seule
//  application, rangée dans la barre des menus.
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import Carbon.HIToolbox
import ServiceManagement
import SwiftUI

// ---------------------------------------------------------------- raccourcis Ctrl + Maj + lettre, actifs partout
enum Raccourcis {
    static let liste: [(lettre: String, nom: String)] = [("d", "Dessin ou souris"), ("h", "Surligneur"), ("l", "Laser"), ("e", "Gomme"), ("x", "Texte"), ("u", "Halo"), ("j", "Projecteur"), ("z", "Annuler"), ("y", "Rétablir"), ("k", "Effacer"), ("b", "Tableau"), ("i", "Masquer"), ("p", "Capture"), ("q", "Fermer la barre")]
    static var refuses = Set<String>()
    private static var actions: [UInt32: () -> Void] = [:], prises: [EventHotKeyRef] = []

    static func poser(_ f: @escaping (String) -> Void) {
        prises.forEach { UnregisterEventHotKey($0) }; prises = []; actions = [:]; refuses = []
        var type = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        if !installe {
            InstallEventHandler(GetApplicationEventTarget(), { _, e, _ in
                var id = EventHotKeyID()
                GetEventParameter(e, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil, MemoryLayout<EventHotKeyID>.size, nil, &id)
                Raccourcis.actions[id.id]?(); return noErr
            }, 1, &type, nil, nil)
            installe = true
        }
        let touches = codes(); var n: UInt32 = 1
        var tous: [(String, UInt32?)] = liste.map { ($0.lettre, touches[$0.lettre]) }
        tous.append(("suivante", UInt32(kVK_PageDown))); tous.append(("precedente", UInt32(kVK_PageUp)))
        for (nom, code) in tous {
            var r: EventHotKeyRef?
            if let c = code, RegisterEventHotKey(c, UInt32(controlKey | shiftKey), EventHotKeyID(signature: 0x464F4144, id: n), GetApplicationEventTarget(), 0, &r) == noErr, let r = r { prises.append(r); actions[n] = { f(nom) } } else { refuses.insert(nom) }
            n += 1
        }
    }
    private static var installe = false
    /// Position des lettres sur le clavier en cours (AZERTY, QWERTY…).
    private static func codes() -> [String: UInt32] {
        var m: [String: UInt32] = [:]
        guard let s = TISCopyCurrentKeyboardLayoutInputSource()?.takeRetainedValue(), let p = TISGetInputSourceProperty(s, kTISPropertyUnicodeKeyLayoutData) else { return m }
        let d = Unmanaged<CFData>.fromOpaque(p).takeUnretainedValue() as Data
        d.withUnsafeBytes { b in
            guard let l = b.bindMemory(to: UCKeyboardLayout.self).baseAddress else { return }
            for c in 0..<UInt16(50) {
                var mort: UInt32 = 0, n = 0, t = [UniChar](repeating: 0, count: 4)
                if UCKeyTranslate(l, c, UInt16(kUCKeyActionDown), 0, UInt32(LMGetKbdType()), OptionBits(kUCKeyTranslateNoDeadKeysMask), &mort, 4, &n, &t) == noErr, n == 1 { let k = String(utf16CodeUnits: t, count: 1).lowercased(); if m[k] == nil { m[k] = UInt32(c) } }
            }
        }
        return m
    }
}

// ---------------------------------------------------------------- application
final class Appli: NSObject, NSApplicationDelegate, NSMenuDelegate {
    let classe = Classe(), maj = MiseAJour()
    var bulle: Fenetre!, calque: Calque!, barre: Barre!, menu: NSStatusItem!
    private var minuteries: [Timer] = []

    func applicationDidFinishLaunching(_ n: Notification) {
        NSRunningApplication.runningApplications(withBundleIdentifier: "ci.edu.ujlg.foad.classe").forEach { $0.terminate() }      // l'ancienne version, bulle seule
        menuPrincipal()
        bulle = Fenetre(classe)
        calque = Calque(); barre = Barre(calque)
        barre.quitter = { [weak self] in self?.fermerStylo() }; barre.majProposer = { [weak self] in self?.maj.montrer() }
        maj.barre = barre; maj.enClasse = { [weak self] in self?.classe.reliee ?? false }
        chaque(0.1) { s in s.bulle.ajuster(s.classe.visible) }
        chaque(60) { s in if s.calque.change { _ = s.calque.enregistrer(Dossiers.seance) } }

        menu = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        menu.button?.image = Icone.image("pen", 17); menu.button?.toolTip = "Foad Pen"
        let m = NSMenu(); m.delegate = self; menu.menu = m
        let session = NSAppleEventManager.shared().currentAppleEvent?.paramDescriptor(forKeyword: AEKeyword(keyAEPropData))?.enumCodeValue == OSType(keyAELaunchedAsLogInItem)
        calque.ouvrir(Dossiers.seance, tableauSeul: session)       // à l'ouverture de session, les traits de la veille ne reviennent pas à l'écran
        calque.montrer(); barre.montrer()
        if session { barre.retracter() }
        Raccourcis.poser { [weak self] r in self?.raccourci(r) }
        DistributedNotificationCenter.default().addObserver(forName: NSNotification.Name("com.apple.Carbon.TISNotifySelectedKeyboardInputSourceChanged"), object: nil, queue: .main) { [weak self] _ in Raccourcis.poser { self?.raccourci($0) } }
        maj.demarrer()
        if env["FOAD_CLASSE_VISIBLE"] == nil && !UserDefaults.standard.bool(forKey: "accueil_vu") { accueillir() }
        if CommandLine.arguments.contains("--exemple") { classe.montrerExemple() }
        if env["FOAD_PEN_ESSAI"] != nil { DistributedNotificationCenter.default().addObserver(forName: NSNotification.Name("foadpen.essai"), object: nil, queue: .main) { [weak self] n in self?.essai(n.object as? String ?? "") }; print("BARRE \(barre.fenetre.frame) ECRAN \(calque.fenetre.frame)"); fflush(stdout) }
    }
    private func chaque(_ d: TimeInterval, _ f: @escaping (Appli) -> Void) { let t = Timer(timeInterval: d, repeats: true) { [weak self] _ in if let s = self { f(s) } }; RunLoop.main.add(t, forMode: .common); minuteries.append(t) }
    private func accueillir() {
        UserDefaults.standard.set(true, forKey: "accueil_vu")
        try? SMAppService.mainApp.register()                                      // avec l'ouverture de session, modifiable dans le menu
        let a = NSAlert(); a.messageText = "Foad Pen est prêt"
        a.informativeText = "La barre d'outils est sur le bord droit de l'écran : touchez « Stylo » et écrivez par-dessus vos applications.\n\nQuand vous réduisez BigBlueButton dans Google Chrome ou Microsoft Edge, une petite bulle en haut de l'écran vous dit qui lève la main, qui parle et qui vous écrit. Si le navigateur demande l'accès aux applications de cet appareil, choisissez « Autoriser ».\n\nLe petit crayon, dans la barre des menus, permet de rouvrir ou de quitter Foad Pen."
        a.addButton(withTitle: "Commencer"); a.addButton(withTitle: "Voir un exemple de la bulle")
        if barre.devant({ a.runModal() }) == .alertSecondButtonReturn { classe.montrerExemple() }
    }
    func fermerStylo() {
        calque.modeSouris(true); _ = calque.enregistrer(Dossiers.seance)
        if calque.halo { calque.basculerHalo() }; if calque.projecteur { calque.basculerProjecteur() }
        barre.cacher(); calque.fenetre.orderOut(nil)
    }
    @objc func ouvrirStylo() { calque.montrer(); barre.montrer(); barre.deployer() }
    func applicationShouldHandleReopen(_ a: NSApplication, hasVisibleWindows v: Bool) -> Bool { if !barre.visible || barre.etat.onglet { ouvrirStylo() }; return false }
    func application(_ a: NSApplication, open u: [URL]) { guard let f = u.first(where: { $0.pathExtension.lowercased() == "foadpen" }), barre != nil else { return }; ouvrirStylo(); barre.ouvrir(f) }
    func applicationWillTerminate(_ n: Notification) { calque?.validerTexte(); _ = calque?.enregistrer(Dossiers.seance) }

    private func raccourci(_ r: String) {
        if !barre.visible { ouvrirStylo(); if r == "q" { return } }
        switch r {
        case "d": if calque.souris { calque.choisir([.stylo, .surligneur].contains(calque.outil) ? calque.outil : .stylo) } else { calque.modeSouris(true) }
        case "h": calque.choisir(.surligneur); case "l": calque.choisir(.laser); case "e": calque.choisir(.gomme); case "x": calque.choisir(.texte)
        case "u": calque.basculerHalo(); case "j": calque.basculerProjecteur(); case "z": calque.annuler(); case "y": calque.retablir(); case "k": calque.effacer()
        case "b": calque.basculerTableau(); case "i": calque.basculerMasque(); case "p": calque.capturer(); case "q": fermerStylo()
        case "suivante": if calque.tableau { calque.allerPage(calque.page + 1) }
        case "precedente": if calque.tableau { calque.allerPage(calque.page - 1) }
        default: break
        }
    }

    // ------------------------------------------------ menus
    private func menuPrincipal() {                                               // copier, coller et annuler dans les champs de texte
        let m = NSMenu(), a = NSMenuItem(), e = NSMenuItem(), s = NSMenu(title: "Foad Pen"), t = NSMenu(title: "Édition")
        s.addItem(withTitle: "Quitter Foad Pen", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        for (n, f, k) in [("Annuler", "undo:", "z"), ("Rétablir", "redo:", "Z"), ("Couper", "cut:", "x"), ("Copier", "copy:", "c"), ("Coller", "paste:", "v"), ("Tout sélectionner", "selectAll:", "a")] { t.addItem(withTitle: n, action: Selector((f)), keyEquivalent: k) }
        a.submenu = s; e.submenu = t; m.addItem(a); m.addItem(e); NSApp.mainMenu = m
    }
    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        func ligne(_ t: String, _ a: Selector?) -> NSMenuItem { let i = m.addItem(withTitle: t, action: a, keyEquivalent: ""); i.target = a == nil ? nil : self; return i }
        _ = barre.visible ? ligne("Fermer le stylo", #selector(cacher)) : ligne("Ouvrir le stylo", #selector(ouvrirStylo))
        m.addItem(.separator())
        _ = ligne(classe.reliee ? "Classe virtuelle reliée" : "Aucune classe virtuelle ouverte", nil)
        _ = ligne("Voir un exemple de la bulle", #selector(exemple))
        m.addItem(.separator())
        if let v = barre.etat.majVersion { _ = ligne("Mettre à jour (\(v))", #selector(majour)) }
        _ = ligne("Aide", #selector(aider))
        ligne("Ouvrir avec la session", #selector(session)).state = SMAppService.mainApp.status == .enabled ? .on : .off
        m.addItem(.separator())
        _ = ligne("Foad Pen \(versionApp), Armando ANZAN", nil)
        m.addItem(withTitle: "Quitter", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "")
    }
    @objc func cacher() { fermerStylo() }
    @objc func exemple() { classe.montrerExemple() }
    @objc func majour() { maj.montrer() }
    @objc func aider() { barre.aide() }
    @objc func session() { if SMAppService.mainApp.status == .enabled { try? SMAppService.mainApp.unregister() } else { try? SMAppService.mainApp.register() } }

    // ------------------------------------------------ commandes des essais automatiques (variable FOAD_PEN_ESSAI)
    private func essai(_ s: String) {
        let c = s.components(separatedBy: "::"), v = c.count > 1 ? c[1] : ""
        switch c[0] {
        case "outil": if let o = Outil(rawValue: v) { calque.choisir(o) }
        case "souris": calque.modeSouris(true)
        case "curseur":                                                            // couleur du curseur telle que le système la connaît
            let i = NSCursor.currentSystem?.image, r = i?.tiffRepresentation.flatMap { NSBitmapImageRep(data: $0) }
            let c = r.flatMap { $0.colorAt(x: $0.pixelsWide / 2, y: $0.pixelsHigh / 2)?.usingColorSpace(.sRGB) }
            print("CURSEUR \(i?.size ?? .zero) rouge=\(c?.redComponent ?? -1) vert=\(c?.greenComponent ?? -1) bleu=\(c?.blueComponent ?? -1)")
        case "teinte": calque.choisir(teinte: lireTeinte(v))
        case "taille": calque.choisir(taille: CGFloat(Double(v) ?? 5))
        case "volet": if let w = Volet(rawValue: v) { barre.deployer(); barre.basculer(w); barre.etat.hauteur = barre.fenetre.frame.midY } else { barre.fermer() }
        case "symboles": barre.etat.formules = false
        case "page": calque.allerPage((Int(v) ?? 1) - 1)
        case "fond": calque.fond(Int(v) ?? 0)
        case "raccourci": raccourci(v)
        case "math": calque.inserer("math", hexa(calque.teinte) + "\u{1F}" + v)
        case "schema": calque.inserer("svg", Schemas.integres[Int(v) ?? 0].svg, largeur: 640)
        case "editeur": barre.editeur(v, nil)
        case "aide": barre.aide()
        case "enregistrer": print("ENREGISTRE", calque.enregistrer(URL(fileURLWithPath: v)))
        case "ouvrir": barre.ouvrir(URL(fileURLWithPath: v))
        case "nouveau": calque.nouveau()
        case "exporter": print("EXPORT", calque.exporter()?.path ?? "rien")
        case "deployer": barre.deployer(); case "retracter": barre.retracter()
        case "installer": maj.installer()
        case "etat": print("ETAT \(v) outil=\(calque.outil.rawValue) souris=\(calque.souris) traits=\(calque.contenu.traits.count) elements=\(calque.contenu.elements.count) selection=\(calque.selection.count) tableau=\(calque.tableau) page=\(calque.page + 1) saisie=\(calque.saisie) refuses=\(Raccourcis.refuses.sorted()) barre=\(barre.fenetre.frame) onglet=\(barre.etat.onglet) version=\(versionApp)")
        default: break
        }
        fflush(stdout)
    }
}

let app = NSApplication.shared
let appli = Appli()
app.delegate = appli
app.setActivationPolicy(.accessory)
app.run()
