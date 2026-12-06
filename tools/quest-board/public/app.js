// All text from quest files goes in through textContent only.
const $ = (id) => document.getElementById(id);
function el(tag, attrs = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) k === 'onclick' ? (e.onclick = v) : e.setAttribute(k, v);
  for (const c of kids) if (c != null && c !== false && c !== '') e.append(c);
  return e;
}
function say(text, bad) { $('msg').textContent = text || ''; $('msg').className = bad ? 'msg bad' : 'msg'; }

async function post(url, body, btn) {
  btn.disabled = true;
  try {
    const r = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
    const j = await r.json().catch(() => ({}));
    if (!r.ok) throw new Error(j.error || `ผิดพลาด ${r.status}`);
    await load();
    say('เรียบร้อย — commit เข้า repo แล้ว');
  } catch (e) { say(e.message, true); btn.disabled = false; }
}

// "ลำดับ 2 — ชื่อ" → { order: 2, name: "ชื่อ" }
function splitTitle(title) {
  const m = /^ลำดับ (\d+) — (.*)$/.exec(title || '');
  return m ? { order: +m[1], name: m[2] } : { order: 99, name: title };
}
// Owner lines carry a long note after " — " or " (": show just the name part on the card
const shortOwner = (o) => { const s = o.split(/ — | \(/)[0]; return s.length > 28 ? s.slice(0, 27) + '…' : s; };

function card(q, me, canWrite, repo, branch) {
  const free = q.owner.startsWith('ยังไม่มี');
  const mine = q.owner.includes(`(@${me.login})`);
  const { order, name } = splitTitle(q.title);
  const pill = free ? el('span', { class: 'pill free' }, 'รอคนรับ') : el('span', { class: mine ? 'pill you' : 'pill hold' }, mine ? 'คุณรับอยู่' : `${shortOwner(q.owner)} รับอยู่`);
  const actions = el('div', { class: 'actions' });
  if (canWrite && free) actions.append(el('button', { class: 'primary', onclick: (e) => post('/api/claim', { id: q.id, action: 'claim' }, e.target) }, 'รับเควส'));
  if (canWrite && mine) actions.append(el('button', { onclick: (e) => post('/api/claim', { id: q.id, action: 'unclaim' }, e.target) }, 'ปล่อยคืน'));
  if (canWrite) actions.append(el('button', { class: 'quiet', onclick: (e) => confirm(`ปิดเควส "${name}"?
ไฟล์จะย้ายไป archive`) && post('/api/close', { id: q.id }, e.target) }, 'ปิดเควส'));
  const row = (label, text) => text && el('div', { class: 'row' }, el('dt', {}, label), el('dd', {}, text));
  const boilerNext = free && q.next.startsWith('รอคนในทีมรับ'); // the default "waiting for someone" line says nothing new
  return el('article', { class: 'card' },
    el('div', { class: 'top' }, order < 99 && el('span', { class: 'order' }, `ลำดับ ${order}`), pill),
    el('h3', {}, name || q.id),
    q.goal && el('p', { class: 'goal' }, q.goal),
    !boilerNext && q.next && el('p', { class: 'next' }, el('b', {}, 'ถัดไป: '), q.next),
    el('details', { class: 'more' }, el('summary', {}, 'รายละเอียดเต็ม'),
      el('dl', {},
        row('ไฟล์ที่ต้องแก้', q.files),
        row('ข้อมูลประกอบ', q.context),
        row('ผลตรวจ', q.validation),
        row('คนรับ', q.owner),
        row('สถานะในไฟล์', q.status)),
      el('a', { href: `https://github.com/${repo}/blob/${branch}/Context/quests/${q.id}.md`, target: '_blank', rel: 'noopener' }, `เปิดไฟล์ ${q.id}.md บน GitHub`)),
    actions.children.length ? actions : null);
}

// GitHub device flow: show a code, the user types it at github.com/login/device, we poll until done
async function login(btn) {
  btn.disabled = true;
  try {
    const r = await fetch('/api/login', { method: 'POST' });
    const d = await r.json();
    if (!r.ok) throw new Error(d.error || `ผิดพลาด ${r.status}`);
    const link = d.verification_uri.startsWith('https://github.com/') ? d.verification_uri : 'https://github.com/login/device';
    $('me').replaceChildren(el('div', { class: 'device' },
      el('p', {}, '1. เปิด ', el('a', { href: link, target: '_blank', rel: 'noopener' }, link)),
      el('p', {}, '2. พิมพ์รหัสนี้แล้วกด Authorize:'),
      el('div', { class: 'code' }, d.user_code),
      el('p', { class: 'lbl' }, 'หน้านี้จะเข้าเองเมื่อเสร็จ')));
    let wait = (d.interval || 5) * 1000;
    for (;;) {
      await new Promise((ok) => setTimeout(ok, wait));
      const p = await fetch('/api/poll', { method: 'POST' });
      const j = await p.json().catch(() => ({}));
      if (p.status === 202) { if (j.interval) wait = j.interval * 1000; continue; }
      if (!p.ok) throw new Error(j.error || `ผิดพลาด ${p.status}`);
      return load();
    }
  } catch (e) { say(e.message, true); load(); }
}

async function load() {
  const r = await fetch('/api/quests');
  if (r.status === 401) {
    $('me').replaceChildren(el('button', { class: 'primary', onclick: (e) => login(e.target) }, 'ล็อกอินด้วย GitHub'));
    $('board').replaceChildren();
    return;
  }
  const d = await r.json();
  if (!r.ok) throw new Error(d.error || `ผิดพลาด ${r.status}`);
  $('me').replaceChildren(el('span', {}, `@${d.me.login} · branch ${d.branch}${d.canWrite ? '' : ' · ดูได้อย่างเดียว (ไม่มีสิทธิ์ push)'}`), el('a', { class: 'btn', href: '/api/logout' }, 'ออกจากระบบ'));
  const groups = new Map();
  for (const q of [...d.open].sort((x, y) => splitTitle(x.title).order - splitTitle(y.title).order)) {
    const c = q.category || 'ไม่มีหมวด';
    if (!groups.has(c)) groups.set(c, []);
    groups.get(c).push(q);
  }
  const sections = [...groups].map(([c, qs]) => el('section', {}, el('h2', {}, `${c} (${qs.length})`), el('div', { class: 'grid' }, ...qs.map((q) => card(q, d.me, d.canWrite, d.repo, d.branch)))));
  if (!d.open.length) sections.push(el('p', {}, 'ไม่มีเควสเปิดอยู่'));
  const hist = el('details', {}, el('summary', {}, `ปิดแล้ว ${d.closed.length} เควส`),
    el('ul', {}, ...d.closed.map((q) => el('li', {}, el('b', {}, splitTitle(q.title).name), el('span', { class: 'muted' }, ` — ${q.status}`)))));
  $('board').replaceChildren(...sections, hist);
}

load().catch((e) => say(e.message, true));
