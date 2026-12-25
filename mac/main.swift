// =====================================================================
//  Foad Classe pour Mac : la bulle de la classe virtuelle
//
//  Même bulle que celle de Foad Pen sous Windows (src/ClassAlerts.cs),
//  même liaison avec la page BigBlueButton (plugin « ujlog-suivi ») :
//  WebSocket interne à l'ordinateur, 127.0.0.1:47615, sites autorisés
//  seulement. Rien ne passe par Internet.
//
//  © 2026 Armando ANZAN. Licence MIT.
// =====================================================================
import AppKit
import Network
import ServiceManagement
import SwiftUI

let versionApp = "1.0.0"
let env = ProcessInfo.processInfo.environment
let sites = (env["FOAD_CLASSE_SITES"] ?? UserDefaults.standard.string(forKey: "classe_sites") ?? "https://classevirtuelle-ujlog.online")
    .split(whereSeparator: { " ;,".contains($0) }).map { String($0).lowercased() }

// ---------------------------------------------------------------- données
struct Personne: Identifiable, Equatable { let id: String; let nom: String; let couleur: String }
enum Genre: String { case main, message, parole, info }
struct Evenement: Identifiable {
    let id = UUID(); let genre: Genre; let cle: String; let nom: String; let couleur: String; let texte: String; let heure = Date()
}
struct Bulle: Identifiable {
    let id = UUID(); let genre: Genre; var groupe: Bool; var evenements: [Evenement]; var fin: Date
}

typealias Message = [String: [String]]
func lire(_ s: String) -> Message {
    var m = Message()
    for p in s.split(separator: "&") {
        let kv = p.split(separator: "=", maxSplits: 1, omittingEmptySubsequences: false)
        guard kv.count == 2 else { continue }
        m[String(kv[0]), default: []].append(String(kv[1]).removingPercentEncoding ?? "")
    }
    return m
}
func net(_ s: String, _ max: Int) -> String {
    let t = String(String.UnicodeScalarView(s.unicodeScalars.map { CharacterSet.controlCharacters.contains($0) ? " " : $0 })).trimmingCharacters(in: .whitespaces)
    return t.count > max ? String(t.prefix(max - 1)) + "…" : t
}

// ---------------------------------------------------------------- liaison avec la page BigBlueButton
final class Liaison {
    var recu: ((NWConnection, Message) -> Void)?
    var parti: ((NWConnection) -> Void)?
    private var ecoute: NWListener?
    private var clients: [ObjectIdentifier: NWConnection] = [:]

    func demarrer() {
        let ws = NWProtocolWebSocket.Options()
        ws.autoReplyPing = true
        ws.maximumMessageSize = 32 * 1024
        ws.setClientRequestHandler(.main) { _, entetes in
            let origine = entetes.first { $0.name.lowercased() == "origin" }?.value.lowercased() ?? ""
            return NWProtocolWebSocket.Response(status: sites.contains(origine) ? .accept : .reject, subprotocol: nil)
        }
        let p = NWParameters.tcp
        p.requiredLocalEndpoint = .hostPort(host: "127.0.0.1", port: 47615)     // cet ordinateur seulement
        p.allowLocalEndpointReuse = true
        p.defaultProtocolStack.applicationProtocols.insert(ws, at: 0)
        guard let l = try? NWListener(using: p) else { reessayer(); return }
        l.newConnectionHandler = { [weak self] c in self?.accueillir(c) }
        l.stateUpdateHandler = { [weak self] e in if case .failed(let err) = e { NSLog("Foad Classe, liaison : \(err)"); self?.ecoute = nil; self?.reessayer() } }
        l.start(queue: .main)
        ecoute = l
    }
    private func reessayer() { DispatchQueue.main.asyncAfter(deadline: .now() + 10) { [weak self] in self?.demarrer() } }

