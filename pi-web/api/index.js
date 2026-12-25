// The live server on Vercel. vercel.json sends /api/*, /pinet/meta and /validation-key.txt here.
import { nodeHandler } from '../server/node.js';
import { piPlatform } from '../server/pi-platform.js';
import { supabaseStore } from '../server/store-supabase.js';

const need = (name) => {
  if (!process.env[name]) throw new Error(`Set ${name} in the project's environment variables`);
  return process.env[name];
};

let handler;
export default (req, res) => {
  // Pi asks for the key before anything else is set up, so it is answered on its own
  if (req.url.split('?')[0] === '/validation-key.txt') {
    res.statusCode = process.env.PI_VALIDATION_KEY ? 200 : 404;
    res.setHeader('content-type', 'text/plain; charset=utf-8');
    return res.end(process.env.PI_VALIDATION_KEY || '');
  }
  handler ||= nodeHandler({
    store: supabaseStore({ url: need('SUPABASE_URL'), key: need('SUPABASE_SECRET_KEY') }),
    pi: piPlatform({ apiKey: need('PI_API_KEY') }),
    secret: need('SESSION_SECRET'),
    site: { url: process.env.SITE_URL || '' },
  });
  return handler(req, res);
};
