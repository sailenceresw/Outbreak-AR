// Screens and buttons. The night itself is in night.js.
import { HOURS, LAST_WORDS, SURVIVORS, turnedFace, PRODUCTS, buildNight, nextNightAt, nightNumber } from './rules.js';
import { createStage } from './night.js';
import { net } from './net.js';
import { ENDS, END_COUNT, WAKING, readEnds } from './afterwards.js';
import { createShop } from './shop.js';
import { createFriendsScreen } from './friends.js';
import { createTogether } from './together.js';
import { readLink } from './links.js';
import { sound } from './sound.js';
import { ENDING_SHOTS, OPENING, TURNED_SHOTS, WAKING_SHOTS } from './scenes.js';
import { KEEPSAKES, MEDALS, TORCHES, addKeepsake, addNight, goalsFor, readRecord, twistOf } from './extras.js';
import { CHAPTERS, ENDING_NAMES, PROLOGUE, TALES, advance, advanceTale, beatFor, finished, newStory, nextFor, readStory, taleFor, talesOf, waiting } from './story.js';

const $ = (id) => document.getElementById(id);
const HOUR_NAMES = ['12 AM', '1 AM', '2 AM', '3 AM', '4 AM', '5 AM'];
const WEATHER_NAMES = { fog: 'Fog', rain: 'Rain', clear: 'Clear sky', storm: 'Storm' };

// makes elements; text always goes in as text, so a name can never become markup
function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (key.startsWith('on')) node.addEventListener(key.slice(2), value);
    else if (key in node && key !== 'style') node[key] = value;
    else node.setAttribute(key, value);
  }
  node.append(...children.flat().filter((c) => c !== null && c !== undefined && c !== false));
  return node;
}

const remembered = {
  get(key) { try { return localStorage.getItem(`knocks.${key}`); } catch { return null; } },
  set(key, value) { try { localStorage.setItem(`knocks.${key}`, value); } catch { /* private window */ } },
};

let tonight = null, stage, toastTimer, lineTimer, answerAsk = null, actNow = null, playing = false, online = false, starting = false, signing = false;

function toast(text) {
  $('toast').textContent = text;
  $('toast').classList.add('on');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $('toast').classList.remove('on'), 3200);
}
// runs something that may fail, with its button held down meanwhile
async function attempt(button, work) {
  if (button) button.disabled = true;
  try {
    return await work();
  } catch (error) {
    toast(error.message);
    return undefined;
  } finally {
    if (button) button.disabled = false;
  }
}

