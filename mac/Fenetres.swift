// =====================================================================
//  Foad Pen pour Mac : éditeur de formule, aide, mise à jour
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import CryptoKit
import SwiftUI
import WebKit

final class FenetreEchap: NSWindow { override func cancelOperation(_ s: Any?) { close() } }
func fenetreClaire(_ titre: String, _ t: NSSize, _ v: AnyView) -> NSWindow {
    let f = FenetreEchap(contentRect: NSRect(origin: .zero, size: t), styleMask: [.titled, .closable], backing: .buffered, defer: false)
    f.title = titre; f.isReleasedWhenClosed = false; f.level = Niveau.volet; f.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]; f.appearance = NSAppearance(named: .aqua)
    f.contentView = NSHostingView(rootView: v.frame(width: t.width, height: t.height).background(Color.white)); f.center()
    return f
}

// ---------------------------------------------------------------- éditeur de formule (visuel ou LaTeX)
final class FenetreEditeur: NSObject, WKScriptMessageHandler {        // gardée en mémoire : la page n'est chargée qu'une fois
    private var fenetre: NSWindow!, vue: WKWebView!, pret = false
    private var latex = "", modifier = false, poser: (String) -> Void = { _ in }
    private let attente = NSTextField(labelWithString: "Ouverture de l'éditeur…")
    override init() {
        super.init()
        let c = WKWebViewConfiguration(); c.userContentController.add(self, name: "foad"); c.websiteDataStore = .nonPersistent()
        vue = WKWebView(frame: NSRect(x: 0, y: 0, width: 760, height: 580), configuration: c)
        fenetre = NSWindow(contentRect: vue.frame, styleMask: [.titled, .closable, .resizable], backing: .buffered, defer: false)
        fenetre.isReleasedWhenClosed = false; fenetre.level = Niveau.volet; fenetre.appearance = NSAppearance(named: .aqua)
        fenetre.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]; fenetre.minSize = NSSize(width: 560, height: 460); fenetre.contentView = vue; fenetre.center()
        attente.font = .systemFont(ofSize: 14); attente.textColor = .secondaryLabelColor; attente.sizeToFit()
        attente.setFrameOrigin(NSPoint(x: (760 - attente.frame.width) / 2, y: 290)); attente.autoresizingMask = [.minXMargin, .maxXMargin, .minYMargin, .maxYMargin]; vue.addSubview(attente)
        if let r = Bundle.main.resourceURL { vue.loadFileURL(r.appendingPathComponent("editeur/index.html"), allowingReadAccessTo: r) }
    }
    func ouvrir(_ l: String, _ m: Bool, _ p: @escaping (String) -> Void) {
        latex = l; modifier = m; poser = p
        fenetre.title = m ? "Modifier la formule" : "Éditeur de formule"
        NSApp.activate(ignoringOtherApps: true); fenetre.makeKeyAndOrderFront(nil); fenetre.makeFirstResponder(vue)
        if pret { remplir() }
    }
    private func remplir() {
        guard let j = try? JSONSerialization.data(withJSONObject: [latex, modifier] as [Any]), let s = String(data: j, encoding: .utf8) else { return }
        vue.evaluateJavaScript("ouvrir(...\(s))"); fenetre.makeFirstResponder(vue)
    }
    func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) {
        guard let d = m.body as? [String: Any] else { return }
        if d["pret"] != nil { pret = true; attente.removeFromSuperview(); if fenetre.isVisible { remplir() } }
        if let s = d["poser"] as? String { fenetre.orderOut(nil); poser(s) }
        if d["fermer"] != nil { fenetre.orderOut(nil) }
    }
}

