// The rules of a night. Pure logic, shared by the game in the browser and by the server that checks its scores.

export const HOURS = 5;
export const DAY_MS = 86400000;
export const NIGHT_ONE = Date.UTC(2026, 11, 25);

export const KINDS = {
  walker: { hp: 3, speed: 0.85, bite: 14, points: 10 },
  runner: { hp: 2, speed: 2.4, bite: 12, points: 15 },
  crawler: { hp: 2, speed: 1.45, bite: 10, points: 15 },
  // stops halfway and screams; the others hurry while it does
  screamer: { hp: 2, speed: 0.95, bite: 12, points: 25 },
  brute: { hp: 11, speed: 0.72, bite: 30, points: 40 },
  // Dinesh Karki, patient zero, closes the night
  boss: { hp: 20, speed: 0.95, bite: 35, points: 100 },
};

// The guns. Each is better at something and worse at something else, and every one of them can be earned:
// dawns is how many counted nights you have to survive. Pi only brings it sooner.
// rounds in the gun, spare in your pocket, box found after each hour, reload (seconds), gap (seconds between shots), head and body (hit points taken)
export const GUNS = {
  pistol: { name: 'PT-9M pistol', about: 'Quick, honest, and it was in the drawer.', dawns: 0, rounds: 12, spare: 24, box: 14, reload: 1.15, gap: 0.15, head: 3, body: 1 },
  revolver: { name: 'Magnum revolver', about: 'One in the chest is enough for most of them. Six rounds, slow to fill.', dawns: 2, rounds: 6, spare: 18, box: 9, reload: 1.7, gap: 0.5, head: 5, body: 3 },
  // pellets: everything inside the cone is hit, weaker the further away it stands
  shotgun: { name: 'Pump shotgun', about: 'Clears the porch. Useless past the gate.', dawns: 4, rounds: 5, spare: 26, box: 16, reload: 1.9, gap: 0.8, head: 4, body: 3, cone: 0.13, reach: 9 },
  // burst: rounds let go by one tap
  smg: { name: 'Vector SMG', about: 'Three rounds a tap. Good on runners, poor on heads.', dawns: 7, rounds: 30, spare: 60, box: 36, reload: 1.6, gap: 0.3, head: 1.5, body: 0.8, burst: 3 },
  // through: how many it goes through; quiet: nobody outside hears it
  crossbow: { name: 'Hunter’s crossbow', about: 'Silent, and it goes through two of them. One bolt at a time.', dawns: 10, rounds: 1, spare: 20, box: 12, reload: 0.95, gap: 0.1, head: 8, body: 4, through: 2, quiet: true },
  rifle: { name: 'Assault rifle', about: 'Two hard rounds a tap. Made for brutes. Slow to fill.', dawns: 14, rounds: 24, spare: 44, box: 24, reload: 2.1, gap: 0.42, head: 3, body: 1.5, burst: 2 },
};

// Who you are tonight. Each is better at one thing and worse at another, so the board stays fair, and like the guns
// all of them can be earned. bites: how much of a bite gets through; hush: how far your steps carry; pace: on foot and
// aside; reload: how long it takes; spare: rounds carried; strike: a blow with an empty gun; heal: back after each hour
export const SURVIVORS = {
  neighbour: { name: 'The neighbour', about: 'Number 7. Has never done this before.', dawns: 0, good: 'No strengths', bad: 'no weaknesses' },
  gardener: { name: 'The gardener', about: 'Knows every gate on the street, and which ones creak.', dawns: 3, good: 'The dead hear him later', bad: 'one grenade fewer', hush: 0.6, grenades: -1 },
  lumber: { name: 'The woodcutter', about: 'An empty gun is still something to swing.', dawns: 5, good: 'Quick on his feet, and hits three times as hard with an empty gun', bad: 'bites cut deeper', pace: 1.2, strike: 3, bites: 1.2 },
  builder: { name: 'The builder', about: 'Nailed your door shut twice already.', dawns: 8, good: 'Starts each night with two boards up', bad: 'reloads slower', boards: 2, reload: 1.15 },
  medic: { name: 'The paramedic', about: 'Her shift ended three days ago.', dawns: 10, good: 'Gets 12 health back after each hour', bad: 'carries a quarter fewer rounds', heal: 12, spare: 0.75 },
  riot: { name: 'The riot officer', about: 'Came to keep people indoors. Stayed.', dawns: 12, good: 'Reloads faster and carries a quarter more rounds', bad: 'slow on their feet', reload: 0.82, spare: 1.25, pace: 0.8 },
  fire: { name: 'The firefighter', about: 'Teeth do not go through this coat easily.', dawns: 15, good: 'Bites take a third less', bad: 'the dead hear his boots sooner', bites: 0.67, hush: 1.35 },
};
export const PLAIN = { bites: 1, hush: 1, pace: 1, reload: 1, spare: 1, strike: 1, heal: 0, boards: 0, grenades: 0 };
export const skillsOf = (who) => ({ ...PLAIN, ...SURVIVORS[who] });

