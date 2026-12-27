// Draws the pictures for the shop and the board into public/img/faces. Needs playwright-core and Chrome:
// PLAYWRIGHT=/path/to/playwright-core CHROME=/usr/bin/google-chrome node art/faces.mjs
import { createServer } from 'node:http';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const root = join(import.meta.dirname, '..'), out = join(root, 'public/img/faces');
const { chromium } = await import(process.env.PLAYWRIGHT || 'playwright-core');
const TYPES = { js: 'text/javascript', html: 'text/html', webp: 'image/webp', json: 'application/json' };
const server = createServer(({ url }, answer) => {
  const path = url.split('?')[0];
  try {
    const data = readFileSync(join(root, path.startsWith('/art/') ? '' : 'public', path));
    answer.writeHead(200, { 'content-type': TYPES[path.split('.').pop()] || 'application/octet-stream' }).end(data);
  } catch { answer.writeHead(404).end(); }
}).listen(5034);

const PEOPLE = ['neighbour', 'gardener', 'lumber', 'builder', 'medic', 'riot', 'fire'];
const body = (who, dead) => (who === 'neighbour' ? (dead ? 'jogger' : 'town3') : `${who}${dead ? '-dead' : ''}`);
const jobs = [
  ...PEOPLE.map((who, i) => [`face-${who}`, body(who), { side: i % 2 ? -0.32 : 0.32, away: ['riot', 'fire', 'builder'].includes(who) ? 0.92 : 0.8 }]),
  ...PEOPLE.map((who, i) => [`face-${who}-dead`, body(who, true), { dead: true, clip: 'idle', tilt: 0.22, side: i % 2 ? 0.3 : -0.3, away: ['riot', 'fire', 'builder'].includes(who) ? 0.92 : 0.8, eyes: ['riot', 'fire'].includes(who) }]),
  ['face-screamer', 'girl', { dead: true, clip: 'scream', from: 1.1, away: 0.95, jaw: 0.3 }],
  ['face-zero', 'dinesh', { dead: true, clip: 'still', side: 0, away: 0.8, eyes: true }],
  ['face-brute', 'soldier', { dead: true, clip: 'idle', side: 0.4, away: 0.95, eyes: true }],
  ['face-sheru', 'dog', { away: 1.25, side: 0.5 }],
];
mkdirSync(out, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.CHROME, args: ['--no-sandbox', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
const page = await browser.newPage();
page.on('pageerror', (error) => { throw error; });
await page.goto('http://127.0.0.1:5034/art/faces.html');
await page.waitForFunction('window.ready');
for (const [name, who, how] of jobs) {
  const picture = await page.evaluate(([w, h]) => window.draw(w, h), [who, how]);
  writeFileSync(join(out, `${name}.webp`), Buffer.from(picture.split(',')[1], 'base64'));
}
await browser.close();
server.close();
console.log(jobs.length, 'faces');
