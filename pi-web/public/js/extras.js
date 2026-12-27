// What makes one night differ from the next: a twist, supplies to choose from, goals and medals.
// Nothing here touches the score. Supplies help a player live longer; points still come only from the night's own dead.
import { dice } from './rules.js';

// ---------- supplies: after each hour but the last, take one of three ----------
export const SUPPLIES = {
  dressing: { name: 'Field dressing', about: '40 health back', again: true, use: (kit) => { kit.heal += 40; } },
  rounds: { name: 'Two boxes of rounds', about: 'You will run out. Everybody does', again: true, use: (kit) => { kit.boxes += 2; } },
  grenades: { name: 'Two grenades', about: 'For when they bunch up', again: true, use: (kit) => { kit.grenades += 2; } },
  boards: { name: 'Boards and nails', about: 'The door takes the next three bites for you', again: true, use: (kit) => { kit.boards += 3; } },
  magazine: { name: 'Long magazine', about: 'Half as many rounds again', use: (kit) => { kit.magazine = Math.ceil(kit.magazine * 1.5); } },
  hands: { name: 'Quick hands', about: 'Reload in half the time', use: (kit) => { kit.reload *= 0.5; } },
  hollow: { name: 'Hollow points', about: 'Body shots hit twice as hard', use: (kit) => { kit.body = 2; } },
  wire: { name: 'Barbed wire', about: 'They come a fifth slower until dawn', use: (kit) => { kit.pace *= 0.8; } },
  nerve: { name: 'Steady nerve', about: 'Every headshot gives 3 health back', use: (kit) => { kit.mend = 3; } },
};

export const newKit = (rounds = 12) => ({ magazine: rounds, reload: 1, body: 1, pace: 1, mend: 0, boards: 0, heal: 0, grenades: 0, boxes: 0, dark: false, early: false, taken: [] });

// Everybody is shown the same finds in the same order; only what you already carry, or can't use, is passed over.
// Somebody nearly out of rounds is always shown some.
export function finds(night, hour, taken, healthy, low = false) {
  const roll = dice(night * 131 + hour * 17 + 5);
  const order = Object.keys(SUPPLIES).map((id) => [roll(), id]).sort((a, b) => a[0] - b[0]).map(([, id]) => id);
  const three = order.filter((id) => (SUPPLIES[id].again || !taken.includes(id)) && !(id === 'dressing' && healthy)).slice(0, 3);
  if (low && !three.includes('rounds')) three[0] = 'rounds';
  return three;
}
export function take(kit, id) {
  SUPPLIES[id].use(kit);
  kit.taken.push(id);
}

// ---------- the twist: one for each night, the same for everybody ----------
export const TWISTS = [
  { id: 'plain', name: 'A plain night', about: 'As plain as they come now.', use: () => {} },
  { id: 'cut', name: 'Power cut', about: 'No street lamps. You start with a third grenade.', use: (kit) => { kit.dark = true; kit.grenades += 1; } },
  { id: 'restless', name: 'Restless dead', about: 'They are quicker. You start with a long magazine.', use: (kit) => { kit.pace *= 1.14; take(kit, 'magazine'); } },
  { id: 'cold', name: 'Hard frost', about: 'They are slow, and so are your fingers.', use: (kit) => { kit.pace *= 0.86; kit.reload *= 1.35; } },
  { id: 'found', name: 'A bag on the step', about: 'You choose a supply before midnight.', use: (kit) => { kit.early = true; } },
];
// goes through all of them before any comes back
export function twistOf(night) {
  const size = TWISTS.length, round = Math.floor((night - 1) / size), roll = dice(round * 97 + 3);
  const order = TWISTS.map((_, i) => [round ? roll() : i, i]).sort((a, b) => a[0] - b[0]);
  return TWISTS[order[(((night - 1) % size) + size) % size][1]];
}