// ---------- what the night shows ----------
const hud = {
  start(magazine, grenades, spare) {
    $('hud').hidden = false;
    this.rounds(magazine);
    this.spare(spare);
    this.boards(0);
    this.grenades(grenades);
    this.health(100);
    this.score(0);
    $('hour').textContent = HOUR_NAMES[0];
    $('line').classList.remove('on');
  },
  stop() { $('hud').hidden = true; document.body.classList.remove('guarding', 'fighting'); this.chain(0); this.boards(0); $('pick').hidden = true; document.body.classList.remove('picking'); this.ask(null); this.heard(null); this.sides(0, 0); },
  rounds(magazine) {
    $('rounds').replaceChildren(...Array.from({ length: magazine }, () => el('i')));
    $('rounds').classList.toggle('long', magazine > 12);
    $('rounds').classList.toggle('many', magazine > 20);
    this.ammo(magazine, false);
  },
  // what is left in your pockets
  spare(left) {
    $('spare').textContent = left;
    $('reload').classList.toggle('out', left < 1);
    $('reload').setAttribute('aria-label', `Reload. ${left} rounds left`);
  },
  // everything a find may have changed
  kit(magazine, grenades, health, boards) { this.rounds(magazine); this.grenades(grenades); this.health(health); this.boards(boards); },
  boards(left) { $('boards').hidden = !left; $('boards').textContent = `${left} ${left === 1 ? 'board' : 'boards'}`; },
  chain(count, full) {
    const sign = $('chain');
    sign.classList.remove('on');
    if (!count) return;
    sign.replaceChildren(el('b', {}, `${count} in a row`), full ? 'Magazine full' : '');
    void sign.offsetWidth;
    sign.classList.add('on');
  },
  // one of three; resolves with its id
  async pick(list, until) {
    let chosen = null;
    // a last shot at the street must not land on a button that has just appeared
    const shown = performance.now();
    $('pick').replaceChildren(el('h2', {}, 'Take one'), ...list.map(([id, thing]) => el('button', { className: 'slab', onclick: () => { if (performance.now() - shown > 450) chosen = id; } }, thing.name, el('small', {}, thing.about))));
    $('pick').hidden = false;
    document.body.classList.add('picking');
    try { await until(() => chosen !== null); } finally { $('pick').hidden = true; document.body.classList.remove('picking'); }
    return chosen;
  },
  hour(hour) { $('hour').textContent = HOUR_NAMES[hour]; },
  score(score) { $('score').textContent = score; },
  health(value, from) {
    $('life').style.transform = `scaleX(${value / 100})`;
    $('lifeText').textContent = value;
    document.querySelector('.health').classList.toggle('low', value <= 40);
    if (from !== undefined) {
      $('blood').style.transition = 'none';
      $('blood').style.opacity = 1;
      requestAnimationFrame(() => requestAnimationFrame(() => { $('blood').style.transition = ''; $('blood').style.opacity = value <= 40 ? 0.4 : 0; }));
    } else $('blood').style.opacity = value <= 40 ? 0.4 : 0;
  },
  ammo(left, busy) {
    [...$('rounds').children].forEach((round, i, all) => round.classList.toggle('spent', all.length - i > left));
    $('reload').classList.toggle('busy', busy);
  },
  grenades(left) { $('grenades').textContent = left; $('grenade').classList.toggle('none', !left); },
  // the camera picture, shown only while the night is played in the player's room
  // it stays on the page when out of sight, because a phone stops a video that is taken away
  room(on) { document.body.classList.toggle('inroom', on); $('shade').hidden = !on; },
  beam(aim, out) { $('shade').classList.toggle('out', out); $('shade').style.setProperty('--x', `${50 + aim.x * 34}%`); $('shade').style.setProperty('--y', `${50 - aim.y * 30}%`); },
  // pad: whether you can step about while you fight
  fighting(on, pad = false) {
    document.querySelector('.bottom').classList.toggle('on', on);
    document.body.classList.toggle('guarding', on && pad);
    document.body.classList.toggle('fighting', on);
    if (!on) { this.sides(0, 0); this.stick(null); }
  },
  sides(left, right) { $('left').style.opacity = left; $('right').style.opacity = right; },
  shot(x, y, part) {
    const mark = el('i', { className: `mark ${part || ''}` });
    mark.style.left = `${x}px`;
    mark.style.top = `${y}px`;
    mark.addEventListener('animationend', () => mark.remove());
    document.body.append(mark);
  },
  line(who, words, seconds) {
    $('line').replaceChildren(...(who ? [el('b', {}, who)] : []), words);
    $('line').classList.add('on');
    clearTimeout(lineTimer);
    lineTimer = setTimeout(() => $('line').classList.remove('on'), seconds * 1000);
  },
  dark(on) { $('dark').classList.toggle('on', on); },
  lens(on) { $('lens').classList.toggle('on', on); },
  // each knock is seen as well as heard: the whole screen flinches and a ring opens
  knock() {
    $('lens').classList.remove('knock');
    void $('lens').offsetWidth;
    $('lens').classList.add('knock');
    const ring = el('i', { className: 'mark' });
    Object.assign(ring.style, { left: '50%', top: '45%', width: '110px', height: '110px', margin: '-55px' });
    ring.addEventListener('animationend', () => ring.remove());
    document.body.append(ring);
  },
  ask(answer, yes = 'Open the door', no = 'Stay silent', timed = true) {
    answerAsk = answer;
    $('ask').hidden = !answer;
    document.querySelector('.clock').hidden = !timed;
    document.querySelector('[data-open=yes]').textContent = yes;
    document.querySelector('[data-open=no]').textContent = no;
  },
  // two ways on, and no clock: resolves with 'yes' or 'no'
  async choose(yes, no, until) {
    let answer = null;
    this.ask((open) => { answer = open ? 'yes' : 'no'; }, yes, no, false);
    document.body.classList.add('choosing');
    try { await until(() => answer !== null); } finally { this.ask(null); document.body.classList.remove('choosing'); }
    return answer;
  },
  // ---------- scenes ----------
  // skippable: a touch goes to the next line, and the button to the end
  scene(on, skippable = !playing) { document.body.classList.toggle('scene', on); $('film').hidden = !on || !skippable; if (on) this.map(false); },
  caption(words, who) { const p = $('film').firstElementChild; p.replaceChildren(...(who ? [el('b', {}, who)] : []), words); p.classList.remove('on'); void p.offsetWidth; if (words) p.classList.add('on'); },
  radar(on) { if ($('radar').hidden === on) $('radar').hidden = !on; },
  // the whole town on one page. Alone, the street waits while you read it; with others it cannot
  map(on) {
    if ($('plan').hidden === !on) return;
    if (on && !stage.map()) return;
    $('plan').hidden = !on;
    if (!stage.shared) stage.pause(on);
  },
  call(who) { $('call').hidden = !who; if (who) $('call').firstElementChild.textContent = who; },
  searching(part) { $('act').classList.toggle('busy', part !== null); $('act').style.setProperty('--part', part ?? 0); },
  found(thing) { this.line(thing.name, thing.words, 5); },
  // ---------- on foot ----------
  walking(on) {
    document.body.classList.toggle('walking', on);
    if (!on) { this.act(null); this.stick(null); $('way').hidden = true; }
  },
  goal(words) { $('goal').textContent = words; $('way').hidden = false; },
  // the arrow points where it is, the number says how far
  way(name, metres, angle) { $('way').lastElementChild.hidden = name === null; if (name === null) return; $('point').style.transform = `rotate(${angle}rad)`; $('metres').textContent = `${name}, ${Math.round(metres)} m`; },
  act(label, use) { actNow = label ? use : null; $('act').hidden = !label; if (label) $('act').textContent = label; },
  press() { actNow?.(); },
  stick(x, y, dx, dy) {
    $('stick').classList.toggle('held', x !== null);
    if (x === null) { $('stick').style.left = $('stick').style.top = ''; $('stick').firstElementChild.style.transform = ''; return; }
    $('stick').style.left = `${x}px`;
    $('stick').style.top = `${y}px`;
    $('stick').firstElementChild.style.transform = `translate(${dx}px, ${dy}px)`;
  },
  // ---------- after you fall ----------
  undead(on) {
    $('blood').style.opacity = 0;
    document.body.classList.toggle('undead', on);
    this.walking(on);
    document.querySelector('.bottom').classList.toggle('on', on);
    if (on) { $('hour').textContent = 'After'; $('way').lastElementChild.hidden = false; }
  },
  // with others: the clock, who is left on each side, and your points
  match(now) {
    document.body.classList.toggle('online', Boolean(now));
    if (!now) return;
    const left = Math.max(0, Math.ceil(now.left ?? 0));
    $('hour').textContent = now.left === null ? '' : `${Math.floor(left / 60)}:${String(left % 60).padStart(2, '0')}`;
    this.goal(now.left === null ? 'The next round is close' : `${now.living} living, ${now.dead} dead`);
  },
  mind(part) { $('mind').firstElementChild.style.transform = `scaleX(${part})`; $('mind').parentElement.classList.toggle('low', part < 0.3); },
  knocked(count) { $('knocks').textContent = count || ''; $('knocks').classList.remove('on'); void $('knocks').offsetWidth; if (count) $('knocks').classList.add('on'); },
  // the number of a chapter, or the name of a tale, alone on black
  card(title) {
    const show = title !== null, chapter = typeof title === 'number';
    document.body.classList.toggle('card', show);
    if (show) $('card').replaceChildren(el('span', {}, chapter ? `Chapter ${title + 1}` : 'Somebody else’s night'), chapter ? CHAPTERS[title] : title);
  },
  // a black screen that still lets words and choices through
  black(on) { document.body.classList.toggle('black', on); },
  clock(part) { document.querySelector('.clock b').style.transform = `scaleX(${Math.max(0, part)})`; },
  heard(amount) {
    $('heard').hidden = amount === null;
    if (amount !== null) document.querySelector('#heard b').style.transform = `scaleX(${amount})`;
  },
  turned(on) { $('blood').classList.toggle('turned', on); },
};

// ---------- sheets ----------
function sheet(...children) {
  $('sheet').replaceChildren(el('div', {}, ...children));
  $('sheet').hidden = false;
  $('screen').hidden = true;
  $('sheet').scrollTop = 0;
}
const closeSheet = () => { $('sheet').hidden = true; $('screen').hidden = false; };
const back = (to = home) => el('button', { className: 'back', onclick: to }, 'Back');
const foot = (...children) => el('div', { className: 'foot' }, ...children);
const people = (n) => `${n.toLocaleString()} ${n === 1 ? 'pioneer' : 'pioneers'}`;

// ---------- goals and medals, kept on this phone ----------
let record = readRecord(remembered.get('record'));
const torchNow = () => (TORCHES[remembered.get('torch')]?.medals <= record.medals.length ? remembered.get('torch') : 'warm');
const metOn = (night) => (goal) => record.night === night && record.met.includes(goal.id);
// a night can end after midnight, so its goals go by the night it began
const goalList = (night, goals = goalsFor(night), metTonight = metOn(night)) => el('ul', { className: 'goals' }, goals.map((goal) => el('li', { className: metTonight(goal) ? 'met' : '' }, el('i'), el('div', {}, el('b', {}, goal.text)), el('span', {}, metTonight(goal) ? 'Done' : ''))));

