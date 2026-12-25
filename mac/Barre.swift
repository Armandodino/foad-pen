// =====================================================================
//  Foad Pen pour Mac : la barre d'outils et ses volets
//  Même disposition que sous Windows (src/Toolbar.cs).
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import JavaScriptCore
import SwiftUI
import UniformTypeIdentifiers

// ---------------------------------------------------------------- ressources communes avec Windows
struct Donnees: Decodable {
    let icones: [String: String], formules: [[String]], modeles: [[String]], symboles: [String]
    static let tout: Donnees = {
        guard let u = Bundle.main.url(forResource: "donnees", withExtension: "json"), let d = try? Data(contentsOf: u), let r = try? JSONDecoder().decode(Donnees.self, from: d)
        else { NSLog("Foad Pen : ressources introuvables"); return Donnees(icones: [:], formules: [], modeles: [], symboles: []) }
        return r
    }()
}
struct Icone: View {
    let nom: String, taille: CGFloat
    var body: some View { if let i = Icone.image(nom, taille) { Image(nsImage: i).renderingMode(.template) } else { Color.clear.frame(width: taille, height: taille) } }
    private static var cache: [String: NSImage] = [:]
    static func image(_ nom: String, _ taille: CGFloat, _ couleur: NSColor? = nil) -> NSImage? {
        let cle = "\(nom)/\(taille)/\(couleur == nil ? "" : "b")"
        if let i = cache[cle] { return i }
        guard let d = Donnees.tout.icones[nom] else { return nil }
        let s = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"\(taille)\" height=\"\(taille)\" viewBox=\"0 0 24 24\"><path d=\"\(d)\" fill=\"none\" stroke=\"\(couleur == nil ? "#000000" : "#FFFFFF")\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></svg>"
        let i = NSImage(data: Data(s.utf8)); i?.isTemplate = couleur == nil; cache[cle] = i
        return i
    }
}
enum Formules {
    struct Erreur: Error { let message: String }
    private static let moteur: JSContext? = {
        guard let u = Bundle.main.url(forResource: "formules", withExtension: "js"), let s = try? String(contentsOf: u, encoding: .utf8) else { return nil }
        let c = JSContext(); c?.evaluateScript(s); return c
    }()
    private static var cache: [String: NSImage] = [:]
    static func image(_ latex: String, _ t: Teinte) -> Result<NSImage, Erreur> {
        let cle = "\(t)|\(latex)"
        if let i = cache[cle] { return .success(i) }
        guard let r = moteur?.objectForKeyedSubscript("formule")?.call(withArguments: [latex, String(format: "#%06X", t & 0xFFFFFF)])?.toString() else { return .failure(Erreur(message: "Moteur de formules absent")) }
        if r.hasPrefix("!") { return .failure(Erreur(message: String(r.dropFirst()))) }
        guard let k = r.range(of: "<svg"), let i = NSImage(data: Data(r[k.lowerBound...].utf8)), i.size.width > 0 else { return .failure(Erreur(message: "Dessin impossible")) }
        if cache.count > 400 { cache = [:] }
        cache[cle] = i; return .success(i)
    }
}
enum Schemas {
    static let integres: [(titre: String, svg: String)] = {
        guard let d = Bundle.main.resourceURL?.appendingPathComponent("schemas"), let l = try? FileManager.default.contentsOfDirectory(at: d, includingPropertiesForKeys: nil) else { return [] }
        return l.filter { $0.pathExtension == "svg" }.sorted { $0.lastPathComponent < $1.lastPathComponent }.compactMap { u in
            guard let s = try? String(contentsOf: u, encoding: .utf8) else { return nil }
            var t = u.deletingPathExtension().lastPathComponent
            if let a = s.range(of: "<title>"), let b = s.range(of: "</title>") { t = String(s[a.upperBound..<b.lowerBound]).replacingOccurrences(of: "&amp;", with: "&") }
            return (t, s)
        }
    }()
    static func image(_ svg: String) -> NSImage? {
        var svg = svg
        if let a = svg.range(of: "<svg"), let b = svg[a.upperBound...].firstIndex(of: ">"), !svg[a.upperBound..<b].contains("font-family") { svg.insert(contentsOf: " font-family=\"Helvetica Neue, Helvetica, Arial, sans-serif\"", at: a.upperBound) }
        guard let i = NSImage(data: Data(svg.utf8)), i.size.width > 1, i.size.height > 1 else { return nil }; return i
    }
}

