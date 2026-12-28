// The radar: a round piece of the street around you, turned the way you look. What is dead shows red and beats when it has
// noticed you. A touch opens the whole town on one page.
import { DOORS, plan } from './town.js';

const SCALE = 9, FROM = { x: -40, z: -60 }, WIDE = 80, DEEP = 72;
export const REACH = 19;
const COLOURS = { dead: '#ff4a2a', awake: '#ff4a2a', alive: '#7fd6c4', loot: '#e8c37a', door: '#b9a78c', goal: '#ff6a41', dog: '#e8c37a' };

// where something is on the radar, from the middle, in metres: right of you is +x, ahead of you is -y
export function turnTo(me, yaw, at) {
  const dx = at.x - me.x, dz = at.z - me.z, c = Math.cos(yaw), s = Math.sin(yaw);
  return { x: dx * c - dz * s, y: dx * s + dz * c };
}

// the town from above, drawn once
function paint() {
  const c = document.createElement('canvas');
  c.width = WIDE * SCALE;
  c.height = DEEP * SCALE;
  const ink = c.getContext('2d');
  ink.scale(SCALE, SCALE);
  ink.translate(-FROM.x, -FROM.z);
  ink.fillStyle = '#1b1613';
  ink.fillRect(FROM.x, FROM.z, WIDE, DEEP);
  const strip = (x, z, w, d, colour) => { ink.fillStyle = colour; ink.fillRect(x, z, w, d); };
  // the ground you can stand on is a little lighter than nobody's land
  strip(-23.4, -32.4, 47.6, 40.4, '#332a24');
  strip(-35, -56, 70, 23.8, '#332a24');
  for (const [z, d] of [[-16.2, 10.3], [-42.6, 10.2]]) strip(z > -20 ? -23.4 : -35, z, z > -20 ? 47.6 : 70, d, '#54483d');
  strip(-23.4, -14.5, 47.6, 7, '#6b5d50');
  strip(-35, -41, 70, 7, '#6b5d50');
  strip(-0.9, -6, 1.8, 4.4, '#54483d');
  strip(-33.4, -52, 13, 9.4, '#54483d');
  strip(-19.5, -52.5, 12, 9.9, '#46574c');
  const { solid, round } = plan();
  for (const low of [true, false]) for (const b of solid) {
    if (b.bare || Boolean(b.low) !== low) continue;
    ink.save();
    ink.translate(b.x, b.z);
    ink.rotate(-Math.atan2(b.s, b.c));
    ink.fillStyle = low ? '#93816e' : '#cdb99c';
    ink.fillRect(-b.w, -b.d, b.w * 2, b.d * 2);
    ink.restore();
  }
  ink.fillStyle = '#5e6b4c';
  for (const r of round) if (r.r > 0.2 && r.r < 1.3) { ink.beginPath(); ink.arc(r.x, r.z, Math.max(0.35, r.r), 0, 7); ink.fill(); }
  ink.fillStyle = '#332a24';
  for (const door of DOORS) { ink.beginPath(); ink.arc(door.x - Math.sin(door.out) * 1.7, door.z - Math.cos(door.out) * 1.7, 0.45, 0, 7); ink.fill(); }
  return c;
}

const NAMES = [['Your door', 0, 3.6], ['Kamala', -10.5, 4.6], ['Karki Sir', 10.5, 4.6], ['White van', -18.4, -6.8], ['School bus', 17.4, -5.2], ['School gate', 20, -13.6], ['Fuel station', -27.4, -51], ['Market', -13.4, -48.2], ['Rekha’s shop', -3.2, -45.4], ['Playground', 7.6, -52.6], ['Field station', 20.2, -51.4], ['Back road', 0, -37.1], ['Your street', 0, -10.4]];

