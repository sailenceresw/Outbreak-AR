// The story, told by what you find outside. Five chapters, one a night, and an ending made of your choices.
// Pure logic and words: no drawing here, so the tests can walk every path.

import { everyWord } from './afterwards.js';

// where things are in the street, in metres from your door; near: how close you have to come
export const PLACES = {
  van: { x: -22.1, z: -9.0, look: [-19, -10.7], name: 'White van' },
  bus: { x: 14.2, z: -7.2, look: [17, -8.9], name: 'School bus' },
  gate: { x: 23.0, z: -11.1, look: [30, -12.5], name: 'School gate' },
  kitchen: { x: -10.9, z: 3.0, name: 'Kamala’s kitchen' },
  desk: { x: 10.4, z: 3.1, name: 'Karki Sir’s house' },
  step: { x: 8.3, z: -17.6, look: [9.4, -22], name: 'The wrong house' },
  road: { x: -1.5, z: -12.2, name: 'The road' },
  // on the back road
  shop: { x: -1.6, z: -42.7, look: [-3.2, -44], name: 'Rekha’s shop' },
  pump: { x: -27.4, z: -45.6, name: 'Fuel station' },
  tent: { x: 17.7, z: -43.7, look: [17.4, -47], name: 'Halden’s tent' },
  swings: { x: 4.9, z: -44.3, look: [4.8, -46], name: 'The swings' },
};

export const CHAPTERS = ['The Knock', 'The Search', 'The Noise', 'The Gun', 'The Door'];