    private func accueillir(_ c: NWConnection) {
        guard clients.count < 4 else { c.cancel(); return }
        let cle = ObjectIdentifier(c)
        clients[cle] = c
        c.stateUpdateHandler = { [weak self] e in
            switch e {
            case .ready: self?.envoyer(c, "t=bonjour&v=mac-\(versionApp)"); self?.suivant(c)
            case .failed, .cancelled: if self?.clients.removeValue(forKey: cle) != nil { self?.parti?(c) }
            default: break
            }
        }
        c.start(queue: .main)
    }
    private func suivant(_ c: NWConnection) {
        c.receiveMessage { [weak self] data, contexte, _, erreur in
            let meta = contexte?.protocolMetadata(definition: NWProtocolWebSocket.definition) as? NWProtocolWebSocket.Metadata
            if erreur != nil || meta == nil || meta?.opcode == .close { c.cancel(); return }
            if meta?.opcode == .text, let d = data, let s = String(data: d, encoding: .utf8) { self?.recu?(c, lire(s)) }
            self?.suivant(c)
        }
    }
    func envoyer(_ c: NWConnection, _ s: String) {
        let ctx = NWConnection.ContentContext(identifier: "texte", metadata: [NWProtocolWebSocket.Metadata(opcode: .text)])
        c.send(content: s.data(using: .utf8), contentContext: ctx, isComplete: true, completion: .contentProcessed { _ in })
    }
    var nombre: Int { clients.count }
}

// ---------------------------------------------------------------- état de la bulle
final class Classe: ObservableObject {
    static let seuil = 3                                    // à partir de 3 mains ou 3 messages : une seule liste
    @Published var active = false
    @Published var mains: [Personne] = []
    @Published var paroles: [Personne] = []
    @Published var bulles: [Bulle] = []
    @Published var journal: [Evenement] = []                // le plus récent en premier
    @Published var ouvert = false
    @Published var filtre: Genre?
    @Published var nonLus = 0
    @Published var titre = ""
    let liaison = Liaison()
    var survol: UUID?
    private var source: NWConnection?
    private var idClasse = ""
    private var finParole: [String: Date] = [:]
    private var dites: [String: Date] = [:]
    private var recentes: [String: Date] = [:]
    private var exemple = false, finExemple = Date()

    init() {
        liaison.recu = { [weak self] c, m in self?.traiter(c, m) }
        liaison.parti = { [weak self] c in guard let s = self, s.source === c else { return }; s.source = nil; if !s.exemple { s.ranger() } }
        liaison.demarrer()
        let t = Timer(timeInterval: 0.25, repeats: true) { [weak self] _ in self?.battre() }
        RunLoop.main.add(t, forMode: .common)
    }

    var visible: Bool { active || !bulles.isEmpty || ouvert }
    func recente(_ cle: String) -> Bool { recentes[cle].map { Date().timeIntervalSince($0) < 10 } ?? false }

    func ranger() {
        active = false; exemple = false; ouvert = false; nonLus = 0
        mains = []; paroles = []; bulles = []; finParole = [:]
    }

    private func gens(_ m: Message, _ p: String) -> [Personne] {
        let ids = m[p + "i"] ?? [], noms = m[p + "n"] ?? [], teintes = m[p + "c"] ?? []
        return zip(ids, noms).enumerated().map { i, x in Personne(id: x.0, nom: net(x.1, 80), couleur: i < teintes.count ? teintes[i] : "") }
    }