// ---------------------------------------------------------------- couleurs de la barre
extension Color {
    static let vert = Color(teinte: 0xFF0DAA5B), nuitBarre = Color(teinte: 0xF41E242E), survolBarre = Color(teinte: 0xFF3A4352), legende = Color(teinte: 0xFFD8DEE9), muet = Color(teinte: 0xFFA9B4C6), trait = Color(teinte: 0x30FFFFFF)
}
struct Panneau<C: View>: View {
    @ViewBuilder let contenu: C
    var body: some View {
        contenu.padding(8).background(RoundedRectangle(cornerRadius: 12).fill(Color.nuitBarre).shadow(color: .black.opacity(0.35), radius: 7, y: 2))
            .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(Color.white.opacity(0.25))).padding(10).environment(\.colorScheme, .dark)
    }
}
struct Touche: View {                                         // bouton 54 × 54 : icône et nom
    let icone: String, nom: String, aide: String
    var choisi = false, volet = false
    let action: () -> Void
    @State private var survol = false
    var body: some View {
        Button(action: action) {
            VStack(spacing: 3) { Icone(nom: icone, taille: 22).foregroundColor(.white); Text(nom).font(.system(size: 10)).foregroundColor(.legende).lineLimit(1).minimumScaleFactor(0.8) }
                .frame(width: 54, height: 54).background(RoundedRectangle(cornerRadius: 8).fill(choisi ? Color.vert : survol ? .survolBarre : .clear))
                .overlay(alignment: .bottomTrailing) { if volet { Path { $0.move(to: CGPoint(x: 0, y: 6)); $0.addLine(to: CGPoint(x: 6, y: 6)); $0.addLine(to: CGPoint(x: 6, y: 0)) }.fill(Color.muet).frame(width: 6, height: 6).padding(4) } }
                .contentShape(Rectangle())
        }.buttonStyle(.plain).onHover { survol = $0 }.help(aide)
    }
}
struct Rangee: View {
    let icone: String, texte: String, action: () -> Void
    @State private var survol = false
    var body: some View {
        Button(action: action) {
            HStack(spacing: 10) { Icone(nom: icone, taille: 20); Text(texte).font(.system(size: 13)); Spacer(minLength: 0) }.foregroundColor(.white).padding(.horizontal, 8).padding(.vertical, 7)
                .background(RoundedRectangle(cornerRadius: 8).fill(survol ? Color.survolBarre : .clear)).contentShape(Rectangle())
        }.buttonStyle(.plain).onHover { survol = $0 }
    }
}
struct Etiquette: View {
    let texte: String; var choisi = false; let action: () -> Void
    var body: some View { Button(action: action) { Text(texte).font(.system(size: 12, weight: .semibold)).foregroundColor(.white).padding(.horizontal, 10).padding(.vertical, 5).background(RoundedRectangle(cornerRadius: 6).fill(choisi ? Color.vert : .survolBarre)) }.buttonStyle(.plain) }
}
func grille(_ n: Int, _ l: CGFloat, _ e: CGFloat) -> [GridItem] { Array(repeating: GridItem(.fixed(l), spacing: e), count: n) }

// ---------------------------------------------------------------- barre
enum Volet: String { case formes, maths, schemas, tableau, cours, couleurs }
final class EtatBarre: ObservableObject {
    @Published var volet: Volet?
    @Published var onglet = false                             // rétractée
    @Published var verrou = UserDefaults.standard.bool(forKey: "barre_verrouillee") { didSet { UserDefaults.standard.set(verrou, forKey: "barre_verrouillee") } }
    @Published var autre: Teinte?
    @Published var majVersion: String?
    @Published var formules = true
    var hauteur: CGFloat = 0                                  // hauteur du bouton qui a ouvert le volet
    var activite = Date()
}

struct VueBarre: View {
    @ObservedObject var k: Calque
    @ObservedObject var e: EtatBarre
    let b: Barre
    static let teintes: [(Teinte, String)] = [(0xFF000000, "Noir"), (0xFFFFFFFF, "Blanc"), (0xFF9E9E9E, "Gris"), (0xFF6D4C41, "Marron"), (0xFFE53935, "Rouge"), (0xFFEC407A, "Rose"), (0xFFFB8C00, "Orange"), (0xFFFDD835, "Jaune"),
        (0xFFC0CA33, "Vert clair"), (0xFF43A047, "Vert"), (0xFF00897B, "Sarcelle"), (0xFF00ACC1, "Cyan"), (0xFF29B6F6, "Bleu ciel"), (0xFF1E88E5, "Bleu"), (0xFF3949AB, "Indigo"), (0xFF8E24AA, "Violet")]
    static let logo = Bundle.main.image(forResource: "logo_small")

    var body: some View { if e.onglet { onglet } else { entiere } }

    private func outil(_ o: Outil, _ n: String, _ a: String) -> some View { Touche(icone: o.icone, nom: n, aide: a, choisi: !k.souris && k.outil == o) { b.fermer(); k.choisir(o) } }
    private func volet(_ v: Volet, _ i: String, _ n: String, _ a: String, choisi: Bool = false) -> some View { Touche(icone: i, nom: n, aide: a, choisi: choisi, volet: true) { b.basculer(v) } }
    private func faire(_ i: String, _ n: String, _ a: String, choisi: Bool = false, _ f: @escaping () -> Void) -> some View { Touche(icone: i, nom: n, aide: a, choisi: choisi) { b.fermer(); f() } }
    private var filet: some View { Rectangle().fill(Color.trait).frame(height: 1).padding(.horizontal, 6).padding(.vertical, 4) }

