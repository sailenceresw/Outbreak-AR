// Packs the preview into one page: node preview/build.js [output.html]. Needs esbuild (npx --yes esbuild is enough).
import { execFileSync } from 'node:child_process';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const here = import.meta.dirname, site = join(here, '../public');
const data = (path, type) => `data:${type};base64,${readFileSync(join(site, path)).toString('base64')}`;
const [command, ...before] = process.env.ESBUILD ? [process.env.ESBUILD] : ['npx', '--yes', 'esbuild'];
const pack = (entry) => execFileSync(command, [...before, entry, '--bundle', '--minify', '--format=esm', '--legal-comments=none', `--alias:three=${join(site, 'vendor/three.module.min.js')}`], { maxBuffer: 1e8 }).toString();

const models = join(site, 'models'), files = Object.fromEntries(readdirSync(models).map((name) => [name, readFileSync(join(models, name)).toString('base64')]));
const images = { '/img/title.webp': 'image/webp', '/img/seven.webp': 'image/webp' };
const inline = (text) => Object.entries(images).reduce((all, [path, type]) => all.replaceAll(path, data(path, type)), text);
const css = readFileSync(join(site, 'app.css'), 'utf8').replace(/url\((\/fonts\/[^)]+)\)/g, (_, path) => `url(${data(path, 'font/woff2')})`);
const safe = (code) => code.replaceAll('</script', '<\\/script');

const page = readFileSync(join(site, 'index.html'), 'utf8')
  .replace(/ {2}<(link|meta property|meta name="twitter)[^>]*>\n/g, '')
  .replace(/ {2}<script[\s\S]*?<\/script>\n/g, '')
  .replace('</title>', '</title>\n  <meta name="claude:search" content="Outbreak: Three Knocks, a playable first-person zombie survival game for phones. Hold a door from midnight to dawn: drag to look, tap to shoot, and decide whether to open when somebody knocks. Dark 3D street, bone-coloured buttons, peephole view.">')
  .replace('</head>', () => `<style>${css}.legal{display:none}</style>\n</head>`)
  .replace('</body>', () => `<script>window.outbreakFiles = ${JSON.stringify(files)};</script>\n<script type="module">${safe(pack(join(here, 'preview.js')))}</script>\n<script type="module">${safe(inline(pack(join(site, 'js/main.js'))))}</script>\n</body>`);
writeFileSync(process.argv[2] || join(here, 'preview.html'), inline(page));