    private func traiter(_ c: NWConnection, _ m: Message) {
        func un(_ k: String) -> String { m[k]?.first ?? "" }
        switch un("t") {
        case "classe":
            if un("id") != idClasse { idClasse = un("id"); journal = []; dites = [:] }
            titre = net(un("nom"), 60)
        case "etat":
            let oui = un("actif") == "1"
            if exemple { if !oui { return }; journal = []; ranger() }
            if !oui, let s = source, s !== c { return }     // une autre salle, à l'arrière-plan
            source = c
            let parlent = gens(m, "p")
            parlent.forEach(parole)
            if !oui { ranger(); return }
            active = true
            mains = gens(m, "m")
            for p in parlent { finParole[p.id] = .distantFuture; if !paroles.contains(where: { $0.id == p.id }) { paroles.append(p) } }
            for p in paroles where finParole[p.id] == .distantFuture && !parlent.contains(where: { $0.id == p.id }) { finParole[p.id] = Date().addingTimeInterval(2.5) }
            mainsChangees()
        case "alerte":
            guard let g = Genre(rawValue: un("g")) else { return }
            let e = Evenement(genre: g, cle: un("id"), nom: net(un("nom"), 80), couleur: un("c"), texte: net(un("x"), 280))
            if g == .main || g == .message { noter(e) }
            if un("force") == "1" || (active && un("vu") != "1") { montrer(e) }
        default: break
        }
    }

    private func noter(_ e: Evenement) { journal.insert(e, at: 0); if journal.count > 300 { journal.removeLast() } }
    private func parole(_ p: Personne) {
        if dites[p.id].map({ Date().timeIntervalSince($0) > 45 }) ?? true {
            noter(Evenement(genre: .parole, cle: p.id, nom: p.nom, couleur: p.couleur, texte: "a pris la parole"))
        }
        dites[p.id] = Date()
    }
    private func mainsChangees() {
        bulles.removeAll { b in b.genre == .main && (b.groupe ? mains.isEmpty : !mains.contains { $0.id == b.evenements.last?.cle }) }
    }

    func montrer(_ e: Evenement) {
        recentes[e.cle] = Date()
        if ouvert { return }                                // l'historique est ouvert : tout s'y ajoute déjà
        if e.genre == .message { nonLus += 1 }
        let duree = e.genre == .main ? 10 : min(14, 7 + Double(e.texte.count) / 25)
        if e.genre == .main || e.genre == .message {
            if let i = bulles.firstIndex(where: { $0.genre == e.genre && $0.groupe }) {
                bulles[i].evenements.append(e); bulles[i].fin = Date().addingTimeInterval(15); return
            }
            bulles.removeAll { $0.genre == e.genre && $0.evenements.last?.cle == e.cle }
            let seules = bulles.filter { $0.genre == e.genre }
            if (e.genre == .main ? mains.count : seules.count + 1) >= Classe.seuil {
                bulles.removeAll { $0.genre == e.genre }
                bulles.append(Bulle(genre: e.genre, groupe: true, evenements: seules.flatMap(\.evenements) + [e], fin: Date().addingTimeInterval(15)))
                return
            }
        }
        bulles.append(Bulle(genre: e.genre, groupe: false, evenements: [e], fin: Date().addingTimeInterval(duree)))
    }

    func baisser(_ id: String) {
        if exemple { mains.removeAll { $0.id == id }; mainsChangees(); return }
        if let s = source { liaison.envoyer(s, "t=baisser&id=" + (id.addingPercentEncoding(withAllowedCharacters: .alphanumerics) ?? "")) }
        bulles.removeAll { $0.genre == .main && !$0.groupe && $0.evenements.last?.cle == id }
    }
    func fermer(_ b: Bulle) { bulles.removeAll { $0.id == b.id } }
    func basculer() { ouvert.toggle(); bulles = []; filtre = nil; if ouvert { nonLus = 0 } }

    private func battre() {
        guard visible else { return }
        let t = Date()
        if bulles.contains(where: { $0.fin < t && $0.id != survol }) { bulles.removeAll { $0.fin < t && $0.id != survol } }
        if paroles.contains(where: { (finParole[$0.id] ?? t) <= t }) { paroles.removeAll { (finParole[$0.id] ?? t) <= t } }
        if exemple && !ouvert && t > finExemple { journal = []; ranger() }
    }

