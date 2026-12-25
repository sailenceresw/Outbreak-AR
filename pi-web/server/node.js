// Joins the game's server to Node's own request and response, for Vercel and for local work.
import { createApp } from './app.js';

const LIMIT = 20000;

async function readBody(req) {
  if (req.body !== undefined) return typeof req.body === 'string' ? JSON.parse(req.body || '{}') : req.body;
  let text = '';
  for await (const chunk of req) {
    text += chunk;
    if (text.length > LIMIT) throw new Error('too long');
  }
  return text ? JSON.parse(text) : {};
}

export function nodeHandler(options) {
  const handle = createApp(options);
  return async (req, res) => {
    const path = new URL(req.url, 'http://local').pathname.replace(/^\/(api\/)?/, '');
    let answer;
    try {
      const body = req.method === 'POST' ? await readBody(req) : {};
      answer = await handle({ method: req.method, path, body, token: (req.headers.authorization || '').replace(/^Bearer /, '') });
    } catch {
      answer = { status: 400, json: { error: 'Could not read that request.' } };
    }
    res.statusCode = answer.status;
    res.setHeader('cache-control', 'no-store');
    res.setHeader('content-type', answer.text !== undefined ? 'text/plain; charset=utf-8' : 'application/json');
    res.end(answer.text !== undefined ? answer.text : JSON.stringify(answer.json));
  };
}