function showGoals() {
  const twist = twistOf(tonight.night), have = record.medals.length;
  sheet(back(),
    el('h2', {}, twist.name),
    el('p', {}, `${twist.about} Every night is different, and it is the same night for everybody.`),
    el('h2', { style: 'margin-top:10px' }, 'Goals tonight'),
    goalList(tonight.night),
    el('h2', { style: 'margin-top:26px' }, `Medals, ${have} of ${MEDALS.length}`),
    el('ul', { className: 'goals' }, MEDALS.map((m) => el('li', { className: record.medals.includes(m.id) ? 'met' : '' }, el('i'), el('div', {}, el('b', {}, m.name), el('span', {}, m.about))))),
    el('h2', { style: 'margin-top:26px' }, `What people left, ${record.keeps.length} of ${KEEPSAKES.length}`),
    el('p', {}, record.keeps.length ? 'You found these in the houses.' : 'Go into the houses on the street and search. Some things are worth keeping.'),
    record.keeps.length > 0 && el('ul', {}, KEEPSAKES.filter((k) => record.keeps.includes(k.id)).map((k) => el('li', {}, el('div', {}, el('b', {}, k.name), el('span', {}, k.words))))),
    el('h2', { style: 'margin-top:26px' }, 'Torch'),
    el('p', {}, 'Medals bring new lights. They change the colour and nothing else.'),
    el('ul', {}, Object.entries(TORCHES).map(([id, t]) => {
      const swatch = el('i', { className: 'finish' });
      swatch.style.background = `radial-gradient(circle at 50% 50%, ${t.colour}, ${t.colour}66 45%, #120c0a 90%)`;
      return el('li', {}, swatch, el('div', {}, el('b', {}, t.name)),
        torchNow() === id ? el('span', {}, 'In hand')
          : have >= t.medals ? el('button', { className: 'slab small dim', onclick: () => { remembered.set('torch', id); stage.torch(id); showGoals(); } }, 'Use')
            : el('span', {}, `${t.medals} medals`));
    })),
    el('p', { className: 'quiet', style: 'margin-top:16px' }, 'Goals and medals are kept on this phone.'));
}

// ---------- the story ----------
let story = readStory(remembered.get('story'));
const keepStory = (next) => { story = next; remembered.set('story', JSON.stringify(story)); };
// what the street needs to know: where the story is, and whom to tell
const teller = (night) => ({
  night,
  state: () => story,
  hint() {
    const never = !remembered.get('walked');
    remembered.set('walked', '1');
    return never;
  },
  kept: () => record.keeps,
  keep(id) {
    const { record: next, medals } = addKeepsake(record, id);
    record = next;
    remembered.set('record', JSON.stringify(record));
    if (medals.length) toast(`New medal: ${medals.map((m) => m.name).join(', ')}`);
  },
  tell(choice) {
    // in the preview there is no waiting for tomorrow
    const { story: next, ending } = (beatFor(story, night) ? advance : advanceTale)(story, choice, window.outbreakCall ? -1 : night);
    keepStory(next);
    return ending;
  },
});
const chapterLine = () => (taleFor(story, tonight.night)?.title
  || (finished(story) ? (talesOf(story).at < TALES.length ? 'Search the houses. Another story starts tomorrow.' : 'Explore the street and search the houses.')
  : waiting(story, tonight.night) ? `Explore and search the houses. Chapter ${beatChapter() + 1} is tomorrow.`
    : `Chapter ${beatChapter() + 1}: ${CHAPTERS[beatChapter()]}`));
const beatChapter = () => beatFor({ ...story, night: -1 }, 0)?.chapter ?? CHAPTERS.length;

// who steps out of the door, and from where you see them
const going = (counts) => {
  const out = shop.outfit(counts);
  $('view').setAttribute('aria-pressed', out.behind);
  $('mine').replaceChildren(shop.face(out.who === (tonight.me?.who || 'neighbour') ? tonight.me?.face || 'face-neighbour' : `face-${out.who}`, tonight.me?.frame));
  return out;
};
async function wander(button) {
  if (playing || starting) return;
  if (!(await setOut(button))) return;
  playing = true;
  // the walk is out on the street, so the camera has no business being on
  stage.room.stop();
  hud.room(false);
  document.body.classList.remove('home');
  $('screen').replaceChildren();
  document.body.classList.add('stroll');
  const ended = await stage.stroll({ story: teller(tonight.night), ...going(false), fallen: tonight.fallen, finish: tonight.me?.finish || 'steel', gun: shop.gunFor(false) });
  playing = false;
  document.body.classList.remove('stroll');
  if (ended?.fell) toast('They got you. You wake at your own door.');
  if (ended?.ending) return void showEnding(ended.ending, enter);
  enter();
}

// the other half of the story: your own walk as one of them
let ends = readEnds(remembered.get('ends'));
const hasTurned = () => ends.length > 0 || remembered.get('turned') === '1' || Boolean(tonight?.me?.fallen);
async function walkOn(button) {
  if (playing || starting) return;
  if (!(await ready(button))) return;
  playing = true;
  stage.room.stop();
  hud.room(false);
  closeSheet();
  document.body.classList.remove('home');
  $('screen').replaceChildren();
  if (!remembered.get('woke')) {
    await watch(WAKING_SHOTS, WAKING);
    remembered.set('woke', '1');
  }
  $('screen').hidden = false;
  document.body.classList.remove('home');
  const ended = await stage.turned({ who: shop.outfit(false).who, night: tonight.night, look: tonight.night + ends.length, names: tonight.fallen.filter((f) => !f.mine && f.name !== 'A pioneer').map((f) => f.name) });
  playing = false;
  if (!ended) return void enter();
  ends = readEnds(JSON.stringify([...ends, ended.end]));
  remembered.set('ends', JSON.stringify(ends));
  await watch(TURNED_SHOTS[ended.end], ended.lines);
  const me = tonight.me;
  sheet(
    el('p', { className: 'quiet', style: 'margin-top:10vh' }, `After you fall, ending ${ends.length} of ${END_COUNT}`),
    el('h2', {}, ended.name),
    ...ended.lines.map((line) => el('p', { className: 'tale' }, line)),
    el('p', { className: 'quiet' }, `You found ${ended.found} of 3 things and bit ${ended.bites === 0 ? 'nobody' : ended.bites === 1 ? 'one person' : `${ended.bites} people`}.`),
    foot(
      el('button', { className: 'slab', onclick: (e) => walkOn(e.currentTarget) }, 'Get up again'),
      me?.fallen && el('button', { className: 'slab dim', onclick: showFallen }, 'Be brought back', el('small', {}, 'With an antidote, before dawn')),
      el('button', { className: 'slab dim', onclick: enter }, 'Back to the door')));
}

