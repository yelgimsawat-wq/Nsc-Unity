import { getSession } from '../lib/session.js';
import { loadBoard } from '../lib/quests.js';

export default async function handler(req, res) {
  res.setHeader('Cache-Control', 'no-store');
  const user = getSession(req);
  if (!user) return res.status(401).json({ error: 'ยังไม่ได้ล็อกอิน' });
  try {
    res.status(200).json({ me: { login: user.login, name: user.name }, ...(await loadBoard(user.token)) });
  } catch (e) {
    if (!e.status) console.error(e);
    res.status(e.status || 500).json({ error: e.status ? e.message : 'เซิร์ฟเวอร์ผิดพลาด' });
  }
}