// ---------------------------------------------------------------- aide
struct VueAide: View {
    @State private var page = 0
    private let titres = ["Commencer", "Outils", "Classe virtuelle", "Raccourcis", "À propos"]
    var body: some View {
        HStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 4) {
                if let l = VueBarre.logo { Image(nsImage: l).resizable().interpolation(.high).frame(width: 52, height: 52).padding(.bottom, 10) }
                ForEach(titres.indices, id: \.self) { i in
                    Button { page = i } label: { Text(titres[i]).font(.system(size: 13, weight: page == i ? .semibold : .regular)).foregroundColor(Color(hex: "#1D2A30")).frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 10).padding(.vertical, 7).background(RoundedRectangle(cornerRadius: 7).fill(page == i ? Color(hex: "#DFF3E8") : .clear)).contentShape(Rectangle()) }.buttonStyle(.plain)
                }
                Spacer()
            }.padding(16).frame(width: 180).background(Color(hex: "#F5F8F6"))
            ScrollView { VStack(alignment: .leading, spacing: 12) { Text(titres[page]).font(.system(size: 20, weight: .semibold)); contenu }.foregroundColor(Color(hex: "#1D2A30")).frame(maxWidth: .infinity, alignment: .leading).padding(24) }
        }.environment(\.colorScheme, .light)
    }
    private func p(_ s: String) -> some View { Text(s).font(.system(size: 13.5)).lineSpacing(3).fixedSize(horizontal: false, vertical: true) }
    private func ligne(_ a: String, _ b: String) -> some View { HStack(alignment: .top, spacing: 12) { Text(a).font(.system(size: 13, weight: .semibold)).frame(width: 118, alignment: .leading); Text(b).font(.system(size: 13)).fixedSize(horizontal: false, vertical: true) } }
    @ViewBuilder private var contenu: some View {
        switch page {
        case 0:
            p("Foad Pen écrit par-dessus n'importe quelle application : PowerPoint, PDF, navigateur, Meet ou Zoom.")
            p("Touchez « Stylo » puis écrivez à l'écran. Touchez « Souris » pour reprendre la main sur vos applications : l'encre reste affichée.")
            p("La barre se range sur le bord de l'écran après 12 secondes sans utilisation. Touchez l'onglet pour la rouvrir, ou le cadenas pour la garder ouverte.")
            p("« Tableau » ouvre 16 pages blanches, quadrillées, millimétrées ou sombres. Vos annotations sont gardées à la fermeture.")
            p("La croix ferme la barre. Foad Pen reste dans la barre des menus, en haut de l'écran, pour la bulle de la classe virtuelle : c'est aussi là que vous rouvrez le stylo.")
        case 1:
            ForEach([("Stylo", "Écrire et dessiner. L'épaisseur suit la pression avec une tablette graphique."), ("Surligneur", "Trait large et transparent."), ("Laser", "Encre rouge qui disparaît toute seule."), ("Gomme", "Efface la zone touchée. Touchez un texte, une formule ou un schéma pour l'enlever."), ("Sélection", "Touchez ou entourez, puis déplacez. Les coins agrandissent."), ("Formes", "Ligne, flèches, pointillés, rectangle, ellipse, triangle, repère gradué."), ("Texte", "Touchez puis tapez. Entrée valide, Maj+Entrée va à la ligne. Touchez un texte posé pour le modifier."), ("Maths", "Symboles, 55 formules prêtes et éditeur de formule."), ("Schémas", "13 schémas d'hydrologie et de géosciences, et les vôtres."), ("Halo, Projecteur", "Guident le regard autour du curseur."), ("Capture", "Enregistre l'écran annoté dans Bureau, Foad Pen, Captures, et le copie."), ("Cours", "Enregistrer, rouvrir ou exporter les pages en images. Les fichiers .foadpen s'ouvrent aussi sous Windows.")], id: \.0) { ligne($0.0, $0.1) }
        case 2:
            p("Quand vous réduisez BigBlueButton, une petite bulle en haut de l'écran vous dit qui lève la main, qui parle et qui vous écrit. Touchez-la pour revoir toutes les interventions.")
            p("Faites vos classes avec Google Chrome ou Microsoft Edge. Safari ne permet pas cette liaison. Si le navigateur demande l'accès aux applications de cet appareil, choisissez « Autoriser ».")
            bouton("Voir un exemple") { appli.classe.montrerExemple() }
        case 3:
            p("Ctrl + Maj + une lettre, depuis n'importe quelle application :")
            ForEach(Raccourcis.liste, id: \.lettre) { r in ligne("Ctrl + Maj + \(r.lettre.uppercased())", r.nom + (Raccourcis.refuses.contains(r.lettre) ? "  (déjà pris par une autre application)" : "")) }
            ligne("Page ⇞ / ⇟", "Avec Ctrl + Maj : page précédente ou suivante du tableau")
        default:
            p("Foad Pen \(versionApp) pour Mac")
            p("Conçu par Armando ANZAN pour la FOAD de l'Université Jean Lorougnon Guédé.")
            p("Logiciel libre, licence MIT. Formules dessinées avec MathJax (licence Apache 2.0) et saisies avec MathLive (licence MIT).")
            HStack { bouton("Chercher une mise à jour") { appli.maj.chercher(demande: true) }; bouton("Code source") { NSWorkspace.shared.open(URL(string: "https://github.com/Armandodino/foad-pen")!) } }
        }
    }
    private func bouton(_ t: String, _ a: @escaping () -> Void) -> some View { Button(action: a) { Text(t).font(.system(size: 13, weight: .semibold)).foregroundColor(.white).padding(.horizontal, 14).padding(.vertical, 8).background(RoundedRectangle(cornerRadius: 8).fill(Color.vert)) }.buttonStyle(.plain) }
}