    func montrerExemple() {
        if active && !exemple { return }
        ranger(); journal = []; exemple = true; active = true; finExemple = Date().addingTimeInterval(40)
        let qui = [("ex1", "KOUAMÉ Awa", "#7B1FA2"), ("ex2", "TRAORÉ Issa", "#AD1457"), ("ex3", "N'GUESSAN Kouadio", "#4527A0"), ("ex4", "KONÉ Fatou", "#00695C")]
        mains = qui.map { Personne(id: $0.0, nom: $0.1, couleur: $0.2) }
        let v = Personne(id: "ex5", nom: "YAO Serge", couleur: "#0277BD")
        paroles = [v]; finParole[v.id] = Date().addingTimeInterval(12); dites = [:]; parole(v)
        for q in qui { let e = Evenement(genre: .main, cle: q.0, nom: q.1, couleur: q.2, texte: "a levé la main"); noter(e); montrer(e) }
        for (i, d) in [("KONÉ Fatou", "#00695C", "Bonjour Monsieur"), ("YAO Serge", "#0277BD", "Pouvez-vous reprendre la deuxième formule ?"), ("KOUAMÉ Awa", "#7B1FA2", "On vous entend très bien.")].enumerated() {
            let e = Evenement(genre: .message, cle: "exm\(i)", nom: d.0, couleur: d.1, texte: d.2); noter(e); montrer(e)
        }
    }
    var reliee: Bool { liaison.nombre > 0 }
}

// ---------------------------------------------------------------- dessin (couleurs de BigBlueButton)
extension Color {
    init(hex: String) {
        let v = UInt32(hex.dropFirst(), radix: 16)
        let n = hex.count == 7 && hex.hasPrefix("#") ? (v ?? 0x0F70D7) : 0x0F70D7
        self.init(.sRGB, red: Double(n >> 16 & 255) / 255, green: Double(n >> 8 & 255) / 255, blue: Double(n & 255) / 255)
    }
    static let nuit = Color(hex: "#06172A"), gris = Color(hex: "#4E5A66"), bleu = Color(hex: "#0F70D7"), sarcelle = Color(hex: "#008081"), rouge = Color(hex: "#DF2721")
}
func symbole(_ g: Genre) -> String { switch g { case .main: return "hand.raised.fill"; case .message: return "bubble.left.fill"; case .parole: return "mic.fill"; case .info: return "checkmark" } }
func initiales(_ n: String) -> String {
    let m = n.split(whereSeparator: { " -.".contains($0) })
    return (m.count > 1 ? String(m[0].prefix(1) + m[1].prefix(1)) : String((m.first ?? "?").prefix(2))).uppercased()
}

