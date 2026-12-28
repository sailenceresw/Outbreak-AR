// The shots themselves. Metres from the player's door; rooms are measured from their own middle.
// cast: [who, { at: [x, z], face, clip, go: metres a second, talks, dead }]
const PI = Math.PI;
const horde = (n, x, z, face, go, seed = 3) => Array.from({ length: n }, (_, i) => {
  const r = (k) => ((Math.sin((i + 1) * 12.9 + k * 78.2 + seed) * 43758.5) % 1 + 1) % 1;
  return [['girl', 'neighbour', 'shopkeeper', 'student', 'jogger'][i % 5], { at: [x + (r(1) - 0.5) * 7, z + (r(2) - 0.5) * 4.6], face: face + (r(3) - 0.5) * 0.5, clip: 'walk', rate: 0.9 + r(4) * 0.3, from: r(5) * 3, go, dead: true }];
});

export const OPENING = [
  { place: 'home', from: [1.75, 1.42, 0.35], to: [2.2, 1.45, 1.05], look: [2.9, 1.28, 1.9], fov: 40, seconds: 4.6, light: ['#ffd9ab', 13, [2.2, 2.3, 0.4], [2.9, 1.2, 1.9]], cast: [['mira', { at: [2.95, 1.95], face: -2.55, clip: 'gladF', mood: 'glad' }]] },
  { place: 'ward', from: [-3.75, 0.9, 0.62], to: [-3.4, 1.0, 0.72], look: [-2.1, 1.34, 0.35], lookTo: [-2.2, 1.36, 0.42], fov: 54, tilt: 0.2, seconds: 6, light: ['#dff0ff', 7, [-3.3, 2.5, 1.5], [-2.0, 1.2, 0.2]], cast: [['asha', { at: [-2.15, 0.4], face: -1.75, clip: 'nervousF', rate: 0.6 }], ['dinesh', { at: [-0.4, -1.2], face: -0.9, clip: 'still', rate: 0.3 }]] },
  { place: 'street', from: [7.4, 1.9, -11.2], to: [9.2, 4.4, -11.4], look: [24, 1.7, -11], lookTo: [27, 3, -11], fov: 52, seconds: 6.4, light: ['#ffcf98', 75, [7, 5, -10], [15, 0.8, -11]], cast: horde(8, 13.5, -11, PI / 2, [0.38, 0]) },
  { place: 'street', from: [-3.4, 1.62, -0.9], to: [-2.6, 1.6, -0.75], look: [-1.5, 1.35, 1.1], lookTo: [0.4, 1.35, 0.9], fov: 50, seconds: 5.4, light: ['#ffd9ab', 22, [-0.4, 2.7, -1.6], [-0.9, 1.2, 1.3]], knocks: [0.5, 1.02, 1.54], cast: [['town4', { at: [-1.44, 1.05], y: 0.47, face: 0.05, clip: 'knock', from: 0 }], ['girl', { at: [0.7, 0.75], y: 0.1, face: 0.35, clip: 'idle', rate: 0.6, dead: true, head: [0, 0, 0.35] }]] },
  { place: 'street', from: [0, 1.75, -2.6], to: [0, 1.62, -3.6], look: [0, 1.3, -10], fov: 58, seconds: 5.4, light: ['#ffe9cc', 60, [0.8, 2.6, -3], [0, 1.0, -9.5]], cast: horde(9, 0, -10.4, 0, [0, 0.5], 9) },
];

// a new chapter: the camera goes ahead of you to where it happens
export function chapterShot({ x, z }) {
  const deep = z > -3, at = deep ? -1.2 : z;
  return { place: null, from: [x * 0.35, 4.2, deep ? -9 : -4.2], to: [x * 0.82, 2.5, deep ? -7 : at + (x > 20 || x < -20 ? 0.5 : 4.6)], look: [x * 0.8, 1.4, at], lookTo: [x + (Math.abs(x) > 20 ? Math.sign(x) * 3 : 0), 1.3, at], fov: 55, seconds: 3.6, light: ['#ffd9ab', 60, [x * 0.8, 5.5, at + 4.5], [x, 0.6, at]] };
}

