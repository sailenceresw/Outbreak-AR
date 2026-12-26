// The story, told by what you find outside. Five chapters, one a night, and an ending made of your choices.
// Pure logic and words: no drawing here, so the tests can walk every path.

// where things are in the street, in metres from your door; near: how close you have to come
export const PLACES = {
  van: { x: -22.1, z: -9.0, look: [-19, -10.7], name: 'White van' },
  bus: { x: 14.2, z: -7.2, look: [17, -8.9], name: 'School bus' },
  gate: { x: 23.0, z: -11.1, look: [30, -12.5], name: 'School gate' },
  kitchen: { x: -10.9, z: 3.0, name: 'Kamala’s kitchen' },
  desk: { x: 10.4, z: 3.1, name: 'Karki Sir’s house' },
  step: { x: 8.3, z: -17.6, look: [9.4, -22], name: 'The wrong house' },
  road: { x: -1.5, z: -12.2, name: 'The road' },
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
  for (const beat of BEATS) for (const line of [...beat.call, ...beat.found, ...Object.values(beat.choice?.after || {}).flat()]) if (!line.black) lines.push(line.line || line);
  for (const ending of Object.values(ENDINGS)) lines.push(...ending.lines.map((words) => ['', words]));
  return [...new Map(lines.map((l) => [l.join('|'), l])).values()];
}

export const newStory = () => ({ beat: 0, chosen: {}, night: 0, endings: [] });

// what was saved may be old, cut short or edited: anything odd starts again
export function readStory(text) {
  try {
    const s = JSON.parse(text);
    if (!Number.isInteger(s.beat) || s.beat < 0 || s.beat > BEAT_COUNT || typeof s.chosen !== 'object' || !s.chosen) return newStory();
    return { beat: s.beat, chosen: s.chosen, night: Number(s.night) || 0, endings: Array.isArray(s.endings) ? s.endings.filter((e) => ENDING_NAMES.includes(e)) : [] };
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

// after a beat: remembers the choice and moves on. Returns the new story, with an ending if that was the last one.
export function advance(story, choice, night) {
  const beat = BEATS[story.beat], chosen = { ...story.chosen };
  if (beat.choice) chosen[beat.choice.id] = choice === 'yes' ? 'yes' : 'no';
  const next = { beat: story.beat + 1, chosen, night, endings: story.endings };
  if (!finished(next)) return { story: next, ending: null };
  const ending = endingOf(chosen);
  next.endings = [...new Set([...story.endings, ending.name])];
  return { story: next, ending };
}
