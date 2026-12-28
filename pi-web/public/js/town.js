// What stops you in the street: walls, cars, trees and fences, as seen from above. It matches art/street.py.
import { QUARTER } from './quarter.js';

const SOLID = [], ROUND = [];
// x, z, heading, width, depth; low things block feet but not eyes
const wall = (x, z, yaw, w, d, low = false) => SOLID.push({ x, z, s: Math.sin(yaw), c: Math.cos(yaw), w: w / 2, d: d / 2, low });
const round = (x, z, r) => ROUND.push({ x, z, r });

for (const [x, z, yaw, w, d] of [
  [-15.5, -17.5, 0.62, 6.6, 7], [-7.6, -22.5, 0.22, 6.2, 6.5], [0.6, -23.5, -0.03, 7, 7], [9.4, -22, -0.3, 6.2, 6.5],
  [16.8, -16.8, -0.7, 6.4, 7],
  [0, 5.05, 0, 7.2, 6.4], [-19.5, 4.2, -0.2, 6.4, 6.4], [19.5, 4.4, 0.2, 6.4, 6.4],
]) wall(x, z, yaw, w + 0.2, d + 0.2);
// the two houses you can go into: back, sides, and a front with a doorway; then what stands inside
for (const x of [-10.5, 10.5]) {
  wall(x, 5.6, 0, 6.4, 0.2);
  for (const side of [-1, 1]) {
    wall(x + side * 3.1, 2.4, 0, 0.2, 6.4);
    wall(x + side * 1.86, -0.8, 0, 2.48, 0.2);
  }
}
// both face the road, so their left and right are swapped
for (const [x, z, w, d] of [[-11.8, 3.3, 1.3, 0.85], [-8.4, 4.4, 1.5, 2.05], [-12.1, 5.3, 1, 0.4], [-13.2, 1.1, 0.6, 1.9], [10.3, 3.9, 1.6, 0.8], [13.35, 3.3, 0.3, 3.6], [7.65, 4.1, 0.3, 2.4], [8.8, 1.5, 0.7, 0.7]]) wall(x, z, 0, w, d, true);
wall(5.2, -10.4, 0.5, 4.3, 1.8, true);
wall(-12.5, -12.6, 3.0, 4.3, 1.8, true);
wall(-19, -10.7, 0.45, 5.6, 2.1);
wall(17.4, -8.95, -0.05, 7.4, 2.2);
wall(-7.6, -9.6, 0, 2.7, 0.7, true);
for (const [x0, x1, z] of [[-19, -11.5, -5.75], [11.5, 19, -5.75], [-24, -11, -16.4], [3.4, 7.5, -16.4], [-8, -3.4, -5.75], [3.4, 8, -5.75]]) wall((x0 + x1) / 2, z, 0, x1 - x0, 0.12, true);
for (const [x, z] of [[-22, -15.4], [-5.2, -15.4], [12.5, -15.4]]) round(x, z, 0.18);
for (const [x, z] of [[-9.4, -5], [6.8, -17.6], [11.8, -4.4], [-3.9, -19.2]]) round(x, z, 0.26);
for (const [x, z] of [[-2.9, -6.6], [-3.9, -7], [5.2, -6.6]]) round(x, z, 0.42);
round(1.35, -5.55, 0.14);
// the back road, and everything on it
for (const [x, z, yaw, w, d, low] of QUARTER.solid) wall(x, z, yaw, w, d, Boolean(low));
for (const [x, z, r] of QUARTER.round) round(x, z, r);
// nobody's land on either side of the first street. It stops feet; eyes and bullets go over it
for (const [x, z, w, d] of [[-30.4, -11.2, 14, 42.2], [31.2, -11.2, 14, 42.2]]) SOLID.push({ x, z, s: 0, c: 1, w: w / 2, d: d / 2, low: true, bare: true });
// your own porch: you leave it over the rail and come back the same way
round(0, 0, 1.75);

// all of it, for the radar
export const plan = () => ({ solid: SOLID, round: ROUND });

