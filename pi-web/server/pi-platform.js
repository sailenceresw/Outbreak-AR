// The few calls the server makes to Pi. The API key stays here and never reaches the browser.
import { Refused } from './app.js';

export function piPlatform({ apiKey, fetch = globalThis.fetch, base = 'https://api.minepi.com/v2' }) {
  async function ask(path, { method = 'GET', body, bearer, wait = 15000 } = {}) {
    const answer = await fetch(`${base}${path}`, {
      method,
      headers: { authorization: bearer ? `Bearer ${bearer}` : `Key ${apiKey}`, 'content-type': 'application/json' },
      body: body && JSON.stringify(body),
      signal: AbortSignal.timeout(wait),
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
    // shown in the Notification Center of the Pi app, to players who allowed it. At most 256 at a time
    async notify(notifications) {
      for (let i = 0; i < notifications.length; i += 256) await ask('/in_app_notifications/notify', { method: 'POST', body: { notifications: notifications.slice(i, i + 256) }, wait: 4000 });
    },
    adStatus: (id) => ask(`/ads_network/status/${id}`),
  };
}