const roof = ['#ffc58a', 45, [3, 4, -2], [0, 1.2, -9]];
export const ENDING_SHOTS = {
  everyone: [
    { place: 'ward', from: [1.6, 1.55, -0.6], to: [0.9, 1.5, 0.1], look: [-1.6, 1.3, 1.4], fov: 48, light: ['#fff0d8', 18, [1.5, 2.5, 0.2], [-1.6, 1.2, 1.4]], cast: [['asha', { at: [-1.1, 1.0], face: 2.2, clip: 'nervousF', rate: 0.7 }], ['dinesh', { at: [-2.2, 1.9], face: 1.5, clip: 'still', rate: 0.3 }]] },
    { place: 'street', dawn: 1, from: [1.6, 1.5, -6.4], to: [0.7, 1.5, -7.2], look: [0, 1.4, -9.6], fov: 44, light: roof, cast: [['mira', { at: [0, -9.4], face: 0.35, clip: 'nervousF' }]] },
    { place: 'street', dawn: 1, from: [1.4, 1.5, -7.2], to: [2.2, 1.7, -6.2], look: [1.2, 1.4, -11], fov: 50, light: roof, cast: [['mira', { at: [0.2, -9.4], face: 0.9, clip: 'nervousF' }], ['dinesh', { at: [2.4, -13.6], face: 0, clip: 'walk', rate: 0.9, go: [0, 0.5] }]] },
  ],
  donor: [
    { place: 'home', from: [0.35, 1.6, 0.6], to: [0.15, 1.58, 1.5], look: [0, 1.5, 3.5], fov: 48, light: ['#ffd9ab', 12, [0.7, 2.4, 1.6], [0, 1.4, 3.3]], cast: [['asha', { at: [0, 3.2], face: PI, clip: 'nervousF', rate: 0.7, head: [0.3, 0, 0] }]] },
    { place: 'street', dawn: 0.9, from: [-6, 2.4, -7.6], to: [5, 2.6, -7.2], look: [-2, 1.1, -3], lookTo: [2, 1.1, -3], fov: 55, steady: true, light: roof, cast: Array.from({ length: 9 }, (_, i) => [['town1', 'town2', 'town4', 'suraj'][i % 4], { at: [-6.4 + i * 1.35, -4.4 - (i % 2) * 0.3], face: PI / 2, clip: i % 4 < 2 ? 'nervousF' : 'nervous', rate: 0.7, from: i }]) },
    { place: 'street', dawn: 1, from: [6, 1.4, -9.4], to: [9, 2.6, -9.8], look: [14, 1.3, -11], fov: 48, light: roof, cast: [['mira', { at: [10.6, -11], face: 1.1, clip: 'nervousF' }]] },
  ],
  tea: [
    { place: 'home', from: [1.65, 1.42, 0.6], to: [2.05, 1.44, 1.15], look: [2.9, 1.28, 2.1], fov: 40, light: ['#ffd9ab', 13, [2.1, 2.3, 0.4], [2.9, 1.2, 2]], cast: [['mira', { at: [2.95, 2.05], face: -2.5, clip: 'nervousF' }]] },
    { place: 'home', from: [3.9, 1.35, 1.6], to: [3.5, 1.25, 1.9], look: [2.35, 0.85, 3.2], fov: 42, light: ['#ffd9ab', 11, [2.6, 2.4, 1.6], [2.3, 0.8, 3.1]], cast: [['mira', { at: [1.75, 2.3], face: 0.5, clip: 'nervousF' }]] },
    { place: 'street', from: [0, 4.4, -3.2], to: [0, 3.4, -2.6], look: [0, 0.9, -9], fov: 56, light: ['#ffcf98', 60, [0, 5, -3], [0, 0, -9]], cast: horde(12, 0, -8.6, 0, [0, 0], 5).map(([w, p]) => [w, { ...p, clip: 'idle', rate: 0.5 }]) },
  ],
  property: [
    { place: 'home', knocks: [0.6, 1.1], from: [-0.75, 1.4, -0.2], to: [-0.6, 1.42, 0.25], look: [0.15, 1.3, 3], fov: 46, light: ['#dfe9ff', 13, [-0.4, 2.4, 0.2], [0.2, 1.2, 2.4]], cast: [['mira', { at: [-0.1, 1.75], face: 0.15, clip: 'nervousF', rate: 1.2 }]] },
    { place: 'home', from: [3.3, 1.7, 2.2], to: [2.8, 1.35, 2.6], look: [2.35, 0.78, 3.2], fov: 40, light: ['#dfe9ff', 12, [2.4, 2.4, 2], [2.35, 0.8, 3.2]], cast: [] },
    { place: 'ward', from: [0, 1.6, 5.2], to: [0, 1.5, 0.6], look: [0, 1.3, -5], fov: 56, steady: true, light: ['#dff0ff', 26, [0, 2.5, 1], [0, 1, -4]], cast: [['dinesh', { at: [0, -3.6], face: PI, clip: 'walk', rate: 0.6, go: [0, -0.12] }]] },
  ],
  feet: [
    { place: 'home', from: [0.75, 1.5, 1.2], to: [0.5, 1.45, 1.7], look: [0, 1.4, 3.4], fov: 46, light: ['#cfe0ff', 8, [0.4, 2.4, 1.2], [0, 1.3, 3.2]], cast: [['mira', { at: [0.05, 3.0], face: 0.1, clip: 'nervousF' }]] },
    { place: 'home', from: [-0.5, 1.5, 3.3], to: [-0.35, 1.52, 3.0], look: [0.05, 1.32, 1.7], fov: 40, light: ['#cfe0ff', 8, [0.7, 2.4, 2.8], [0, 1.4, 1.8]], cast: [['mira', { at: [0.1, 1.75], face: -0.2, clip: 'nervousF', rate: 1.3 }]] },
    { place: 'home', from: [0.3, 0.32, 1.4], to: [0.12, 0.2, 2.5], look: [0, 0.1, 4], fov: 50, light: ['#cfe0ff', 6, [0, 2.3, 2], [0, 0, 3.9]], cast: [] },
  ],
};