struct Rond: View {
    let nom: String, couleur: String, taille: CGFloat
    var body: some View {
        Text(initiales(nom)).font(.system(size: taille * 0.38, weight: .semibold)).foregroundColor(.white)
            .frame(width: taille, height: taille).background(Circle().fill(Color(hex: couleur)))
    }
}
struct Signe: View {
    let nom: String, fond: Color, taille: CGFloat
    var body: some View { Image(systemName: nom).font(.system(size: taille * 0.48, weight: .semibold)).foregroundColor(.white).frame(width: taille, height: taille).background(Circle().fill(fond)) }
}
struct BoutonBaisser: View {
    let nom: String, action: () -> Void
    var body: some View {
        Button(action: action) { Text("Baisser").font(.system(size: 13, weight: .semibold)).foregroundColor(.white).padding(.horizontal, 11).padding(.vertical, 5).background(RoundedRectangle(cornerRadius: 4).fill(Color.bleu)) }
            .buttonStyle(.plain).help("Baisser la main de \(nom)")
    }
}
struct Croix: View {
    let action: () -> Void
    var body: some View { Button(action: action) { Image(systemName: "xmark").font(.system(size: 11, weight: .medium)).foregroundColor(.gris).frame(width: 26, height: 26).contentShape(Rectangle()) }.buttonStyle(.plain).help("Fermer") }
}
struct Carte<C: View>: View {
    @ViewBuilder let contenu: C
    var body: some View {
        contenu.frame(width: 440).background(RoundedRectangle(cornerRadius: 8).fill(Color.white).shadow(color: .black.opacity(0.28), radius: 6, y: 2))
            .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(Color(hex: "#DCE4EC")))
    }
}
struct Entete: View {
    let signe: String, texte: String, fond: Color, fermer: () -> Void
    var body: some View {
        HStack(spacing: 8) { Signe(nom: signe, fond: fond, taille: 26); Text(texte).font(.system(size: 14.5, weight: .semibold)).foregroundColor(.nuit).lineLimit(1); Spacer(); Croix(action: fermer) }
            .padding(.leading, 14).padding(.trailing, 8).padding(.top, 8).padding(.bottom, 4)
    }
}
struct LignesMains: View {
    @ObservedObject var c: Classe
    var body: some View {
        ForEach(Array(c.mains.enumerated()), id: \.element.id) { i, p in
            HStack(spacing: 9) {
                Text("\(i + 1)").font(.system(size: 12.5)).foregroundColor(.gris).frame(width: 16, alignment: .leading)
                Rond(nom: p.nom, couleur: p.couleur, taille: 26)
                Text(p.nom).font(.system(size: 13.5, weight: .semibold)).foregroundColor(.nuit).lineLimit(1)
                Spacer(minLength: 8)
                BoutonBaisser(nom: p.nom) { c.baisser(p.id) }
            }.padding(.horizontal, 8).frame(height: 38).background(RoundedRectangle(cornerRadius: 5).fill(c.recente(p.id) ? Color(hex: "#E5F0FB") : .clear))
        }
    }
}
struct Ligne: View {
    let e: Evenement, signe: Bool, neuve: Bool
    static let h: DateFormatter = { let f = DateFormatter(); f.dateFormat = "HH'h'mm"; return f }()
    var body: some View {
        HStack(alignment: .top, spacing: 9) {
            Rond(nom: e.nom, couleur: e.couleur, taille: 26)
            VStack(alignment: .leading, spacing: 1) {
                Text(e.nom).font(.system(size: 13, weight: .semibold)).foregroundColor(.nuit).lineLimit(1)
                Text(e.texte).font(.system(size: 13)).foregroundColor(.gris).fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 8)
            HStack(spacing: 5) {
                if signe { Image(systemName: symbole(e.genre)).font(.system(size: 11)).foregroundColor(e.genre == .main ? .bleu : .sarcelle) }
                Text(Ligne.h.string(from: e.heure)).font(.system(size: 12)).foregroundColor(.gris)
            }.padding(.top, 1)
        }.padding(.horizontal, 8).padding(.vertical, 5).background(RoundedRectangle(cornerRadius: 5).fill(neuve ? Color(hex: "#E5F0FB") : .clear))
    }
}
/// Hauteur du contenu, défilement au-delà du maximum.
struct Defilant<C: View>: View {
    let max: CGFloat, bas: Bool
    @ViewBuilder let contenu: C
    @State private var haut: CGFloat = 40
    var body: some View {
        ScrollViewReader { r in
            ScrollView { VStack(alignment: .leading, spacing: 0) { contenu; Color.clear.frame(height: 1).id("fin") }
                .background(GeometryReader { g in Color.clear.onAppear { haut = g.size.height }.onChange(of: g.size.height) { haut = $0; if bas { r.scrollTo("fin", anchor: .bottom) } } })
            }.frame(height: min(haut, max)).onAppear { if bas { DispatchQueue.main.async { r.scrollTo("fin", anchor: .bottom) } } }
        }.padding(.horizontal, 6).padding(.bottom, 8)
    }
}
struct VueBulle: View {
    @ObservedObject var c: Classe
    let b: Bulle
    var body: some View {
        Carte {
            if b.groupe {
                VStack(spacing: 0) {
                    if b.genre == .main {
                        Entete(signe: symbole(.main), texte: "\(c.mains.count) main\(c.mains.count > 1 ? "s" : "") levée\(c.mains.count > 1 ? "s" : "")", fond: .bleu) { c.fermer(b) }
                        Defilant(max: 247, bas: true) { LignesMains(c: c) }
                    } else {
                        Entete(signe: symbole(.message), texte: "\(b.evenements.count) nouveaux messages", fond: .sarcelle) { c.fermer(b) }
                        Defilant(max: 247, bas: true) { ForEach(b.evenements) { Ligne(e: $0, signe: false, neuve: c.recente($0.cle)) } }
                    }
                }
            } else if let e = b.evenements.last {
                HStack(spacing: 10) {
                    Rond(nom: e.nom, couleur: e.couleur, taille: 36).overlay(Signe(nom: symbole(e.genre), fond: e.genre == .main ? .bleu : .sarcelle, taille: 18).overlay(Circle().strokeBorder(.white, lineWidth: 1.5)).offset(x: 5, y: 4), alignment: .bottomTrailing)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(e.nom).font(.system(size: 14, weight: .semibold)).foregroundColor(.nuit).lineLimit(1)
                        Text(e.genre == .main ? "a levé la main" : e.texte).font(.system(size: 13)).foregroundColor(.gris).lineLimit(3).fixedSize(horizontal: false, vertical: true)
                    }.padding(.leading, 2)
                    Spacer(minLength: 6)
                    if e.genre == .main { BoutonBaisser(nom: e.nom) { c.baisser(e.cle) } }
                    Croix { c.fermer(b) }
                }.padding(.leading, 12).padding(.trailing, 6).padding(.vertical, 10)
            }
        }.onHover { c.survol = $0 ? b.id : (c.survol == b.id ? nil : c.survol) }
    }
}
struct Historique: View {
    @ObservedObject var c: Classe
    var body: some View {
        let l = c.journal.filter { c.filtre == nil || $0.genre == c.filtre }
        let mains = !c.mains.isEmpty && (c.filtre == nil || c.filtre == .main)
        Carte {
            VStack(alignment: .leading, spacing: 0) {
                Entete(signe: "person.2.fill", texte: c.titre.isEmpty ? "Classe virtuelle" : c.titre, fond: .bleu) { c.basculer() }
                HStack(spacing: 4) {
                    onglet("Tout", nil); onglet("Mains", .main); onglet("Paroles", .parole); onglet("Messages", .message)
                }.padding(.leading, 12).padding(.bottom, 6)
                Defilant(max: min(420, (NSScreen.main?.frame.height ?? 800) * 0.55), bas: false) {
                    if mains { section(c.mains.count > 1 ? "\(c.mains.count) mains levées en ce moment" : "1 main levée en ce moment"); LignesMains(c: c) }
                    if !l.isEmpty { section("Depuis le début"); ForEach(l) { Ligne(e: $0, signe: true, neuve: false) } }
                    if l.isEmpty && !mains { Text("Rien pour le moment.").font(.system(size: 13)).foregroundColor(.gris).padding(10) }
                }
            }
        }
    }
    func section(_ t: String) -> some View { Text(t).font(.system(size: 12, weight: .semibold)).foregroundColor(.gris).padding(.leading, 8).padding(.top, 6).padding(.bottom, 3) }
    func onglet(_ t: String, _ g: Genre?) -> some View {
        Button { c.filtre = g } label: { Text(t).font(.system(size: 12.5, weight: .semibold)).foregroundColor(c.filtre == g ? .white : .gris).padding(.horizontal, 11).padding(.vertical, 4).background(Capsule().fill(c.filtre == g ? Color.bleu : Color(hex: "#F3F6F9"))) }.buttonStyle(.plain)
    }
}
struct Pastille: View {
    @ObservedObject var c: Classe
    var body: some View {
        HStack(spacing: 0) {
            Signe(nom: "person.2.fill", fond: .bleu, taille: 22)
            if let p = c.mains.first {
                Image(systemName: "hand.raised.fill").font(.system(size: 12)).padding(.leading, 9).padding(.trailing, 5)
                Text(p.nom + (c.mains.count > 1 ? "  +\(c.mains.count - 1)" : "")).font(.system(size: 13.5, weight: .semibold)).lineLimit(1)
            }
            if c.nonLus > 0 {
                HStack(spacing: 4) { Image(systemName: "bubble.left.fill").font(.system(size: 9)); Text(c.nonLus > 99 ? "99+" : "\(c.nonLus)").font(.system(size: 12, weight: .semibold)) }
                    .padding(.horizontal, 7).frame(height: 20).background(Capsule().fill(Color.rouge)).padding(.leading, 9)
            }
            Image(systemName: c.ouvert ? "chevron.up" : "chevron.down").font(.system(size: 9, weight: .bold)).foregroundColor(Color(hex: "#9FB0C2")).padding(.leading, 8).padding(.trailing, 7)
        }.foregroundColor(.white).padding(.horizontal, 4).frame(height: 30).background(Capsule().fill(Color.nuit).shadow(color: .black.opacity(0.3), radius: 4, y: 2))
            .contentShape(Capsule()).help("Toucher pour voir qui est intervenu, glisser pour déplacer")
            .gesture(DragGesture(minimumDistance: 0).onChanged { _ in Fenetre.partagee?.glisser() }.onEnded { _ in if Fenetre.partagee?.lacher() != true { c.basculer() } })
    }
}
struct Racine: View {
    @ObservedObject var c: Classe
    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 8) {
                Pastille(c: c)
                ForEach(c.paroles.prefix(2)) { p in
                    HStack(spacing: 8) { Signe(nom: "mic.fill", fond: .sarcelle, taille: 22); Text(p.nom).font(.system(size: 13.5, weight: .semibold)).foregroundColor(.white).lineLimit(1) }
                        .padding(.leading, 4).padding(.trailing, 13).frame(height: 30).background(Capsule().fill(Color(hex: p.couleur)).shadow(color: .black.opacity(0.3), radius: 4, y: 2)).help("\(p.nom) parle")
                }
            }
            if c.ouvert { Historique(c: c) } else { ForEach(c.bulles) { VueBulle(c: c, b: $0).transition(.move(edge: .top).combined(with: .opacity)) } }
        }.animation(.easeOut(duration: 0.2), value: c.bulles.map(\.id)).padding(.horizontal, 12).padding(.top, 6).padding(.bottom, 14)
            .frame(width: 464, alignment: .top).fixedSize().environment(\.colorScheme, .light)
    }
}

