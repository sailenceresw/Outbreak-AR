// Postgres through Supabase's own web API, so there is nothing to install. Tables are in db/schema.sql.
// schema: which set of tables, so that one database can hold a Testnet game and a Mainnet game apart
export function supabaseStore({ url, key, schema = 'public', fetch = globalThis.fetch }) {
  async function ask(path, { method = 'GET', body, prefer, count } = {}) {
    const headers = { apikey: key, 'content-type': 'application/json', 'accept-profile': schema, 'content-profile': schema };
    // the older service_role keys are tokens and go in both headers
    if (key.startsWith('ey')) headers.authorization = `Bearer ${key}`;
    if (prefer || count) headers.prefer = [prefer, count && 'count=exact'].filter(Boolean).join(',');
    const answer = await fetch(`${url}/rest/v1/${path}`, { method: count ? 'HEAD' : method, headers, body: body && JSON.stringify(body) });
    if (!answer.ok) throw new Error(`Database ${answer.status} on ${path.split('?')[0]}: ${await answer.text()}`);
    if (count) return Number(answer.headers.get('content-range')?.split('/')[1] || 0);
    const text = await answer.text();
    return text ? JSON.parse(text) : null;
  }
  const is = (value) => `eq.${encodeURIComponent(value)}`;
  const toFallen = (row) => row && { ...row, curedBy: row.cured_by };

  return {
    async getPlayer(uid) {
      const [row] = await ask(`players?uid=${is(uid)}&select=rev,data`);
      return row ? { ...row.data, uid, rev: row.rev } : null;
    },
    async byCode(code) {
      const [row] = await ask(`players?data->>code=${is(code)}&select=uid,rev,data&limit=1`);
      return row ? { ...row.data, uid: row.uid, rev: row.rev } : null;
    },
    // players who want messages and last survived on this night
    async atRisk(night, limit) {
      const rows = await ask(`players?data->notify=eq.true&data->last=${is(night)}&select=uid,rev,data&limit=${limit}`);
      return rows.map((row) => ({ ...row.data, uid: row.uid, rev: row.rev }));
    },
    // several at once: how they look, and for friends how their night went
    async players(uids) {
      if (!uids.length) return [];
      const list = uids.map((uid) => `"${uid.replace(/["\\]/g, '\\$&')}"`).join(',');
      const parts = ['who', 'face', 'frame', 'nights', 'best', 'owned', 'name', 'code', 'friends', 'notify', 'night', 'last', 'streak', 'fallenId'].map((part) => `${part}:data->${part}`).join(',');
      const rows = await ask(`players?uid=in.(${encodeURIComponent(list)})&select=uid,${parts}`);
      return rows.map((row) => ({ ...row, nights: row.nights || 0, best: row.best || 0, owned: row.owned || [] }));
    },
    // saves only if nobody else has since the player was read
    async savePlayer(player) {
      const { uid, rev, ...data } = player;
      const rows = rev === 0
        ? await ask('players?on_conflict=uid', { method: 'POST', body: { uid, rev: 1, data }, prefer: 'return=representation,resolution=ignore-duplicates' })
        : await ask(`players?uid=${is(uid)}&rev=${is(rev)}`, { method: 'PATCH', body: { rev: rev + 1, data }, prefer: 'return=representation' });
      if (!rows?.length) return false;
      player.rev = rev + 1;
      return true;
    },
    // keeps the better run of the night; see keep_best_run in the schema
    async saveRun(run) { await ask('rpc/keep_best_run', { method: 'POST', body: { p_uid: run.uid, p_night: run.night, p_name: run.name, p_score: run.score, p_hour: run.hour, p_survived: run.survived } }); },
    async board(night, limit) { return ask(`runs?night=${is(night)}&order=score.desc&limit=${limit}`); },
    async addFallen({ curedBy, ...row }) { await ask('fallen', { method: 'POST', body: row }); },
    async getFallen(id) {
      if (!/^[0-9a-f-]{36}$/i.test(id)) return null;
      return toFallen((await ask(`fallen?id=${is(id)}`))[0]) || null;
    },
    async fallen(night, limit) { return (await ask(`fallen?night=${is(night)}&cured_by=is.null&order=fell_at.desc&limit=${limit}`)).map(toFallen); },
    async cureFallen(id, by) {
      const rows = await ask(`fallen?id=${is(id)}&cured_by=is.null`, { method: 'PATCH', body: { cured_by: by }, prefer: 'return=representation' });
      return rows.length > 0;
    },
    async counts(night) {
      const [survived, fallen, cured] = await Promise.all([
        ask(`runs?night=${is(night)}&survived=is.true`, { count: true }),
        ask(`fallen?night=${is(night)}&cured_by=is.null`, { count: true }),
        ask(`fallen?night=${is(night)}&cured_by=not.is.null`, { count: true }),
      ]);
      return { survived, fallen, cured };
    },
    async savePayment(payment) { await ask('payments?on_conflict=id', { method: 'POST', body: payment, prefer: 'resolution=merge-duplicates' }); },
    async rename(uid, name) {
      await Promise.all(['runs', 'fallen'].map((table) => ask(`${table}?uid=${is(uid)}`, { method: 'PATCH', body: { name } })));
    },
    async forget(uid) {
      for (const table of ['runs', 'fallen', 'players']) await ask(`${table}?uid=${is(uid)}`, { method: 'DELETE' });
    },
  };
}
