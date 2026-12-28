// Keeps everything in memory. For tests, local work and the preview; a real server uses store-supabase.js.
export function memoryStore(saved = {}) {
  const data = { players: {}, runs: {}, fallen: {}, payments: {}, ...saved };
  const copy = (value) => (value ? structuredClone(value) : null);
  const list = (table) => Object.values(data[table]);
  return {
    data,
    async getPlayer(uid) { return copy(data.players[uid]); },
    async players(uids) { return uids.filter((uid) => data.players[uid]).map((uid) => copy(data.players[uid])); },
    async byCode(code) { return copy(list('players').find((player) => player.code === code)); },
    // players who want messages and last survived on this night
    async atRisk(night, limit) { return list('players').filter((player) => player.notify && player.last === night).slice(0, limit).map(copy); },
    async savePlayer(player) {
      const current = data.players[player.uid];
      if ((current?.rev ?? 0) !== player.rev) return false;
      player.rev++;
      data.players[player.uid] = copy(player);
      return true;
    },
    async saveRun(run) {
      const key = `${run.night}/${run.uid}`;
      if (!data.runs[key] || data.runs[key].score < run.score) data.runs[key] = copy(run);
    },
    async board(night, limit) { return list('runs').filter((r) => r.night === night).sort((a, b) => b.score - a.score).slice(0, limit).map(copy); },
    async addFallen(row) { data.fallen[row.id] = copy(row); },
    async getFallen(id) { return copy(data.fallen[id]); },
    async fallen(night, limit) { return list('fallen').filter((f) => f.night === night && !f.curedBy).slice(-limit).reverse().map(copy); },
    async cureFallen(id, by) {
      const row = data.fallen[id];
      if (!row || row.curedBy) return false;
      row.curedBy = by;
      return true;
    },
    async counts(night) {
      const fallen = list('fallen').filter((f) => f.night === night);
      return {
        survived: list('runs').filter((r) => r.night === night && r.survived).length,
        fallen: fallen.filter((f) => !f.curedBy).length,
        cured: fallen.filter((f) => f.curedBy).length,
      };
    },
    async savePayment(payment) { data.payments[payment.id] = copy(payment); },
    async rename(uid, name) {
      for (const row of [...list('runs'), ...list('fallen')]) if (row.uid === uid) row.name = name;
    },
    async forget(uid) {
      delete data.players[uid];
      for (const table of ['runs', 'fallen']) for (const [key, row] of Object.entries(data[table])) if (row.uid === uid) delete data[table][key];
    },
  };
}