// ---------------------------------------------------------------- fenêtre toujours au premier plan
final class Fenetre: NSPanel {
    static var partagee: Fenetre?
    private var hote: NSHostingView<Racine>!
    private var depart: (souris: CGFloat, x: CGFloat)?, bouge = false
    override var canBecomeKey: Bool { false }

    init(_ c: Classe) {
        super.init(contentRect: NSRect(x: 0, y: 0, width: 464, height: 60), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false; backgroundColor = .clear; hasShadow = false; hidesOnDeactivate = false; isReleasedWhenClosed = false
        level = .screenSaver                                                     // devant les diaporamas en plein écran
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        if env["FOAD_CLASSE_VISIBLE"] == nil { sharingType = .none }             // cachée pendant un partage d'écran, selon la version de macOS
        hote = NSHostingView(rootView: Racine(c: c))
        contentView = hote
        Fenetre.partagee = self
    }
    /// Garde le haut fixe et suit la hauteur du contenu.
    func ajuster(_ visible: Bool) {
        guard visible else { orderOut(nil); return }
        guard let e = NSScreen.screens.first else { return }
        hote.layoutSubtreeIfNeeded()
        let h = max(50, hote.fittingSize.height), zone = e.visibleFrame
        let x = isVisible ? frame.minX : borner((UserDefaults.standard.object(forKey: "bulle_x") as? Double).map { CGFloat($0) } ?? zone.midX - 232)
        let r = NSRect(x: x, y: zone.maxY - h, width: 464, height: h)
        if r != frame { setFrame(r, display: true) }
        if !isVisible { orderFrontRegardless() }
    }
    private func borner(_ x: CGFloat) -> CGFloat {
        let g = NSScreen.screens.map(\.frame.minX).min() ?? 0, d = NSScreen.screens.map(\.frame.maxX).max() ?? 1440
        return max(g - 100, min(x, d - 364))
    }
    func glisser() {
        let m = NSEvent.mouseLocation.x
        guard let d = depart else { depart = (m, frame.minX); bouge = false; return }
        if !bouge && abs(m - d.souris) < 6 { return }
        bouge = true
        setFrameOrigin(NSPoint(x: borner(d.x + m - d.souris), y: frame.minY))
    }
    /// Vrai si la bulle a été déplacée (ce n'était pas un simple toucher).
    func lacher() -> Bool {
        depart = nil
        if bouge { UserDefaults.standard.set(Double(frame.minX), forKey: "bulle_x") }
        return bouge
    }
}

// ---------------------------------------------------------------- application (icône dans la barre des menus)
final class Appli: NSObject, NSApplicationDelegate, NSMenuDelegate {
    let classe = Classe()
    var fenetre: Fenetre!, menu: NSStatusItem!, minuterie: Timer?

