// Your street: the friends who guard it with you, how their night went, and the way to call each other back.
import { cleanCode, inviteLink } from './links.js';

const STATES = { held: 'Saw the dawn', fell: 'Fell tonight. Bring them back', waiting: 'Not here yet tonight' };

export function createFriendsScreen({ el, sheet, back, foot, attempt, toast, net, shop, cure, toggle, share, now, take, home, remembered }) {
  const me = () => now().me;

  // turning messages on asks Pi for leave first, and only then tells our server
  async function messages(on, button) {
    const answer = await attempt(button, async () => {
      if (on && !(await net.allowMessages())) throw new Error('Pi did not allow it. Update Pi Browser and try again.');
      return net.settings({ notify: on });
    });
    if (!answer) return false;
    take(answer);
    if (on) toast('We will tell you in the Pi app.');
    return true;
  }
  const messageSwitch = () => toggle('Tell me in the Pi app', me().notify, messages);

  function invite() {
    const link = inviteLink(now().home || location.origin, me().code);
    return share(`Guard my street tonight in Outbreak: Three Knocks. If I fall, you can bring me back. Open ${link} or type the code ${me().code}.`);
  }

  function row(friend) {
    const streak = friend.streak ? `, ${friend.streak} in a row` : '';
    return el('li', {}, shop.face(friend.face, friend.frame),
      el('div', {}, el('b', {}, friend.name), el('span', {}, `${STATES[friend.state]}${streak}`)),
      friend.state === 'fell' ? el('button', { className: 'slab small', onclick: (e) => cure({ id: friend.fallenId, name: friend.name }, e.currentTarget, show) }, me().antidotes ? 'Cure' : `Cure, ${shop.price('antidote')}`)
        : el('button', { className: 'plain part', 'aria-label': `Remove ${friend.name}`, onclick: () => part(friend) }, 'Remove'));
  }

  function part(friend) {
    sheet(back(show), el('h2', {}, `Remove ${friend.name}?`), el('p', {}, 'You will no longer see each other’s nights. A new invitation joins you again.'),
      foot(el('button', { className: 'slab', onclick: async (e) => {
        const answer = await attempt(e.currentTarget, () => net.leaveFriend(friend.code));
        if (answer) { take(answer); show(); }
      } }, 'Remove'), el('button', { className: 'slab dim', onclick: show }, 'Keep')));
  }

  // both see each other's Pi name, so it is said before anybody joins
  async function ask(code, button) {
    const other = await attempt(button, () => net.lookFriend(code));
    remembered.set('with', '');
    if (!other) return false;
    sheet(back(), el('div', { className: 'me-card' }, shop.face(other.face, other.frame, 'large'), el('div', {}, el('h2', {}, `${other.name} wants you on their street.`))),
      el('p', {}, 'You see how each other’s nights go, and you can bring each other back. You will see each other’s Pi names.'),
      !me().nights && el('p', {}, 'Finish your first counted night and you each get an antidote.'),
      foot(el('button', { className: 'slab', onclick: async (e) => {
        const answer = await attempt(e.currentTarget, () => net.joinFriend(code));
        if (!answer) return;
        take(answer);
        toast(`You and ${answer.joined} guard the same street.`);
        show();
      } }, 'Guard it together'), el('button', { className: 'slab dim', onclick: home }, 'Not now')));
    return true;
  }

  function show() {
    if (!me()) return void sheet(back(), el('h2', {}, 'Your street'), el('p', {}, 'Sign in with Pi and you can guard a street with friends.'));
    const { friends = [], code } = me();
    const field = el('input', { type: 'text', placeholder: 'Friend’s code', 'aria-label': 'Friend’s code', maxLength: 10, autocomplete: 'off', autocapitalize: 'characters', spellcheck: false });
    const enter = async (e) => {
      e.preventDefault();
      const typed = cleanCode(field.value);
      if (!typed) return void toast('A code has 8 letters and numbers.');
      field.blur();
      await ask(typed, e.submitter);
    };
    sheet(back(),
      el('h2', {}, 'Your street'),
      el('p', {}, friends.length ? 'Friends who fall tonight can be brought back until midnight UTC.' : 'Guard it with friends. You see how each other’s nights go, and you can bring each other back.'),
      friends.length > 0 && el('ul', {}, friends.map(row)),
      el('button', { className: 'slab', style: 'margin-top:14px', onclick: invite }, 'Invite a friend', el('small', {}, 'You each get an antidote after their first night')),
      el('p', { className: 'code' }, 'Your code ', el('b', {}, code)),
      el('form', { className: 'enter', onsubmit: enter }, field, el('button', { className: 'slab small', type: 'submit' }, 'Join')),
      messageSwitch(),
      el('p', { className: 'quiet' }, 'A message when a friend falls, when somebody brings you back, and one a day if your streak is about to end.'));
  }

  // one line for the title screen
  function line() {
    const friends = me()?.friends || [], fell = friends.filter((one) => one.state === 'fell');
    if (fell.length) return fell.length === 1 ? `${fell[0].name} fell. Bring them back` : `${fell.length} friends fell. Bring them back`;
    return friends.length ? `Your street, ${friends.length} ${friends.length === 1 ? 'friend' : 'friends'}` : 'Guard the street with friends';
  }
  return { show, ask, line, messages };
}