    private var entiere: some View {
        Panneau {
            VStack(spacing: 0) {
                HStack(spacing: 0) {
                    HStack(spacing: 5) { if let l = VueBarre.logo { Image(nsImage: l).resizable().interpolation(.high).frame(width: 28, height: 28) }; Text("Foad Pen").font(.system(size: 13, weight: .semibold)).foregroundColor(.white).lineLimit(1).fixedSize(); Spacer(minLength: 0) }
                        .contentShape(Rectangle()).gesture(b.glisser(touche: nil)).help("Glisser pour déplacer la barre")
                    petit(e.verrou ? "lock" : "unlock", e.verrou ? "Barre verrouillée : elle reste affichée" : "Verrouiller la barre : elle ne se rétractera plus toute seule", e.verrou ? .vert : .white) { e.verrou.toggle(); k.dire(e.verrou ? "Barre verrouillée : elle reste affichée" : "Barre déverrouillée : elle se rétracte après 12 s") }
                    petit("collapse", "Réduire la barre sur le bord de l'écran", .white) { b.retracter() }
                    petit("close", "Fermer Foad Pen. Les annotations sont gardées et la bulle de la classe reste active.", .white) { b.quitter() }
                }.frame(width: 174).padding(.bottom, 4)
                LazyVGrid(columns: grille(3, 54, 4), spacing: 4) {
                    Group {
                    faire("mouse", "Souris", "Utiliser les applications, l'encre reste affichée  (Ctrl+Maj+D)", choisi: k.souris) { k.modeSouris(true) }
                    outil(.stylo, "Stylo", "Écrire et dessiner  (Ctrl+Maj+D)")
                    outil(.surligneur, "Surligneur", "Surligneur  (Ctrl+Maj+H)")
                    outil(.laser, "Laser", "Pointeur laser : l'encre disparaît toute seule  (Ctrl+Maj+L)")
                    outil(.gomme, "Gomme", "Gomme. Touchez un texte, une formule ou un schéma pour l'enlever  (Ctrl+Maj+E)")
                    outil(.selection, "Sélection", "Entourez, refermez la boucle et déplacez sans lever le doigt")
                    }
                    Group {
                    volet(.formes, k.derniereForme.icone, "Formes", "Ligne, flèche, rectangle, cercle, repère…", choisi: !k.souris && k.outil.forme)
                    outil(.texte, "Texte", "Touchez l'écran puis tapez. Entrée pour valider, Maj+Entrée pour une nouvelle ligne  (Ctrl+Maj+X)")
                    volet(.maths, "maths", "Maths", "Symboles et formules mathématiques")
                    volet(.schemas, "schema", "Schémas", "Bassin versant, cycle de l'eau, hydrogramme, aquifères…")
                    faire("image", "Image", "Insérer une image ou un schéma depuis un fichier") { b.choisirImage() }
                    faire("halo", "Halo", "Halo jaune autour du curseur  (Ctrl+Maj+U)", choisi: k.halo) { k.basculerHalo() }
                    }
                }
                filet
                LazyVGrid(columns: grille(6, 22, 7), spacing: 6) {
                    ForEach(VueBarre.teintes, id: \.0) { t, n in rond(t, n) }
                    Button { b.basculer(.couleurs) } label: {
                        ZStack { Circle().fill(e.autre.map { Color(teinte: $0) } ?? .survolBarre); Text("+").font(.system(size: 14, weight: .semibold)).foregroundColor(.white).offset(y: -1) }.frame(width: 22, height: 22).overlay(Circle().strokeBorder(e.autre == k.teinte ? Color.white : Color.white.opacity(0.4), lineWidth: e.autre == k.teinte ? 3 : 1))
                    }.buttonStyle(.plain).help("Autre couleur")
                }.padding(.vertical, 3)
                HStack(spacing: 4) {
                    ForEach([(CGFloat(2.5), CGFloat(6), "fin"), (5, 11, "moyen"), (10, 17, "épais")], id: \.0) { l, d, n in
                        Button { b.fermer(); k.choisir(taille: l) } label: { Circle().fill(.white).frame(width: d, height: d).frame(width: 54, height: 30).background(RoundedRectangle(cornerRadius: 6).fill(k.taille == l ? Color.vert : .clear)).contentShape(Rectangle()) }.buttonStyle(.plain).help("Épaisseur et taille du texte : \(n)")
                    }
                }
                filet
                LazyVGrid(columns: grille(3, 54, 4), spacing: 4) {
                    faire("undo", "Annuler", "Annuler  (Ctrl+Maj+Z)") { k.annuler() }
                    faire("redo", "Rétablir", "Rétablir  (Ctrl+Maj+Y)") { k.retablir() }
                    faire("trash", k.selection.isEmpty ? "Effacer" : "Suppr. sél.", "Effacer la page, ou la sélection  (Ctrl+Maj+K)") { k.effacer() }
                    volet(.tableau, "board", k.tableau ? "Page \(k.page + 1)" : "Tableau", "Tableau blanc de 16 pages : quadrillé, millimétré…  (Ctrl+Maj+B)", choisi: k.tableau)
                    faire(k.masque ? "eyeoff" : "eye", k.masque ? "Afficher" : "Masquer", "Masquer ou afficher les annotations  (Ctrl+Maj+I)", choisi: k.masque) { k.basculerMasque() }
                    faire("camera", "Capture", "Capture de l'écran annoté, dans le dossier Foad Pen du Bureau  (Ctrl+Maj+P)") { k.capturer() }
                    volet(.cours, "book", "Cours", "Nouveau, ouvrir, enregistrer, exporter les pages")
                    faire("spotlight", "Projecteur", "Assombrit l'écran sauf autour du curseur  (Ctrl+Maj+J)", choisi: k.projecteur) { k.basculerProjecteur() }
                    faire("help", "Aide", "Aide, raccourcis et à propos") { b.aide() }
                }
                if let v = e.majVersion {
                    Button { b.fermer(); b.majProposer() } label: { HStack(spacing: 7) { Icone(nom: "update", taille: 16); Text("Mettre à jour (\(v))").font(.system(size: 11.5, weight: .semibold)) }.foregroundColor(.white).frame(width: 166).padding(.vertical, 7).background(RoundedRectangle(cornerRadius: 8).fill(Color.vert)) }.buttonStyle(.plain).padding(.top, 6)
                }
                Text(etat).font(.system(size: 10)).foregroundColor(.muet).multilineTextAlignment(.center).frame(width: 166).fixedSize(horizontal: false, vertical: true).padding(.top, 4)
            }
        }.fixedSize()
    }
    private var etat: String {
        if !k.annonce.isEmpty { return k.annonce }
        if k.souris { return "Mode souris : touchez un outil pour écrire" }
        if k.saisie { return "Saisie du texte : Entrée pour valider" }
        return k.tableau ? "Tableau, page \(k.page + 1) sur \(Calque.pages)" : "Mode dessin"
    }
    private func petit(_ i: String, _ a: String, _ c: Color, _ f: @escaping () -> Void) -> some View { Button { b.fermer(); f() } label: { Icone(nom: i, taille: 15).foregroundColor(c).frame(width: 24, height: 28).contentShape(Rectangle()) }.buttonStyle(.plain).help(a) }
    private func rond(_ t: Teinte, _ n: String) -> some View {
        let s = k.teinte == t && e.autre != t
        return Button { b.fermer(); e.autre = e.autre == t ? nil : e.autre; k.choisir(teinte: t) } label: { Circle().fill(Color(teinte: t)).frame(width: 22, height: 22).overlay(Circle().strokeBorder(s ? (t == 0xFFFFFFFF ? Color.vert : .white) : Color.white.opacity(0.4), lineWidth: s ? 3 : 1)) }.buttonStyle(.plain).help(n)
    }
    private var onglet: some View {
        HStack(alignment: .center, spacing: 0) {
            if !k.annonce.isEmpty { Panneau { Text(k.annonce).font(.system(size: 12.5)).foregroundColor(.white).frame(width: min(280, ceil((k.annonce as NSString).size(withAttributes: [.font: NSFont.systemFont(ofSize: 12.5)]).width) + 4), alignment: .leading).fixedSize(horizontal: false, vertical: true).padding(.horizontal, 4) } }
            Panneau {
                VStack(spacing: 6) {
                    if let l = VueBarre.logo { Image(nsImage: l).resizable().interpolation(.high).frame(width: 40, height: 40) }
                    ZStack {
                        Circle().fill(k.souris ? Color.survolBarre : .vert)
                        if !k.souris && ![.gomme, .selection, .laser].contains(k.outil) { Circle().strokeBorder(Color(teinte: k.teinte), lineWidth: 2.5) }
                        Icone(nom: k.souris ? "mouse" : k.outil.icone, taille: 18).foregroundColor(.white)
                    }.frame(width: 34, height: 34)
                    if e.majVersion != nil { Icone(nom: "update", taille: 14).foregroundColor(.white).frame(width: 22, height: 22).background(Circle().fill(Color(hex: "#F59E0B"))).help("Mise à jour disponible") }
                    Icone(nom: "left", taille: 14).foregroundColor(.muet)
                }.frame(width: 42).contentShape(Rectangle())
            }.gesture(b.glisser(touche: { b.deployer() })).help("Toucher pour afficher la barre, glisser pour la déplacer")
        }.fixedSize()
    }
}

