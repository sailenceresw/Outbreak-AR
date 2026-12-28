// The live server on Vercel. vercel.json sends /api/*, /pinet/meta and /validation-key.txt here.
import { hkdfSync } from 'node:crypto';
import { preview } from '../server/app.js';
import { nodeHandler } from '../server/node.js';
import { piPlatform } from '../server/pi-platform.js';
import { supabaseStore } from '../server/store-supabase.js';

const env = process.env;
const NEEDED = ['PI_API_KEY', 'SUPABASE_URL', 'SUPABASE_SECRET_KEY'];
// signs the players' sessions. Made from the two keys only this server has, unless one is given
const secret = () => env.SESSION_SECRET || Buffer.from(hkdfSync('sha256', env.SUPABASE_SECRET_KEY, env.PI_API_KEY, 'three-knocks-session', 32)).toString('hex');
const site = env.SITE_URL || (env.VERCEL_PROJECT_PRODUCTION_URL ? `https://${env.VERCEL_PROJECT_PRODUCTION_URL}` : '');

function json(res, status, body) {
  res.statusCode = status;
  res.setHeader('content-type', 'application/json; charset=utf-8');
  res.setHeader('cache-control', 'no-store');
  res.end(JSON.stringify(body));
}

let handler;
export default (req, res) => {
  const path = req.url.split('?')[0];
  // Pi asks for the key before anything else is set up, so it is answered on its own
  if (path === '/validation-key.txt') {
    res.statusCode = env.PI_VALIDATION_KEY ? 200 : 404;
    res.setHeader('content-type', 'text/plain; charset=utf-8');
    return res.end((env.PI_VALIDATION_KEY || '').trim());
  }
  // PiNet's link preview needs no keys either
  if (path === '/pinet/meta') return json(res, 200, preview({ url: site }));
  const missing = NEEDED.filter((name) => !env[name]);
  // which settings are still to be made: names only, never values
  if (path === '/api/setup') return json(res, 200, { ready: !missing.length, missing, validationKey: Boolean(env.PI_VALIDATION_KEY), online: Boolean(env.SUPABASE_PUBLISHABLE_KEY) });
  if (missing.length) return json(res, 503, { error: 'Sign-in is not switched on yet. Practice nights work.' });
  handler ||= nodeHandler({
    store: supabaseStore({ url: env.SUPABASE_URL.trim(), key: env.SUPABASE_SECRET_KEY.trim(), schema: env.DB_SCHEMA?.trim() || 'public' }),
    pi: piPlatform({ apiKey: env.PI_API_KEY.trim() }),
    secret: secret(),
    // passes notes between players' phones. The publishable key is meant to be seen; the tables stay closed to it
    live: env.SUPABASE_PUBLISHABLE_KEY ? { url: env.SUPABASE_URL.trim(), key: env.SUPABASE_PUBLISHABLE_KEY.trim() } : null,
    site: { url: site, home: env.PINET_URL?.trim() || site },
  });
  return handler(req, res);
};