async function showEnding(ending, then) {
  let over = false;
  hud.black(false);
  sound.dawn();
  await watch(ENDING_SHOTS[ending.id], ending.lines);
  sheet(
    el('p', { className: 'quiet', style: 'margin-top:12vh' }, `Ending ${story.endings.length} of ${ENDING_NAMES.length}`),
    el('h2', {}, ending.name),
    ...ending.lines.map((line) => el('p', { className: 'tale' }, line)),
    foot(el('button', { className: 'slab', onclick: () => { if (!over) { over = true; then(); } } }, 'Go on')));
}
// a scene with the screens out of the way
async function watch(shots, lines) {
  $('sheet').hidden = $('screen').hidden = true;
  document.body.classList.remove('home');
  document.body.classList.add('watching');
  try { await stage.show(shots, lines); } catch (error) { console.error(error); } finally { document.body.classList.remove('watching'); }
}

function showStory() {
  const at = beatChapter();
  sheet(back(), el('h2', {}, 'Three Knocks'),
    el('p', {}, 'The story is outside. Go out between the hours, or walk the street, and find what it needs. A new chapter opens every night.'),
    el('button', { className: 'plain', style: 'text-align:left', onclick: async (e) => { if (await ready(e.currentTarget)) { await watch(OPENING, PROLOGUE); hud.room(stage.room.on); document.body.classList.add('home'); showStory(); } } }, el('u', {}, 'Watch the beginning')),
    el('ul', {}, CHAPTERS.map((name, i) => el('li', { className: i === at ? 'me' : '' },
      el('div', {}, el('b', {}, i <= at ? `${i + 1}. ${name}` : `${i + 1}. Not yet`), el('span', {}, i < at ? 'Told' : i === at ? (waiting(story, tonight.night) ? 'Tomorrow night' : 'Tonight') : ''))))),
    el('p', { className: 'quiet', style: 'margin-top:16px' }, story.endings.length ? `Endings found: ${story.endings.join(', ')}. There are ${ENDING_NAMES.length}.` : `There are ${ENDING_NAMES.length} endings. What you choose decides who is at the door. The story is kept on this phone.`),
    el('h2', { style: 'margin-top:26px' }, 'After you fall'),
    el('p', {}, hasTurned() ? 'You are the one in the street now. Find what is left of you, stay out of the torches, and try to knock three times.' : 'This part opens when the dead get you.'),
    hasTurned() && el('button', { className: 'slab', onclick: (e) => walkOn(e.currentTarget) }, 'Walk as one of them', el('small', {}, `Endings found: ${ends.length} of ${END_COUNT}`)),
    ends.length > 0 && el('p', { className: 'quiet', style: 'margin-top:10px' }, ends.map((id) => ENDS[id].name).join('. ') + '.'),
    el('h2', { style: 'margin-top:26px' }, 'Other people’s nights'),
    el('p', {}, 'When your own story rests, somebody else on the street has one. A new one starts each night.'),
    el('ul', {}, TALES.map((tale, i) => {
      const { at: now, beat } = talesOf(story);
      const state = i < now ? 'Heard' : i > now ? '' : beat ? 'Half told' : taleFor(story, tonight.night) ? 'Tonight' : 'Next';
      return el('li', { className: i === now ? 'me' : '' }, el('div', {}, el('b', {}, i <= now ? tale.name : 'Not yet'), el('span', {}, state)));
    })),
    finished(story) && foot(el('button', { className: 'slab', onclick: () => { keepStory({ ...newStory(), endings: story.endings, ...(story.tales && { tales: story.tales }) }); showStory(); } }, 'Tell it again')));
}

function home() {
  closeSheet();
  hud.black(false);
  hud.turned(false);
  $('blood').style.opacity = 0;
  hud.lens(false);
  hud.dark(false);
  hud.walking(false);
  document.body.classList.add('home');
  const me = tonight.me, { fallen, cured } = tonight.counts;
  // asked after the first night that counts; until then nobody sees it anyway
  if (me && !me.asked && !me.counts) return void askName();
  const status = signing ? 'Signing in with Pi. Play now and it is practice.'
    : !me ? 'Practice night. Sign in and it counts.'
    : me.fallen ? 'You are one of them until somebody cures you.'
      : me.savedBy && me.counts ? `${me.savedBy} brought you back. Tonight is yours again.`
        : me.counts ? (me.streak ? `${me.streak} ${me.streak === 1 ? 'night' : 'nights'} survived in a row.` : 'Your streak starts tonight.')
          : `Tonight is done. ${me.streak} in a row.`;
  const toll = fallen ? `${people(fallen)} ${fallen === 1 ? 'is' : 'are'} out there. ${cured ? `${cured} brought back.` : 'Nobody has been brought back yet.'}` : 'Nobody has fallen yet tonight.';
  const storyFirst = Boolean(nextFor(story, window.outbreakCall ? -2 : tonight.night));
  const inOrder = (walkButton) => (storyFirst && !stage.room.on ? [walkButton('slab'), nightButton('slab dim')] : [nightButton('slab'), walkButton('slab dim')]);
  const nightButton = (look) => el('button', { className: look, id: 'play', onclick: (e) => begin(e.currentTarget) }, stage.room.on ? 'Fight in my room' : me?.counts ? 'Hold the door' : 'Practise the night', el('small', {}, stage.room.on ? 'Through your camera. ' + status : status));
  $('screen').replaceChildren(el('div', { id: 'title' },
    el('img', { src: '/img/title.webp', alt: 'Outbreak', width: 900, height: 253 }),
    el('div', { className: 'under' },
      window.outbreakNote && el('p', { className: 'quiet', style: 'margin:0 0 6px;font-size:17px' }, window.outbreakNote),
      el('strong', { className: 'night' }, `Night ${tonight.night}. ${WEATHER_NAMES[buildNight(tonight.night).weather]}.`),
      el('p', { className: 'toll' }, toll),
      el('button', { className: 'plain twist', onclick: showGoals }, el('u', {}, `${twistOf(tonight.night).name}. Goals ${goalsFor(tonight.night).filter(metOn(tonight.night)).length} of 3`)),
      el('button', { className: 'plain self', onclick: () => shop.show('people') }, shop.face(me?.face || 'face-neighbour', me?.frame), el('u', {}, `${SURVIVORS[me?.who || 'neighbour'].name}${me?.dog ? ' and Sheru' : ''}`)),
      me && el('button', { className: `plain twist${me.friends?.some((one) => one.state === 'fell') ? ' alarm' : ''}`, onclick: friends.show }, el('u', {}, friends.line())),
      el('div', { className: 'where' }, [['The street', false], ['My room', true]].map(([label, inRoom]) => el('button', { 'aria-pressed': stage.room.on === inRoom, onclick: (e) => choosePlace(inRoom, e.currentTarget) }, label))),
      // whichever has something new tonight comes first
      ...((both) => [both[0], el('div', { className: 'pair' }, both[1], el('button', { className: 'slab dim', id: 'together', onclick: together.show }, 'Play with others', el('small', {}, 'Online, as the living or the dead')))])(inOrder((look) => el('button', { className: look, id: 'walk', onclick: (e) => wander(e.currentTarget) }, storyFirst ? (story.beat ? 'Go on with the story' : 'Begin the story') : 'Walk the street', el('small', {}, stage.room.on ? 'This part is out on the 3D street' : chapterLine())))),
      hasTurned() && el('button', { className: 'plain', onclick: (e) => walkOn(e.currentTarget) }, el('u', {}, `Walk as one of them, ${ends.length} of ${END_COUNT} endings`)),
      !me && !signing && el('button', { className: 'plain', onclick: (e) => signIn(e.currentTarget) }, el('u', {}, 'Sign in with Pi')),
      el('div', { className: 'row' },
        el('button', { onclick: showStory }, el('u', {}, 'Story')),
        el('button', { onclick: showFallen }, el('u', {}, 'Fallen')),
        el('button', { onclick: showBoard }, el('u', {}, 'Board')),
        el('button', { onclick: () => shop.show() }, el('u', {}, 'Shop')),
        el('button', { onclick: showMore }, el('u', {}, 'More'))))));
}