// Sheru walks beside you on the street and pulls one of them off your porch each hour. Nobody can hurt him.
export const DOG = { name: 'Sheru', about: 'He was waiting outside number 9. He walks with you, and once each hour he pulls one of them off your porch.', dawns: 20 };

// The picture beside your name, on the board and among the fallen. It changes nothing in the game.
// of: comes with this survivor; dawns: earned by surviving; the rest are bought
export const FACES = {
  ...Object.fromEntries(Object.entries(SURVIVORS).map(([id, s]) => [`face-${id}`, { name: s.name, of: id }])),
  'face-screamer': { name: 'The screamer', dawns: 2 },
  'face-zero': { name: 'Patient zero', dawns: 10 },
  'face-sheru': { name: 'Sheru', of: 'sheru' },
  ...Object.fromEntries(Object.entries(SURVIVORS).map(([id, s]) => [`face-${id}-dead`, { name: `${s.name}, turned` }])),
  'face-brute': { name: 'The brute' },
};
// a survivor's face once they have fallen; every other face stays as it is
export const turnedFace = (id) => (id in FACES && `${id}-dead` in FACES ? `${id}-dead` : id);
export const FRAMES = {
  'frame-plain': { name: 'No frame', streak: 0 },
  'frame-gold': { name: 'First light', about: 'Survive seven nights in a row.', streak: 7 },
  'frame-ember': { name: 'Ember', about: 'Still burning at the edges.' },
  'frame-marigold': { name: 'Marigold', about: 'From Kamala’s step.' },
  'frame-pioneer': { name: 'Pioneer', about: 'Teal and copper, for those who were here first.' },
};
const turnedFaces = Object.keys(FACES).filter((id) => id.endsWith('-dead'));

