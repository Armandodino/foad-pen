import { Main, Parole, Message, encoder, couleur, initiales } from './commun';

const ADRESSE = 'ws://127.0.0.1:47615';       // Foad Pen, sur le PC de l'enseignant
const PAUSE_PAROLE = 45_000;                  // notifications Windows : pas plus d'une annonce par étudiant toutes les 45 s
const CLE = 'ujlog-alertes-ecran';

type Genre = 'main' | 'message' | 'parole' | 'info';
interface Alerte { genre: Genre; id: string; nom: string; couleur?: string; texte: string }

/** L'enseignant ne regarde plus la classe : page réduite, cachée, ou autre logiciel au premier plan. */
const ailleurs = () => document.hidden || !document.hasFocus();

async function autorisationLocale(): Promise<string> {
  for (const name of ['loopback-network', 'local-network-access']) {
    try { return (await navigator.permissions.query({ name: name as PermissionName })).state; } catch { /* nom inconnu de ce navigateur */ }
  }
  return 'granted';                           // navigateurs sans cette protection
}

/** Bulles sur l'écran : par Foad Pen s'il est ouvert, sinon par les notifications de Windows. */
export class Alertes {
  surBaisser: ((id: string) => void) | null = null;
  actives = (() => { try { return localStorage.getItem(CLE) !== '0'; } catch { return true; } })();
  private ws: WebSocket | null = null;
  private prete = false;
  private finie = false;
  private essais = 0;
  private minuterie = 0;
  private veille = 0;
  private dernierEtat = '';
  private etatEnvoye = 0;
  private mains: Main[] = [];
  private paroles: Parole[] = [];
  private vusMains: Set<string> | null = null;
  private vusMessages: Set<string> | null = null;
  private classe = { id: '', nom: '' };
  private dites = new Map<string, number>();

  demarrer(): void {
    window.addEventListener('focus', this.etat); window.addEventListener('blur', this.etat);
    document.addEventListener('visibilitychange', this.etat);
    document.addEventListener('pointerdown', this.clic, true);
    this.veille = window.setInterval(this.etat, 1000);
    if (this.actives) autorisationLocale().then((e) => { if (e === 'granted') this.connecter(); });
  }

  arreter(): void {
    this.finie = true;
    window.removeEventListener('focus', this.etat); window.removeEventListener('blur', this.etat);
    document.removeEventListener('visibilitychange', this.etat);
    document.removeEventListener('pointerdown', this.clic, true);
    window.clearInterval(this.veille); window.clearTimeout(this.minuterie);
    this.ws?.close();
  }

  basculer(): boolean {
    this.actives = !this.actives;
    try { localStorage.setItem(CLE, this.actives ? '1' : '0'); } catch { /* rien */ }
    if (!this.actives) { this.dernierEtat = ''; this.envoyer([['t', 'etat'], ['actif', '0']]); } else { this.connecter(); this.etat(); }
    return this.actives;
  }

  /** Le navigateur ne pose ses questions qu'après un geste : on profite du premier clic de l'enseignant dans la classe. */
  private clic = () => {
    if (!this.actives) return;
    if (!this.ws && !this.essais) { this.connecter(); return; }
    if (!this.prete && this.essais > 0 && 'Notification' in window && Notification.permission === 'default') Notification.requestPermission();
  };

  private connecter(): void {
    if (this.finie || this.ws) return;
    let ouvert = false;
    let ws: WebSocket;
    try { ws = new WebSocket(ADRESSE); } catch { this.essais += 1; return; }
    this.ws = ws;
    ws.onopen = () => { ouvert = true; this.prete = true; this.dernierEtat = ''; this.presenter(); this.etat(); };
    ws.onmessage = (e) => {
      const m = new URLSearchParams(String(e.data));
      const id = m.get('id');
      if (m.get('t') === 'baisser' && id && this.mains.some((x) => x.id === id)) this.surBaisser?.(id);
    };
    ws.onclose = () => {
      this.ws = null; this.prete = false; this.essais += 1;
      if (!this.finie) this.minuterie = window.setTimeout(() => { if (this.actives) this.connecter(); }, ouvert ? 3000 : 30_000);
    };
  }