// the player's room through the camera, or the street
async function choosePlace(inRoom, button) {
  if (inRoom) await attempt(button, () => stage.room.start());
  else stage.room.stop();
  enter();
  if (!stage.room.on) return;
  // allowed, but no picture: say so instead of leaving a black screen
  setTimeout(() => {
    if (!stage.room.on || stage.room.picture) return;
    stage.room.stop();
    if (!playing) enter();
    toast('Your camera is on but sends no picture. Close other apps that use it and try again.');
  }, 6000);
}

// a Pi name belongs to its owner, so other players see it only after a clear yes
function askName() {
  const answer = (hidden) => async (e) => {
    const done = await attempt(e.currentTarget, () => net.settings({ hidden }));
    if (!done) return;
    tonight = done.tonight;
    home();
    void follow({});
  };
  sheet(el('h2', { style: 'margin-top:14vh' }, 'May other players see your name?'),
    el('p', {}, `If you fall, you walk through their games as one of the dead with "${tonight.me.name}" over your head, and they can cure you. Your name is also on the board.`),
    el('p', { className: 'quiet' }, 'If you say no, you are called "A pioneer". You can change this under More.'),
    foot(el('button', { className: 'slab', onclick: answer(false) }, 'Show my name'),
      el('button', { className: 'slab dim', onclick: answer(true) }, 'Keep it private')));
}

// Outside Pi Browser Pi never answers, not even with a no. So the game asks quietly when it opens,
// and only a player who tapped the button hears that nothing came back.
async function signIn(button) {
  const tapped = Boolean(button), silent = !tapped && !net.surelyPi;
  signing = !silent;
  const label = button?.firstChild;
  if (tapped) { button.disabled = true; label.textContent = 'Asking Pi...'; }
  const noAnswer = tapped && setTimeout(() => {
    signing = false;
    if (net.signedIn || playing || starting) return;
    home();
    piIsSilent();
  }, 12000);
  try {
    const answer = await net.signIn();
    tonight = answer.tonight;
    if (remembered.get('with')) setTimeout(() => void follow({}), 0);
    if (answer.delivered) toast('Your earlier payment is complete.');
    else if (tapped) toast('You are signed in.');
  } catch (error) {
    if (!silent) toast(error?.message || 'Pi did not let you in. Try again.');
  }
  clearTimeout(noAnswer);
  signing = false;
  if (tapped) { button.disabled = false; label.textContent = 'Sign in with Pi'; }
  // it can take a while, so don't pull the player out of whatever they opened meanwhile
  if (!playing && !starting && ($('sheet').hidden || (net.signedIn && $('sheet').querySelector('.unanswered')))) home();
}

function piIsSilent() {
  sheet(back(), el('h2', { className: 'unanswered' }, 'Pi has not answered.'),
    el('p', {}, 'If a Pi window is open, answer it there. If there is none, close the game and open it inside Pi Browser from its own page: Develop, then the name of the app. Pi may stay silent when the address is typed in.'),
    el('p', {}, location.host),
    el('p', { className: 'quiet' }, 'Already in Pi Browser? Take a picture of these lines and send it to us.'),
    ...net.report().map((line) => el('p', { className: 'quiet', style: 'margin:4px 0;overflow-wrap:anywhere' }, line)));
}

const refresh = async () => { tonight = await net.tonight(); };

// ---------- playing ----------
// everything has to be here before anybody goes near the door
async function ready(button) {
  sound.wake();
  starting = true;
  const label = button?.firstChild, was = label?.textContent;
  if (button) button.disabled = true;
  try {
    await stage.prepare((part) => { if (label && part < 1) label.textContent = `Getting ready, ${Math.floor(part * 100)}%`; });
    return true;
  } catch {
    toast('The dead did not load. Check your signal and try again.');
    return false;
  } finally {
    starting = false;
    if (label) label.textContent = was;
    if (button) button.disabled = false;
  }
}

// the first time, the story opens with its scenes
async function setOut(button) {
  if (!(await ready(button))) return false;
  if (remembered.get('told')) return true;
  starting = true;
  try { await watch(OPENING, PROLOGUE); } finally { starting = false; }
  remembered.set('told', '1');
  $('screen').hidden = false;
  return true;
}

