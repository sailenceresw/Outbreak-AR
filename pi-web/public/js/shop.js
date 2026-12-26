// The shop: guns, bags, finishes and help. Everything here is priced and handed over by the server; this only shows it.
import { FINISHES } from './gun.js';
import { FREE_FINISHES, GUNS, PRODUCTS, apart, keeps } from './rules.js';

const SHELVES = { gun: 'Guns', bag: 'Bags', finish: 'Finishes', help: 'Help' };
const WORDS = {
  gun: 'Every gun can be earned by surviving. Pi brings it sooner.',
  bag: 'Several things together, for less than they cost one by one.',
  finish: 'Finishes change how your gun looks and nothing else.',
  help: 'For you, and for the people who fell tonight.',
};
const shelf = (kind) => Object.entries(PRODUCTS).filter(([, p]) => p.kind === kind);

// me(): the signed-in player or null. took(answer): the server's answer after a change. again(): back to the title
export function createShop({ el, sheet, back, attempt, toast, net, remembered, me, took, again, bought }) {
  const ownsGun = (id) => (me() ? me().guns.includes(id) : id === 'pistol');
  const owns = (id) => ownsGun(id) || Boolean(me()?.owned.includes(id));
  // what you own when the night counts, anything you like when it doesn't
  function gunFor(counts) {
    const tried = remembered.get('trying');
    return !counts && GUNS[tried] ? tried : me()?.gun || 'pistol';
  }

  const price = (id) => `${PRODUCTS[id].price} π`;
  const buyButton = (id) => el('button', { className: 'slab small', 'aria-label': `Buy ${PRODUCTS[id].name}, ${price(id)}`, onclick: (e) => buy(id, e.currentTarget) }, price(id));
  const useButton = (change, on) => el('button', { className: 'slab small dim', onclick: async (e) => {
    if (change.gun) remembered.set('trying', '');
    if (me()) {
      const answer = await attempt(e.currentTarget, () => net.settings(change));
      if (!answer) return;
      took(answer);
    }
    show(on);
  } }, 'Use');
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

  function show(on = 'gun') {
    const rows = on === 'gun' ? Object.entries(GUNS).map(gunRow)
      : on === 'bag' ? shelf('bag').map(bagRow)
        : on === 'finish' ? [...Object.entries(FREE_FINISHES), ...shelf('finish')].map(finishRow)
          : shelf('help').map(helpRow);
    sheet(back(), el('h2', {}, 'The shop'),
      el('div', { className: 'where' }, Object.entries(SHELVES).map(([id, name]) => el('button', { 'aria-pressed': id === on, onclick: () => show(id) }, name))),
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
    show(PRODUCTS[id].kind);
  }

  return { show, gunFor, price };
}