export function createRadar({ canvas, page }) {
  const ink = canvas.getContext('2d'), size = canvas.width, half = size / 2, metre = half / REACH;
  let town = null, drawn = 0, shown = null;

  function mark(pen, x, y, kind, big, now) {
    pen.fillStyle = pen.strokeStyle = COLOURS[kind];
    pen.beginPath();
    if (kind === 'loot') pen.rect(x - big * 0.7, y - big * 0.7, big * 1.4, big * 1.4);
    else if (kind === 'door') pen.rect(x - big * 0.8, y - big * 0.35, big * 1.6, big * 0.7);
    else pen.arc(x, y, big * (kind === 'goal' ? 1.25 : 1), 0, 7);
    pen.globalAlpha = kind === 'dead' ? 0.62 : 1;
    pen.fill();
    if (kind === 'awake' || kind === 'goal') {
      // a ring going out: it has seen you, or it is where you are going
      const k = (now * (kind === 'goal' ? 0.8 : 1.6)) % 1;
      pen.globalAlpha = 1 - k;
      pen.lineWidth = big * 0.4;
      pen.beginPath();
      pen.arc(x, y, big * (1 + k * 2.2), 0, 7);
      pen.stroke();
    }
    pen.globalAlpha = 1;
  }
  function arrow(pen, x, y, big, turn = 0) {
    pen.save();
    pen.translate(x, y);
    pen.rotate(turn);
    pen.fillStyle = '#f4ead9';
    pen.beginPath();
    pen.moveTo(0, -big * 1.5);
    pen.lineTo(big, big);
    pen.lineTo(0, big * 0.45);
    pen.lineTo(-big, big);
    pen.fill();
    pen.restore();
  }

  return {
    // state: { me: {x, z}, yaw, marks: [{ x, z, kind }], room: the plan of the room you are in, bare: no street at all }
    draw(now, state) {
      shown = state;
      // twenty times a second is plenty for something this small
      if (now - drawn < 0.05 && now >= drawn) return;
      drawn = now;
      const { me, yaw, marks, room, bare } = state;
      ink.clearRect(0, 0, size, size);
      ink.save();
      ink.beginPath();
      ink.arc(half, half, half - 2, 0, 7);
      ink.clip();
      ink.fillStyle = '#14100e';
      ink.fillRect(0, 0, size, size);
      ink.save();
      ink.translate(half, half);
      ink.rotate(yaw);
      const near = room ? 2 : 1;
      ink.scale(metre * near, metre * near);
      ink.translate(-me.x, -me.z);
      if (room) {
        ink.fillStyle = '#2b231e';
        ink.fillRect(-room.wide / 2, -room.deep / 2, room.wide, room.deep);
        for (const [x, z, w, d, low] of room.solid) {
          ink.fillStyle = low ? '#5d5044' : '#cdb99c';
          ink.fillRect(x - w / 2, z - d / 2, w, d);
        }
      } else if (!bare) ink.drawImage((town ||= paint()), FROM.x, FROM.z, WIDE, DEEP);
      ink.restore();
      // rings, and the wedge you can see
      const beam = ink.createRadialGradient(half, half, 0, half, half, half);
      beam.addColorStop(0, 'rgba(255,226,180,.34)');
      beam.addColorStop(1, 'rgba(255,226,180,0)');
      ink.fillStyle = beam;
      ink.beginPath();
      ink.moveTo(half, half);
      ink.arc(half, half, half, -Math.PI / 2 - 0.5, -Math.PI / 2 + 0.5);
      ink.fill();
      ink.strokeStyle = 'rgba(220,209,191,.16)';
      ink.lineWidth = size / 110;
      ink.beginPath();
      ink.arc(half, half, half / 2, 0, 7);
      ink.stroke();
      const big = size / 30;
      for (const kind of ['door', 'loot', 'alive', 'dog', 'dead', 'awake', 'goal']) for (const m of marks) {
        if (m.kind !== kind) continue;
        let { x, y } = turnTo(me, yaw, m);
        x *= metre * near;
        y *= metre * near;
        const far = Math.hypot(x, y), edge = half - big * 1.6;
        if (far > edge) {
          // where you are going waits at the rim; the rest is simply too far away
          if (kind !== 'goal') continue;
          x *= edge / far;
          y *= edge / far;
        }
        mark(ink, half + x, half + y, kind, big, now);
      }
      arrow(ink, half, half, big);
      ink.restore();
      ink.strokeStyle = 'rgba(220,209,191,.55)';
      ink.lineWidth = size / 70;
      ink.beginPath();
      ink.arc(half, half, half - ink.lineWidth, 0, 7);
      ink.stroke();
    },
    // the whole town, drawn once on the page's own canvas; north is up
    open() {
      if (!shown || shown.room || shown.bare) return false;
      const pen = page.getContext('2d'), k = page.width / 72;
      page.height = Math.round(k * 68);
      pen.setTransform(k, 0, 0, k, 36 * k, 58 * k);
      pen.drawImage((town ||= paint()), FROM.x, FROM.z, WIDE, DEEP);
      pen.font = '600 2.3px Oswald, sans-serif';
      pen.textAlign = 'center';
      for (const m of shown.marks) if (m.kind !== 'awake' && m.kind !== 'dead') mark(pen, m.x, m.z, m.kind, 0.8, 0.3);
      Object.assign(pen, { fillStyle: '#f6ecdb', strokeStyle: 'rgba(13,10,9,.95)', lineWidth: 0.75, lineJoin: 'round' });
      for (const [name, x, z] of NAMES) {
        pen.strokeText(name, x, z);
        pen.fillText(name, x, z);
      }
      for (const m of shown.marks) if (m.kind === 'awake' || m.kind === 'dead') mark(pen, m.x, m.z, 'dead', 0.7, 0);
      arrow(pen, shown.me.x, shown.me.z, 1.2, -shown.yaw);
      return true;
    },
  };
}
