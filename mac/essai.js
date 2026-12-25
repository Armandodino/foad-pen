// Essai complet sur Mac : page BigBlueButton simulée (plugin réel) -> Foad Classe -> photos de l'écran.
const http = require('http'), fs = require('fs'), path = require('path'), { execFileSync } = require('child_process');
const { chromium } = require('playwright-core');
const D = path.join(__dirname, '../tests/classe'), S = path.join(__dirname, 'sortie');
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
const photo = (n) => execFileSync('screencapture', ['-x', path.join(S, n)]);
let rate = 0; const verifier = (ok, t) => { console.log((ok ? 'OK    ' : 'ECHEC ') + t); if (!ok) rate++; };
(async () => {
  http.createServer((q, s) => { const f = path.join(D, q.url === '/' ? 'index.html' : path.basename(q.url)); fs.readFile(f, (e, d) => { s.writeHead(e ? 404 : 200, { 'Content-Type': f.endsWith('.js') ? 'text/javascript' : 'text/html; charset=utf-8' }); s.end(d); }); }).listen(8765, '127.0.0.1').on('error', (e) => { throw e; });
  http.createServer((q, s) => { s.writeHead(200, { 'Content-Type': 'text/html' }); s.end('<p>autre site'); }).listen(8766, '127.0.0.1');
  const nav = await chromium.launch({ channel: 'chrome', headless: false }); const ctx = await nav.newContext();
  const autre = await ctx.newPage(); await autre.goto('http://127.0.0.1:8766/');
  const essaiWs = (p) => p.evaluate(() => new Promise((r) => { const s = new WebSocket('ws://127.0.0.1:47615'); s.onmessage = (e) => { r(e.data); s.close(); }; s.onclose = () => r('refus'); setTimeout(() => r('rien'), 5000); }));
  verifier(await essaiWs(autre) === 'refus', 'un site inconnu est refusé'); await autre.close();
  const page = await ctx.newPage(); await page.goto('http://127.0.0.1:8765/');
  verifier(/bonjour/.test(await essaiWs(page)), 'la classe est acceptée');
  const maj = (d) => page.evaluate((x) => { Object.assign(donnees, x); dispatchEvent(new Event('maj')); }, d);
  await maj({ moi: { userId: 'prof', role: 'MODERATOR', presenter: true }, mains: { user: [] }, paroles: { user_voice: [] }, messages: { chat_message_public: [] } });
  await page.mouse.click(300, 300); await attendre(1500);
  await page.evaluate(() => { document.hasFocus = () => false; }); await attendre(1300);
  const noms = ['KOUAMÉ Awa', 'YAO Serge', 'N\'GUESSAN Kouadio', 'KONÉ Fatou', 'BAMBA Moussa'], teintes = ['#7b1fa2', '#0277bd', '#4527a0', '#00695c', '#ad1457'];
  const gens = noms.map((name, i) => ({ userId: 'g' + i, name, color: teintes[i] }));
  const chat = (n) => ({ chat_message_public: ['Bonjour Monsieur', 'On vous entend très bien.', 'Pouvez-vous reprendre la deuxième formule, s\'il vous plaît ? Je n\'ai pas compris le passage à la limite.'].slice(0, n).map((message, i) => ({ messageId: 'n' + i, senderId: 'g' + i, senderName: noms[i], user: { color: teintes[i] }, message })).reverse() });
  await maj({ mains: { user: gens.slice(0, 1) } }); await attendre(300);
  await maj({ paroles: { user_voice: [{ userId: 'c', user: { name: 'TRAORÉ Issa', color: '#ad1457' } }] }, messages: chat(1) }); await attendre(1500); photo('1-une-main.png');
  await maj({ mains: { user: gens }, paroles: { user_voice: [] } }); for (const n of [2, 3]) { await maj({ messages: chat(n) }); await attendre(400); }
  await attendre(1500); photo('2-listes.png'); await attendre(18000); photo('3-retractee.png');
  const { width } = JSON.parse(execFileSync('osascript', ['-l', 'JavaScript', '-e', 'ObjC.import("AppKit"); JSON.stringify({width:$.NSScreen.mainScreen.frame.size.width})'], { encoding: 'utf8' }));
  try { execFileSync('cliclick', ['c:' + Math.round(width / 2) + ',' + 46]); } catch (e) { console.log('clic impossible : ' + e.message.slice(0, 200)); }
  await attendre(1500); photo('4-historique.png');
  await page.evaluate(() => { document.hasFocus = () => true; }); await attendre(2500); photo('5-retour-classe.png');
  await nav.close(); console.log(rate ? rate + ' échec(s)' : 'Tout est passé'); process.exit(rate ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
