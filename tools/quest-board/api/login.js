// Device flow step 1: GitHub gives a short code the user types at github.com/login/device.
// No client secret is needed anywhere, so the only setting is the public GITHUB_CLIENT_ID.
import { cookie, seal } from '../lib/session.js';

export default async function handler(req, res) {
  res.setHeader('Cache-Control', 'no-store');
  if (req.method !== 'POST') return res.status(405).json({ error: 'POST only' });
  if (!process.env.GITHUB_CLIENT_ID) return res.status(500).json({ error: 'ยังไม่ได้ตั้ง GITHUB_CLIENT_ID ใน Vercel' });
  try {
    const r = await fetch('https://github.com/login/device/code', {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({ client_id: process.env.GITHUB_CLIENT_ID }),
    });
    const d = await r.json();
    if (!d.device_code) throw new Error(d.error || `device code ${r.status}`);
    res.setHeader('Set-Cookie', cookie('qb_device', seal({ device_code: d.device_code }), d.expires_in));
    res.status(200).json({ user_code: d.user_code, verification_uri: d.verification_uri, interval: d.interval });
  } catch (e) {
    console.error(e);
    res.status(502).json({ error: 'ติดต่อ GitHub ไม่ได้ ลองใหม่อีกครั้ง' });
  }
}