// after you fall: you, on the ground, and then not
const cold = ['#a9c9dc', 40, [2, 4.4, -3], [0, 0.6, -5]];
const you = (part) => ['jogger', { dead: true, clip: 'idle', rate: 0.6, ...part }];
export const WAKING_SHOTS = [
  { place: 'street', from: [1.7, 0.5, -6.6], to: [1.1, 1.0, -7.2], look: [0, 0.5, -4.6], lookTo: [0, 1.2, -4.6], fov: 48, tilt: 0.3, light: cold, cast: [you({ at: [0, -4.6], face: PI, clip: 'crawl', rate: 0.5 })] },
  { place: 'street', from: [0.7, 1.3, -6.2], to: [0.35, 1.5, -5.9], look: [0, 1.45, -4.6], fov: 40, light: cold, cast: [you({ at: [0, -4.6], face: PI, head: [0.3, 0, 0.4] })] },
  { place: 'street', from: [-9, 5.6, -5], to: [6, 4.6, -5.6], look: [-6, 0.8, -14], lookTo: [6, 0.8, -14], fov: 55, steady: true, light: ['#ffb463', 70, [0, 6, -8], [0, 0, -14]], cast: horde(6, 0, -11.5, 1.2, [0.25, 0], 7) },
  { place: 'street', from: [0.6, 1.9, -2.7], to: [0.5, 1.8, -3.0], look: [-0.3, 1.2, -10], fov: 58, light: cold, cast: [you({ at: [0, -5.4], face: PI, clip: 'walk', go: [0, -0.35] })] },
];
export const TURNED_SHOTS = {
  heard: [
    { place: 'street', from: [1.5, 1.5, -4.6], to: [1.2, 1.55, -4.2], look: [0, 1.35, -2.6], fov: 44, light: ['#ffd9ab', 26, [0.5, 2.9, -1.4], [0, 1.1, -2.6]], cast: [you({ at: [0, -2.75], face: 0, clip: 'still', rate: 0.3 })] },
    { place: 'home', from: [0.75, 1.5, 1.2], to: [0.5, 1.45, 1.7], look: [0, 1.4, 3.4], fov: 46, light: ['#ffd9ab', 9, [0.4, 2.4, 1.2], [0, 1.3, 3.2]], cast: [['town1', { at: [0.05, 3.0], face: 0.1, clip: 'nervousF', rate: 0.6 }]] },
    { place: 'street', dawn: 0.9, from: [2.6, 1.7, -6.4], to: [2.0, 1.6, -5.6], look: [0, 1.2, -2.6], fov: 46, light: ['#ffc58a', 30, [2, 4, -6], [0, 1, -2.6]], cast: [you({ at: [0, -2.75], face: 0, clip: 'still', rate: 0.3 })] },
  ],
  count: [
    { place: 'street', from: [-1.4, 1.6, -4.4], to: [-1.1, 1.6, -4.0], look: [0, 1.35, -2.6], fov: 44, light: cold, cast: [you({ at: [0, -2.75], face: 0, clip: 'idle' })] },
    { place: 'home', from: [0.3, 0.9, 0.6], to: [0.2, 1.1, 1.5], look: [0, 1.4, 3.6], fov: 50, light: ['#cfe0ff', 6, [0, 2.3, 2], [0, 1, 3.9]], cast: [] },
    { place: 'street', from: [0, 3.4, -4.2], to: [0, 4.6, -4.6], look: [0, 1.0, -8.6], fov: 54, light: cold, cast: [you({ at: [0, -6.4], face: PI, clip: 'walk', go: [0, -0.3] }), ...horde(5, 0, -11, 0.4, [0, 0], 4)] },
  ],
  shot: [
    { place: 'street', from: [2.2, 0.7, -8.2], to: [1.7, 0.8, -8.0], look: [0, 1.2, -10], fov: 46, light: ['#ffd9ab', 40, [3, 3, -6], [0, 0.6, -10]], cast: [['town4', { at: [0.4, -10.4], face: 0.4, clip: 'nervous' }], ['town1', { at: [-0.7, -10.8], face: 0.6, clip: 'nervousF' }]] },
    { place: 'street', from: [0, 2.0, -9.5], to: [0, 1.7, -7.6], look: [0, 1.4, 0], fov: 50, light: ['#ffd9ab', 34, [0.5, 3.2, -3], [0, 1, -1]], cast: [] },
    { place: 'street', dawn: 0.8, from: [4, 4.4, -7.4], to: [7, 5.2, -7.8], look: [-4, 0.6, -13], fov: 56, light: ['#ffc58a', 40, [2, 5, -6], [-2, 0, -12]], cast: [] },
  ],
  them: [
    { place: 'street', from: [1.4, 1.6, -7.8], to: [1.0, 1.6, -8.2], look: [0, 1.45, -10.4], fov: 46, light: cold, cast: [you({ at: [0, -10.4], face: 0.3 }), ...horde(6, 0, -12.4, 0.3, [0, 0], 8).map(([w, p]) => [w, { ...p, clip: 'idle', rate: 0.5 }])] },
    { place: 'street', from: [0.35, 1.62, -9.2], to: [0.2, 1.6, -9.5], look: [0, 1.5, -10.4], fov: 34, light: cold, cast: [you({ at: [0, -10.4], face: 0.3, head: [0.2, 0, 0.3] })] },
    { place: 'street', from: [0, 4.6, -3.4], to: [0, 3.2, -2.9], look: [0, 1, -9.6], fov: 56, light: ['#ffcf98', 60, [0, 5, -3], [0, 0, -9]], cast: horde(12, 0, -9, 0, [0, 0], 5).map(([w, p]) => [w, { ...p, clip: 'idle', rate: 0.5 }]) },
  ],
};

