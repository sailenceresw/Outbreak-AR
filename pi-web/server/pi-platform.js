// The few calls the server makes to Pi. The API key stays here and never reaches the browser.
import { Refused } from './app.js';

// pasted keys often bring a space, a quote or the word Key with them
export const cleanKey = (text) => String(text || '').trim().replace(/^['"]|['"]$/g, '').replace(/^key\s+/i, '').trim();

export function piPlatform({ apiKey, fetch = globalThis.fetch, base = 'https://api.minepi.com/v2' }) {
  async function ask(path, { method = 'GET', body, bearer, wait = 15000 } = {}) {
    const answer = await fetch(`${base}${path}`, {
      method,
      headers: { authorization: bearer ? `Bearer ${bearer}` : `Key ${apiKey}`, 'content-type': 'application/json' },
      body: body && JSON.stringify(body),
      signal: AbortSignal.timeout(wait),
    });
    if (bearer && answer.status === 401) throw new Refused(401, 'Pi did not recognise this sign-in.');
    // the game's own key is wrong: say so at once, instead of letting the player's wallet wait for nothing
    if (answer.status === 401) {
      console.error('Pi refused PI_API_KEY');
      throw new Refused(424, 'Payments are not switched on yet. No Pi has left your wallet.');
    }
    if (!answer.ok) throw new Error(`Pi answered ${answer.status} on ${method} ${path.split('/')[1]}`);
    return answer.json();
  }
  return {
    // whether Pi knows this key at all; nothing is changed by asking
    async known() {
      const answer = await fetch(`${base}/payments/incomplete_server_payments`, { headers: { authorization: `Key ${apiKey}` }, signal: AbortSignal.timeout(8000) });
      return answer.status !== 401;
    },
    me: (accessToken) => ask('/me', { bearer: accessToken || 'none' }),
    getPayment: (id) => ask(`/payments/${id}`),
    approve: (id) => ask(`/payments/${id}/approve`, { method: 'POST' }),
    complete: (id, txid) => ask(`/payments/${id}/complete`, { method: 'POST', body: { txid } }),
    // shown in the Notification Center of the Pi app, to players who allowed it. At most 256 at a time
    async notify(notifications) {
      for (let i = 0; i < notifications.length; i += 256) await ask('/in_app_notifications/notify', { method: 'POST', body: { notifications: notifications.slice(i, i + 256) }, wait: 4000 });
    },
    adStatus: (id) => ask(`/ads_network/status/${id}`),
  };
}
