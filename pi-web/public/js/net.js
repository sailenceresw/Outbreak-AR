// Talks to the game's server and to Pi. Prices, scores and ownership are decided on the server.
const call = window.outbreakCall || (async (method, path, body, token) => {
  const answer = await fetch(`/api/${path}`, {
    method,
    headers: { ...(token && { authorization: `Bearer ${token}` }), ...(body && { 'content-type': 'application/json' }) },
    body: body && JSON.stringify(body),
  });
  return { status: answer.status, json: await answer.json().catch(() => ({})) };
});

let token = null;

async function ask(method, path, body) {
  let answer;
  try {
    answer = await call(method, path, body, token);
  } catch {
    throw Object.assign(new Error('No connection. Check your signal and try again.'), { status: 0 });
  }
  // the sign-in ran out during a long night: renew it once and carry on
  if (answer.status === 401 && token) {
    token = null;
    await net.signIn();
    return ask(method, path, body);
  }
  if (answer.status !== 200) throw Object.assign(new Error(answer.json?.error || 'Something broke. Try again.'), { status: answer.status });
  return answer.json;
}

// Pi sign-in works inside Pi Browser, or in Pi's sandbox, which shows the game in a frame.
// Not every phone's Pi Browser says its own name, so this only tells when we are sure. The game asks Pi either way.
const sandbox = /^https:\/\/sandbox\.minepi\.com(\/|$)/.test(document.referrer);
const surelyPi = Boolean(window.outbreakCall) || /PiBrowser/i.test(navigator.userAgent) || sandbox;
let ready = null;
// what the game may do for this player. Messages are asked for later, by those who want them
const SCOPES = ['username', 'payments'], MESSAGES = 'in_app_notifications', ALLOWED = 'knocks.messages';
const allowed = () => { try { return localStorage.getItem(ALLOWED) === '1'; } catch { return false; } };
// gives up on a promise that never answers
const within = (ms, promise) => Promise.race([promise, new Promise((_, no) => { setTimeout(() => no(new Error('Pi did not answer. Try again.')), ms); })]);

const startPi = () => (ready ||= (async () => {
  if (!window.Pi) throw new Error('Pi did not load. Check your signal and reopen the game.');
  await window.Pi.init({ version: '2.0', sandbox });
})().catch((error) => { ready = null; throw error; })); // a failed start must not block the next try

export const net = {
  surelyPi,
  // what a player can read out or photograph when Pi stays silent; nothing private in it
  report: () => [`Pi tools: ${window.Pi ? 'loaded' : 'missing'}`, `Frame: ${window.parent === window ? 'no' : 'yes'}`, `Browser: ${navigator.userAgent}`],
  get signedIn() { return Boolean(token); },
  tonight: () => ask('GET', 'tonight'),
  startRun: () => ask('POST', 'run/start', {}),
  finishRun: (run, result, words) => ask('POST', 'run/finish', { run, result, words }),
  cure: (id) => ask('POST', 'cure', { id }),
  again: () => ask('POST', 'again', {}),
  settings: (change) => ask('POST', 'settings', change),
  forget: async () => { await ask('POST', 'forget', {}); token = null; },

  async signIn() {
    await startPi();
    const unfinished = [];
    const { accessToken } = await window.Pi.authenticate(SCOPES, (payment) => unfinished.push(payment));
    const { token: given, tonight } = await ask('POST', 'login', { accessToken });
    token = given;
    // a payment that went through while the game was closed is still owed its goods
    let fresh = tonight, delivered = false;
    for (const payment of unfinished) {
      try {
        fresh = (await ask('POST', 'pay/complete', { paymentId: payment.identifier, txid: payment.transaction?.txid })).tonight;
        delivered = true;
      } catch { /* Pi offers it again at the next sign-in */ }
    }
    return { tonight: fresh, delivered };
  },

  // Pi shows its own question. An older Pi Browser refuses, and then nothing changes: the normal sign-in never asks for this
  async allowMessages() {
    if (allowed()) return true;
    try {
      await startPi();
      await within(60000, window.Pi.authenticate([...SCOPES, MESSAGES], () => { /* handed over at the next sign-in */ }));
      try { localStorage.setItem(ALLOWED, '1'); } catch { /* asked again next time */ }
      return true;
    } catch {
      return false;
    }
  },
  // the player's own yes to the terms, and then a place on a shared street
  accept: (version) => ask('POST', 'terms', { version, adult: true, accept: true }),
  joinOnline: (code) => ask('POST', 'online/join', { code }),
  doneOnline: (visit) => ask('POST', 'online/done', { visit }),
  lookFriend: (code) => ask('POST', 'friend/look', { code }),
  joinFriend: (code) => ask('POST', 'friend/join', { code }),
  leaveFriend: (code) => ask('POST', 'friend/leave', { code }),

  // resolves with the server's answer once the goods are handed over, or null if the player backed out
  buy(product, { price, name }, target) {
    return new Promise((resolve, reject) => {
      const send = (path, body) => ask('POST', path, body).catch((error) => {
        // Pi keeps asking for a while, so only a clear no ends it
        if (error.status >= 400 && error.status < 500) reject(error);
        return null;
      });
      window.Pi.createPayment({ amount: price, memo: `Outbreak: ${name}`, metadata: { product, ...(target && { target }) } }, {
        onReadyForServerApproval: (paymentId) => send('pay/approve', { paymentId }),
        onReadyForServerCompletion: async (paymentId, txid) => {
          const done = await send('pay/complete', { paymentId, txid });
          if (done) resolve(done);
        },
        onCancel: () => resolve(null),
        onError: (error) => reject(new Error(error?.message || 'The payment did not finish. If Pi left your wallet, reopen the game and it will be completed.')),
      });
    });
  },

  async canShowAds() {
    try {
      await startPi();
      return (await window.Pi.nativeFeaturesList()).includes('ad_network');
    } catch {
      return false;
    }
  },
  // Pi loads adverts ahead of time, but not always
  async adReady(type) {
    const { ready: there } = await window.Pi.Ads.isAdReady(type);
    return there || (await within(8000, window.Pi.Ads.requestAd(type))).result === 'AD_LOADED';
  },
  // the full-screen kind, between two nights. Whatever goes wrong, the game simply goes on
  async breakAd() {
    try {
      if (await net.canShowAds() && await net.adReady('interstitial')) await within(90000, window.Pi.Ads.showAd('interstitial'));
    } catch { /* no advert, then */ }
  },
  async watchAd() {
    if (!(await net.adReady('rewarded'))) throw new Error('There is no advert right now. Try later.');
    const shown = await window.Pi.Ads.showAd('rewarded');
    if (shown.result !== 'AD_REWARDED' || !shown.adId) return null;
    return ask('POST', 'ad', { adId: shown.adId });
  },

  async share(title, text) {
    if ((surelyPi || token) && window.Pi?.openShareDialog) return void window.Pi.openShareDialog(title, text);
    if (navigator.share) return void (await navigator.share({ title, text }).catch(() => {}));
    await navigator.clipboard.writeText(text);
    return 'copied';
  },
};