// call: heard as you step out. found: said when you get there. Lines are [who, words]; a line can depend on earlier choices.
const BEATS = [
  {
    chapter: 0, place: 'van', thing: 'radio', goal: 'Get the radio from the white van', take: 'Take the radio',
    call: [['Mira', 'You picked up! How’s the night shift?'], ['Mira', 'We’re stuck at school. The line keeps cutting. Find something better than a phone.']],
    found: [['', 'It hisses, then finds a voice.'], ['Asha', 'Whoever has this radio, keep it on. I’m Dr Asha Rai, from Halden.'], ['', 'Halden. You know that name. You signed their form.']],
  },
  {
    chapter: 0, place: 'kitchen', who: 'town1', goal: 'Somebody is alive in Kamala’s house', take: 'Talk to Kamala',
    call: [['', 'Three knocks, then two. Not at your door. Next door.']],
    found: [['Kamala', 'They got Hari. I can hear him on the path.'], ['', 'Her left sleeve is wet. She looks at your arm, not at your face.']],
    choice: {
      id: 'kamala', yes: 'Bring her home', no: 'Leave her here',
      after: {
        yes: [['Kamala', 'Thank you. I was a nurse for thirty years. Sit down, you’re shaking.']],
        no: [['Kamala', 'Then take these. For your arm.'], ['', 'Bandages. You never told her about your arm.']],
      },
    },
  },
  {
    chapter: 1, place: 'bus', thing: 'key', goal: 'Find the lab key by the school bus', take: 'Take the key',
    call: [['Suraj', 'Hi, scary older one. It’s Suraj. I stole Mira’s phone.'], ['Suraj', 'We’re locked in the science lab. Our driver had the spare key.']],
    found: [['', 'A key with a paper tag, under the bus. The driver is not far away. Most of him.'], ['Suraj', 'You found it? I’d hug you. Nobody tell Mira I said hug.']],
  },
  {
    chapter: 1, place: 'step', thing: 'ring', goal: 'Somebody in slippers is trying the doors', take: 'Pick it up',
    call: [['', 'Slippers, dragging on the road. It is Hari, looking for his own front door.']],
    found: [['', 'His wedding ring, on the step of the wrong house.'], ['Suraj', 'It’s just me. I looked under the bandage. It isn’t a scratch.'], ['Suraj', 'If she asks, say I’ll be fine. Please.']],
    choice: {
      id: 'suraj', yes: 'Tell Mira the truth', no: 'Keep his secret',
      after: {
        yes: [['Mira', 'Thank you for not lying to me.'], ['Mira', 'I’m going to sit by his door and sing. Badly. He hates it.']],
        no: [['Mira', 'You’d tell me if it was bad, wouldn’t you?'], ['', 'You tell her he’ll be fine.']],
      },
    },
  },
  {
    chapter: 2, place: 'gate', thing: 'sound', goal: 'Listen at the school gate', take: 'Listen',
    call: [['Asha', 'They follow noise. Walk slowly and they lose you.'], ['Mira', 'Lila went back for her brother. We were thirteen. We’re eleven.']],
    found: [['', 'Three knocks, then two. From inside the gym.'], ['Mira', 'That’s our class knock! Karki Sir taught us. Lila’s alive in there!'], ['Asha', 'Make a noise and they’ll leave the gym. They’ll come to you.']],
    choice: {
      id: 'lila', yes: 'Shake the gate', no: 'Stay quiet', loud: 'yes',
      after: {
        yes: [['Mira', 'She’s out! She’s carrying him on her back!'], ['Mira', 'Thirteen. We’re thirteen!']],
        no: [['Mira', 'The knocking stopped.'], ['Mira', 'I’m going to say it was the wind. Please let me say that.']],
      },
    },
  },
  {
    chapter: 2, place: 'kitchen', thing: 'note', goal: 'Look for Kamala', take: 'Read the note',
    call: [
      { if: ['kamala', 'yes'], line: ['', 'You wake and the chain is off your door. Kamala is gone.'] },
      { if: ['kamala', 'no'], line: ['', 'Kamala’s lamp has been on all night. Nobody walks past it.'] },
    ],
    found: [['', 'A cup, still warm, and a note.'], ['Kamala’s note', 'Bitten the first night. I didn’t want you to lose sleep. Lock it behind me.'], ['', 'There is more on the back, in smaller writing. It is too dark to read.']],
  },
  {
    chapter: 3, place: 'desk', thing: 'diary', goal: 'Find the diary in Karki Sir’s house', take: 'Read the diary',
    call: [['Asha', 'Dinesh Karki taught me chemistry. He was my first volunteer. He kept a diary.'], ['Halden', 'This is Halden Biotech. We know your street. We know which building your sister is in.']],
    found: [['Dinesh’s diary', 'Day 9. My legs moved today. Asha cried. So did I.'], ['Dinesh’s diary', 'Day 11. I climbed the stairs to my lab. Forty-two. I counted.'], ['Dinesh’s diary', 'Day 14. The fever won’t break. If I change, keep me away from the school.'], ['Halden', 'Give us that diary and your sister flies out tonight.']],
    choice: {
      id: 'halden', yes: 'Give it to Halden', no: 'Keep it for Asha',
      after: {
        yes: [['Halden', 'Thank you. We already know your name.']],
        no: [['Asha', 'You went quiet. Who was that?'], ['', 'You tell her everything.'], ['Asha', 'Then stay close to this radio. Please.']],
      },
    },
  },
  {
    chapter: 3, place: 'road', who: 'dinesh', goal: 'A man in a lab coat is waiting in the road', take: 'Face him', hush: true,
    call: [['', 'Three knocks, then two. Everything outside goes silent.']],
    found: [['', 'He doesn’t come at you. He waits, like a man at a classroom door.'], ['Asha', 'Is it him?']],
    choice: {
      id: 'dinesh', yes: 'Lower the gun', no: 'Fire', shot: 'no',
      after: {
        yes: [['', 'Two seconds pass. Then ten.'], ['Dinesh', 'Thirty-nine. Forty. Forty-one.'], ['', 'He walks to your wall, sits down against it, and goes on counting.']],
        no: [['', 'He falls with one hand held out, as if there was a door there.'], ['Asha', 'Dinesh.'], ['', 'She has never said his first name before.']],
      },
    },
  },
  {
    chapter: 4, place: 'kitchen', thing: 'note', goal: 'Read the back of Kamala’s note', take: 'Turn it over',
    call: [['Asha', 'I told you there were seven trials. There was an eighth.'], ['Asha', 'Two hundred people. One dose worked. It was yours.']],
    found: [['Kamala’s note', 'I put the needle in your arm. I came that night to see if you were still you. You were.'], ['Asha', 'It hurts them, all the time. Near you, it stops. That’s why they come to your door.'], ['Asha', 'I can end it. I need your blood. Nearly all of it.']],
    choice: {
      id: 'blood', yes: 'Give your blood', no: 'Go and get Mira',
      after: {
        yes: [['Asha', 'Thank you. It will wake the fever in you. You have tonight. Go to her.']],
        no: [['Asha', 'Then go. I would.'], ['', 'Something turns over in your blood. It was only sleeping.']],
      },
    },
  },
  {
    chapter: 4, place: 'gate', thing: 'door', goal: 'Walk to the school. They won’t hurt you now.', take: 'Knock', calm: true,
    call: [['', 'You open your own door. The dead are all facing it.'], ['', 'They move aside.']],
    found: [['', 'You lift your hand. Three knocks, then two.'], { black: true }, ['', 'The room is dark. The phone in your hand says Mira.'], ['', 'You are her now. Somebody is knocking.']],
    choice: { id: 'mira', yes: 'Open the door', no: 'Keep it shut', after: { yes: [], no: [] } },
  },
];
export const BEAT_COUNT = BEATS.length;

