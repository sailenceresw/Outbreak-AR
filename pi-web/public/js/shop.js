// The shop: survivors, guns, finishes, faces, bags and help. Everything here is priced and handed over by the server; this only shows it.
import { FINISHES } from './gun.js';
import { DOG, FACES, FRAMES, FREE_FINISHES, GUNS, PRODUCTS, SURVIVORS, apart, keeps } from './rules.js';

const SHELVES = { people: 'People', gun: 'Guns', finish: 'Finishes', face: 'Faces', bag: 'Bags', help: 'Help' };
const SHELF_OF = { survivor: 'people', dog: 'people', frame: 'face' };
const WORDS = {
  gun: 'Every gun can be earned by surviving. Pi brings it sooner.',
  bag: 'Several things together, for less than they cost one by one.',
  face: 'Beside your health while you play, beside your name on the board, and over your head when you walk through other players’ nights. Looks only.',
  finish: 'Finishes change how your gun looks and nothing else.',
  help: 'For you, and for the people who fell tonight.',
};
const shelf = (kind) => Object.entries(PRODUCTS).filter(([, p]) => p.kind === kind);

// me(): the signed-in player or null. took(answer): the server's answer after a change. again(): back to the title
export function createShop({ el, sheet, back, attempt, toast, net, remembered, me, took, again, bought, dressing, spin }) {
  const ownsGun = (id) => (me() ? me().guns.includes(id) : id === 'pistol');
  const ownsSurvivor = (id) => (me() ? me().survivors.includes(id) : id === 'neighbour');
  const owns = (id) => ownsGun(id) || ownsSurvivor(id) || Boolean(me()?.owned.includes(id) || me()?.faces.includes(id) || me()?.frames.includes(id) || (id === 'sheru' && me()?.sheru));
  // the picture beside a name
  const face = (id, frame = 'frame-plain', size = '') => el('i', { className: `face ${frame} ${size}` }, el('img', { src: `${window.outbreakPictures ?? '/img/'}faces/${FACES[id] ? id : 'face-neighbour'}.webp`, alt: '', width: 160, height: 160, loading: 'lazy' }));
  // who goes out: your own when the night counts, whoever you are trying when it doesn't
  function outfit(counts) {
    const tried = !counts && remembered.get('tryingWho'), dog = !counts && remembered.get('tryingDog') === '1';
    const who = SURVIVORS[tried] ? tried : me()?.who || 'neighbour';
    return { who, dog: dog || Boolean(me()?.dog), behind: remembered.get('tpp') !== '0' };
  }
  // what you own when the night counts, anything you like when it doesn't
  function gunFor(counts) {
    const tried = remembered.get('trying');
    return !counts && GUNS[tried] ? tried : me()?.gun || 'pistol';
  }

  const price = (id) => `${PRODUCTS[id].price} π`;
  const buyButton = (id) => el('button', { className: 'slab small', 'aria-label': `Buy ${PRODUCTS[id].name}, ${price(id)}`, onclick: (e) => buy(id, e.currentTarget) }, price(id));
  const useButton = (change, on, label = 'Use') => el('button', { className: 'slab small dim', onclick: async (e) => {
    if (change.gun) remembered.set('trying', '');
    if (change.who) remembered.set('tryingWho', '');
    if (change.dog === false) remembered.set('tryingDog', '');
    if (me()) {
      const answer = await attempt(e.currentTarget, () => net.settings(change));
      if (!answer) return;
      took(answer);
    }
    show(on);
  } }, label);
  const bar = (label, part) => {
    const fill = el('b');
    fill.style.width = `${Math.round(Math.min(1, part) * 100)}%`;
    return el('span', {}, label, el('i', {}, fill));
  };

  function gunRow([id, gun]) {
    const inHand = gunFor(Boolean(me()?.counts)) === id, owned = ownsGun(id), dawns = me()?.nights || 0;
    return el('li', { className: 'arm' },
      el('img', { src: `${window.outbreakPictures ?? '/img/'}guns/${id}.webp`, alt: '', width: 360, height: 150 }),
      el('div', {}, el('b', {}, gun.name), el('span', {}, gun.about),
        el('div', { className: 'stats' }, bar('Power', (gun.body * (gun.burst || 1)) / 4), bar('Speed', 0.17 / gun.gap), bar('Rounds', gun.rounds / 30)),
        !owned && el('span', { className: 'earn' }, `Free after ${gun.dawns} dawns. You have seen ${dawns}.`),
        !owned && !inHand && !me()?.counts && el('button', { className: 'plain', onclick: () => { remembered.set('trying', id); toast(`${gun.name}, for practice.`); show('gun'); } }, el('u', {}, 'Try it in practice'))),
      el('div', { className: 'deal' }, inHand && el('span', {}, 'In hand'), !owned ? buyButton(id) : !inHand && useButton({ gun: id }, 'gun')));
  }
  function finishRow([id, finish]) {
    const look = FINISHES[id], owned = me() ? me().owned.includes(id) : id === 'steel', worn = me() ? me().finish === id : id === 'steel';
    const swatch = el('i', { className: 'finish' });
    swatch.style.background = `linear-gradient(115deg, ${look.body} 30%, #fff8 44%, ${look.body} 54%, ${look.glow || look.grip} 82%)`;
    return el('li', {}, swatch, el('div', {}, el('b', {}, finish.name), el('span', {}, finish.about)),
      worn ? el('span', {}, 'On') : owned ? useButton({ finish: id }, 'finish') : finish.price ? buyButton(id) : el('span', {}, `Best: ${me()?.best || 0} of ${finish.streak}`));
  }
  function bagRow([id, bag]) {
    const inside = keeps(id), had = inside.filter(owns), names = inside.map((thing) => PRODUCTS[thing].name);
    if (id === 'album') names.splice(0, names.length, `${inside.filter((thing) => FACES[thing]).length} faces`, `${inside.filter((thing) => FRAMES[thing]).length} frames`);
    if (bag.antidotes) names.push(`${bag.antidotes} antidotes`);
    return el('li', {}, el('div', {}, el('b', {}, bag.name), el('span', {}, bag.about),
      el('span', { className: 'inside' }, `${names.join(', ')}. ${apart(id)} π one by one.`),
      // nobody should pay for something twice without knowing it
      had.length > 0 && had.length < inside.length && el('span', { className: 'earn' }, `You already have: ${had.map((thing) => PRODUCTS[thing].name).join(', ')}.`)),
    had.length === inside.length ? el('span', {}, 'Yours') : buyButton(id));
  }
  function helpRow([id, help]) {
    const mine = me();
    const note = mine && { pass: mine.watch ? `${mine.watch} nights left` : '', again: mine.agains ? `In your bag: ${mine.agains}` : '', antidote: `In your bag: ${mine.antidotes}` }[id];
    return el('li', {}, el('div', {}, el('b', {}, help.name), el('span', {}, help.about), note && el('span', { className: 'earn' }, note),
      id === 'again' && mine?.agains > 0 && mine.again && el('button', { className: 'plain', onclick: async (e) => {
        const answer = await attempt(e.currentTarget, () => net.again());
        if (!answer) return;
        took(answer);
        toast('Tonight counts once more.');
        again();
      } }, el('u', {}, 'Use it tonight'))), buyButton(id));
  }

  // ---------- people: one at a time, alive in front of you ----------
  let looking = null, wearing = null;
  function people() {
    const mine = outfit(false);
    looking ||= me()?.who || 'neighbour';
    const dog = looking === 'sheru', one = dog ? DOG : SURVIVORS[looking], owned = owns(looking), dawns = me()?.nights || 0;
    const out = dog ? mine.dog : mine.who === looking, real = dog ? me()?.dog : (me()?.who || 'neighbour') === looking;
    if (wearing !== looking) {
      wearing = looking;
      dressing(looking).catch(() => toast('They did not arrive. Check your signal.'));
    }
    let from = null;
    const stop = () => { from = null; };
    const stand = el('div', { className: 'stand', 'aria-hidden': true, onpointerdown: (e) => { from = e.clientX; stand.setPointerCapture(e.pointerId); }, onpointermove: (e) => { if (from === null) return; spin((e.clientX - from) * 0.012); from = e.clientX; }, onpointerup: stop, onpointercancel: stop });
    const row = [...Object.keys(SURVIVORS), 'sheru'];
    return [stand,
      el('div', { className: 'who' },
        el('div', {}, el('h2', {}, one.name), el('p', {}, one.about)),
        el('div', { className: 'deal' },
          !owned ? buyButton(looking)
            : dog ? useButton({ dog: !real }, 'people', real ? 'Leave him home' : 'Take him along')
              : real ? el('span', {}, 'This is you') : useButton({ who: looking, ...(me() && { face: `face-${looking}` }) }, 'people', 'Be them'))),
      !dog && el('p', { className: 'skills' }, `${one.good}, ${one.dawns ? 'but ' : 'and '}${one.bad}.`),
      !owned && el('p', { className: 'earn' }, `Free after ${one.dawns} dawns. You have seen ${dawns}.`,
        (out ? dog ? ' He is with you for practice.' : ' You are them for practice.' : el('button', { className: 'plain', onclick: () => {
          remembered.set(...(dog ? ['tryingDog', '1'] : ['tryingWho', looking]));
          toast(dog ? 'He comes along when you walk the street.' : `${one.name}, on the street and on practice nights.`);
          show('people');
        } }, el('u', {}, dog ? 'Take him for a walk' : 'Try them first')))),
      el('div', { className: 'faces' }, row.map((id) => el('button', { 'aria-pressed': id === looking, 'aria-label': id === 'sheru' ? DOG.name : SURVIVORS[id].name, onclick: () => { looking = id; show('people'); } },
        face(`face-${id}`), el('span', {}, owns(id) ? 'Yours' : price(id)))))];
  }

  // ---------- faces and frames ----------
  let shown = null, round = null;
  function album() {
    const now = { face: me()?.face || 'face-neighbour', frame: me()?.frame || 'frame-plain' };
    shown ||= now.face;
    round ||= now.frame;
    const line = (id, thing, slot) => {
      const how = thing.of ? `Comes with ${thing.of === 'sheru' ? 'Sheru' : SURVIVORS[thing.of].name.toLowerCase()}.` : thing.dawns ? `Free after ${thing.dawns} dawns. You have seen ${me()?.nights || 0}.` : thing.about || '';
      return el('div', { className: 'who' }, el('div', {}, el('b', {}, thing.name), el('span', {}, how)),
        el('div', { className: 'deal' }, now[slot] === id ? el('span', {}, 'On') : owns(id) || thing.streak === 0 ? useButton({ [slot]: id }, 'face') : PRODUCTS[id] ? buyButton(id) : null));
    };
    const cell = (id, slot, picture) => el('button', { 'aria-pressed': id === (slot === 'face' ? shown : round), 'aria-label': (FACES[id] || FRAMES[id]).name, onclick: () => { if (slot === 'face') shown = id; else round = id; show('face', true); } },
      picture, el('span', {}, owns(id) ? 'Yours' : PRODUCTS[id] ? price(id) : 'Earn it'));
    return [
      el('div', { className: 'me-card' }, face(shown, round, 'large'), el('div', {}, line(shown, FACES[shown], 'face'), line(round, FRAMES[round], 'frame'))),
      el('div', { className: 'faces' }, Object.keys(FACES).map((id) => cell(id, 'face', face(id)))),
      el('h2', { style: 'font-size:25px;margin:20px 0 10px' }, 'Frames'),
      el('div', { className: 'faces' }, Object.keys(FRAMES).map((id) => cell(id, 'frame', face(shown, id)))),
    ];
  }

  const tabs = (on) => el('div', { className: 'where shelves' }, Object.entries(SHELVES).map(([id, name]) => el('button', { 'aria-pressed': id === on, onclick: () => show(id) }, name)));
  function show(on = 'people', stay = false) {
    if (on !== 'people' && wearing) {
      wearing = null;
      void dressing(null);
    }
    document.body.classList.toggle('dressing', on === 'people');
    const at = stay && document.getElementById('sheet').scrollTop;
    if (on === 'people' || on === 'face') {
      sheet(back(close), tabs(on), on === 'face' && el('p', {}, WORDS.face), ...(on === 'people' ? people() : album()));
      if (at) document.getElementById('sheet').scrollTop = at;
      return;
    }
    const rows = on === 'gun' ? Object.entries(GUNS).map(gunRow)
      : on === 'bag' ? shelf('bag').map(bagRow)
        : on === 'finish' ? [...Object.entries(FREE_FINISHES), ...shelf('finish')].map(finishRow)
          : shelf('help').map(helpRow);
    sheet(back(close), tabs(on),
      el('p', {}, WORDS[on]),
      el('ul', { className: 'shop' }, rows),
      on === 'help' && el('p', { className: 'quiet', style: 'margin-top:16px' }, 'You also earn an antidote every third night you survive in a row. The night watch ends after 30 nights and never renews by itself.'));
  }
  async function buy(id, button) {
    if (!net.signedIn) return void toast('Sign in with Pi first.');
    const answer = await attempt(button, () => net.buy(id, PRODUCTS[id]));
    if (!answer) return;
    took(answer);
    if (keeps(id).some((thing) => GUNS[thing])) remembered.set('trying', '');
    bought();
    toast(`${PRODUCTS[id].name}: yours.`);
    const { kind } = PRODUCTS[id];
    if (kind === 'survivor') remembered.set('tryingWho', '');
    if (kind === 'face') shown = id;
    if (kind === 'frame') round = id;
    show(SHELF_OF[kind] || kind, kind === 'face' || kind === 'frame');
  }
  // the wardrobe is a place on the street, so leaving it puts the title back
  function close() {
    document.body.classList.remove('dressing');
    looking = shown = round = null;
    if (wearing) {
      wearing = null;
      void dressing(null);
    }
    again();
  }

  return { show, gunFor, price, face, outfit };
}
