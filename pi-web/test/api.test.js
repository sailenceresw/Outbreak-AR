import assert from 'node:assert/strict';
import test from 'node:test';

for (const name of ['PI_API_KEY', 'SUPABASE_URL', 'SUPABASE_SECRET_KEY']) delete process.env[name];
process.env.PI_VALIDATION_KEY = ' abc123\n';
const { default: handler } = await import('../api/index.js');

function get(url) {
  const res = { headers: {}, setHeader(name, value) { this.headers[name] = value; }, end(text) { this.text = text; } };
  handler({ url, method: 'GET', headers: {} }, res);
  return res;
}

test('before it is set up the server says what is missing, by name only', () => {
  const setup = JSON.parse(get('/api/setup').text);
  assert.deepEqual(setup, { ready: false, missing: ['PI_API_KEY', 'SUPABASE_URL', 'SUPABASE_SECRET_KEY'], validationKey: true, online: false });
  assert.equal(get('/api/tonight').statusCode, 503);
});

test('PiNet gets its link preview without any keys', () => {
  const meta = JSON.parse(get('/pinet/meta').text);
  assert.equal(meta.title, 'Outbreak: Three Knocks');
  assert.ok(meta.description.length > 20 && meta.description.length < 160);
});

test('Pi can read the domain key before anything else works', () => {
  const res = get('/validation-key.txt');
  assert.equal(res.statusCode, 200);
  assert.equal(res.text, 'abc123');
});