// Other people's nights. One a night, once the main story is done for tonight.
// They lean on nothing you chose in it, so they hold in any order of events.
export const TALES = [
  {
    id: 'road', name: 'The Back Road',
    beats: [
      {
        place: 'pump', who: 'town4', name: 'Sagar', goal: 'An engine is coughing on the back road', take: 'Talk to him',
        call: [['', 'An engine, coughing, beyond the back gardens. Somebody is trying to leave.'], ['', 'There are lanes between the houses. They all come out on the back road.']],
        found: [['Sagar', 'Don’t come closer. I’ve got a lighter, and I’m standing in petrol.'], ['Sagar', 'Sorry. I say that to everyone. Nobody has ever asked to see the lighter.'], ['Sagar', 'I kept one tank back, for the school bus. Somebody has to drive those kids out.'], ['Sagar', 'Halden took the pump key. Their tent is down the road. I can’t make my legs go there.']],
      },
      {
        place: 'tent', thing: 'key', goal: 'Find the pump key in Halden’s tent', take: 'Take the key',
        call: [['Asha', 'The field station? I put that tent up myself. Don’t stay in it long.']],
        found: [['', 'Six beds. Six wristbands. No names, only numbers.'], ['Asha', 'Number four was yours. I kept you nearest the door. I still don’t know why.'], ['', 'The pump key hangs under a list of everybody who walked in.']],
      },
      {
        place: 'swings', who: 'town4', name: 'Sagar', goal: 'Meet Sagar at the swings', take: 'Give him the key',
        call: [['Sagar', 'You found it? Meet me at the swings. They creak. It covers the engine.']],
        found: [['Sagar', 'I used to push my sister on this one. She always said, higher.'], ['Sagar', 'The tank’s full. I can wait for the school, or I can go now, while the road’s empty.'], ['Sagar', 'Tell me what to do. I’m really asking.']],
        choice: { id: 'road', yes: 'Wait for the school', no: 'Go while you can', after: { yes: [['Sagar', 'All right. I’ll be by the gate. Engine off, lights off.'], ['', 'He pushes the empty swing, once, and walks back to his pumps.']], no: [['Sagar', 'Thank you. I’ll leave you a can by the road.'], ['', 'You hear the engine for a long time. Then you only hear the swing.']] } },
      },
    ],
  },
  {
    id: 'ledger', name: 'Rekha’s Ledger',
    beats: [
      {
        place: 'shop', who: 'town2', name: 'Rekha', goal: 'Somebody is counting out loud', take: 'Talk to her',
        call: [['', 'A woman’s voice, over on the back road, counting under her breath.']],
        found: [['Rekha', 'Don’t shoot. I’m only open until nine.'], ['', 'She keeps the shop on the corner. She has a ledger under one arm, held like a baby.'], ['Rekha', 'Everybody on this street owes me something. Find my keys and I’ll show you who.']],
      },
      {
        place: 'van', thing: 'key', goal: 'Find Rekha’s keys by the white van', take: 'Take the keys',
        call: [['', 'She says she dropped them by the van, running. She says it as if running were rude.']],
        found: [['', 'Shop keys on a red ribbon. There is a price tag on them. It says, not for sale.']],
      },
      {
        place: 'desk', thing: 'diary', goal: 'Rekha left the ledger for you', take: 'Open the ledger',
        call: [['', 'She has gone. The ledger is on Karki Sir’s table, open, with a stone on it.']],
        found: [['Rekha’s ledger', 'Bishnu, rice, two kilos. Hari, lamp oil. Karki Sir, chalk, again.'], ['', 'Every debt on the street is crossed out, all with one date. The first night.'], ['', 'Under the last line is your name, and a number. That one she left.']],
        choice: { id: 'ledger', yes: 'Pay what you owe', no: 'Cross it out', after: { yes: [['', 'You leave the money in the tin. In the morning there is a bag of rice on your step.']], no: [['', 'You draw the line yourself. It is the only crooked one on the page.']] } },
      },
    ],
  },
  {
    id: 'bus', name: 'Bus Number Nine',
    beats: [
      {
        place: 'bus', thing: 'note', goal: 'Look in the driver’s seat', take: 'Read the timetable',
        call: [['', 'The school bus has its inside light on. It was off yesterday.']],
        found: [['', 'A timetable, with one stop written in by hand.'], ['Bishnu’s note', 'If the road is bad, I take them the long way. Nobody gets off until I count them.']],
      },
      {
        place: 'road', thing: 'sound', goal: 'Something sounded a horn', take: 'Listen',
        call: [['', 'A horn, far off. Two short, one long.']],
        found: [['', 'Every child on this street knows that horn. It meant, sit down, we’re going.'], ['', 'The bus behind you has no battery. You checked.']],
      },
      {
        place: 'van', thing: 'radio', goal: 'The horn is coming from the van', take: 'Turn the dial',
        call: [['', 'There it is again. Two short, one long. Smaller this time, and made of tin.']],
        found: [['Bishnu', 'Thirteen on. Thirteen sitting. We are going the long way.'], ['', 'It is a recording. It has played at this hour every night since the first.']],
        choice: { id: 'bus', yes: 'Let it play', no: 'Switch it off', after: { yes: [['', 'You turn it up, so that whoever is out there knows the bus is running.']], no: [['', 'The street gets quieter. You had not noticed that it was helping.']] } },
      },
    ],
  },
  {
    id: 'hill', name: 'The Man on the Hill',
    beats: [
      {
        place: 'desk', thing: 'radio', goal: 'A radio is talking to itself', take: 'Answer it',
        call: [['', 'A voice in Karki Sir’s house. An old man, being polite to nobody.']],
        found: [['Old Tamang', 'Anybody? This is Tamang, on the hill. I have a radio, a goat, and a very good view.'], ['Old Tamang', 'I can see your street. I can see which windows still have a light.']],
      },
      {
        place: 'step', who: 'town4', name: 'Dipesh', goal: 'Somebody is at the wrong house', take: 'Speak to him',
        call: [['Old Tamang', 'There is a boy at the wrong house. He does not move the way they do. Go and look.']],
        found: [['Dipesh', 'I knocked three times. Everywhere. People have stopped opening.'], ['', 'He is breathing. You can see it in the cold.'], ['Dipesh', 'Who told you I was here?']],
      },
      {
        place: 'road', thing: 'sound', goal: 'Tamang is calling again', take: 'Hold up the radio',
        call: [['Old Tamang', 'Is the boy inside? Good. Good.']],
        found: [['Old Tamang', 'They are coming up the hill now. It is all right. I have had the view.']],
        choice: { id: 'hill', yes: 'Tell him to run', no: 'Stay on the line', after: { yes: [['Old Tamang', 'On these knees? Go on, then. Look after the boy.'], ['', 'The radio hisses. A long way off, a goat.']], no: [['Old Tamang', 'Kind of you. Tell me what your street looks like, from the inside.'], ['', 'You tell him about every door, until nobody is listening.']] } },
      },
    ],
  },
  {
    id: 'clipboard', name: 'The Clipboard',
    beats: [
      {
        place: 'van', thing: 'note', goal: 'Something is under the wiper of the van', take: 'Take the clipboard',
        call: [['', 'The van was empty yesterday. Now there is paper on the glass.']],
        found: [['', 'A clipboard, with a map of your street. Every house has a number, and some have a tick.'], ['Halden’s clipboard', 'House four, three subjects. House six, none left.']],
      },
      {
        place: 'step', thing: 'sound', goal: 'Somebody is knocking on every door', take: 'Speak through the door',
        call: [['', 'Three knocks. A pause, to write something down. Three knocks, on the next door.']],
        found: [['The clipboard man', 'You have my list. Good. I couldn’t remember which ones I had done.'], ['', 'You can see only his shoes, under the door. They are not a pair.'], ['The clipboard man', 'I was only meant to knock, and write down who answered.']],
      },
      {
        place: 'desk', thing: 'note', goal: 'Read the last page of the list', take: 'Turn to the end',
        call: [['', 'He walked off to the next street, still knocking. He left you the last page.']],
        found: [['', 'It is your own address. The tick is already there.'], ['Halden’s clipboard', 'Subject answers the door. Subject always answers the door.']],
        choice: { id: 'clipboard', yes: 'Burn the list', no: 'Keep the list', after: { yes: [['', 'It takes three matches. The ink burns green.']], no: [['', 'Somebody will want to know their names one day. You put it under the floor.']] } },
      },
    ],
  },
  {
    id: 'marigolds', name: 'Marigolds',
    beats: [
      {
        place: 'bus', thing: 'note', goal: 'There is an envelope on the bus step', take: 'Open the envelope',
        call: [['', 'An envelope, tied to the bus with garden string. It has no name on it.']],
        found: [['Anita’s note', 'To whoever is still walking about. The seeds are for you. It has to be somebody.'], ['', 'Marigolds. She has written, plant after the rain, and underlined after.']],
      },
      {
        place: 'road', thing: 'sound', goal: 'Find some earth', take: 'Kneel down',
        call: [['', 'The road has split, down the middle, where nobody has driven for a week.']],
        found: [['', 'A crack as wide as your hand, with real earth in it.']],
        choice: { id: 'marigolds', yes: 'Plant them here', no: 'Keep them for spring', after: { yes: [['', 'You make the holes with a grenade pin. It is the best use you have found for one.']], no: [['', 'You put them in your pocket. They rattle when you run. It helps.']] } },
      },
      {
        place: 'step', thing: 'note', goal: 'Another envelope, on the wrong house', take: 'Read it',
        call: [['', 'The same garden string, on another door.']],
        found: [['Anita’s note', 'Thank you. I knew it would be somebody.'], ['', 'It is dated tomorrow.'], ['', 'All along the wall there are flowers in yellow chalk, as high as a child can reach.']],
      },
    ],
  },
];
const NO_TALES = { kept: 2, at: 0, beat: 0, night: 0, chosen: {} };

