// Essai du stylo sur un vrai Mac : vraie souris (cliclick), vraies touches, photos de l'écran.
const http = require('http'), fs = require('fs'), path = require('path'), crypto = require('crypto'), { execFileSync, spawn } = require('child_process');
const { chromium } = require('playwright-core');
const S = path.join(__dirname, 'sortie'), APP = '/tmp/inst/Foad Pen.app', D = '/tmp/foad-bureau';
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
let rate = 0; const verifier = (ok, t) => { console.log((ok ? 'OK    ' : 'ECHEC ') + t); if (!ok) rate++; };
const photo = (n) => execFileSync('screencapture', ['-x', '-C', path.join(S, n)]);
const cli = (...a) => execFileSync('cliclick', ['-w', '15', ...a], { encoding: 'utf8' });
const jxa = (s) => execFileSync('osascript', ['-l', 'JavaScript', '-e', s], { encoding: 'utf8' }).trim();
const dire = (c) => jxa(`ObjC.import('Foundation');$.NSDistributedNotificationCenter.defaultCenter.postNotificationNameObjectUserInfoDeliverImmediately('foadpen.essai',${JSON.stringify(c)},$(),true)`);
let sortie = '', n = 0;
const etat = async () => { const m = 'n' + ++n; dire('etat::' + m); for (let i = 0; i < 40; i++) { const l = sortie.split('\n').find((x) => x.startsWith('ETAT ' + m + ' ')); if (l) return Object.fromEntries([...l.matchAll(/(\w+)=(\S+)/g)].map((x) => [x[1], x[2]])); await attendre(100); } console.log('pas de réponse'); return {}; };
const tracer = (pts) => cli('dd:' + pts[0].map(Math.round), ...pts.slice(1).map((p) => 'dm:' + p.map(Math.round)), 'du:' + pts.at(-1).map(Math.round));
const touche = (c) => jxa(`ObjC.import('CoreGraphics');for(const b of [true,false]){$.CGEventPost(0,$.CGEventCreateKeyboardEvent($(),${c},b));delay(0.05)}`);
const vague = (x, y, l, h, k = 26) => Array.from({ length: k + 1 }, (_, i) => [x + (l * i) / k, y + h * Math.sin((i / k) * Math.PI * 4)]);
(async () => {
  execFileSync('mkdir', ['-p', '/tmp/inst', D]); execFileSync('ditto', [path.join(S, 'Foad Pen.app'), APP]);
  const zip = path.join(S, 'FoadPen_Mac.zip'), sha = crypto.createHash('sha256').update(fs.readFileSync(zip)).digest('hex'); let maj = false;
  http.createServer((q, s) => { if (q.url === '/version_mac.txt') { s.writeHead(maj ? 200 : 404); s.end(`version=9.9.0\nurl=http://127.0.0.1:8770/a.zip\nsha256=${sha}\nnotes=Essai : la mise à jour s'annonce en bas de l'écran.\n`); } else if (q.url === '/a.zip') { s.writeHead(200, { 'Content-Length': fs.statSync(zip).size }); fs.createReadStream(zip).pipe(s); } else { s.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); s.end('<body style="font:28px Helvetica;margin:60px;background:#fff" onmousedown="window.n=(window.n||0)+1"><h1>Cours d\'hydrologie</h1><p>Le bassin versant reçoit la pluie P, une partie ruisselle.</p><p>Le coefficient de ruissellement compare la lame ruisselée à la pluie.</p>'); } }).listen(8770, '127.0.0.1');
  const nav = await chromium.launch({ channel: 'chrome', headless: false, args: ['--start-maximized'] }), page = await (await nav.newContext({ viewport: null })).newPage(); await page.goto('http://127.0.0.1:8770/'); await attendre(1500);
  const p = spawn(APP + '/Contents/MacOS/FoadPen', [], { env: { ...process.env, FOAD_CLASSE_VISIBLE: '1', FOAD_PEN_ESSAI: '1', FOAD_PEN_DOSSIER: D, FOAD_PEN_MAJ: 'http://127.0.0.1:8770/version_mac.txt' } });
  p.stdout.on('data', (d) => { sortie += d; }); p.stderr.on('data', (d) => process.stdout.write('app: ' + d)); p.on('exit', (c, s) => console.log('application fermée', c, s));
  await attendre(4000); let e = await etat(); console.log(JSON.stringify(e)); verifier(e.souris === 'true' && e.refuses === '[]', 'démarrage en mode souris, raccourcis tous posés'); photo('p01-barre.png');
  const { width: L, height: H } = JSON.parse(jxa('ObjC.import("AppKit"); JSON.stringify($.NSScreen.mainScreen.frame.size)')); console.log('écran', L, H);

  cli('c:300,400'); await attendre(300); const avant = await page.evaluate(() => window.n || 0); verifier(avant === 1, 'mode souris : le clic va à l\'application du dessous');
  cli('kd:ctrl,shift', 't:d', 'ku:ctrl,shift'); await attendre(500); e = await etat(); verifier(e.souris === 'false' && e.outil === 'stylo', 'raccourci Ctrl+Maj+D : stylo'); if (e.souris !== 'false') dire('outil::stylo');
  tracer(vague(120, 330, 380, 26)); await attendre(300); e = await etat(); verifier(e.traits === '1', 'un trait au stylo'); verifier(await page.evaluate(() => window.n || 0) === avant, 'mode dessin : le clic ne traverse pas');
  dire('teinte::#FFE53935'); dire('taille::10'); await attendre(200); tracer(vague(120, 420, 380, 10)); photo('p02-stylo.png'); for (const v of [1, 2, 0]) { dire('curseur::' + v); await attendre(200); cli('m:510,425', 'm:500,420'); await attendre(300); photo(`p02-curseur-${v}.png`); }
  dire('outil::surligneur'); dire('teinte::#FFFDD835'); dire('outil::surligneur'); dire('taille::5'); await attendre(200); tracer([[70, 208], [200, 207], [330, 209], [470, 208]]);
  dire('outil::fleche'); dire('teinte::#FF1E88E5'); dire('outil::fleche'); await attendre(200); tracer([[560, 440], [620, 380], [700, 330]]); dire('outil::ellipse'); await attendre(150); tracer([[540, 460], [600, 500], [720, 560]]); dire('outil::pointilles'); await attendre(150); tracer([[120, 500], [300, 505], [480, 500]]);
  dire('outil::texte'); await attendre(300); cli('c:130,560'); await attendre(400); cli('t:Debit de crue'); await attendre(300); e = await etat(); verifier(e.saisie === 'true', 'saisie d\'un texte en cours'); photo('p03-saisie.png'); touche(36); await attendre(400);
  e = await etat(); verifier(e.traits === '6' && e.elements === '1' && e.saisie === 'false', `six traits et un texte (${e.traits}, ${e.elements})`); photo('p04-outils.png');
  dire('outil::gomme'); await attendre(200); tracer([[300, 290], [300, 360], [300, 450]]); await attendre(200); photo('p05-gomme.png'); dire('raccourci::z'); await attendre(200);
  dire('outil::laser'); await attendre(200); tracer(vague(560, 250, 200, 14)); photo('p06-laser.png'); await attendre(2000); e = await etat(); verifier(e.traits === '6', 'le laser ne laisse rien, l\'annulation rend les traits');
  dire('outil::selection'); await attendre(200); const c = [630, 460], cercle = Array.from({ length: 30 }, (_, i) => [c[0] + 150 * Math.cos(i / 30 * 6.28 - 1.5), c[1] + 160 * Math.sin(i / 30 * 6.28 - 1.5)]);
  tracer([...cercle.slice(0, 26)]); await attendre(300); e = await etat(); verifier(e.selection === '2', `lasso : deux formes choisies (${e.selection})`); photo('p07-selection.png'); tracer([c, [c[0] + 40, c[1] + 30], [c[0] + 90, c[1] + 60]]); await attendre(200); photo('p08-deplacee.png');
  dire('schema::0'); await attendre(500); photo('p09-schema.png');
  dire('page::2'); dire('fond::3'); dire('outil::repere'); dire('teinte::#FF000000'); dire('outil::repere'); await attendre(300); tracer([[120, 560], [300, 400], [480, 300]]);
  dire('teinte::#FF3949AB'); await attendre(100); dire('math::\\bar{P} = \\frac{\\sum_{i=1}^{n} A_i P_i}{\\sum_{i=1}^{n} A_i}'); await attendre(500); photo('p10-tableau.png'); e = await etat(); verifier(e.tableau === 'true' && e.page === '2' && e.traits === '1' && e.elements === '1', 'tableau page 2, repère et formule');
  for (const v of ['formes', 'maths', 'schemas', 'tableau', 'cours', 'couleurs']) { dire('volet::' + v); await attendre(v === 'maths' || v === 'schemas' ? 1800 : 700); photo(`p11-volet-${v}.png`); }
  dire('volet::'); dire('editeur::Q = \\frac{V}{t}'); await attendre(2500); cli('t:2'); await attendre(400); photo('p12-editeur.png'); touche(36); await attendre(700); e = await etat(); verifier(e.elements === '2', 'formule tapée dans l\'éditeur et posée');
  dire('aide'); await attendre(900); photo('p13-aide.png'); touche(53); await attendre(400); 
  dire(`enregistrer::${D}/essai.foadpen`); await attendre(400); const f = fs.readFileSync(D + '/essai.foadpen', 'utf8'); verifier((f.match(/^TR\|/gm) || []).length === 7 && (f.match(/^EL\|/gm) || []).length === 4, 'cours enregistré : 7 traits, 4 éléments'); fs.copyFileSync(D + '/essai.foadpen', S + '/essai.foadpen');
  dire('nouveau'); await attendre(300); dire(`ouvrir::${D}/essai.foadpen`); await attendre(600); dire('page::2'); await attendre(300); e = await etat(); verifier(e.traits === '1' && e.elements === '2', 'cours rouvert à l\'identique'); photo('p14-rouvert.png');
  dire(`ouvrir::${path.join(__dirname, '../tests/cours/windows.foadpen')}`); await attendre(700); dire('page::2'); await attendre(300); e = await etat(); photo('p14b-cours-windows.png'); verifier(e.traits === '17' && e.elements === '2', `cours enregistré sous Windows relu sur Mac (${e.traits}, ${e.elements})`); dire(`ouvrir::${D}/essai.foadpen`); await attendre(500); dire('page::2'); await attendre(200);
  dire('raccourci::p'); await attendre(1200); dire('exporter'); await attendre(900); verifier(fs.readdirSync(D + '/Captures').length === 1, 'capture enregistrée'); const x = fs.readdirSync(D + '/Cours').flatMap((d) => fs.readdirSync(D + '/Cours/' + d)); verifier(x.length === 1 && x[0] === 'page_02.png', 'page exportée en image'); if (x.length) fs.copyFileSync(D + '/Cours/' + fs.readdirSync(D + '/Cours')[0] + '/page_02.png', S + '/p15-export.png');
  dire('raccourci::b'); await attendre(200); dire('raccourci::u'); dire('raccourci::j'); cli('m:500,330'); await attendre(400); photo('p16-projecteur.png'); dire('raccourci::u'); dire('raccourci::j'); dire('souris'); dire('retracter'); await attendre(700); photo('p17-onglet.png');
  e = await etat(); const [bx, by, bw, bh] = [e.barre, ...sortie.split('ETAT n' + n)[1].match(/barre=\(([^)]*)\)/)[1].split(',')].slice(1).map(Number); cli(`c:${Math.round(bx + bw - 35)},${Math.round(H - by - bh / 2)}`); await attendre(700); e = await etat(); verifier(e.onglet === 'false', 'un toucher sur l\'onglet rouvre la barre'); photo('p18-rouverte.png');
  maj = true; p.kill(); await attendre(1500);
  // mise à jour : annonce toute seule, un clic, remplacement et relance
  const inode = fs.statSync(APP).ino; sortie = ''; const q = spawn(APP + '/Contents/MacOS/FoadPen', [], { env: { ...process.env, FOAD_CLASSE_VISIBLE: '1', FOAD_PEN_ESSAI: '1', FOAD_PEN_DOSSIER: D, FOAD_PEN_MAJ: 'http://127.0.0.1:8770/version_mac.txt' } }); q.stdout.on('data', (d) => { sortie += d; });
  await attendre(6000); e = await etat(); verifier(e.traits === '6', 'les annotations de l\'écran sont reprises au lancement suivant'); photo('p19-maj.png'); dire('installer'); await attendre(9000); verifier(fs.statSync(APP).ino !== inode && !fs.existsSync(APP + '.ancienne'), 'mise à jour en un clic : application remplacée');
  const vivants = execFileSync('sh', ['-c', 'pgrep -f "/tmp/inst/Foad Pen.app" || true'], { encoding: 'utf8' }).trim().split('\n').filter(Boolean); verifier(vivants.length >= 1 && !vivants.includes(String(q.pid)), 'Foad Pen relancé après la mise à jour'); photo('p20-accueil.png');
  execFileSync('sh', ['-c', 'pkill -f "/tmp/inst/Foad Pen.app" || true']); await nav.close(); console.log(rate ? rate + ' échec(s)' : 'Tout est passé'); process.exit(rate ? 1 : 0);
})().catch((e) => { console.error(e); try { photo('p99-erreur.png'); } catch {} process.exit(1); });
