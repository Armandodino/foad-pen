// Essai complet : page BigBlueButton simulée (plugin réel) -> Foad Pen réel -> bulles à l'écran.
// Lancé sous Windows par .github/workflows/essai.yml. Foad Pen doit déjà tourner.
const http = require('http'), fs = require('fs'), path = require('path'), net = require('net');
const { execFileSync } = require('child_process');
const { chromium } = require('playwright-core');
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
const ps = (c) => execFileSync('powershell', ['-NoProfile', '-Command', c], { encoding: 'utf8' });
const photo = (n) => ps(`Add-Type -AssemblyName System.Windows.Forms,System.Drawing; $b=[Windows.Forms.Screen]::PrimaryScreen.Bounds; $i=New-Object Drawing.Bitmap $b.Width,$b.Height; $g=[Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0,0,0,0,$i.Size); $i.Save('${path.resolve('captures', n)}')`);
let rate = 0; const verifier = (ok, t) => { console.log((ok ? 'OK    ' : 'ECHEC ') + t); if (!ok) rate++; };
const refus = (origine) => new Promise((r) => { const s = net.connect(47615, '127.0.0.1', () => s.write(`GET / HTTP/1.1\r\nHost: x\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n${origine ? `Origin: ${origine}\r\n` : ''}\r\n`)); s.once('data', (d) => { r(String(d).split('\r\n')[0]); s.destroy(); }); s.on('error', (e) => r(String(e))); });
(async () => {
  fs.mkdirSync('captures', { recursive: true });
  photo('0-annonce.png');
  http.createServer((q, s) => { const f = path.join(__dirname, q.url === '/' ? 'index.html' : path.basename(q.url)); fs.readFile(f, (e, d) => { s.writeHead(e ? 404 : 200, { 'Content-Type': f.endsWith('.js') ? 'text/javascript' : 'text/html; charset=utf-8' }); s.end(d); }); }).listen(8765, '127.0.0.1');
  verifier(/403/.test(await refus('https://site-inconnu.example')), 'un site inconnu est refusé');
  verifier(/403/.test(await refus('')), 'une connexion sans origine est refusée');
  const nav = await chromium.launch({ channel: 'chrome', headless: false });
  const page = await (await nav.newContext()).newPage();
  await page.goto('http://127.0.0.1:8765/');
  const maj = (d) => page.evaluate((x) => { Object.assign(donnees, x); dispatchEvent(new Event('maj')); }, d);
  // la page croit être réduite, comme quand l'enseignant passe sur le bureau
  const reduire = (oui) => page.evaluate((o) => { document.hasFocus = () => !o; }, oui);
  await maj({ moi: { userId: 'prof', role: 'MODERATOR', presenter: true }, mains: { user: [] }, paroles: { user_voice: [] }, messages: { chat_message_public: [] } });
  await page.mouse.click(300, 300); await attendre(1500);
  await reduire(false);
  await maj({ mains: { user: [{ userId: 'z', name: 'Pas affiché', color: '#7b1fa2' }] } }); await attendre(1500); photo('1-classe-visible.png');
  await maj({ mains: { user: [] } }); await reduire(true); await attendre(1300);
  const cdp = await nav.newBrowserCDPSession(); const { targetInfos } = await cdp.send('Target.getTargets');
  const { windowId } = await cdp.send('Browser.getWindowForTarget', { targetId: targetInfos.find((t) => t.type === 'page').targetId });
  await cdp.send('Browser.setWindowBounds', { windowId, bounds: { windowState: 'minimized' } }); await attendre(1200);
  const deux = { user: [{ userId: 'a', name: 'KOUAMÉ Awa', color: '#7b1fa2' }, { userId: 'b', name: 'YAO Serge', color: '#0277bd' }] };
  await maj({ mains: deux }); await attendre(300);
  await maj({ paroles: { user_voice: [{ userId: 'c', user: { name: 'TRAORÉ Issa', color: '#ad1457' } }] }, messages: { chat_message_public: [{ messageId: '1', senderId: 'd', senderName: 'KONÉ Fatou', user: { color: '#00695c' }, message: 'Monsieur, je n\'ai pas compris la <b>deuxième</b> formule, vous pouvez la reprendre ?' }] } });
  await attendre(1500); photo('2-reduite.png');
  // clic réel sur le bouton « Baisser » de la première bulle, trouvé par sa couleur (bleu de BigBlueButton)
  const ou = ps(`Add-Type -AssemblyName System.Drawing; $i=New-Object Drawing.Bitmap '${path.resolve('captures', '2-reduite.png')}'; for($y=40;$y -lt 300;$y++){ for($x=$i.Width-200;$x -gt $i.Width/2;$x--){ $n=0; while($n -lt 45 -and $i.GetPixel($x-$n,$y).ToArgb() -eq [Drawing.Color]::FromArgb(255,15,112,215).ToArgb()){$n++}; if($n -ge 45){ "$($x-30) $($y+4)"; exit } } }`).trim();
  console.log('bouton Baisser :', ou);
  if (ou) { const [x, y] = ou.split(' '); ps(`Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class S { [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint d,int e); }'; [S]::SetCursorPos(${x},${y}); Start-Sleep -m 300; [S]::mouse_event(2,0,0,0,0); Start-Sleep -m 80; [S]::mouse_event(4,0,0,0,0)`); }
  await attendre(700);
  const b = await page.evaluate(() => baisses); console.log('mains baissées demandées :', JSON.stringify(b));
  verifier(b.length === 1 && b[0].raiseHand === false, 'le bouton Baisser de la bulle agit dans la classe');
  await attendre(11500); photo('3-apres-10-secondes.png');
  // tableau blanc de Foad Pen en plein écran (Ctrl+Maj+B) : les bulles doivent rester devant
  ps(`Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class K { [DllImport("user32.dll")] public static extern void keybd_event(byte k,byte s,uint f,int e); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); }'; [K]::SetCursorPos(100,600); foreach($k in 0x11,0x10,0x42){[K]::keybd_event($k,0,0,0)}; foreach($k in 0x42,0x10,0x11){[K]::keybd_event($k,0,2,0)}`);
  await attendre(3500);
  await maj({ mains: { user: [...deux.user, { userId: 'f', name: 'N\'GUESSAN Kouadio Jean-Baptiste Emmanuel', color: '#4527a0' }] } });
  await attendre(4500); photo('5-tableau-blanc.png');
  // beaucoup de mains et de messages : des listes, qui se rétractent, puis l'historique
  const clic = (x, y) => ps(`Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class S { [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint d,int e); }'; [S]::SetCursorPos(${x},${y}); Start-Sleep -m 300; [S]::mouse_event(2,0,0,0,0); Start-Sleep -m 80; [S]::mouse_event(4,0,0,0,0); Start-Sleep -m 200; [S]::SetCursorPos(100,600)`);
  const noms = ['KOUAMÉ Awa', 'YAO Serge', 'N\'GUESSAN Kouadio', 'KONÉ Fatou', 'BAMBA Moussa'];
  const teintes = ['#7b1fa2', '#0277bd', '#4527a0', '#00695c', '#ad1457'];
  const cinq = { user: noms.map((name, i) => ({ userId: 'g' + i, name, color: teintes[i] })) };
  const dits = ['Bonjour Monsieur', 'On vous entend très bien.', 'Pouvez-vous reprendre la deuxième formule, s\'il vous plaît ? Je n\'ai pas compris le passage à la limite.', 'Merci Monsieur'];
  const chat = (n) => ({ chat_message_public: dits.slice(0, n).map((message, i) => ({ messageId: 'n' + i, senderId: 'g' + i, senderName: noms[i], user: { color: teintes[i] }, message })).reverse() });
  await maj({ mains: { user: [] }, paroles: { user_voice: [] } }); await attendre(600);
  await maj({ mains: cinq }); await attendre(500);
  for (const n of [1, 2, 3, 4]) { await maj({ messages: chat(n) }); await attendre(400); }
  await attendre(1200); photo('6-mains-et-messages.png');
  await attendre(18000); photo('7-retractee.png');
  clic(512, 27); await attendre(1200); photo('8-historique.png');
  clic(512, 27); await attendre(800);
  // Foad Pen fermé (Ctrl+Maj+Q) : la bulle continue seule
  ps(`Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class K { [DllImport("user32.dll")] public static extern void keybd_event(byte k,byte s,uint f,int e); }'; foreach($k in 0x11,0x10,0x51){[K]::keybd_event($k,0,0,0)}; foreach($k in 0x51,0x10,0x11){[K]::keybd_event($k,0,2,0)}`);
  await attendre(3000);
  const reste = ps(`(Get-CimInstance Win32_Process -Filter "Name='FoadPen.exe'").CommandLine`).trim(); console.log('programmes restants :', reste);
  verifier(/\/classe/.test(reste) && reste.split('\n').length === 1, 'Foad Pen fermé, la bulle tourne toujours');
  await maj({ mains: { user: [{ userId: 'q', name: 'ZADI Franck', color: '#ad1457' }] } }); await attendre(1500); photo('9-sans-foad-pen.png');
  await maj({ paroles: { user_voice: [] } }); await reduire(false); await attendre(4000); photo('4-retour-classe.png');
  await nav.close(); console.log(rate ? rate + ' échec(s)' : 'Tout est passé'); process.exit(rate ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