const ENDINGS = {
  everyone: {
    name: 'Everyone Home',
    lines: [
      'Dinesh carried the fever and you carried the answer, so Asha needed only a little from each of you.',
      'On the school roof at sunrise, Mira asks if that means nobody has to die.',
      'A man climbs the last stair, breathing hard. “Forty-two,” he says.',
    ],
  },
  donor: {
    name: 'The Donor',
    lines: [
      'It is Asha at the door. She can’t speak, so she holds out your phone.',
      'Later there is a queue all the way down your street, and everybody touches your door as they pass.',
      'Mira rides past them on her bicycle without looking down.',
    ],
  },
  tea: {
    name: 'Tea for Two',
    lines: [
      'She always knew about the trial. She was waiting for you to say it.',
      'There is no cure. There is tea, and a good lock.',
      'Forty of them stand quietly under the window, because you are home.',
    ],
  },
  feetOpen: {
    name: 'Feet Under the Door',
    lines: ['“Was there ever a night shift?” she asks through the wood.', 'She lets you in, with the khukuri behind her back.', 'You sit down where Kamala sat. Your sleeve is wet.'],
  },
  feetShut: {
    name: 'Feet Under the Door',
    lines: ['“Was there ever a night shift?” she asks through the wood.', 'She holds her breath until the knocking stops.', '“I can see your feet,” she says.'],
  },
  property: {
    name: 'Property of Halden',
    lines: [
      'It is two men with a contract. Mira hides, the way you taught her.',
      'They leave a paper on the table. It says you belong to them.',
      'Somewhere under a school the lights never go off, and someone is counting steps.',
    ],
  },
};
for (const [id, ending] of Object.entries(ENDINGS)) ending.id = id.startsWith('feet') ? 'feet' : id;
export const ENDING_NAMES = [...new Set(Object.values(ENDINGS).map((e) => e.name))];