// the doors that open: where they are, which way you face coming out, and what is behind them
export const DOORS = [
  { x: -11.26, z: -13.83, out: 0.62, room: 'home' }, { x: -7.68, z: -17.15, out: 0.22, room: 'store' }, { x: -0.96, z: -18.09, out: -0.03, room: 'home' },
  { x: 9.05, z: -16.67, out: -0.3, room: 'ward' }, { x: 12.31, z: -13.46, out: -0.7, room: 'store' }, { x: -17.22, z: -0.59, out: 2.94, room: 'ward' }, { x: 19.73, z: -0.9, out: 3.34, room: 'home' },
  ...QUARTER.doors.map(([x, z, out, room]) => ({ x, z, out, room })),
];
// what can be searched without opening a front door
export const OUTSIDE = [
  ['the medicine cabinet', -12.1, 4.55, 1.2], ['the drawers under the bed', -8.4, 2.9, 0.5], ['the bookshelf', 12.7, 3.1, 1.2],
  ['the wreck', 5.4, -8.6, 0.8], ['the car boot', -10.4, -11.6, 0.8], ['the bins', -7.6, -8.7, 0.8], ['the bus', 13.2, -8.6, 1],
  ...QUARTER.spots,
];
let indoorsNow = null;
export function enterRoom(room) {
  indoorsNow = room && {
    wide: room.wide / 2, deep: room.deep / 2,
    solid: room.solid.map(([x, z, w, d, low]) => ({ x, z, s: 0, c: 1, w: w / 2, d: d / 2, low: Boolean(low) })),
  };
}
export const reach = () => (indoorsNow ? { left: -indoorsNow.wide, right: indoorsNow.wide, far: -indoorsNow.deep, near: indoorsNow.deep } : { left: -34, right: 34, far: -53, near: -3 });

const EDGE = { left: -34.6, right: 34.6, far: -56, near: 8 };

// moves a point out of everything it is inside of, so feet slide along walls
export function slide(p, r) {
  for (const b of indoorsNow?.solid || SOLID) {
    const dx = p.x - b.x, dz = p.z - b.z, lx = dx * b.c - dz * b.s, lz = dx * b.s + dz * b.c;
    const ox = b.w + r - Math.abs(lx), oz = b.d + r - Math.abs(lz);
    if (ox <= 0 || oz <= 0) continue;
    const mx = ox < oz ? Math.sign(lx || 1) * ox : 0, mz = ox < oz ? 0 : Math.sign(lz || 1) * oz;
    p.x += mx * b.c + mz * b.s;
    p.z += -mx * b.s + mz * b.c;
  }
  for (const c of indoorsNow ? [] : ROUND) {
    const dx = p.x - c.x, dz = p.z - c.z, away = Math.hypot(dx, dz) || 0.001, over = c.r + r - away;
    if (over > 0) {
      p.x += (dx / away) * over;
      p.z += (dz / away) * over;
    }
  }
  const e = indoorsNow ? reach() : EDGE;
  p.x = Math.max(e.left, Math.min(e.right, p.x));
  p.z = Math.max(e.far, Math.min(e.near, p.z));
  return p;
}
const inside = (x, z) => (indoorsNow?.solid || SOLID).some((b) => !b.low && Math.abs((x - b.x) * b.c - (z - b.z) * b.s) < b.w && Math.abs((x - b.x) * b.s + (z - b.z) * b.c) < b.d);
export function clear(a, b) {
  const steps = Math.ceil(Math.hypot(b.x - a.x, b.z - a.z) / 0.15);
  for (let i = 1; i < steps; i++) if (inside(a.x + ((b.x - a.x) * i) / steps, a.z + ((b.z - a.z) * i) / steps)) return false;
  return true;
}
// what a bullet meets first: { at, face, low }, low for cars, bins and other things below shoulder height, or null for the sky.
// skip: how far in front of the camera the shooter stands
export function strikeAt(from, way, skip = 0) {
  const at = { x: 0, y: 0, z: 0 }, boxes = indoorsNow?.solid || SOLID;
  for (let far = skip + 0.5; far < 30; far += 0.06) {
    at.x = from.x + way.x * far;
    at.y = from.y + way.y * far;
    at.z = from.z + way.z * far;
    if (at.y <= ground(at)) return { at: { ...at, y: ground(at) }, face: { x: 0, y: 1, z: 0 }, low: false };
    for (const b of boxes) {
      if (b.bare) continue;
      const dx = at.x - b.x, dz = at.z - b.z, lx = dx * b.c - dz * b.s, lz = dx * b.s + dz * b.c, ox = b.w - Math.abs(lx), oz = b.d - Math.abs(lz);
      if (ox < 0 || oz < 0 || at.y > (b.low ? 1.1 : 5)) continue;
      const nx = ox < oz ? Math.sign(lx) : 0, nz = ox < oz ? 0 : Math.sign(lz), push = Math.min(ox, oz);
      const x = nx * b.c + nz * b.s, z = -nx * b.s + nz * b.c;
      return { at: { x: at.x + x * push, y: at.y, z: at.z + z * push }, face: { x, y: 0, z }, low: Boolean(b.low) };
    }
  }
  return null;
}
export const isFree = (p, r = 0.3) => {
  const q = slide({ x: p.x, z: p.z }, r);
  return Math.hypot(q.x - p.x, q.z - p.z) < 0.01;
};
export const indoors = (p) => Boolean(indoorsNow) || (p.z > -0.8 && p.z < 5.6 && Math.abs(Math.abs(p.x) - 10.5) < 3.1);
// how high the ground is, as it was modelled: a net of heights filled in once the street has arrived. Without it (in the
// tests, and before it has loaded) the road is level and everything beside it stands a step higher
const NET = { x: -38, z: -58, size: 0.2, wide: 381, deep: 351, high: null };
const paved = (p) => (p.z < -7.4 && p.z > -14.6) || (p.z < -34 && p.z > -41);
export function layGround(parts) {
  // the back road arrives later and is added to what is there
  const high = NET.high || new Float32Array(NET.wide * NET.deep).fill(-1);
  for (const { position, index } of parts) {
    const at = (i, k) => position[index[i] * 3 + k];
    for (let i = 0; i < index.length; i += 3) {
      const [ax, ay, az, bx, by, bz, cx, cy, cz] = [0, 1, 2].flatMap((v) => [at(i + v, 0), at(i + v, 1), at(i + v, 2)]);
      const area = (bx - ax) * (cz - az) - (cx - ax) * (bz - az), flat = Math.abs(area) / Math.hypot((by - ay) * (cz - az) - (bz - az) * (cy - ay), area, (bx - ax) * (cy - ay) - (by - ay) * (cx - ax));
      // walls and roofs are not ground
      if (Math.max(ay, by, cy) > 0.4 || !(flat > 0.8)) continue;
      const cell = (v, from) => (v - from) / NET.size;
      for (let z = Math.max(0, Math.ceil(cell(Math.min(az, bz, cz), NET.z))); z <= Math.min(NET.deep - 1, cell(Math.max(az, bz, cz), NET.z)); z++) for (let x = Math.max(0, Math.ceil(cell(Math.min(ax, bx, cx), NET.x))); x <= Math.min(NET.wide - 1, cell(Math.max(ax, bx, cx), NET.x)); x++) {
        const px = NET.x + x * NET.size, pz = NET.z + z * NET.size;
        const b = ((px - ax) * (cz - az) - (cx - ax) * (pz - az)) / area, c = ((bx - ax) * (pz - az) - (px - ax) * (bz - az)) / area;
        if (b < -1e-6 || c < -1e-6 || b + c > 1 + 1e-6) continue;
        const n = z * NET.wide + x, y = ay + (by - ay) * b + (cy - ay) * c;
        if (y > high[n]) high[n] = y;
      }
    }
  }
  NET.high = high;
}
export const ground = (p) => {
  if (indoorsNow) return 0;
  if (indoors(p)) return 0.12;
  const level = paved(p) ? 0 : 0.1;
  if (!NET.high) return level;
  const fx = (p.x - NET.x) / NET.size, fz = (p.z - NET.z) / NET.size, x = Math.floor(fx), z = Math.floor(fz);
  if (x < 0 || z < 0 || x >= NET.wide - 1 || z >= NET.deep - 1) return level;
  const n = z * NET.wide + x, h = NET.high, kx = fx - x, kz = fz - z;
  const [a, b, c, d] = [h[n], h[n + 1], h[n + NET.wide], h[n + NET.wide + 1]];
  return Math.min(a, b, c, d) < 0 ? level : (a * (1 - kx) + b * kx) * (1 - kz) + (c * (1 - kx) + d * kx) * kz;
};
// what a step sounds like
export const underfoot = (p) => (indoors(p) ? 'wood' : paved(p) ? 'road' : 'grass');