async function begin(button) {
  if (playing || starting) return;
  if (!(await setOut(button))) return;
  const start = await attempt(button, async () => {
    try {
      if (nightNumber(Date.now()) !== tonight.night) await refresh();
      return await net.startRun();
    } catch (error) {
      // a night that would count waits for the server; practice never does
      if (net.signedIn) throw error;
      return { night: nightNumber(Date.now()), seed: crypto.getRandomValues(new Uint32Array(1))[0], counts: false, run: null };
    }
  });
  if (!start || playing) return;
  playing = true;
  document.body.classList.remove('home');
  $('screen').replaceChildren();
  closeSheet();
  document.documentElement.requestFullscreen?.({ navigationUI: 'hide' }).catch(() => {});
  let light;
  try { light = await navigator.wakeLock?.request('screen'); } catch { /* the phone may say no */ }
  const first = !remembered.get('played');
  const ended = await stage.play({
    night: start.night, seed: start.seed, first, finish: tonight.me?.finish || 'steel', gun: shop.gunFor(Boolean(start.run)), fallen: tonight.fallen,
    story: teller(start.night), ...going(Boolean(start.run)),
    survivors: tonight.board.filter((row) => row.survived && !row.mine && row.name !== 'A pioneer').map((row) => row.name),
  });
  light?.release();
  playing = false;
  remembered.set('played', '1');
  if (ended && !ended.result.survived) remembered.set('turned', '1');
  if (!ended) return void enter();
  const { ending, ...result } = ended.result;
  ended.result = result;
  ended.won = addNight(record, start.night, result, ended.facts);
  record = ended.won.record;
  remembered.set('record', JSON.stringify(record));
  const onward = () => (start.run && !result.survived ? chooseWords(ended, start) : finish(ended, start, 0));
  if (ending) await showEnding(ending, onward);
  else await onward();
}

function chooseWords(ended, start) {
  let chosen = 0;
  const buttons = LAST_WORDS.map((words, i) => el('button', {
    'aria-pressed': i === 0,
    onclick: () => { chosen = i; buttons.forEach((b, n) => b.setAttribute('aria-pressed', n === i)); },
  }, words));
  sheet(
    el('h2', {}, 'You turned.'),
    el('p', {}, `Tonight you walk through other pioneers' games${tonight.me?.asked && !tonight.me.hidden ? ' with your name over your head' : ''}. What are your last words?`),
    el('div', { className: 'words' }, buttons),
    foot(el('button', { className: 'slab', onclick: (e) => finish(ended, start, chosen, e.currentTarget) }, 'Join the dead')));
}

async function finish(ended, start, words, button) {
  let counted = null, problem = null;
  if (start.run) {
    counted = await attempt(button, () => net.finishRun(start.run, ended.result, words).catch(async (error) => {
      problem = error;
      // the first answer got lost on the way, but the night was saved
      if (error.status !== 409) throw error;
      await refresh();
      return { tonight, gifts: {} };
    }));
    if (!counted) {
      // refused for good, or worth another try
      const refused = problem?.status >= 400 && problem.status < 500;
      return void sheet(el('h2', {}, refused ? 'Your night was not counted.' : 'Your night is not saved yet.'), el('p', {}, problem?.message, !refused && ' Your result is still here.'),
        foot(!refused && el('button', { className: 'slab', onclick: (e) => finish(ended, start, words, e.currentTarget) }, 'Try again'), el('button', { className: 'slab dim', onclick: enter }, 'Back to the door')));
    }
    tonight = counted.tonight;
  } else await refresh().catch(() => {});
  results(ended, counted);
}

function results(ended, counted) {
  const { result, met, won } = ended;
  const me = tonight.me, kills = Object.values(result.kills).reduce((a, b) => a + b, 0);
  const waiting = met.filter((person) => tonight.fallen.some((f) => f.id === person.id));
  const heading = result.survived ? 'You saw the dawn.' : `You fell at ${HOUR_NAMES[result.hour]}.`;
  const message = result.survived
    ? `Night ${tonight.night}: I held the door until dawn. ${kills} dead, ${result.knocks} of 3 knocks answered right. Would you open yours?`
    : `Night ${tonight.night}: I turned at ${HOUR_NAMES[result.hour]}. I am walking through your game tonight. Bring me back before dawn.`;
  sheet(
    el('h2', {}, heading),
    el('p', { className: 'big' }, String(counted?.score ?? Number($('score').textContent))),
    el('div', { className: 'facts' },
      el('div', {}, el('b', {}, String(kills)), el('span', {}, 'put down')),
      el('div', {}, el('b', {}, String(result.heads)), el('span', {}, 'headshots')),
      el('div', {}, el('b', {}, `${result.knocks} of 3`), el('span', {}, 'knocks right'))),
    counted?.gifts.antidote && el('p', {}, 'Three nights in a row. You earned an antidote.'),
    counted?.gifts.friend && el('p', {}, 'Your first night on a friend’s street. You each get an antidote.'),
    result.survived && me && el('p', {}, `${me.streak} ${me.streak === 1 ? 'night' : 'nights'} in a row.`),
    !counted && el('p', { className: 'quiet' }, me ? 'This was practice. Your counted night is already in.' : 'This was practice. Sign in with Pi and your nights count.'),
    el('h2', { style: 'font-size:25px;margin-top:4px' }, 'Goals tonight'),
    goalList(won.record.night),
    won.medals.length > 0 && el('p', { className: 'medal' }, el('b', {}, won.medals.length > 1 ? 'New medals' : 'New medal'), won.medals.map((m) => m.name).join(', ')),
    waiting.length > 0 && el('div', {}, el('h2', { style: 'font-size:25px;margin-top:10px' }, 'You met them tonight'), fallenList(waiting.slice(0, 5), () => results(ended, counted))),
    counted && !me?.notify && toggle(result.survived ? 'Remind me before my streak ends' : 'Tell me if somebody brings me back', false, friends.messages),
    foot(
      !result.survived && el('button', { className: 'slab', onclick: (e) => walkOn(e.currentTarget) }, 'Get up as one of them', el('small', {}, ends.length ? `Endings found: ${ends.length} of ${END_COUNT}` : 'The story goes on')),
      el('button', { className: result.survived ? 'slab' : 'slab dim', onclick: () => share(message) }, 'Tell someone'),
      counted && me?.again && el('button', { className: 'slab dim', onclick: () => shop.show('help') }, 'Try tonight again', el('small', {}, 'Your best run stands')),
      el('button', { className: 'slab dim', onclick: afterNight }, 'Back to the door')));
}
// Pi's own advert after every third night, and never for anybody who has bought something
const AD_EVERY = 3;
async function afterNight(e) {
  const nights = Number(remembered.get('sinceAd') || 0) + 1, due = Boolean(tonight.me) && !tonight.me.noAds && nights >= AD_EVERY;
  remembered.set('sinceAd', due ? 0 : nights);
  if (due) await attempt(e.currentTarget, () => net.breakAd());
  enter();
}
async function share(text) {
  if (await net.share('Outbreak: Three Knocks', text).catch(() => toast('Sharing is not available here.')) === 'copied') toast('Copied. Paste it anywhere.');
}
// back to the title, with the street behind it
function enter() {
  stage.home(buildNight(tonight.night).weather);
  home();
}

// ---------- the fallen, and bringing them back ----------