// ---------- goals: three a night ----------
export const newFacts = () => ({ shots: 0, hits: 0, chain: 0, thrown: 0, blast: 0, bitten: 0 });
const total = (kills) => Object.values(kills).reduce((a, b) => a + b, 0);
const GOALS = [
  [
    { id: 'kills25', text: 'Put down 25', met: (r) => total(r.kills) >= 25 },
    { id: 'heads10', text: 'Land 10 headshot kills', met: (r) => r.heads >= 10 },
    { id: 'hour2', text: 'Hold the door until 2 AM', met: (r) => r.hour >= 2 },
    { id: 'chain3', text: 'Three headshots in a row', met: (r, f) => f.chain >= 3 },
  ],
  [
    { id: 'knocks2', text: 'Answer two knocks right', met: (r) => r.knocks >= 2 },
    { id: 'blast3', text: 'Catch three with one grenade', met: (r, f) => f.blast >= 3 },
    { id: 'aim', text: 'Reach 2 AM and hit 7 shots in 10', met: (r, f) => r.hour >= 2 && f.hits >= f.shots * 0.7 },
    { id: 'heads20', text: 'Land 20 headshot kills', met: (r) => r.heads >= 20 },
  ],
  [
    { id: 'dawn', text: 'See the dawn', met: (r) => r.survived },
    { id: 'chain7', text: 'Seven headshots in a row', met: (r, f) => f.chain >= 7 },
    { id: 'spare', text: 'Reach 3 AM without throwing a grenade', met: (r, f) => r.hour >= 3 && !f.thrown },
    { id: 'whole', text: 'Reach 2 AM without a single bite', met: (r, f) => r.hour >= 2 && !f.bitten },
  ],
];
export function goalsFor(night) {
  const roll = dice(night * 61 + 29);
  return GOALS.map((step) => roll.pick(step));
}

// ---------- medals, and what they unlock ----------
export const MEDALS = [
  { id: 'first', name: 'First night', about: 'Play a night to its end', met: (s) => s.nights >= 1 },
  { id: 'dawn', name: 'Early riser', about: 'See one dawn', met: (s) => s.dawns >= 1 },
  { id: 'dawns', name: 'Night watch', about: 'See seven dawns', met: (s) => s.dawns >= 7 },
  { id: 'heads', name: 'Steady hand', about: '50 headshot kills', met: (s) => s.heads >= 50 },
  { id: 'chain', name: 'Metronome', about: 'Ten headshots in a row', met: (s) => s.chain >= 10 },
  { id: 'kills', name: 'Gravedigger', about: 'Put down 300', met: (s) => s.kills >= 300 },
  { id: 'boss', name: 'Patient Zero', about: 'Put down Dinesh Karki', met: (s) => s.boss >= 1 },
  { id: 'knocks', name: 'Good neighbour', about: 'Answer ten knocks right', met: (s) => s.knocks >= 10 },
  { id: 'goals', name: 'Word kept', about: 'Meet ten goals', met: (s) => s.goals >= 10 },
  { id: 'keeps', name: 'Remembered', about: 'Find eight things people left', met: (s) => s.keeps.length >= 8 },
  { id: 'whole', name: 'Not a scratch', about: 'Reach 3 AM without a bite', met: (s) => s.whole >= 1 },
];
export const TORCHES = {
  warm: { name: 'Warm', colour: '#ffe9cc', medals: 0 },
  cold: { name: 'Cold white', colour: '#cfe4ff', medals: 2 },
  green: { name: 'Marsh green', colour: '#b6ffb0', medals: 4 },
  violet: { name: 'Violet', colour: '#d3b0ff', medals: 6 },
  red: { name: 'Emergency red', colour: '#ff8f7a', medals: 8 },
};