    func applicationDidFinishLaunching(_ n: Notification) {
        fenetre = Fenetre(classe)
        let t = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in guard let s = self else { return }; s.fenetre.ajuster(s.classe.visible) }
        RunLoop.main.add(t, forMode: .common); minuterie = t
        menu = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        menu.button?.image = NSImage(systemSymbolName: "hand.raised", accessibilityDescription: "Foad Classe")
        let m = NSMenu(); m.delegate = self; menu.menu = m
        if env["FOAD_CLASSE_VISIBLE"] == nil && !UserDefaults.standard.bool(forKey: "accueil_vu") {
            UserDefaults.standard.set(true, forKey: "accueil_vu")
            try? SMAppService.mainApp.register()                                 // avec l'ouverture de session, modifiable dans le menu
            let a = NSAlert()
            a.messageText = "La bulle de la classe virtuelle est prête"
            a.informativeText = "Quand vous réduisez BigBlueButton, une petite bulle en haut de l'écran vous dit qui lève la main, qui parle et qui vous écrit.\n\nUtilisez Google Chrome ou Microsoft Edge pour vos classes. Si le navigateur demande l'accès aux applications de cet appareil, choisissez « Autoriser ».\n\nLe petit symbole de main, dans la barre des menus, permet de voir un exemple ou de quitter."
            a.addButton(withTitle: "Voir un exemple"); a.addButton(withTitle: "Fermer")
            NSApp.activate(ignoringOtherApps: true)
            if a.runModal() == .alertFirstButtonReturn { classe.montrerExemple() }
        }
        if CommandLine.arguments.contains("--exemple") { classe.montrerExemple() }
    }
    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        m.addItem(withTitle: classe.reliee ? "Classe reliée" : "Aucune classe ouverte", action: nil, keyEquivalent: "")
        m.addItem(.separator())
        m.addItem(withTitle: "Voir un exemple", action: #selector(exemple), keyEquivalent: "").target = self
        let s = m.addItem(withTitle: "Ouvrir avec la session", action: #selector(session), keyEquivalent: "")
        s.target = self; s.state = SMAppService.mainApp.status == .enabled ? .on : .off
        m.addItem(.separator())
        m.addItem(withTitle: "Foad Classe \(versionApp), Armando ANZAN", action: nil, keyEquivalent: "")
        m.addItem(withTitle: "Quitter", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
    }
    @objc func exemple() { classe.montrerExemple() }
    @objc func session() { if SMAppService.mainApp.status == .enabled { try? SMAppService.mainApp.unregister() } else { try? SMAppService.mainApp.register() } }
}

let app = NSApplication.shared
let appli = Appli()
app.delegate = appli
app.setActivationPolicy(.accessory)
app.run()