function fallenList(list, after) {
  return el('ul', {}, list.map((person) => {
    const row = tonight.fallen.find((f) => f.id === person.id) || person;
    return el('li', { className: row.mine ? 'me' : '' }, shop.face(row.face ? turnedFace(row.face) : 'face-neighbour-dead', row.frame),
      el('div', {}, el('b', {}, row.mine ? `${row.name} (you)` : row.friend ? `${row.name}, your friend` : row.name), el('span', {}, `${HOUR_NAMES[row.hour]}. ${row.words}`)),
      el('button', { className: 'slab small', onclick: (e) => cure(row, e.currentTarget, after) }, tonight.me?.antidotes ? 'Cure' : `Cure, ${shop.price('antidote')}`));
  }));
}

async function cure(person, button, after) {
  if (!net.signedIn) return void toast('Sign in with Pi first.');
  const answer = await attempt(button, () => (tonight.me.antidotes ? net.cure(person.id) : net.buy('antidote', PRODUCTS.antidote, person.id)));
  if (!answer) {
    await refresh().catch(() => {});
    return void after();
  }
  tonight = answer.tonight;
  if (answer.cured) {
    sound.cured();
    toast(person.mine ? 'You are yourself again. Tonight is yours to replay.' : `${answer.cured} is breathing again.`);
  } else toast('Somebody reached them first. The antidote is in your bag.');
  after();
}

async function showFallen() {
  await refresh().catch(() => {});
  const me = tonight.me, left = nextNightAt(Date.now()) - Date.now();
  const time = left > 3600e3 ? `${Math.floor(left / 3600e3)} hours` : `${Math.max(1, Math.floor(left / 60e3))} minutes`;
  const adSlot = el('div');
  sheet(back(),
    el('h2', {}, 'The fallen'),
    el('p', {}, `Real players who turned tonight. An antidote gives them the night back. Dawn is in ${time}, and after that it is too late.`),
    me && el('p', { className: 'quiet' }, `Antidotes in your bag: ${me.antidotes}. You have brought back ${people(me.cured)}.`),
    adSlot,
    tonight.fallen.length ? fallenList([...tonight.fallen].sort((a, b) => b.mine - a.mine || Boolean(b.friend) - Boolean(a.friend)), showFallen)
      : el('p', {}, 'Nobody is out there. Either the night is young or everyone was saved.'));
  if (me?.adReady && await net.canShowAds()) {
    adSlot.append(el('button', { className: 'slab dim', style: 'margin-bottom:14px', onclick: async (e) => {
      const answer = await attempt(e.currentTarget, () => net.watchAd());
      if (answer) { tonight = answer.tonight; toast('One antidote added.'); showFallen(); }
    } }, 'Watch an advert for an antidote', el('small', {}, 'Once a night')));
  }
}

async function showBoard() {
  await refresh().catch(() => {});
  sheet(back(),
    el('h2', {}, `Night ${tonight.night}`),
    el('p', { className: 'quiet' }, 'Everybody faces the same dead tonight. Your best counted run stands here until midnight UTC.'),
    tonight.board.length ? el('ul', {}, tonight.board.map((row, i) => el('li', { className: row.mine ? 'me' : '' },
      el('span', { className: 'n' }, String(i + 1)), shop.face(row.face, row.frame),
      el('div', {}, el('b', {}, row.name), el('span', {}, row.survived ? 'Saw the dawn' : `Fell at ${HOUR_NAMES[row.hour]}`)),
      el('span', { className: 'n' }, String(row.score)))))
      : el('p', {}, 'Nobody has finished tonight. Be the first name here.'));
}

const shop = createShop({
  el, sheet, back, attempt, toast, net, remembered,
  me: () => tonight.me,
  took: (answer) => { tonight = answer.tonight; },
  again: () => home(),
  dressing: (what) => stage.dressing(what),
  spin: (by) => stage.spin(by),
  bought: () => sound.pickup(),
});

const friends = createFriendsScreen({
  el, sheet, back, foot, attempt, toast, net, shop, cure, toggle, share, remembered,
  now: () => tonight,
  take: (answer) => { tonight = answer.tonight; },
  home: () => home(),
});

const together = createTogether({
  el, sheet, back, foot, attempt, toast, net, shop, remembered,
  now: () => tonight,
  take: (answer) => { tonight = answer.tonight; },
  home: () => home(),
  signIn: (button) => signIn(button),
  async play(button, match) {
    if (playing || starting || !(await setOut(button))) return undefined;
    playing = online = true;
    stage.room.stop();
    hud.room(false);
    closeSheet();
    document.body.classList.remove('home');
    $('screen').replaceChildren();
    let light;
    try { light = await navigator.wakeLock?.request('screen'); } catch { /* the phone may say no */ }
    try {
      return await stage.together({ ...match, behind: going(false).behind, who: match.me.who, finish: tonight.me?.finish || 'steel' });
    } finally {
      light?.release();
      playing = online = false;
      closeSheet();
      stage.home(buildNight(tonight.night).weather);
    }
  },
});

// where the address or a notification wanted to go; an invitation waits until its reader has signed in
async function follow(link) {
  if (playing || starting || !$('sheet').hidden) return;
  const screens = { online: together.show, fallen: showFallen, board: showBoard, friends: friends.show, shop: () => shop.show(), story: showStory };
  const code = link.code || remembered.get('with');
  if (code && tonight.me) return void (await friends.ask(code));
  if (code) return void toast('Sign in with Pi to join your friend’s street.');
  await screens[link.screen]?.();
}

function toggle(label, on, change) {
  const b = el('button', { className: 'switch', role: 'switch', 'aria-checked': on }, el('span', {}, label), el('i'));
  b.addEventListener('click', async () => {
    const next = b.getAttribute('aria-checked') !== 'true';
    if (await change(next, b) !== false) b.setAttribute('aria-checked', next);
  });
  return b;
}
// how the picture is drawn. A phone that saves battery is held to 30 pictures a second, whatever is chosen
const QUALITY = { auto: 'Automatic', best: 'Sharpest', light: 'Smoothest' };
const qualityNow = () => (Object.hasOwn(QUALITY, remembered.get('quality') ?? '') ? remembered.get('quality') : 'auto');
function qualityChoice() {
  const buttons = Object.entries(QUALITY).map(([id, label]) => el('button', { 'aria-pressed': id === qualityNow(), onclick: () => {
    remembered.set('quality', id);
    stage.quality(id);
    buttons.forEach((b, i) => b.setAttribute('aria-pressed', Object.keys(QUALITY)[i] === id));
  } }, label));
  return el('div', {}, el('p', { style: 'margin:12px 0 7px;font-size:21px' }, 'Picture'), el('div', { className: 'where' }, buttons));
}
const soundSwitch = () => toggle('Sound', remembered.get('muted') !== '1', (on) => { remembered.set('muted', on ? '0' : '1'); sound.mute(!on); });

