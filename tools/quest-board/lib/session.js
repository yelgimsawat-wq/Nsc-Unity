// Session = GitHub user token + login sealed with AES-256-GCM in an httpOnly cookie. No database.
import crypto from 'node:crypto';

const MAX_AGE = 8 * 3600; // GitHub App user tokens expire after 8 h, so the session does too

function key() {
  const s = process.env.SESSION_SECRET || '';
  if (s.length < 32) throw new Error('SESSION_SECRET must be at least 32 characters');
  return crypto.createHash('sha256').update(s).digest();
}

export function seal(obj) {
  const iv = crypto.randomBytes(12);
  const c = crypto.createCipheriv('aes-256-gcm', key(), iv);
  const data = Buffer.concat([c.update(JSON.stringify({ ...obj, exp: Date.now() + MAX_AGE * 1000 })), c.final()]);
  return Buffer.concat([iv, c.getAuthTag(), data]).toString('base64url');
}

export function unseal(str) {
  try {
    const b = Buffer.from(str, 'base64url');
    const d = crypto.createDecipheriv('aes-256-gcm', key(), b.subarray(0, 12));
    d.setAuthTag(b.subarray(12, 28));
    const obj = JSON.parse(Buffer.concat([d.update(b.subarray(28)), d.final()]).toString());
    return obj.exp > Date.now() ? obj : null;
  } catch {
    return null;
  }
}

export function readCookie(req, name) {
  for (const part of (req.headers.cookie || '').split(';')) {
    const i = part.indexOf('=');
    if (i > 0 && part.slice(0, i).trim() === name) return decodeURIComponent(part.slice(i + 1).trim());
  }
  return null;
}

export function cookie(name, value, maxAge) {
  return `${name}=${encodeURIComponent(value)}; Path=/; HttpOnly; Secure; SameSite=Lax; Max-Age=${maxAge}`;
}

export const SESSION_COOKIE = 'qb_session';
export const SESSION_MAX_AGE = MAX_AGE;
export const getSession = (req) => {
  const v = readCookie(req, SESSION_COOKIE);
  return v ? unseal(v) : null;
};

// POST endpoints: same-origin JSON only (SameSite=Lax + Origin check + JSON content type = no CSRF)
export function postHandler(fn) {
  return async (req, res) => {
    try {
      if (req.method !== 'POST') return res.status(405).json({ error: 'POST only' });
      if (req.headers.origin !== `https://${req.headers.host}`) return res.status(403).json({ error: 'bad origin' });
      if (!String(req.headers['content-type'] || '').startsWith('application/json')) return res.status(415).json({ error: 'JSON only' });
      const user = getSession(req);
      if (!user) return res.status(401).json({ error: 'ยังไม่ได้ล็อกอิน' });
      await fn(req.body || {}, user);
      res.status(200).json({ ok: true });
    } catch (e) {
      if (!e.status) console.error(e); // details stay in server logs
      res.status(e.status || 500).json({ error: e.status ? e.message : 'เซิร์ฟเวอร์ผิดพลาด' });
    }
  };
}
