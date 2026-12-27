// Friends who guard the same street, and the messages that call players back through Pi's Notification Center.
// Nobody is told anything they did not ask for, and a message that fails never holds up the game.
import { DAY_MS, nextNightAt, nightNumber } from '../public/js/rules.js';

const LETTERS = 'ABCDEFGHJKMNPQRSTVWXYZ23456789';
export const MOST_FRIENDS = 12;
const THANKED = 10; // how many newcomers one player is thanked for
const REMIND_AFTER = 17 * 3600e3; // how far into the night a reminder may go out
const HOURS = ['midnight', '1 AM', '2 AM', '3 AM', '4 AM', '5 AM'];

export const newCode = () => Array.from(crypto.getRandomValues(new Uint8Array(8)), (n) => LETTERS[n % LETTERS.length]).join('');
export const cleanCode = (value) => {
  const code = String(value ?? '').toUpperCase().replace(/[^A-Z0-9]/g, '');
  return code.length === 8 ? code : null;
};

export function createFriends({ store, pi, now, change, looks, Refused }) {
  // friends only count when both sides still say so
  async function friendsOf(player) {
    if (!player.friends?.length) return [];
    return (await store.players(player.friends)).filter((other) => other.friends?.includes(player.uid));
  }

  // what each friend's night looks like so far
  function row(other, night) {
    const tonight = other.night === night;
    const fell = tonight && Boolean(other.fallenId);
    return {
      code: other.code, name: other.name, ...looks(other), streak: other.last >= night - 1 ? other.streak || 0 : 0,
      state: fell ? 'fell' : other.last === night ? 'held' : 'waiting', fallenId: fell ? other.fallenId : null,
    };
  }
  const listFor = async (player, night) => (await friendsOf(player)).map((other) => row(other, night)).sort((a, b) => 'fell held waiting'.indexOf(a.state) - 'fell held waiting'.indexOf(b.state));

  // people: players as stored. Only those who asked are told
  async function tell(people, title, body, subroute = '/') {
    const list = people.filter((one) => one?.notify).map((one) => ({ user_uid: one.uid, title, body, subroute }));
    if (!list.length || !pi.notify) return;
    try {
      await pi.notify(list);
    } catch (error) {
      console.error('notification', error.message);
    }
  }

  async function byCode(value) {
    const code = cleanCode(value), other = code && (await store.byCode(code));
    if (!other) throw new Refused(404, 'No street has that code.');
    return other;
  }

  return {
    listFor,
    tell,

    async look(value) {
      const other = await byCode(value);
      return { name: other.name, ...looks(other) };
    },

    async join(uid, value) {
      const other = await byCode(value);
      if (other.uid === uid) throw new Refused(400, 'That is your own code.');
      const add = (id) => (player) => {
        player.friends ||= [];
        if (player.friends.includes(id)) return false;
        if (player.friends.length >= MOST_FRIENDS) throw new Refused(409, `A street holds ${MOST_FRIENDS} friends.`);
        player.friends.push(id);
        return true;
      };
      await change(other.uid, add(uid));
      let me;
      try {
        me = await change(uid, (player) => {
          const added = add(other.uid)(player);
          // somebody who has never finished a counted night was brought here by this friend
          if (added && !player.invitedBy && !player.runs?.length && !player.nights) player.invitedBy = other.uid;
          return { added, name: player.name };
        });
      } catch (error) {
        await change(other.uid, (player) => { player.friends = player.friends.filter((id) => id !== uid); });
        throw error;
      }
      if (me.added) await tell([other], `${me.name} joined your street`, 'You can see how each other’s nights go, and bring each other back.', '/friends');
      return { joined: other.name };
    },

    async leave(uid, value) {
      const other = await byCode(value);
      await change(uid, (player) => { player.friends = (player.friends || []).filter((id) => id !== other.uid); });
    },

    // a newcomer's first counted night: one antidote each for them and for whoever brought them
    async thank(player) {
      const { invitedBy } = player;
      if (!invitedBy || !(await store.getPlayer(invitedBy))) return false;
      const mine = await change(player.uid, (p) => {
        if (p.thanked) return false;
        p.thanked = true;
        p.antidotes++;
        return true;
      });
      if (!mine) return false;
      const given = await change(invitedBy, (p) => {
        if ((p.brought || 0) >= THANKED) return false;
        p.brought = (p.brought || 0) + 1;
        p.antidotes++;
        return true;
      });
      if (given) await tell([await store.getPlayer(invitedBy)], `${player.name} finished a first night`, 'You each get an antidote.', '/friends');
      return true;
    },

    async fell(player, hour) {
      await tell(await friendsOf(player), `${player.name} fell at ${HOURS[hour]}`, 'One antidote brings them back. After midnight UTC it is too late.', '/fallen');
    },

    // once a day, late in the night: only players with a streak to lose who have not been here. Safe to call at any time.
    async remind() {
      const night = nightNumber(now());
      if (nextNightAt(now()) - now() > DAY_MS - REMIND_AFTER) return { sent: 0 };
      const due = [];
      for (const player of await store.atRisk(night - 1, 200)) {
        if (player.reminded === night || !player.streak || (player.night === night && player.fallenId)) continue;
        // marked before it is sent, so two calls at once can't both tell them
        player.reminded = night;
        if (await store.savePlayer(player)) due.push(player);
      }
      for (const streak of new Set(due.map((player) => player.streak))) {
        await tell(due.filter((player) => player.streak === streak), `${streak} ${streak === 1 ? 'night' : 'nights'} in a row, and tonight?`, 'Hold the door before midnight UTC or your streak ends.', '/');
      }
      return { sent: due.length };
    },
  };
}