export function endingOf({ halden, blood, dinesh, suraj, mira }) {
  if (blood === 'yes') return ENDINGS[halden === 'yes' ? 'property' : dinesh === 'yes' ? 'everyone' : 'donor'];
  if (suraj === 'yes') return ENDINGS.tea;
  return ENDINGS[mira === 'yes' ? 'feetOpen' : 'feetShut'];
}

// told once, before anything else
export const PROLOGUE = [
  'You raise your sister Mira alone, and school costs money.',
  'So you let a company called Halden put a needle in your arm. You told her it was a night shift.',
  'Now the dead are walking, and Mira is locked in her school at the end of your street.',
  'The living knock three times. The dead get it wrong.',
  'Stay alive until dawn. Find a way to bring her home.',
];
// every line anybody says, as [who, words], for the voices
export function everyLine() {
  const lines = PROLOGUE.map((words) => ['', words]);
  for (const beat of [...BEATS, ...TALES.flatMap((tale) => tale.beats)]) for (const line of [...beat.call, ...beat.found, ...Object.values(beat.choice?.after || {}).flat()]) if (!line.black) lines.push(line.line || line);
  for (const ending of Object.values(ENDINGS)) lines.push(...ending.lines.map((words) => ['', words]));
  lines.push(...everyWord().map((words) => ['', words]));
  return [...new Map(lines.map((l) => [l.join('|'), l])).values()];
}

