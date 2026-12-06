import { cookie, SESSION_COOKIE } from '../lib/session.js';

export default function handler(req, res) {
  res.setHeader('Set-Cookie', cookie(SESSION_COOKIE, '', 0));
  res.writeHead(302, { Location: '/' }).end();
}
