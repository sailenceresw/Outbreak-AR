// Carries small notes between the phones on one street. Supabase passes them on and keeps nothing.
const BEAT = 20000, TRIES = 5;

// Supabase's own Realtime protocol, version 1.0.0: https://supabase.com/docs/guides/realtime/protocol
export function realtime({ url, key, room, hear, state = () => {}, Socket = globalThis.WebSocket }) {
  const topic = `realtime:${room}`;
  let socket = null, ref = 0, joined = false, closed = false, tries = 0, beat = 0;
  const put = (event, payload, to = topic) => {
    ref += 1;
    socket.send(JSON.stringify({ topic: to, event, payload, ref: String(ref), ...(to === topic && { join_ref: '1' }) }));
  };
  function open() {
    joined = false;
    ref = 0;
    socket = new Socket(`${url.replace(/^http/, 'ws')}/realtime/v1/websocket?apikey=${encodeURIComponent(key)}&vsn=1.0.0`);
    socket.onopen = () => {
      put('phx_join', { config: { broadcast: { ack: false, self: false }, presence: { enabled: false }, private: false } });
      clearInterval(beat);
      beat = setInterval(() => { if (socket.readyState === 1) put('heartbeat', {}, 'phoenix'); }, BEAT);
    };
    socket.onmessage = ({ data }) => {
      let note;
      try { note = JSON.parse(data); } catch { return; }
      if (note.topic !== topic) return;
      if (note.event === 'phx_reply' && !joined && note.ref === '1') {
        joined = note.payload?.status === 'ok';
        if (joined) tries = 0;
        state(joined ? 'open' : 'refused');
      } else if (note.event === 'broadcast') hear(note.payload?.payload);
      else if (note.event === 'phx_error' || note.event === 'phx_close') socket.close();
    };
    socket.onclose = () => {
      clearInterval(beat);
      joined = false;
      if (closed) return;
      if (++tries > TRIES) return void state('lost');
      state('again');
      setTimeout(() => { if (!closed) open(); }, 600 * tries);
    };
  }
  open();
  return {
    send(note) { if (joined && socket.readyState === 1) put('broadcast', { type: 'broadcast', event: 'n', payload: note }); },
    close() {
      closed = true;
      clearInterval(beat);
      socket.close();
    },
  };
}

// the same between two windows of one browser, for the preview and for trying things out
export function nearby({ room, hear, state = () => {} }) {
  const line = new BroadcastChannel(room);
  line.onmessage = ({ data }) => hear(data);
  setTimeout(() => state('open'), 0);
  return { send: (note) => line.postMessage(note), close: () => line.close() };
}