// ---------------------------------------------------------------- volets
struct VueVolet: View {
    @ObservedObject var k: Calque
    @ObservedObject var e: EtatBarre
    let b: Barre
    @State private var miens: [URL] = []
    var body: some View {
        if let v = e.volet {
            Panneau {
                VStack(alignment: .leading, spacing: 8) {
                    HStack { Text(titre(v)).font(.system(size: 14, weight: .semibold)).foregroundColor(.white); Spacer(minLength: 20); Button { b.fermer() } label: { Icone(nom: "close", taille: 14).foregroundColor(.muet).frame(width: 26, height: 24).contentShape(Rectangle()) }.buttonStyle(.plain) }.padding(.leading, 4)
                    contenu(v)
                }.fixedSize(horizontal: true, vertical: false)
            }.fixedSize()
        }
    }
    private var haut: CGFloat { min(500, (NSScreen.main?.visibleFrame.height ?? 700) - 150) }
    private func titre(_ v: Volet) -> String { switch v { case .formes: return "Formes"; case .maths: return "Mathématiques"; case .schemas: return "Schémas"; case .tableau: return "Tableau"; case .cours: return "Cours"; case .couleurs: return "Autre couleur" } }
    @ViewBuilder private func contenu(_ v: Volet) -> some View {
        switch v {
        case .formes:
            LazyVGrid(columns: grille(3, 58, 4), spacing: 4) {
                ForEach([(Outil.ligne, "Ligne"), (.fleche, "Flèche"), (.double, "Double"), (.pointilles, "Pointillés"), (.rectangle, "Rectangle"), (.ellipse, "Ellipse"), (.triangle, "Triangle"), (.repere, "Repère")], id: \.0) { o, n in
                    Touche(icone: o.icone, nom: n, aide: "Glisser pour tracer", choisi: !k.souris && k.outil == o) { b.fermer(); k.choisir(o) }
                }
            }
        case .maths: maths
        case .schemas: schemas
        case .tableau: tableau
        case .cours:
            VStack(alignment: .leading, spacing: 2) {
                Rangee(icone: "newdoc", texte: "Nouveau cours (tout effacer)") { b.fermer(); b.nouveauCours() }
                Rangee(icone: "folder", texte: "Ouvrir un cours…") { b.fermer(); b.ouvrirCours() }
                Rangee(icone: "save", texte: "Enregistrer le cours…") { b.fermer(); _ = b.enregistrerCours() }
                Rangee(icone: "export", texte: "Exporter les pages en images") { b.fermer(); if let u = k.exporter() { NSWorkspace.shared.open(u) } }
                Rangee(icone: "folder", texte: "Ouvrir le dossier Foad Pen") { b.fermer(); if Dossiers.cours != nil { NSWorkspace.shared.open(Dossiers.racine) } }
                Text("Un cours enregistré contient l'écran et les 16 pages du tableau : encre, textes, formules, schémas et images.").font(.system(size: 11)).foregroundColor(.muet).fixedSize(horizontal: false, vertical: true).padding(6)
            }.frame(width: 250)
        case .couleurs:
            LazyVGrid(columns: grille(12, 22, 4), spacing: 4) {
                ForEach(0..<84, id: \.self) { i in
                    let t = VueVolet.palette(i)
                    Button { e.autre = t; b.fermer(); k.choisir(teinte: t) } label: { RoundedRectangle(cornerRadius: 4).fill(Color(teinte: t)).frame(width: 22, height: 22).overlay(RoundedRectangle(cornerRadius: 4).strokeBorder(Color.white.opacity(0.4))) }.buttonStyle(.plain)
                }
            }
        }
    }
    static func palette(_ i: Int) -> Teinte {
        let l = i / 12, c = i % 12
        if l == 6 { let v = UInt32(255 - c * 23); return 0xFF000000 | v << 16 | v << 8 | v }
        let lum = [0.86, 0.72, 0.58, 0.46, 0.34, 0.22][l], s = (1 - abs(2 * lum - 1)) * 0.78, h = Double(c) / 2, x = s * (1 - abs(h.truncatingRemainder(dividingBy: 2) - 1)), m = lum - s / 2
        let (r, g, b): (Double, Double, Double) = h < 1 ? (s, x, 0) : h < 2 ? (x, s, 0) : h < 3 ? (0, s, x) : h < 4 ? (0, x, s) : h < 5 ? (x, 0, s) : (s, 0, x)
        func o(_ d: Double) -> UInt32 { UInt32(((d + m) * 255).rounded()) }
        return 0xFF000000 | o(r) << 16 | o(g) << 8 | o(b)
    }
    private var maths: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 6) { Etiquette(texte: "Symboles", choisi: !e.formules) { e.formules = false }; Etiquette(texte: "Formules", choisi: e.formules) { e.formules = true }; Etiquette(texte: "Éditeur de formule…") { b.fermer(); b.editeur(nil, nil) } }.padding(.horizontal, 4)
            if e.formules {
                Text("Touchez une formule pour la poser, clic droit pour la modifier avant.").font(.system(size: 11)).foregroundColor(.muet).padding(.horizontal, 4)
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 2) {
                        ForEach(Array(Donnees.tout.formules.enumerated()), id: \.offset) { i, f in
                            if i == 0 || Donnees.tout.formules[i - 1][0] != f[0] { Text(f[0]).font(.system(size: 13, weight: .semibold)).foregroundColor(.vert).padding(.leading, 4).padding(.top, 8) }
                            LigneFormule(nom: f[1], latex: f[2]) { b.fermer(); k.inserer("math", hexa(k.teinte) + "\u{1F}" + f[2]) } modifier: { b.fermer(); b.editeur(f[2], nil) }
                        }
                    }
                }.frame(height: haut)
            } else {
                Text("Pendant la saisie d'un texte, le symbole s'ajoute au texte. Sinon il est posé à l'écran.").font(.system(size: 11)).foregroundColor(.muet).fixedSize(horizontal: false, vertical: true).padding(.horizontal, 4)
                ScrollView {
                    VStack(alignment: .leading, spacing: 4) {
                        ForEach(Donnees.tout.symboles, id: \.self) { g in
                            let q = g.split(separator: "|").map(String.init)
                            Text(q[0]).font(.system(size: 11, weight: .semibold)).foregroundColor(.muet).padding(.leading, 4).padding(.top, 4)
                            LazyVGrid(columns: grille(q[0] == "Unités" ? 7 : 10, q[0] == "Unités" ? 54 : 37, 4), alignment: .leading, spacing: 4) {
                                ForEach(q[1].split(separator: " ").map(String.init), id: \.self) { s in Symbole(s: s) { k.symbole(s); if !k.saisie { b.fermer() } } }
                            }
                        }
                    }
                }.frame(height: haut)
            }
        }.frame(width: 430)
    }
    private var schemas: some View {
        VStack(alignment: .leading, spacing: 8) {
            ScrollView {
                VStack(alignment: .leading, spacing: 6) {
                    Text("Géosciences et hydrologie").font(.system(size: 13, weight: .semibold)).foregroundColor(.vert).padding(.leading, 4)
                    LazyVGrid(columns: grille(3, 156, 6), spacing: 6) { ForEach(Schemas.integres, id: \.titre) { s in carte(s.titre, Schemas.image(s.svg)) { k.inserer("svg", s.svg, largeur: 640) } } }
                    Text("Mes schémas  (Bureau, dossier Foad Pen, Mes schémas)").font(.system(size: 13, weight: .semibold)).foregroundColor(.vert).padding(.leading, 4).padding(.top, 8)
                    if miens.isEmpty { Text("Aucun fichier pour l'instant : déposez vos .svg, .png ou .jpg dans ce dossier.").font(.system(size: 11)).foregroundColor(.muet).padding(.leading, 6) }
                    LazyVGrid(columns: grille(3, 156, 6), spacing: 6) { ForEach(miens, id: \.self) { u in carte(u.deletingPathExtension().lastPathComponent, NSImage(contentsOf: u)) { k.insererImage(u) } } }
                }
            }.frame(height: haut)
            HStack(spacing: 6) { Etiquette(texte: "Ouvrir le dossier « Mes schémas »") { b.fermer(); if let d = Dossiers.schemas { NSWorkspace.shared.open(d) } }; Etiquette(texte: "Insérer un fichier…") { b.fermer(); b.choisirImage() } }.padding(.horizontal, 4)
        }.frame(width: 486).onAppear {
            let l = Dossiers.schemas.flatMap { try? FileManager.default.contentsOfDirectory(at: $0, includingPropertiesForKeys: nil) } ?? []
            miens = Array(l.filter { ["svg", "png", "jpg", "jpeg", "bmp", "gif", "heic"].contains($0.pathExtension.lowercased()) }.sorted { $0.lastPathComponent < $1.lastPathComponent }.prefix(60))
        }
    }
    private func carte(_ t: String, _ i: NSImage?, _ a: @escaping () -> Void) -> some View {
        Button { b.fermer(); a() } label: {
            VStack(alignment: .leading, spacing: 3) {
                ZStack { RoundedRectangle(cornerRadius: 4).fill(.white); if let i = i { Image(nsImage: i).resizable().interpolation(.high).aspectRatio(contentMode: .fit).padding(2) } }.frame(width: 148, height: 98)
                Text(t).font(.system(size: 11)).foregroundColor(.legende).lineLimit(2).multilineTextAlignment(.leading).frame(width: 148, height: 28, alignment: .topLeading)
            }.padding(4).contentShape(Rectangle())
        }.buttonStyle(.plain).help(t)
    }
    private var tableau: some View {
        VStack(alignment: .leading, spacing: 6) {
            Button { k.basculerTableau() } label: { Text(k.tableau ? "Revenir à l'écran" : "Ouvrir le tableau").font(.system(size: 13, weight: .semibold)).foregroundColor(.white).frame(width: 200).padding(.vertical, 8).background(RoundedRectangle(cornerRadius: 8).fill(k.tableau ? Color.survolBarre : .vert)) }.buttonStyle(.plain)
            Text("Fond de la page : \(Fond.noms[k.fondCourant].lowercased())").font(.system(size: 11, weight: .semibold)).foregroundColor(.muet).padding(.top, 4)
            HStack(spacing: 6) {
                ForEach(0..<Fond.noms.count, id: \.self) { i in
                    Button { k.fond(i) } label: { Image(nsImage: VueVolet.fonds[i]).clipShape(RoundedRectangle(cornerRadius: 4)).overlay(RoundedRectangle(cornerRadius: 4).strokeBorder(k.tableau && k.fondCourant == i ? Color.vert : Color.white.opacity(0.4), lineWidth: k.tableau && k.fondCourant == i ? 3 : 1)) }.buttonStyle(.plain).help(Fond.noms[i])
                }
            }
            Text("Pages (16)").font(.system(size: 11, weight: .semibold)).foregroundColor(.muet).padding(.top, 4)
            LazyVGrid(columns: grille(4, 45, 6), spacing: 6) {
                ForEach(0..<Calque.pages, id: \.self) { i in
                    Button { k.allerPage(i) } label: { Text("\(i + 1)").font(.system(size: 13, weight: .semibold)).foregroundColor(.white).frame(width: 45, height: 32).background(RoundedRectangle(cornerRadius: 6).fill(k.tableau && k.page == i ? Color.vert : .survolBarre)).overlay(alignment: .topTrailing) { if k.pleine(i) { Circle().fill(Color(hex: "#F59E0B")).frame(width: 7, height: 7).padding(4) } } }.buttonStyle(.plain).help(k.pleine(i) ? "Page \(i + 1), déjà écrite" : "Page \(i + 1)")
                }
            }
            Text("Le point orange signale une page déjà écrite.").font(.system(size: 10)).foregroundColor(.muet)
        }.frame(width: 200)
    }
    private static let fonds: [NSImage] = (0..<Fond.noms.count).map { n in NSImage(size: NSSize(width: 23, height: 23), flipped: true) { r in if let c = NSGraphicsContext.current?.cgContext { c.scaleBy(x: 0.5, y: 0.5); Fond.dessiner(n, CGRect(x: 0, y: 0, width: 46, height: 46), c) }; return true } }
}
struct Symbole: View {
    let s: String, action: () -> Void
    @State private var survol = false
    var body: some View { Button(action: action) { Text(s).font(.system(size: s.count > 2 ? 13 : 19, design: s.count > 2 ? .default : .serif)).foregroundColor(.white).frame(maxWidth: .infinity, minHeight: 36).background(RoundedRectangle(cornerRadius: 6).fill(survol ? Color.survolBarre : .clear)).contentShape(Rectangle()) }.buttonStyle(.plain).onHover { survol = $0 } }
}
struct LigneFormule: View {
    let nom: String, latex: String, action: () -> Void, modifier: () -> Void
    @State private var survol = false
    var body: some View {
        Button(action: action) {
            VStack(alignment: .leading, spacing: 4) {
                Text(nom).font(.system(size: 11)).foregroundColor(.legende)
                if case .success(let i) = Formules.image(latex, 0xFFFFFFFF) { let k = min(0.62, 46 / i.size.height, 385 / i.size.width); Image(nsImage: i).resizable().interpolation(.high).frame(width: i.size.width * k, height: i.size.height * k) }
            }.frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 8).padding(.vertical, 5).background(RoundedRectangle(cornerRadius: 8).fill(survol ? Color.survolBarre : .clear)).contentShape(Rectangle())
        }.buttonStyle(.plain).onHover { survol = $0 }.contextMenu { Button("Modifier dans l'éditeur", action: modifier) }
    }
}