// ---------- what people left behind ----------
export const KEEPSAKES = [
  { id: 'ticket', name: 'Two cinema tickets', words: 'For the night after. Row F.' },
  { id: 'tooth', name: 'A milk tooth in a matchbox', words: '“For the fairy. DO NOT FORGET, Papa.”' },
  { id: 'list', name: 'A shopping list', words: 'Rice, soap, candles. Then, in another hand: a lock.' },
  { id: 'photo', name: 'A class photograph', words: 'Thirteen children. Somebody has circled two of them.' },
  { id: 'form', name: 'A Halden consent form', words: 'Signed, but the name has been scratched out.' },
  { id: 'cassette', name: 'A cassette', words: '“Wedding. Side B is just your uncle.”' },
  { id: 'key', name: 'A key to nothing', words: 'It fits no door on this street. You tried them all.' },
  { id: 'letter', name: 'A letter, not sent', words: '“I was angry about the money. I am not now.”' },
  { id: 'whistle', name: 'A referee’s whistle', words: 'Still on its cord. Nobody dares to blow it.' },
  { id: 'recipe', name: 'A recipe for dal', words: '“Hari likes it burnt. I pretend it is an accident.”' },
  { id: 'medal', name: 'A swimming medal', words: 'Second place. Engraved on the back: first, to me.' },
  { id: 'glasses', name: 'Reading glasses', words: 'One lens is cracked from the inside of the case.' },
  { id: 'drawing', name: 'A child’s drawing', words: 'Your house. You are at the door, and you are smiling.' },
  { id: 'tag', name: 'A hospital wristband', words: 'Trial 8. There were only meant to be seven.' },
  { id: 'watch', name: 'A stopped watch', words: 'Twelve minutes past three.' },
  { id: 'seed', name: 'Marigold seeds', words: '“Plant after the rain.” It has rained for a week.' },
];
// r: a number from 0 to 1. bring: whether there is a door to take boards home to
export function searchResult(r, found, bring) {
  const left = KEEPSAKES.filter((k) => !found.includes(k.id));
  if (r < 0.26 && left.length) return { kind: 'keepsake', keepsake: left[Math.floor((r / 0.26) * left.length)] };
  if (r < 0.38) return { kind: 'bandage' };
  if (r < 0.52) return { kind: 'rounds' };
  if (r < 0.58) return { kind: 'grenade' };
  if (r < 0.7 && bring) return { kind: 'boards' };
  return { kind: 'nothing' };
}

const EMPTY = { nights: 0, dawns: 0, kills: 0, heads: 0, chain: 0, boss: 0, knocks: 0, goals: 0, whole: 0, night: 0, met: [], medals: [], keeps: [] };
// a damaged or old record falls back to an empty one, piece by piece
export function readRecord(text) {
  let kept = null;
  try { kept = JSON.parse(text); } catch { /* start again */ }
  const record = structuredClone(EMPTY);
  for (const [key, empty] of Object.entries(EMPTY)) {
    const value = kept?.[key];
    if (Array.isArray(empty)) { if (Array.isArray(value)) record[key] = value.filter((v) => typeof v === 'string'); } else if (Number.isFinite(value) && value >= 0) record[key] = value;
  }
  return record;
}
// Adds a finished night. Returns the new record with the goals and medals it brought.
export function addNight(before, night, result, facts) {
  const record = structuredClone(before);
  if (record.night !== night) Object.assign(record, { night, met: [] });
  const goals = goalsFor(night).filter((g) => !record.met.includes(g.id) && g.met(result, facts));
  record.met.push(...goals.map((g) => g.id));
  record.nights += 1;
  record.dawns += result.survived ? 1 : 0;
  record.kills += total(result.kills);
  record.heads += result.heads;
  record.boss += result.kills.boss || 0;
  record.knocks += result.knocks;
  record.goals += goals.length;
  record.chain = Math.max(record.chain, facts.chain);
  record.whole += result.hour >= 3 && !facts.bitten ? 1 : 0;
  return withMedals(record, goals);
}
function withMedals(record, goals = []) {
  const medals = MEDALS.filter((m) => !record.medals.includes(m.id) && m.met(record));
  record.medals.push(...medals.map((m) => m.id));
  return { record, goals, medals };
}
export function addKeepsake(before, id) {
  const record = structuredClone(before);
  if (KEEPSAKES.some((k) => k.id === id) && !record.keeps.includes(id)) record.keeps.push(id);
  return withMedals(record);
}