// What Pi buys. kind says which shelf it stands on; gives lists what a bag holds.
// Finishes change looks only. An antidote brings one fallen player back.
export const PRODUCTS = {
  antidote: { kind: 'help', price: 1, name: 'Antidote', about: 'Brings one fallen pioneer back before dawn.', antidotes: 1 },
  antidotes5: { kind: 'help', price: 4, name: 'Five antidotes', about: 'A doctor’s bag. Five for the price of four.', antidotes: 5 },
  again: { kind: 'help', price: 1, name: 'One more night', about: 'Play tonight for the board again. Your best run stands.', agains: 1 },
  pass: { kind: 'help', price: 12, name: 'Night watch, 30 nights', about: 'An antidote on each night you turn up, and the Marigold finish to keep.', nights: 30, gives: ['marigold'] },

  revolver: { kind: 'gun', price: 4, name: GUNS.revolver.name },
  shotgun: { kind: 'gun', price: 6, name: GUNS.shotgun.name },
  smg: { kind: 'gun', price: 8, name: GUNS.smg.name },
  crossbow: { kind: 'gun', price: 10, name: GUNS.crossbow.name },
  rifle: { kind: 'gun', price: 12, name: GUNS.rifle.name },

  ember: { kind: 'finish', price: 5, name: 'Ember finish', about: 'Cracked black steel, still hot inside.' },
  bone: { kind: 'finish', price: 5, name: 'Bone finish', about: 'Pale, worn and carved.' },
  midnight: { kind: 'finish', price: 5, name: 'Midnight finish', about: 'Deep blue, polished like glass.' },
  rust: { kind: 'finish', price: 3, name: 'Rust finish', about: 'It has been in the rain as long as they have.' },
  jade: { kind: 'finish', price: 5, name: 'Jade finish', about: 'Green stone with a light a long way down.' },
  violet: { kind: 'finish', price: 7, name: 'Pioneer finish', about: 'Teal and copper, for those who were here first.' },
  marigold: { kind: 'finish', price: 7, name: 'Marigold finish', about: 'The colour of the flowers on Kamala’s step.' },

  gardener: { kind: 'survivor', price: 4, name: SURVIVORS.gardener.name },
  lumber: { kind: 'survivor', price: 6, name: SURVIVORS.lumber.name },
  builder: { kind: 'survivor', price: 8, name: SURVIVORS.builder.name },
  medic: { kind: 'survivor', price: 8, name: SURVIVORS.medic.name },
  riot: { kind: 'survivor', price: 10, name: SURVIVORS.riot.name },
  fire: { kind: 'survivor', price: 12, name: SURVIVORS.fire.name },
  sheru: { kind: 'dog', price: 15, name: 'Sheru, the dog' },

  ...Object.fromEntries(turnedFaces.map((id) => [id, { kind: 'face', price: 2, name: FACES[id].name }])),
  'face-brute': { kind: 'face', price: 3, name: FACES['face-brute'].name },
  'frame-ember': { kind: 'frame', price: 3, name: 'Ember frame' },
  'frame-marigold': { kind: 'frame', price: 3, name: 'Marigold frame' },
  'frame-pioneer': { kind: 'frame', price: 5, name: 'Pioneer frame' },

  street: { kind: 'bag', price: 45, name: 'The whole street', about: 'All six survivors, and Sheru.', gives: ['gardener', 'lumber', 'builder', 'medic', 'riot', 'fire', 'sheru'], antidotes: 3 },
  album: { kind: 'bag', price: 18, name: 'The album', about: 'Every face and every frame that Pi can buy.', gives: [...turnedFaces, 'face-brute', 'frame-ember', 'frame-marigold', 'frame-pioneer'] },
  first: { kind: 'bag', price: 6, name: 'First week bag', about: 'For somebody new to the street.', gives: ['revolver', 'rust'], antidotes: 2 },
  porch: { kind: 'bag', price: 13, name: 'Porch bag', about: 'Close work and quick work.', gives: ['shotgun', 'smg', 'ember'], antidotes: 2 },
  hunter: { kind: 'bag', price: 20, name: 'Hunter’s bag', about: 'The two that kill brutes.', gives: ['crossbow', 'rifle', 'jade'], antidotes: 3 },
  painter: { kind: 'bag', price: 22, name: 'Every finish', about: 'All seven that Pi can buy.', gives: ['ember', 'bone', 'midnight', 'rust', 'jade', 'violet', 'marigold'] },
  armoury: { kind: 'bag', price: 30, name: 'The whole armoury', about: 'All five guns, at once.', gives: ['revolver', 'shotgun', 'smg', 'crossbow', 'rifle'], antidotes: 5 },
};
// what stays with you after buying this: the thing itself, or what is in the bag
export const keeps = (id) => PRODUCTS[id].gives || (['bag', 'help'].includes(PRODUCTS[id].kind) ? [] : [id]);
// what the same things cost one by one
export const apart = (id) => keeps(id).reduce((sum, thing) => sum + PRODUCTS[thing].price, 0) + (PRODUCTS[id].antidotes || 0) * PRODUCTS.antidote.price;

export const FREE_FINISHES = {
  steel: { name: 'Steel finish', about: 'The one from the drawer.', streak: 0 },
  firstlight: { name: 'First Light finish', about: 'Gold. Survive seven nights in a row.', streak: 7 },
};
// the day the terms last changed. Players accept them again when this changes, before they play with others
export const TERMS_VERSION = '2026-12-28';
// one piece a night for a whole round with others; this many make an antidote
export const PIECES = 3;
export const ANTIDOTE_EVERY = 3;

// The fallen choose from these, so nobody can write anything cruel over a stranger's head.
export const LAST_WORDS = [
  'I only opened the door.',
  'I counted three knocks.',
  'Tell them I nearly made it.',
  'I ran out of time to reload.',
  'It sounded like someone I knew.',
  'Leave a light on for me.',
  'I should have held still.',
  'Do not let me in.',
];

// Story people stand in when no real pioneer is on the list yet.
export const STORY_NAMES = ['Kamala', 'Suraj', 'Karki Sir', 'Bishnu', 'Anita', 'Old Tamang', 'Rekha', 'Dipesh'];