  majClasse(id: string, nom: string): void { this.classe = { id, nom }; this.presenter(); }
  private presenter(): void { if (this.classe.id) this.envoyer([['t', 'classe'], ['id', this.classe.id], ['nom', this.classe.nom]]); }

  private envoyer(c: [string, string][]): void { if (this.prete) this.ws?.send(encoder(c)); }

  /** Situation du moment (mains levées, qui parle), envoyée quand elle change et toutes les 20 s. */
  private etat = () => {
    if (!this.prete || !this.actives) return;
    const c: [string, string][] = [['t', 'etat'], ['actif', ailleurs() ? '1' : '0']];
    this.mains.slice(0, 30).forEach((m) => c.push(['mi', m.id], ['mn', m.nom], ['mc', couleur(m.couleur)]));
    this.paroles.slice(0, 5).forEach((p) => c.push(['pi', p.id], ['pn', p.nom], ['pc', couleur(p.couleur)]));
    const s = encoder(c); const t = Date.now();
    if (s === this.dernierEtat && t - this.etatEnvoye < 20_000) return;
    this.dernierEtat = s; this.etatEnvoye = t;
    this.ws?.send(s);
  };

  majMains(l: Main[]): void {
    const avant = this.vusMains;
    this.vusMains = new Set(l.map((m) => m.id));
    this.mains = l;
    this.etat();
    if (avant) l.filter((m) => !avant.has(m.id)).forEach((m) => this.montrer({ genre: 'main', id: m.id, nom: m.nom, couleur: m.couleur, texte: 'a levé la main' }));
  }

  majParoles(l: Parole[]): void {
    this.paroles = l;
    this.etat();
    if (this.prete) return;                   // Foad Pen affiche en continu celui qui parle
    const t = Date.now();
    l.forEach((p) => {
      if (t - (this.dites.get(p.id) || 0) > PAUSE_PAROLE) this.montrer({ genre: 'parole', id: p.id, nom: p.nom, couleur: p.couleur, texte: 'prend la parole' });
      this.dites.set(p.id, t);
    });
  }

  majMessages(l: Message[]): void {
    const premier = !this.vusMessages;
    this.vusMessages = this.vusMessages || new Set();
    l.forEach((m) => {
      if (this.vusMessages!.has(m.id)) return;
      this.vusMessages!.add(m.id);
      if (!premier && !m.moi && m.texte) this.montrer({ genre: 'message', id: m.id, nom: m.nom, couleur: m.couleur, texte: m.texte });
    });
  }

  montrer(a: Alerte, force = false): void {
    if (!this.actives) return;
    const vu = !force && !ailleurs();         // il regarde la classe : à noter dans l'historique, sans bulle
    if (this.prete) {
      this.envoyer([['t', 'alerte'], ['g', a.genre], ['id', a.id], ['nom', a.nom], ['c', couleur(a.couleur)], ['x', a.texte], ['force', force ? '1' : '0'], ['vu', vu ? '1' : '0']]);
      return;
    }
    if (vu) return;
    if (!('Notification' in window) || Notification.permission !== 'granted') return;
    try {
      const n = new Notification(a.genre === 'message' ? a.nom : `${a.nom} ${a.texte}`, {
        body: a.genre === 'message' ? a.texte : '', tag: `${a.genre}-${a.id}`, icon: avatar(a), silent: true,
      });
      n.onclick = () => { window.focus(); n.close(); };
      window.setTimeout(() => n.close(), 9000);
    } catch { /* téléphone : pas de notification depuis la page */ }
  }
}

function avatar(a: Alerte): string | undefined {
  const c = document.createElement('canvas'); c.width = 96; c.height = 96;
  const x = c.getContext('2d'); if (!x) return undefined;
  x.fillStyle = couleur(a.couleur); x.beginPath(); x.arc(48, 48, 48, 0, Math.PI * 2); x.fill();
  x.fillStyle = '#fff'; x.font = '600 38px "Segoe UI",sans-serif'; x.textAlign = 'center'; x.textBaseline = 'middle';
  x.fillText(initiales(a.nom), 48, 51);
  return c.toDataURL('image/png');
}
