// Local server: the real game and the real server code, with everything kept in memory. Nothing to install.
//   node dev.js            then open http://localhost:4400 (practice nights, no sign-in)
//   PI_API_KEY=... node dev.js   to try real Pi sandbox sign-in and payments
import { readFile } from 'node:fs/promises';
import http from 'node:http';
import { extname, join, normalize } from 'node:path';
import { nodeHandler } from './server/node.js';
import { piPlatform } from './server/pi-platform.js';
import { memoryStore } from './server/store-memory.js';

const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg', '.woff2': 'font/woff2', '.webmanifest': 'application/manifest+json', '.txt': 'text/plain', '.json': 'application/json', '.bin': 'application/octet-stream' };
const root = join(import.meta.dirname, 'public');
const port = Number(process.env.PORT || 4400);
const api = nodeHandler({ store: memoryStore(), pi: piPlatform({ apiKey: process.env.PI_API_KEY || 'none' }), secret: 'only-for-local-work-1234', validationKey: process.env.PI_VALIDATION_KEY || '' });

http.createServer(async (req, res) => {
  const path = decodeURIComponent(req.url.split('?')[0]);
  if (path.startsWith('/api/') || path === '/pinet/meta' || path === '/validation-key.txt') return api(req, res);
  try {
    const file = join(root, normalize(path === '/' || /^\/(with\/\w+|fallen|board|friends|shop|story|online)$/.test(path) ? '/index.html' : path));
    if (!file.startsWith(root)) throw new Error('outside');
    const data = await readFile(file);
    res.writeHead(200, { 'content-type': TYPES[extname(file)] || 'application/octet-stream', 'cache-control': 'no-store' });
    res.end(data);
  } catch {
    res.writeHead(404).end('Not found');
  }
}).listen(port, '127.0.0.1', () => console.log(`http://localhost:${port}`));
