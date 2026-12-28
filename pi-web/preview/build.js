// Builds the preview into a folder: node preview/build.js [folder]. Needs esbuild (npx --yes esbuild is enough).
// The page itself is small and the models stay beside it, so a slow phone sees something straight away.
import { execFileSync } from 'node:child_process';
import { cpSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const here = import.meta.dirname, site = join(here, '../public');
const data = (path, type) => `data:${type};base64,${readFileSync(join(site, path)).toString('base64')}`;
const [command, ...before] = process.env.ESBUILD ? [process.env.ESBUILD] : ['npx', '--yes', 'esbuild'];
const pack = (entry) => execFileSync(command, [...before, entry, '--bundle', '--minify', '--format=esm', '--legal-comments=none', `--alias:three=${join(site, 'vendor/three.module.min.js')}`], { maxBuffer: 1e8 }).toString();

const images = { '/img/title.webp': 'image/webp', '/img/seven.webp': 'image/webp' };
const inline = (text) => Object.entries(images).reduce((all, [path, type]) => all.replaceAll(path, data(path, type)), text);
const css = readFileSync(join(site, 'app.css'), 'utf8').replace(/url\((\/fonts\/[^)]+)\)/g, (_, path) => `url(${data(path, 'font/woff2')})`);

const page = readFileSync(join(site, 'index.html'), 'utf8')
  .replace(/ {2}<(link|meta property|meta name="twitter)[^>]*>\n/g, '')
  .replace(/ {2}<script[\s\S]*?<\/script>\n/g, '')
  .replace('</title>', '</title>\n  <meta name="claude:search" content="Outbreak: Three Knocks, a playable first-person zombie survival game for phones. Hold a door from midnight to dawn: drag to look, tap to shoot, and decide whether to open when somebody knocks. Dark 3D street, bone-coloured buttons, peephole view.">')
  .replace('</head>', () => `<style>${css}.legal{display:none}</style>\n</head>`)
  .replace('</body>', `<script>window.outbreakModels = 'models/'; window.outbreakVoices = 'voice/'; window.outbreakPictures = '';</script>
<script type="module" src="preview.js"></script>
<script type="module" src="game.js" onerror="document.getElementById('wait').textContent = 'The game did not arrive. Check your signal, then close and open it again.'"></script>
</body>`);
const out = process.argv[2] || join(here, 'out');
mkdirSync(out, { recursive: true });
writeFileSync(join(out, 'index.html'), inline(page));
cpSync(join(site, 'terms.html'), join(out, 'terms.html'));
writeFileSync(join(out, 'preview.js'), pack(join(here, 'preview.js')));
writeFileSync(join(out, 'game.js'), inline(pack(join(site, 'js/main.js'))));
for (const part of ['models', 'voice']) cpSync(join(site, part), join(out, part), { recursive: true });
for (const part of ['guns', 'faces']) cpSync(join(site, 'img', part), join(out, part), { recursive: true });