// where the dead come from, and where small useful things lie
export const ARRIVE = [[-21.5, -13.8], [-16.6, -7], [-5.5, 7], [5.5, 7], [13.2, -18.6], [3, -18.4], [-3, -17.8], [21.8, -13.6], [-9.5, -17.4], [15.4, -1.2], [-15.6, -1.4], [21.5, -2.5]].map(([x, z]) => ({ x, z }));
export const ARRIVE_NORTH = [[-22, -20], [22.8, -22], [-12, -31], [6.8, -31], [21, -31], [-32, -43.6], [-21.5, -51.5], [-12, -53.4], [2.5, -52], [13, -54.6], [28.4, -52.6], [32.4, -34.4], [-33, -34.6], [14, -36], [-10, -39], [1, -38.6]].map(([x, z]) => ({ x, z }));
export const LOOT = [[-9.6, 2.2], [11.6, 1.9], [-19.6, -14], [-14.6, -10.9], [3.2, -12.2], [7.4, -9.3], [19.5, -11], [13.6, -11.2], [-6, -7], [8.7, -7], [0.6, -18.7], [-6.8, -18.2], [-5.5, 1.5], [5.5, 1.5], [15.2, -2]].map(([x, z]) => ({ x, z }));
export const LOOT_NORTH = [[-22.4, -24], [4.8, -25.6], [22.6, -27], [-13, -30.4], [6.6, -29.6], [-31, -46.6], [-22, -49.4], [-11.6, -48.2], [-15.6, -52.2], [0.6, -51.4], [8.6, -50.6], [3.6, -44], [21, -50.4], [23, -45.2], [-8.4, -35], [8.6, -34.8], [24, -40.4], [-26, -39.8]].map(([x, z]) => ({ x, z }));
