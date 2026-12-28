// The other side of the door: the words and rules of the walk you take after you fall. No drawing here.
// The living knock three times and the dead miscount. This is where you find out why.

export const WAKING = [
  'You fell at your own door. Then you got up.',
  'It was not like getting up.',
  'There is something warm in every house. You can hear all of them breathing.',
  'Three things out here are still yours. Find them, while you can still count to three.',
];

// what is left of a life, lying in the street: three of these each time
export const LEFT = [
  { id: 'badge', x: -19.6, z: -14, name: 'A night-shift badge', words: 'The photograph is you. You try the name, and it comes out as air.' },
  { id: 'bell', x: 13.6, z: -11.2, name: 'A bicycle bell', words: 'Yellow. Mira rang it the whole way to school, to annoy you. It worked.' },
  { id: 'shoe', x: 7.4, z: -9.3, name: 'A shoe', words: 'It is yours. So that is why you walk like this.' },
  { id: 'flowers', x: 0.6, z: -18.7, name: 'Marigolds, in a cup', words: 'You know the word for these. You say it until it is only a noise.' },
  { id: 'kettle', x: -9.6, z: 2.2, name: 'Kamala’s kettle', words: 'You put out your hand to see if it is warm. It is your hand that is cold.' },
  { id: 'chalk', x: 11.6, z: 1.9, name: 'A piece of chalk', words: 'Karki Sir taught you to count on this wall. One. Two. There was another one.' },
];

const SPOKEN = {
  first: 'It is warm. Then it is quiet. You had been about to say sorry.',
  again: 'You don’t say sorry this time.',
  home: 'There is a light in your own window. Somebody else is holding your door now. Go home, and knock.',
  door: 'Three times. The living knock three times. Lift your hand.',
  slip: 'Your hand does it again, without you.',
};
export const said = (id) => SPOKEN[id];

export const ENDS = {
  heard: {
    name: 'Three',
    lines: [
      'Three. Then you stop. It is the hardest thing you have ever done.',
      'On the other side somebody breathes out. She knows what three means.',
      'She does not open. She puts her hand on the wood, where yours is, and stays there until it is light.',
    ],
  },
  count: {
    name: 'Four, or Five',
    lines: [
      'It was not three. You meant it to be three.',
      'Inside, somebody lowers the lamp, the way you used to.',
      'You were always so careful about that door.',
    ],
  },
  shot: {
    name: 'On the Way Home',
    lines: [
      'They did it well. They aimed for the head, and one of them said sorry.',
      'You had been on your way home.',
      'Nobody on this street will ever know how far you got.',
    ],
  },
  them: {
    name: 'One of Many',
    lines: [
      'You stop in the road, because the others have stopped.',
      'There was a number. It was a small one.',
      'Somewhere a door opens, and all of you turn your heads.',
    ],
  },
};
export const END_COUNT = Object.keys(ENDS).length;
export const everyWord = () => [...WAKING, ...LEFT.map((l) => l.words), ...Object.values(SPOKEN), ...Object.values(ENDS).flatMap((e) => e.lines)];

// ---------- the rules ----------
export const NEED = 3;
export const newSelf = () => ({ mind: 0.62, body: 1, found: 0, bites: 0 });
// what is left of you runs out by itself in a little under four minutes, and faster close to somebody warm
export function fade(self, seconds, hunger = 0) {
  self.mind = Math.max(0, self.mind - seconds * (0.0032 + hunger * 0.012));
  return self;
}
export function remember(self) {
  self.found++;
  self.mind = Math.min(1, self.mind + 0.24);
  return self;
}
// it mends the body, and costs you
export function bite(self) {
  self.bites++;
  self.body = Math.min(1, self.body + 0.5);
  self.mind = Math.max(0, self.mind - 0.3);
  return self;
}
export function shot(self, away) {
  self.body = Math.max(0, self.body - (away < 4 ? 0.22 : 0.14));
  return self;
}
// how likely the hand is to knock once more than you asked it to
export const slips = (self) => (self.mind > 0.5 ? 0 : self.mind > 0.3 ? 0.25 : 0.7);
export const endOf = (self, knocks) => (self.body <= 0 ? 'shot' : self.mind <= 0 ? 'them' : knocks === undefined ? null : knocks === 3 ? 'heard' : 'count');
// seen from the front, in the open, close enough for a torch
export const sees = ({ away, off, open }) => open && away < 8.5 && Math.abs(off) < (away < 2 ? 1.1 : 0.55);

// which endings somebody has reached; a damaged save starts again
export function readEnds(text) {
  try {
    const list = JSON.parse(text);
    return Array.isArray(list) ? [...new Set(list.filter((id) => Object.hasOwn(ENDS, id)))] : [];
  } catch {
    return [];
  }
}
