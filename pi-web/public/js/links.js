// Addresses that open one screen of the game: an invitation, or what a notification is about.
const SCREENS = ['fallen', 'board', 'friends', 'shop', 'story', 'online'];
export const cleanCode = (value) => {
  const code = String(value ?? '').toUpperCase().replace(/[^A-Z0-9]/g, '');
  return code.length === 8 ? code : null;
};
// what an address asks for: { screen } or { code }. A code may also come as ?with=
export function readLink(address) {
  const { pathname, searchParams } = new URL(address, 'https://game.invalid');
  const [first, second] = pathname.split('/').filter(Boolean);
  const code = cleanCode(first === 'with' ? second : searchParams.get('with'));
  if (code) return { code };
  return SCREENS.includes(first) ? { screen: first } : {};
}
export const inviteLink = (home, code) => `${home}/with/${code}`;
