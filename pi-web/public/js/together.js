// Playing with others: the terms first, then which side you are on and whose street it is.
import { PIECES, TERMS_VERSION, turnedFace } from './rules.js';

const SIDES = {
  h: ['The living', 'You have a pistol and two and a half minutes. Stay alive.'],
  z: ['The dead', 'You are faster than they are. Bite them until they join you.'],
};

export function createTogether({ el, sheet, back, foot, attempt, toast, net, shop, remembered, now, take, home, signIn, play }) {
  const me = () => now().me;
  let side = remembered.get('side') === 'z' ? 'z' : 'h';

  // ---------- the terms ----------
  // the same page that is linked under More, so there is only one text
  async function read() {
    const answer = await fetch(window.outbreakCall ? 'terms.html' : '/terms.html');
    if (!answer.ok) throw new Error('The terms did not load. Check your signal and try again.');
    const page = new DOMParser().parseFromString(await answer.text(), 'text/html');
    return [...page.querySelectorAll('main > h2, main > p')].filter((node) => !node.querySelector('a')).map((node) => el(node.tagName.toLowerCase(), {}, node.textContent));
  }
  function tick(label, changed) {
    const b = el('button', { className: 'tick', role: 'checkbox', 'aria-checked': false, disabled: true, onclick: () => {
      b.setAttribute('aria-checked', b.getAttribute('aria-checked') !== 'true');
      changed();
    } }, el('i'), el('span', {}, label));
    return b;
  }
  async function terms(button) {
    const text = await attempt(button, read);
    if (!text) return;
    const box = el('div', { className: 'terms', tabIndex: 0, role: 'region', 'aria-label': 'Terms' }, text);
    const changed = () => { yes.disabled = ticks.some((t) => t.getAttribute('aria-checked') !== 'true'); };
    const ticks = [tick('I am an adult where I live, and at least 18.', changed), tick('I have read these terms and accept them. I know that no Pi can be won here.', changed)];
    const yes = el('button', { className: 'slab', disabled: true, onclick: async (e) => {
      const answer = await attempt(e.currentTarget, () => net.accept(TERMS_VERSION));
      if (!answer) return;
      take(answer);
      show();
    } }, 'Accept and go on');
    const hint = el('p', { className: 'quiet', style: 'margin:0' }, 'Scroll to the end to go on.');
    const reached = () => {
      if (box.scrollTop + box.clientHeight < box.scrollHeight - 24) return;
      for (const t of ticks) t.disabled = false;
      hint.textContent = '';
    };
    box.addEventListener('scroll', reached, { passive: true });
    sheet(back(), el('h2', {}, 'Before you play with others'), box, hint, ...ticks, foot(yes, el('button', { className: 'slab dim', onclick: home }, 'Not now')));
    // a tall screen may show all of it at once
    reached();
  }

  // ---------- the street ----------
  async function go(button, code) {
    const place = await attempt(button, () => net.joinOnline(code));
    if (!place) return;
    let done = null;
    const id = [...crypto.getRandomValues(new Uint8Array(6))].map((b) => b.toString(16).padStart(2, '0')).join('');
    const ended = await play(button, {
      live: place.live, room: place.room, only: place.only, night: place.night, me: { id, name: place.name, who: place.who, face: place.face, frame: place.frame, side },
      // one piece a night: asked for after a round, until the server has said yes
      told: () => {
        if (!me()?.pieceReady || done) return;
        done = net.doneOnline(place.visit).then((answer) => {
          take(answer);
          return answer;
        }).catch(() => { done = null; });
      },
    });
    if (ended === undefined) return;
    results(ended, await done);
  }
  function results(ended, gift) {
    if (ended?.problem) toast(ended.problem);
    if (!ended?.rounds) return show();
    sheet(el('h2', { style: 'margin-top:12vh' }, 'You left the street.'),
      el('p', { className: 'big' }, String(ended.best ?? ended.points ?? 0)),
      el('p', {}, `Your best round out of ${ended.rounds}.`),
      gift?.antidote ? el('p', {}, 'The third piece. You have a whole antidote now.') : gift?.piece && el('p', {}, 'You found a piece of an antidote.'),
      pieces(),
      foot(el('button', { className: 'slab', onclick: show }, 'Play again'), el('button', { className: 'slab dim', onclick: home }, 'Back to the door')));
    return undefined;
  }
  const pieces = () => el('div', { className: 'pieces' }, Array.from({ length: PIECES }, (_, i) => el('i', { className: i < me().pieces ? 'have' : '' })), el('span', {}, `${me().pieces} of ${PIECES} pieces`));

  function show() {
    if (!me()) return void sheet(back(), el('h2', {}, 'Play with others'), el('p', {}, 'Meet other players on the street, as one of the living or one of the dead. Sign in with Pi first.'),
      foot(el('button', { className: 'slab', onclick: (e) => signIn(e.currentTarget) }, 'Sign in with Pi')));
    const mine = me(), { friends = [] } = mine;
    if (!mine.agreed) return void sheet(back(), el('h2', {}, 'Play with others'),
      el('p', {}, 'Up to four players share a street, as the living or the dead. The computer plays whoever is missing, so there is always somebody to meet.'),
      el('p', {}, 'Please read and accept the terms first.'),
      foot(el('button', { className: 'slab', onclick: (e) => terms(e.currentTarget) }, 'Read the terms')));
    const about = el('p', {}, SIDES[side][1]), face = el('div', { className: 'me-card' });
    const picture = () => face.replaceChildren(shop.face(side === 'z' ? turnedFace(mine.face) : mine.face, mine.frame, 'large'), el('div', {}, el('b', {}, mine.hidden ? 'A pioneer' : mine.name), el('span', {}, side === 'z' ? 'One of the dead' : 'One of the living')));
    const choices = Object.entries(SIDES).map(([id, [name]]) => el('button', { 'aria-pressed': id === side, onclick: () => {
      side = id;
      remembered.set('side', id);
      choices.forEach((b, i) => b.setAttribute('aria-pressed', Object.keys(SIDES)[i] === id));
      about.textContent = SIDES[id][1];
      picture();
    } }, name));
    picture();
    sheet(back(), el('h2', {}, 'Play with others'),
      el('div', { className: 'where' }, choices), face, about,
      el('button', { className: 'slab', onclick: (e) => go(e.currentTarget) }, 'Find a street', el('small', {}, 'With anybody who is there')),
      el('button', { className: 'slab dim', style: 'margin-top:11px', onclick: (e) => go(e.currentTarget, mine.code) }, 'My own street', el('small', {}, 'Only for friends who guard it with you')),
      friends.length > 0 && el('ul', {}, friends.map((one) => el('li', {}, shop.face(one.face, one.frame), el('div', {}, el('b', {}, one.name)), el('button', { className: 'slab small', onclick: (e) => go(e.currentTarget, one.code) }, 'Join')))),
      el('p', { style: 'margin:18px 0 0' }, mine.pieceReady ? 'Stay for a whole round and you find a piece of an antidote. Once a night, whoever wins.' : 'You found tonight’s piece of an antidote.'),
      pieces(),
      el('p', { className: 'quiet' }, 'It costs nothing, and no Pi is won or lost. Everybody carries the same pistol. '));
  }
  return { show };
}