// ---------------------------------------------------------------- fenêtres de la barre
final class PanneauFlottant: NSPanel {
    override var canBecomeKey: Bool { false }
    init(_ n: NSWindow.Level) {
        super.init(contentRect: NSRect(x: 0, y: 0, width: 100, height: 100), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false; backgroundColor = .clear; hasShadow = false; hidesOnDeactivate = false; isReleasedWhenClosed = false; level = n; acceptsMouseMovedEvents = true
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
    }
    override func constrainFrameRect(_ r: NSRect, to s: NSScreen?) -> NSRect { r }
}
final class HoteTactile<V: View>: NSHostingView<V> { override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true } }

final class Barre: NSObject {
    static let repos: TimeInterval = 12
    let k: Calque, etat = EtatBarre()
    let fenetre = PanneauFlottant(Niveau.barre), fenetreVolet = PanneauFlottant(Niveau.volet)
    private var hote: HoteTactile<VueBarre>!, hoteVolet: HoteTactile<VueVolet>!
    private var deplacee = false, prise: (NSPoint, NSPoint)?, bouge = false, taille = NSSize.zero
    private var editeurs: FenetreEditeur?, fenetreAide: NSWindow?
    var quitter: () -> Void = {}, majProposer: () -> Void = {}

    init(_ k: Calque) {
        self.k = k
        super.init()
        hote = HoteTactile(rootView: VueBarre(k: k, e: etat, b: self)); fenetre.contentView = hote; fenetre.title = "Barre Foad Pen"
        hoteVolet = HoteTactile(rootView: VueVolet(k: k, e: etat, b: self)); fenetreVolet.contentView = hoteVolet; fenetreVolet.title = "Volet Foad Pen"
        k.fermerVolets = { [weak self] in self?.fermer() }
        k.montrerPages = { [weak self] in guard let s = self else { return }; s.deployer(); if s.etat.volet != .tableau { s.basculer(.tableau) } }
        k.cacherBarre = { [weak self] oui in guard let s = self else { return }; if oui { s.fermer() }; s.fenetre.alphaValue = oui ? 0 : 1 }
        k.modifierFormule = { [weak self] e in self?.editeur(e.champs.dropFirst().joined(separator: "\u{1F}"), e) }
        let t = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in self?.battre() }
        RunLoop.main.add(t, forMode: .common)
    }
    var visible: Bool { fenetre.isVisible }
    func montrer() { etat.activite = Date(); placer(); fenetre.orderFrontRegardless() }
    func cacher() { fermer(); fenetre.orderOut(nil) }

    private func battre() {
        guard visible else { return }
        let t = hote.fittingSize
        if t != taille { placer() }
        if etat.volet != nil { placerVolet() }
        let m = NSEvent.mouseLocation
        if fenetre.frame.contains(m) || etat.volet != nil || etat.verrou { etat.activite = Date() }
        if !etat.onglet && Date().timeIntervalSince(etat.activite) > Barre.repos { retracter() }
    }
    /// Garde le bord droit et le milieu en place quand la taille change.
    private func placer() {
        hote.layoutSubtreeIfNeeded()
        let t = hote.fittingSize, z = k.ecranCourant.visibleFrame, f = fenetre.frame
        var x = f.maxX - t.width, y = f.midY - t.height / 2
        if !deplacee { x = z.maxX - t.width + 6; y = z.midY - t.height / 2 }
        x = max(z.minX - 6, min(x, z.maxX - t.width + 6)); y = max(z.minY - 6, min(y, z.maxY - t.height + 6))
        taille = t
        fenetre.setFrame(NSRect(origin: NSPoint(x: x, y: y), size: t), display: true)
    }
    func retracter() { fermer(); etat.onglet = true; DispatchQueue.main.async { self.placer() } }
    func deployer() { etat.activite = Date(); if etat.onglet { etat.onglet = false; DispatchQueue.main.async { self.placer() } } }

    func glisser(touche: (() -> Void)?) -> some Gesture {
        DragGesture(minimumDistance: 0, coordinateSpace: .global).onChanged { [weak self] _ in
            guard let s = self else { return }
            let m = NSEvent.mouseLocation
            guard let p = s.prise else { s.prise = (m, s.fenetre.frame.origin); s.bouge = false; return }
            if !s.bouge && hypot(m.x - p.0.x, m.y - p.0.y) < 5 { return }
            if !s.bouge { s.fermer(); s.bouge = true }
            s.fenetre.setFrameOrigin(NSPoint(x: p.1.x + m.x - p.0.x, y: p.1.y + m.y - p.0.y))
        }.onEnded { [weak self] _ in
            guard let s = self else { return }
            s.prise = nil; s.etat.activite = Date()
            if s.bouge { s.deplacee = true; if let e = NSScreen.screens.first(where: { $0.frame.contains(NSEvent.mouseLocation) }) { s.k.placer(sur: e) }; s.placer() } else { touche?() }
        }
    }

    // ------------------------------------------------ volets
    func fermer() { if etat.volet != nil { etat.volet = nil; fenetreVolet.orderOut(nil) } }
    func basculer(_ v: Volet) {
        if etat.volet == v { fermer(); return }
        etat.hauteur = NSEvent.mouseLocation.y; etat.volet = v
        if v == .maths { DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { self.preparerEditeur() } }      // l'éditeur s'ouvrira sans attendre
        DispatchQueue.main.async { self.placerVolet(); self.fenetreVolet.orderFrontRegardless() }
    }
    private func placerVolet() {
        let t = hoteVolet.fittingSize, z = k.ecranCourant.visibleFrame, f = fenetre.frame
        let gauche = f.minX - t.width + 14, x = gauche >= z.minX - 8 ? gauche : f.maxX - 14
        let r = NSRect(x: x, y: max(z.minY - 6, min(etat.hauteur - t.height / 2, z.maxY - t.height + 6)), width: t.width, height: t.height)
        if r != fenetreVolet.frame { fenetreVolet.setFrame(r, display: true) }
    }

    // ------------------------------------------------ boîtes de dialogue, devant le calque
    func devant<T>(_ f: () -> T) -> T {
        let l = [k.fenetre, fenetre, fenetreVolet] as [NSWindow], n = l.map(\.level)
        l.forEach { $0.level = .floating }; k.fenetre.orderFrontRegardless(); fenetre.orderFrontRegardless()
        NSApp.activate(ignoringOtherApps: true)
        defer { for (w, v) in zip(l, n) { w.level = v }; etat.activite = Date() }
        return f()
    }
    static let typeCours = UTType(filenameExtension: "foadpen") ?? .data
    func choisirImage() {
        let p = NSOpenPanel(); p.title = "Insérer une image ou un schéma"; p.allowedContentTypes = [.image, .svg]; p.directoryURL = Dossiers.schemas
        if devant({ p.runModal() }) == .OK, let u = p.url { k.insererImage(u) }
    }
    func ouvrirCours() {
        let p = NSOpenPanel(); p.title = "Ouvrir un cours"; p.allowedContentTypes = [Barre.typeCours]; p.directoryURL = Dossiers.cours
        if devant({ p.runModal() }) == .OK, let u = p.url { ouvrir(u) }
    }
    func ouvrir(_ u: URL) { if k.ouvrir(u) { if k.annonce.isEmpty { k.dire("Cours ouvert : " + u.lastPathComponent) }; if (0..<Calque.pages).contains(where: k.pleine) { k.allerPage(0) } } else { k.dire("Ce fichier ne contient pas de cours lisible") } }
    func enregistrerCours() -> Bool {
        let p = NSSavePanel(); p.title = "Enregistrer le cours"; p.allowedContentTypes = [Barre.typeCours]; p.directoryURL = Dossiers.cours; p.nameFieldStringValue = "Cours_" + Dossiers.date("yyyy-MM-dd_HH'h'mm")
        guard devant({ p.runModal() }) == .OK, let u = p.url else { return false }
        let ok = k.enregistrer(u); k.dire(ok ? "Cours enregistré : " + u.lastPathComponent : "Échec de l'enregistrement"); return ok
    }
    func nouveauCours() {
        if k.quelqueChose {
            let a = NSAlert(); a.messageText = "Enregistrer le cours actuel avant d'en commencer un nouveau ?"; a.informativeText = "Sinon, l'écran et les 16 pages du tableau seront vidés."
            a.addButton(withTitle: "Enregistrer"); a.addButton(withTitle: "Ne pas enregistrer"); a.addButton(withTitle: "Annuler")
            let r = devant { a.runModal() }
            if r == .alertThirdButtonReturn { return }
            if r == .alertFirstButtonReturn && !enregistrerCours() { return }
        }
        k.nouveau(); k.dire("Nouveau cours : écran et 16 pages vides")
    }
    func editeur(_ latex: String?, _ cible: Element?) {
        preparerEditeur()
        editeurs?.ouvrir(latex ?? "", cible != nil) { [weak self] s in
            guard let k = self?.k else { return }
            if let c = cible { k.remplacer(c.id, "math", (c.champs.first ?? hexa(k.teinte)) + "\u{1F}" + s) } else { k.inserer("math", hexa(k.teinte) + "\u{1F}" + s) }
        }
    }
    private func preparerEditeur() { if editeurs == nil { editeurs = FenetreEditeur() } }
    func aide() {
        if fenetreAide == nil { fenetreAide = fenetreClaire("Aide de Foad Pen", NSSize(width: 720, height: 560), AnyView(VueAide())) }
        NSApp.activate(ignoringOtherApps: true); fenetreAide?.makeKeyAndOrderFront(nil)
    }
}
