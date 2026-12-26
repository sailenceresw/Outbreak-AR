// The few calls the server makes to Pi. The API key stays here and never reaches the browser.
import { Refused } from './app.js';

export function piPlatform({ apiKey, fetch = globalThis.fetch, base = 'https://api.minepi.com/v2' }) {
  async function ask(path, { method = 'GET', body, bearer } = {}) {
    const answer = await fetch(`${base}${path}`, {
      method,
      headers: { authorization: bearer ? `Bearer ${bearer}` : `Key ${apiKey}`, 'content-type': 'application/json' },
      body: body && JSON.stringify(body),
      signal: AbortSignal.timeout(15000),
    });
    if (bearer && answer.status === 401) throw new Refused(401, 'Pi did not recognise this sign-in.');
    if (!answer.ok) throw new Error(`Pi answered ${answer.status} on ${method} ${path.split('/')[1]}`);
    return answer.json();
  }
  return {
    me: (accessToken) => ask('/me', { bearer: accessToken || 'none' }),
    getPayment: (id) => ask(`/payments/${id}`),
    approve: (id) => ask(`/payments/${id}/approve`, { method: 'POST' }),
    complete: (id, txid) => ask(`/payments/${id}/complete`, { method: 'POST', body: { txid } }),
    adStatus: (id) => ask(`/ads_network/status/${id}`),
  };
}