function showMore() {
  sheet(back(),
    el('h2', {}, 'How a night works'),
    el('p', {}, `Hold your door from midnight to dawn: ${HOURS} short hours, about four minutes in all. Drag to look around, and use the pad on the left to step aside from a bite. Tap the dead to shoot, and aim for the head. The edges of the screen glow where something is closing in. Grenades clear a crowd. You carry only so many rounds, and one box turns up after each hour, so count them. Three headshots in a row fill your magazine for nothing, and between the hours you take one of three finds.`),
    el('p', {}, 'Choose My room and the dead come at you through your own camera. The picture stays on your phone: it is never saved or sent.'),
    el('p', {}, 'People knock. The living always knock three times, and you can see their breath in the cold. The dead miscount, or stand there without breathing. After three o\'clock the lights go out and something listens for you. Take your hands off the screen.'),
    el('p', {}, 'One night counts each day. Fall, and you walk through other players\' games as one of the dead until somebody spends an antidote on you. Every third night you survive in a row earns you one.'),
    el('h2', { style: 'margin-top:14px' }, 'Settings'),
    qualityChoice(),
    el('p', { className: 'quiet' }, 'If the game looks rough or moves badly, turn off Low Power Mode on your phone.'),
    soundSwitch(),
    tonight.me && toggle('Show my Pi name to other players', !tonight.me.hidden, async (on, b) => {
      const a = await attempt(b, () => net.settings({ hidden: !on }));
      if (!a) return false;
      tonight = a.tonight;
      return true;
    }),
    tonight.me && toggle('Tell me in the Pi app', tonight.me.notify, friends.messages),
    foot(
      el('p', { className: 'quiet legal', style: 'margin:0' }, el('a', { href: '/privacy.html' }, 'Privacy'), '  ', el('a', { href: '/terms.html' }, 'Terms')),
      tonight.me && el('button', { className: 'slab dim', onclick: confirmForget }, 'Delete my data'),
      el('p', { className: 'quiet', style: 'margin:0' }, 'Made by #7 CO. A horror game for ages 16 and up. An independent app. Pi™ is a trademark of PI Community Company.')));
}
function confirmForget() {
  sheet(back(showMore), el('h2', {}, 'Delete everything?'),
    el('p', {}, 'Your streak, scores, antidotes and everything you bought are erased and cannot come back. Records of Pi payments are kept, because they are also on the Pi blockchain.'),
    foot(
      el('button', { className: 'slab', onclick: async (e) => {
        const done = await attempt(e.currentTarget, async () => { await net.forget(); await refresh(); return true; });
        if (done) { toast('Deleted.'); home(); }
      } }, 'Delete my data'),
      el('button', { className: 'slab dim', onclick: showMore }, 'Keep it')));
}

function pause() {
  if (!playing || !$('sheet').hidden) return;
  // the others play on, so this street can't be stopped, only left
  if (online) {
    if (document.hidden) return;
    return void sheet(el('h2', { className: 'paused' }, 'Leave this street?'), el('p', {}, 'The others are still playing.'), soundSwitch(),
      foot(el('button', { className: 'slab', onclick: closeSheet }, 'Play on'), el('button', { className: 'slab dim', onclick: () => stage.leave() }, 'Leave')));
  }
  stage.pause(true);
  const go = () => { closeSheet(); stage.pause(false); };
  sheet(el('h2', { className: 'paused' }, 'Paused'), el('p', {}, 'The dead are waiting.'), qualityChoice(), soundSwitch(),
    foot(el('button', { className: 'slab', onclick: go }, 'Carry on'),
      el('button', { className: 'slab dim', onclick: () => { go(); stage.leave(); } }, 'Leave the night', tonight.me && el('small', {}, 'You have three starts a night'))));
}

// ---------- opening ----------
// a phone only lets sound start inside a touch, and may stop it again after a call: every touch asks
for (const kind of ['pointerup', 'touchend', 'click']) addEventListener(kind, () => { if (!document.hidden && $('sheet').querySelector('.paused') === null) { sound.wake(); if (document.body.classList.contains('home')) sound.music(true); } }, { capture: true, passive: true });
$('film').lastElementChild.addEventListener('click', (e) => { e.stopPropagation(); stage.skip(); });
$('film').addEventListener('click', () => stage.next());
$('radar').addEventListener('click', () => hud.map(true));
$('plan').addEventListener('click', () => hud.map(false));
$('pause').addEventListener('click', pause);
$('view').addEventListener('click', () => {
  const behind = $('view').getAttribute('aria-pressed') !== 'true';
  $('view').setAttribute('aria-pressed', behind);
  remembered.set('tpp', behind ? '1' : '0');
  stage.behind(behind);
});
$('act').addEventListener('click', () => hud.press());
$('reload').addEventListener('click', () => stage.startReload());
$('grenade').addEventListener('click', () => stage.throwGrenade());
$('ask').addEventListener('click', (e) => { const b = e.target.closest('[data-open]'); if (b) answerAsk?.(b.dataset.open === 'yes'); });
document.addEventListener('visibilitychange', () => { if (document.hidden) { pause(); sound.sleep(); } });
sound.mute(remembered.get('muted') === '1');

function showLoading(part) {
  $('loading').classList.add('counting');
  document.querySelector('#loading b').style.transform = `scaleX(${part})`;
  $('wait').textContent = `Loading the street, ${Math.floor(part * 100)}%`;
}

async function open() {
  const link = readLink(location.href);
  if (link.code) remembered.set('with', link.code);
  if (link.code || link.screen) history.replaceState(null, '', '/');
  const shown = new Promise((resolve) => setTimeout(resolve, Math.max(0, 1500 - performance.now())));
  try {
    stage = await createStage($('scene'), hud, showLoading);
  } catch (error) {
    console.error(error);
    document.body.className = '';
    return void sheet(el('h2', {}, 'The street did not load.'), el('p', {}, 'Check your signal and try again. If it keeps happening, update Pi Browser: the game needs WebGL.'), foot(el('button', { className: 'slab', onclick: () => location.reload() }, 'Try again')));
  }
  window.outbreak = { stage };
  stage.torch(torchNow());
  stage.quality(qualityNow());
  stage.prepare().catch(() => { /* asked for again when the night starts */ });
  let problem = null;
  try {
    await refresh();
  } catch (error) {
    // no server: the night is worked out on the phone, so practice still works
    problem = error;
    const night = nightNumber(Date.now());
    tonight = { night, me: null, fallen: [], board: [], counts: { fallen: 0, cured: 0, survived: 0 } };
  }
  stage.home(buildNight(tonight.night).weather);
  await shown;
  document.body.classList.remove('opening');
  const joining = problem ? null : signIn();
  home();
  if (problem) toast('Scores are not available right now. You can still practise.');
  // outside Pi Browser the sign-in never answers, and a link should still open its screen
  await Promise.race([joining, new Promise((resolve) => setTimeout(resolve, 5000))]);
  if (link.screen || (link.code && !tonight.me)) await follow(link);
  await joining;
}
open();