// ---------------------------------------------------------------- mise à jour : annonce en bas de l'écran, un seul clic
final class MiseAJour: ObservableObject {
    static let adresse = env["FOAD_PEN_MAJ"] ?? "https://github.com/Armandodino/foad-pen/releases/download/mac/version_mac.txt"
    struct Info { var version = "", fichier = "", empreinte = "", notes = "" }
    @Published var info: Info?
    @Published var etat = ""
    @Published var avance = 0.0
    @Published var occupe = false
    weak var barre: Barre?
    var enClasse: () -> Bool = { false }
    private var fenetre: PanneauFlottant?, plusTard = Date.distantPast, suivi: NSKeyValueObservation?

    func demarrer() {
        guard env["FOAD_CLASSE_VISIBLE"] == nil || env["FOAD_PEN_MAJ"] != nil else { return }
        DispatchQueue.main.asyncAfter(deadline: .now() + (env["FOAD_PEN_MAJ"] == nil ? 10 : 2)) { self.chercher() }
        let t = Timer(timeInterval: 900, repeats: true) { [weak self] _ in self?.chercher() }
        RunLoop.main.add(t, forMode: .common)
    }
    static func plusRecente(_ a: String, _ b: String) -> Bool { a.compare(b, options: .numeric) == .orderedDescending }
    func chercher(demande: Bool = false) {
        guard !occupe, let u = URL(string: MiseAJour.adresse) else { return }
        var r = URLRequest(url: u); r.cachePolicy = .reloadIgnoringLocalCacheData; r.timeoutInterval = 20
        URLSession.shared.dataTask(with: r) { d, h, _ in
            var i = Info()
            if (h as? HTTPURLResponse)?.statusCode ?? 200 == 200, let d = d, let s = String(data: d, encoding: .utf8) {
                for l in s.split(whereSeparator: \.isNewline) { let c = l.split(separator: "=", maxSplits: 1).map(String.init); if c.count == 2 { switch c[0] { case "version": i.version = c[1]; case "url": i.fichier = c[1]; case "sha256": i.empreinte = c[1].lowercased(); case "notes": i.notes = c[1]; default: break } } }
            }
            DispatchQueue.main.async {
                guard !i.version.isEmpty, i.empreinte.count == 64 else { if demande { self.barre?.k.dire("Vérification impossible : pas de connexion ?") }; return }
                if !MiseAJour.plusRecente(i.version, versionApp) { if demande { self.barre?.k.dire("Foad Pen est à jour (\(versionApp))") }; return }
                self.info = i; self.barre?.etat.majVersion = i.version
                if demande || (Date() > self.plusTard && !self.enClasse()) { self.montrer() }
            }
        }.resume()
    }
    func montrer() {
        guard info != nil else { return }
        let f = fenetre ?? PanneauFlottant(Niveau.volet); fenetre = f
        let h = HoteTactile(rootView: VueMaj(m: self)); f.contentView = h
        let t = h.fittingSize, z = (NSScreen.main ?? NSScreen.screens[0]).visibleFrame
        f.setFrame(NSRect(x: z.maxX - t.width - 8, y: z.minY + 8, width: t.width, height: t.height), display: true); f.orderFrontRegardless()
    }
    func remettre() { plusTard = Date().addingTimeInterval(3 * 3600); fenetre?.orderOut(nil) }
    func installer() {
        guard !occupe, let i = info, let u = URL(string: i.fichier) else { return }
        let ici = Bundle.main.bundleURL
        guard !ici.path.contains("/AppTranslocation/"), FileManager.default.isWritableFile(atPath: ici.deletingLastPathComponent().path) else {
            etat = "Glissez d'abord Foad Pen dans le dossier Applications, puis relancez-le."; return }
        occupe = true; etat = "Téléchargement…"; avance = 0
        let t = URLSession.shared.downloadTask(with: u) { f, h, e in
            let r = Result { () throws -> URL in
                guard let f = f, (h as? HTTPURLResponse)?.statusCode ?? 200 == 200 else { throw e ?? URLError(.badServerResponse) }
                let d = try Data(contentsOf: f)
                guard SHA256.hash(data: d).map({ String(format: "%02x", $0) }).joined() == i.empreinte else { throw URLError(.cannotDecodeContentData) }
                let dos = FileManager.default.temporaryDirectory.appendingPathComponent("FoadPen-\(UUID().uuidString)"); try FileManager.default.createDirectory(at: dos, withIntermediateDirectories: true)
                let z = dos.appendingPathComponent("a.zip"); try d.write(to: z)
                try MiseAJour.lancer("/usr/bin/ditto", ["-x", "-k", z.path, dos.path])
                let n = dos.appendingPathComponent("Foad Pen.app")
                try MiseAJour.lancer("/usr/bin/codesign", ["--verify", "--deep", n.path])
                return n
            }
            DispatchQueue.main.async {
                switch r {
                case .success(let n):
                    self.etat = "Installation…"
                    // remplace l'application une fois fermée, garde l'ancienne si la copie échoue, puis relance
                    let s = "while kill -0 \(ProcessInfo.processInfo.processIdentifier) 2>/dev/null; do sleep 0.2; done; mv \"$2\" \"$2.ancienne\" && if /usr/bin/ditto \"$1\" \"$2\"; then rm -rf \"$2.ancienne\"; else rm -rf \"$2\"; mv \"$2.ancienne\" \"$2\"; fi; rm -rf \"$(dirname \"$1\")\"; /usr/bin/open \"$2\""
                    let q = Process(); q.executableURL = URL(fileURLWithPath: "/bin/sh"); q.arguments = ["-c", s, "sh", n.path, ici.path]
                    do { try q.run(); NSApp.terminate(nil) } catch { self.occupe = false; self.etat = "Installation impossible." }
                case .failure: self.occupe = false; self.etat = "La mise à jour n'a pas pu être téléchargée. Réessayez plus tard."
                }
            }
        }
        suivi = t.progress.observe(\.fractionCompleted) { p, _ in DispatchQueue.main.async { self.avance = p.fractionCompleted; if self.occupe && p.fractionCompleted < 1 { self.etat = "Téléchargement… \(Int(p.fractionCompleted * 100)) %" } } }
        t.resume()
    }
    static func lancer(_ c: String, _ a: [String]) throws { let p = Process(); p.executableURL = URL(fileURLWithPath: c); p.arguments = a; try p.run(); p.waitUntilExit(); if p.terminationStatus != 0 { throw URLError(.cannotOpenFile) } }
}
struct VueMaj: View {
    @ObservedObject var m: MiseAJour
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 10) { if let l = VueBarre.logo { Image(nsImage: l).resizable().interpolation(.high).frame(width: 34, height: 34) }; VStack(alignment: .leading, spacing: 1) { Text("Mise à jour disponible").font(.system(size: 15, weight: .semibold)); Text("Foad Pen \(m.info?.version ?? "")").font(.system(size: 12)).foregroundColor(.gris) } }
            Text(m.etat.isEmpty ? (m.info?.notes ?? "") : m.etat).font(.system(size: 13)).foregroundColor(.gris).fixedSize(horizontal: false, vertical: true).frame(width: 330, alignment: .leading)
            if m.occupe { ProgressView(value: m.avance).tint(.vert).frame(width: 330) }
            else {
                HStack { Spacer()
                    Button { m.remettre() } label: { Text("Plus tard").font(.system(size: 13)).padding(.horizontal, 12).padding(.vertical, 8).contentShape(Rectangle()) }.buttonStyle(.plain)
                    Button { m.installer() } label: { Text("Mettre à jour maintenant").font(.system(size: 13, weight: .semibold)).foregroundColor(.white).padding(.horizontal, 14).padding(.vertical, 8).background(RoundedRectangle(cornerRadius: 8).fill(Color.vert)) }.buttonStyle(.plain)
                }.frame(width: 330)
            }
        }.foregroundColor(Color(hex: "#1D2A30")).padding(18).background(RoundedRectangle(cornerRadius: 14).fill(.white).shadow(color: .black.opacity(0.3), radius: 10, y: 3)).padding(14).fixedSize().environment(\.colorScheme, .light)
    }
}
