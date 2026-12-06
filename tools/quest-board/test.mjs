// node test.mjs — offline checks; adds one read-only GitHub query when GH_TOKEN is set
import assert from 'node:assert/strict';
process.env.SESSION_SECRET ||= 'test-secret-that-is-at-least-32-chars-long';
const { seal, unseal, readCookie } = await import('./lib/session.js');
const q = await import('./lib/quests.js');

const s = seal({ token: 't', login: 'bob' });
assert.equal(unseal(s).login, 'bob');
const bad = Buffer.from(s, 'base64url'); bad[bad.length - 1] ^= 1;
assert.equal(unseal(bad.toString('base64url')), null, 'tampered cookie must be rejected');
assert.equal(unseal('garbage'), null);
assert.equal(readCookie({ headers: { cookie: 'a=1; qb_session=xyz' } }, 'qb_session'), 'xyz');

assert.ok(q.QUEST_ID.test('Q-20261206-quest-board-web'));
for (const id of ['../x', 'Q-2026-x', 'Q-20261206-a/b', 'Q-20261206-', 'Q-20261206-A']) assert.ok(!q.QUEST_ID.test(id), id);

const text = '### 2026-11-13 — Q-20261113-x — ลำดับ 2 — งาน — ย่อย\r\n- Status: waiting\r\n- Category: สู้\r\n- Owner: ยังไม่มี — รอทีมรับ\r\n- Goal: ทำ\r\n';
const p = q.parse(text);
assert.deepEqual([p.id, p.title, p.status, p.category, p.owner], ['Q-20261113-x', 'ลำดับ 2 — งาน — ย่อย', 'waiting', 'สู้', 'ยังไม่มี — รอทีมรับ']);
assert.ok(q.isFree(p.owner));
const named = q.setField(text, 'Owner', `${q.cleanName('Evil $& (@bob)\nX')} (@evil)`);
assert.ok(named.includes('- Owner: Evil $& bob X (@evil)\r\n'), named);
assert.ok(!q.ownedBy(q.parse(named).owner, 'bob') && q.ownedBy(q.parse(named).owner, 'evil'));
assert.throws(() => q.setField(text, 'Validation', 'x'));
assert.match(q.today(), /^\d{4}-\d{2}-\d{2}$/);
// close + claim with a fake GitHub: check the one commit moves .md + image, deletes the old paths, no force push
{
  Object.assign(process.env, { REPO_OWNER: 'o', REPO_NAME: 'r', QUEST_BRANCH: 'b' });
  const calls = [];
  const b64 = (s) => Buffer.from(s).toString('base64');
  const real = globalThis.fetch;
  globalThis.fetch = async (url, opt = {}) => {
    const path = url.replace('https://api.github.com/repos/o/r', ''), method = opt.method || 'GET';
    calls.push({ path, method, body: opt.body && JSON.parse(opt.body) });
    const ok = (j) => ({ ok: true, status: 200, json: async () => j });
    if (path === '/git/ref/heads/b') return ok({ object: { sha: 'HEAD' } });
    if (path === '/git/commits/HEAD') return ok({ tree: { sha: 'T0' } });
    if (path.startsWith('/contents/Context/quests/Q-20261113-x.md')) return ok({ content: b64(text), sha: 'F1' });
    if (path.startsWith('/contents/Context/quests/Q-20261113-x?')) return ok([{ type: 'file', name: 'a.jpg', path: 'Context/quests/Q-20261113-x/a.jpg', sha: 'IMG' }]);
    if (path === '/git/trees') return ok({ sha: 'T1' });
    if (path === '/git/commits') return ok({ sha: 'C1' });
    return ok({});
  };
  await q.closeQuest('tok', { login: 'bob' }, 'Q-20261113-x');
  const tree = calls.find((c) => c.path === '/git/trees').body;
  assert.equal(tree.base_tree, 'T0');
  const by = Object.fromEntries(tree.tree.map((t) => [t.path, t]));
  assert.match(by['Context/archive/quests/Q-20261113-x.md'].content, /- Status: done — ปิดผ่านกระดาน โดย @bob/);
  assert.equal(by['Context/quests/Q-20261113-x.md'].sha, null);
  assert.equal(by['Context/archive/quests/Q-20261113-x/a.jpg'].sha, 'IMG');
  assert.equal(by['Context/quests/Q-20261113-x/a.jpg'].sha, null);
  assert.deepEqual(calls.find((c) => c.path === '/git/commits').body.parents, ['HEAD']);
  assert.deepEqual(calls.at(-1), { path: '/git/refs/heads/b', method: 'PATCH', body: { sha: 'C1', force: false } });

  calls.length = 0;
  await q.changeOwner('tok', { login: 'eve', name: 'ยังไม่มี' }, 'Q-20261113-x', 'claim');
  const put = calls.at(-1).body;
  const after = Buffer.from(put.content, 'base64').toString();
  assert.equal(put.sha, 'F1');
  assert.ok(after.includes('- Owner: eve (@eve) — รับผ่านกระดาน') && after.includes('- Status: active'), after);
  assert.ok(!q.isFree(q.parse(after).owner));
  globalThis.fetch = real;
  for (const k of ['REPO_OWNER', 'REPO_NAME', 'QUEST_BRANCH']) delete process.env[k];
}
// device-flow poll with a fake GitHub: pending → 202, token → session cookie, no cookie → 400
{
  const poll = (await import('./api/poll.js')).default;
  const mk = () => { const r = { h: {}, setHeader(k, v) { r.h[k] = v; }, status(s) { r.s = s; return r; }, json(b) { r.b = b; return r; } }; return r; };
  const req = { method: 'POST', headers: { cookie: 'qb_device=' + seal({ device_code: 'D' }) } };
  const real = globalThis.fetch;
  let answer = { error: 'authorization_pending' };
  globalThis.fetch = async (url) => ({ ok: true, status: 200, json: async () => (url.endsWith('/user') ? { login: 'bob', name: 'Bob' } : answer) });
  let r = mk(); await poll(req, r); assert.equal(r.s, 202);
  answer = { access_token: 'ghu_x' };
  r = mk(); await poll(req, r); assert.equal(r.s, 200);
  const sess = r.h['Set-Cookie'].find((c) => c.startsWith('qb_session='));
  assert.equal(unseal(decodeURIComponent(sess.split(';')[0].slice(11))).login, 'bob');
  r = mk(); await poll({ method: 'POST', headers: {} }, r); assert.equal(r.s, 400);
  globalThis.fetch = real;
}
console.log('offline: ok');

if (process.env.GH_TOKEN) {
  Object.assign(process.env, { REPO_OWNER: 'yelgimsawat-wq', REPO_NAME: 'Nsc-Unity', QUEST_BRANCH: process.env.QUEST_BRANCH || 'yelmee' });
  const b = await q.loadBoard(process.env.GH_TOKEN);
  console.log(`live (read-only): canWrite=${b.canWrite} open=${b.open.length} closed=${b.closed.length}`);
  for (const x of b.open) console.log(`  ${x.id} [${x.category || '-'}] ${x.owner.slice(0, 30)}`);
}