// Lines with a picture of their own, by the words, or by whose words they are. 'you' is whoever the player is tonight.
// The rest are staged where they are said (talkie.js).
const HALDEN = { place: 'street', from: [-12.6, 1.5, -6.9], to: [-13.6, 1.45, -7.4], look: [-18.2, 1.35, -10.4], fov: 50, light: ['#bcd4ea', 34, [-14.6, 3.6, -7], [-19, 1.2, -10.7]], cast: [] };
const TENT = { place: 'street', from: [14.4, 1.7, -40.6], to: [15.2, 1.6, -41.6], look: [17.5, 1.5, -46], fov: 48, light: ['#e6efff', 40, [14.6, 4, -40.5], [17.4, 1.2, -45]], cast: [] };
const BUS = { place: 'street', from: [11.6, 1.5, -5.7], to: [12.4, 1.6, -6.1], look: [17.2, 1.7, -8.6], fov: 50, light: ['#ffcf98', 40, [11.5, 4, -5], [16.5, 1.4, -8.6]], cast: [] };
const LETTER = { place: 'home', from: [-2.2, 1.25, 1.55], to: [-2.4, 1.2, 1.8], look: [-3.0, 0.95, 3.2], fov: 44, light: ['#ffd9ab', 7, [-1.9, 2.1, 1.9], [-3, 0.9, 3.2]], cast: [['town1', { at: [-3.0, 3.2], face: PI - 0.25, head: [0.3, 0, 0], clip: 'sitF', mood: 'sad' }]] };
const COUNTER = { place: 'store', from: [-3.3, 1.55, 1.9], to: [-3.6, 1.5, 2.3], look: [-4.2, 1.35, 3.95], fov: 42, light: ['#ffd9ab', 12, [-3, 2.3, 1.9], [-4.2, 1.2, 3.9]], cast: [['town2', { at: [-4.2, 3.95], face: PI - 0.3, clip: 'listenF', mood: 'plain' }]] };
const HILL = { place: 'street', from: [-13, 13, 6], to: [-8, 12, 6], look: [0, 0, -13], lookTo: [4, 0, -14], fov: 54, steady: true, light: ['#ffcf98', 60, [0, 7, -8], [0, 0, -12]], cast: horde(6, 0, -11, 0.6, [0.2, 0], 12) };
const lit = (power, at, to, colour = '#dff0ff') => [colour, power, at, to];
export const CUTS = {
  Halden: { radio: true, shots: [HALDEN] },
  Bishnu: { radio: true, shots: [BUS] },
  'Bishnu’s note': { shots: [BUS] },
  'Old Tamang': { radio: true, shots: [HILL] },
  'Kamala’s note': { shots: [LETTER] },
  'Rekha’s ledger': { shots: [COUNTER] },
  'Halden’s clipboard': { shots: [TENT] },
  'The clipboard man': { shots: [TENT] },
  'Halden. You know that name. You signed their form.': { shots: [{ place: 'ward', from: [1.5, 1.6, 2.7], to: [1.0, 1.55, 2.3], look: [-0.3, 1.35, 0.7], fov: 46, light: lit(16, [1.4, 2.5, 2.4], [-0.3, 1.2, 0.8]), cast: [['you', { at: [-0.75, 0.95], face: 0.85, clip: 'rest', mood: 'worry' }], ['asha', { at: [0.1, 0.35], face: -0.5, clip: 'listenF', mood: 'sad' }]] }] },
  'Slippers, dragging on the road. It is Hari, looking for his own front door.': { shots: [{ place: 'street', from: [4.4, 0.5, -11.4], to: [4.9, 0.7, -11.8], look: [6.6, 0.8, -14.6], fov: 50, light: lit(40, [3.6, 3, -11], [6.6, 0.6, -14.6], '#ffcf98'), cast: [['jogger', { at: [5.6, -13.8], face: 0.7, clip: 'walk', rate: 0.8, go: [0.2, 0.24], dead: true }]] }] },
  'Three knocks, then two. From inside the gym.': { shots: [{ place: 'street', from: [19.4, 1.5, -10.6], to: [21, 1.55, -10.9], look: [30, 3.2, -11.4], fov: 52, knocks: [0.3, 0.8, 1.3, 2.3, 2.8], light: lit(80, [19, 5, -10], [27, 1.5, -11], '#ffcf98'), cast: [] }] },
  'You wake and the chain is off your door. Kamala is gone.': { shots: [{ place: 'home', from: [0.4, 1.45, 0.4], to: [0.25, 1.4, 1.5], look: [0, 1.2, 4], fov: 46, light: lit(7, [0.4, 2.3, 1.2], [0, 1.1, 3.8], '#cfe0ff'), cast: [] }] },
  'Day 9. My legs moved today. Asha cried. So did I.': { shots: [{ place: 'ward', from: [1.7, 1.45, 2.9], to: [1.2, 1.45, 2.5], look: [-0.35, 1.35, 0.6], fov: 46, light: lit(17, [1.5, 2.5, 2.6], [-0.3, 1.2, 0.7]), cast: [['karki', { at: [-0.7, 0.35], face: 1.0, clip: 'rest', mood: 'glad' }], ['asha', { at: [0.25, 1.0], face: -2.2, clip: 'gladF', mood: 'glad' }]] }] },
  'Day 11. I climbed the stairs to my lab. Forty-two. I counted.': { shots: [{ place: 'lab', from: [0.35, 1.2, 1.4], to: [0.3, 1.35, 2.6], look: [0, 1.3, -2], fov: 48, steady: true, light: lit(20, [1, 2.5, 1.2], [0, 1, -1.4], '#e9e2c4'), cast: [['karki', { at: [-0.1, -2.6], face: 0, clip: 'stroll', rate: 0.6, go: [0, 0.62], mood: 'glad' }]] }] },
  'Day 14. The fever won’t break. If I change, keep me away from the school.': { shots: [{ place: 'ward', from: [2.0, 1.2, -3.1], to: [1.6, 1.15, -3.3], look: [-0.1, 0.85, -4.6], fov: 46, tilt: 0.08, light: lit(9, [1.4, 2.2, -3.2], [-0.2, 0.7, -4.7], '#a9c9dc'), cast: [['karki', { at: [-0.2, -4.7], face: 0.6, clip: 'crouch', mood: 'sad' }]] }] },
  'He walks to your wall, sits down against it, and goes on counting.': { shots: [{ place: 'street', from: [0.7, 1.5, -2.7], to: [0.4, 1.4, -2.9], look: [-1.3, 1.15, -6.4], fov: 50, light: lit(26, [1.4, 3.2, -2.6], [-1.4, 0.9, -6.2], '#ffd9ab'), cast: [['dinesh', { at: [-1.4, -7.3], face: -0.2, clip: 'stroll', rate: 0.55, go: [-0.1, 0.5], mood: 'plain' }]] }] },
  'He falls with one hand held out, as if there was a door there.': { shots: [{ place: 'street', from: [1.6, 0.8, -10.1], to: [1.3, 0.6, -10.3], look: [-1.4, 0.8, -12.4], fov: 48, light: lit(34, [2, 3, -9.6], [-1.4, 0.6, -12.4], '#ffd9ab'), cast: [['dinesh', { at: [-1.5, -12.6], face: 0.6, clip: 'death', from: 0, rate: 0.8, mood: 'sad' }]] }] },
  'Six beds. Six wristbands. No names, only numbers.': { shots: [{ place: 'ward', from: [0, 1.75, 5.2], to: [0, 1.6, 3.2], look: [0, 1.0, -1.6], fov: 54, steady: true, light: lit(24, [0, 2.5, 3.4], [0, 0.6, -0.6]), cast: [] }] },
  'You open your own door. The dead are all facing it.': { shots: [{ place: 'street', from: [0.5, 1.95, -2.4], to: [0.4, 1.8, -3.4], look: [0, 1.1, -10], fov: 58, light: ['#ffcf98', 60, [0.6, 4.4, -3.4], [0, 0.6, -9]], cast: horde(12, 0, -9, 0, [0, 0], 5).map(([w, p]) => [w, { ...p, clip: 'idle', rate: 0.5 }]) }] },
};
