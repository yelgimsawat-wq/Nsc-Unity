// Device flow step 2: the page asks every few seconds whether the user has typed the code yet.
import { cookie, readCookie, seal, unseal, SESSION_COOKIE, SESSION_MAX_AGE } from '../lib/session.js';
import { gh } from '../lib/quests.js';

export default async function handler(req, res) {
  res.setHeader('Cache-Control', 'no-store');
  if (req.method !== 'POST') return res.status(405).json({ error: 'POST only' });
  const dev = unseal(readCookie(req, 'qb_device') || '');
  if (!dev) return res.status(400).json({ error: 'รหัสหมดอายุ กดล็อกอินใหม่' });
  try {
    const r = await fetch('https://github.com/login/oauth/access_token', {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({
        client_id: process.env.GITHUB_CLIENT_ID,
        device_code: dev.device_code,
        grant_type: 'urn:ietf:params:oauth:grant-type:device_code',
      }),
    });
    const t = await r.json();
    if (t.error === 'authorization_pending' || t.error === 'slow_down') return res.status(202).json({ pending: true, interval: t.interval });
    if (!t.access_token) {
      res.setHeader('Set-Cookie', cookie('qb_device', '', 0));
      return res.status(400).json({ error: t.error === 'access_denied' ? 'ยกเลิกการล็อกอินแล้ว' : 'รหัสหมดอายุ กดล็อกอินใหม่' });
    }
    const me = await gh(t.access_token, '/user');
    res.setHeader('Set-Cookie', [
      cookie('qb_device', '', 0),
      cookie(SESSION_COOKIE, seal({ token: t.access_token, login: me.login, name: me.name || '' }), SESSION_MAX_AGE),
    ]);
    res.status(200).json({ ok: true });
  } catch (e) {
    console.error(e);
    res.status(502).json({ error: 'ติดต่อ GitHub ไม่ได้ ลองใหม่อีกครั้ง' });
  }
}