export const newStory = () => ({ beat: 0, chosen: {}, night: 0, endings: [] });

// what was saved may be old, cut short or edited: anything odd starts again
export function readStory(text) {
  try {
    const s = JSON.parse(text);
    if (!Number.isInteger(s.beat) || s.beat < 0 || s.beat > BEAT_COUNT || typeof s.chosen !== 'object' || !s.chosen) return newStory();
    // a new first tale moved the others along by one, so places kept before it are not these places
    const t = s.tales, whole = t?.kept === 2 && Number.isInteger(t?.at) && t.at >= 0 && t.at <= TALES.length && Number.isInteger(t.beat) && t.beat >= 0 && t.beat < 3 && t.chosen && typeof t.chosen === 'object';
    return {
      beat: s.beat, chosen: s.chosen, night: Number(s.night) || 0, endings: Array.isArray(s.endings) ? s.endings.filter((e) => ENDING_NAMES.includes(e)) : [],
      ...(whole && { tales: { kept: 2, at: t.at, beat: t.beat, night: Number(t.night) || 0, chosen: t.chosen } }),
    };
  } catch {
    return newStory();
  }
}

export const finished = (story) => story.beat >= BEAT_COUNT;
// a new chapter opens the night after the last one closed
export const waiting = (story, night) => !finished(story) && story.night === night && story.beat > 0 && BEATS[story.beat].chapter !== BEATS[story.beat - 1].chapter;

const pick = (lines, chosen) => lines.filter((l) => !l.if || (chosen[l.if[0]] || 'no') === l.if[1]).map((l) => l.line || l);

// the next thing to do outside, ready to play, or null when tonight's part is over
export function beatFor(story, night) {
  if (finished(story) || waiting(story, night)) return null;
  const beat = BEATS[story.beat];
  return { ...beat, opens: story.beat === 0 || BEATS[story.beat - 1].chapter !== beat.chapter, at: PLACES[beat.place], call: pick(beat.call, story.chosen), found: pick(beat.found, story.chosen) };
}

// where the player is among the other people's nights
export const talesOf = (story) => story.tales || NO_TALES;
// the next piece of somebody else's night, or null: they wait until the main story rests, and a new one starts each night
export function taleFor(story, night) {
  const { at, beat, night: told } = talesOf(story);
  if (at >= TALES.length || beatFor(story, night) || (beat === 0 && told === night)) return null;
  const tale = TALES[at];
  return { ...tale.beats[beat], tale: tale.id, title: tale.name, opens: beat === 0, at: PLACES[tale.beats[beat].place] };
}
export const nextFor = (story, night) => beatFor(story, night) || taleFor(story, night);
export function advanceTale(story, choice, night) {
  const { at, beat, chosen } = talesOf(story), now = TALES[at], piece = now.beats[beat];
  const last = beat + 1 >= now.beats.length;
  return { story: { ...story, tales: { kept: 2, at: last ? at + 1 : at, beat: last ? 0 : beat + 1, night, chosen: piece.choice ? { ...chosen, [piece.choice.id]: choice === 'yes' ? 'yes' : 'no' } : chosen } }, ending: null };
}

// after a beat: remembers the choice and moves on. Returns the new story, with an ending if that was the last one.
export function advance(story, choice, night) {
  const beat = BEATS[story.beat], chosen = { ...story.chosen };
  if (beat.choice) chosen[beat.choice.id] = choice === 'yes' ? 'yes' : 'no';
  const next = { beat: story.beat + 1, chosen, night, endings: story.endings, ...(story.tales && { tales: story.tales }) };
  if (!finished(next)) return { story: next, ending: null };
  const ending = endingOf(chosen);
  next.endings = [...new Set([...story.endings, ending.name])];
  return { story: next, ending };
}