export const nightNumber = (now) => Math.floor((now - NIGHT_ONE) / DAY_MS) + 1;
export const nextNightAt = (now) => NIGHT_ONE + nightNumber(now) * DAY_MS;

// mulberry32: small, fast and the same on every phone
export function dice(seed) {
  let a = seed >>> 0;
  const roll = () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  roll.pick = (list) => list[Math.floor(roll() * list.length)];
  roll.between = (low, high) => low + roll() * (high - low);
  return roll;
}

const COUNTS = [6, 9, 11, 13, 17];
export const WEATHER = ['fog', 'rain', 'clear', 'storm'];

// Everybody gets the same dead at the same moments on the same night.
export function buildNight(night) {
  const roll = dice(night * 7919 + 13);
  const hours = COUNTS.map((count, hour) => {
    const dead = [];
    for (let i = 0; i < count; i++) {
      const chance = roll();
      let kind = 'walker';
      if (hour >= 1 && chance > 0.72) kind = 'runner';
      if (hour >= 2 && chance < 0.2) kind = 'crawler';
      if (hour >= 1 && i === Math.floor(count * 0.55)) kind = 'screamer';
      if (hour >= 3 && i === Math.floor(count * 0.7)) kind = 'brute';
      if (hour === 4 && i === count - 1) kind = 'boss';
      dead.push({
        at: (i / count) * (19 + hour * 1.5) + roll.between(0, 1.2),
        kind,
        angle: roll.between(-1.02, 1.02),
        look: Math.floor(roll() * 1e6),
      });
    }
    return dead;
  });
  // the first two dead of all come straight on, so a new player sees them
  hours[0][0].angle = 0.05;
  hours[0][1].angle = -0.3;
  return { night, weather: roll.pick(WEATHER), hours };
}

// The living knock three times. The dead lose count, or stand there without breathing.
// This part belongs to one run, so nobody can post tonight's answers.
export function buildVisitors(seed) {
  const roll = dice(seed);
  const alive = [roll() < 0.5, roll() < 0.5, roll() < 0.5];
  if (alive.every((a) => a === alive[0])) {
    const flip = Math.floor(roll() * 3);
    alive[flip] = !alive[flip];
  }
  let met = 0;
  return alive.map((living) => {
    const look = Math.floor(roll() * 1e6);
    if (living) return { alive: true, knocks: 3, breath: true, look };
    met++;
    const miscounts = met === 1 || roll() < 0.4;
    return { alive: false, knocks: miscounts ? roll.pick([2, 4, 5]) : 3, breath: false, look };
  });
}
// a visitor comes after these hours; after hour 3 something is already inside
export const KNOCK_AFTER = [1, 2, 4];
export const QUIET_AFTER = 3;
export const GRENADES = 2;

export function scoreOf(result) {
  let score = 0;
  for (const kind in KINDS) score += (result.kills[kind] || 0) * KINDS[kind].points;
  return score + result.heads * 5 + result.knocks * 100 + result.hour * 50 + (result.survived ? 300 + result.health * 2 : 0);
}

// Could this result have come out of this night? Returns the reason if not.
export function whyImpossible(result, night, seconds) {
  const whole = (n, max) => Number.isInteger(n) && n >= 0 && n <= max;
  if (!result || typeof result !== 'object' || !result.kills || typeof result.kills !== 'object') return 'no result';
  if (!whole(result.hour, HOURS)) return 'hour';
  if (typeof result.survived !== 'boolean' || result.survived !== (result.hour === HOURS)) return 'survived';
  if (!whole(result.health, 100) || (result.survived && result.health === 0)) return 'health';
  if (!whole(result.knocks, KNOCK_AFTER.filter((after) => after <= result.hour).length)) return 'knocks';
  const reached = buildNight(night).hours.slice(0, result.hour + 1).flat();
  let kills = 0;
  for (const kind in KINDS) {
    // the living you kept out can come back as walkers
    const most = reached.filter((dead) => dead.kind === kind).length + (kind === 'walker' ? KNOCK_AFTER.length : 0);
    const count = result.kills[kind] || 0;
    if (!whole(count, most)) return 'kills';
    kills += count;
  }
  if (!whole(result.heads, kills)) return 'heads';
  if (seconds < result.hour * 15) return 'too fast';
  return null;
}
