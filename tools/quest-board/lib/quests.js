// Read and change quest files. Every write goes through the user's own GitHub token,
// so GitHub itself decides who may push.
export const QUEST_ID = /^Q-\d{8}-[a-z0-9]+(?:-[a-z0-9]+)*$/;
export const OPEN_DIR = 'Context/quests';
export const ARCHIVE_DIR = 'Context/archive/quests';
const API = 'https://api.github.com';

export function repo() {
  const { REPO_OWNER, REPO_NAME, QUEST_BRANCH } = process.env;
  if (!REPO_OWNER || !REPO_NAME || !QUEST_BRANCH) throw new Error('REPO_OWNER, REPO_NAME and QUEST_BRANCH must be set');
  return { owner: REPO_OWNER, name: REPO_NAME, branch: QUEST_BRANCH };
}

export const today = () => new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Bangkok' }); // YYYY-MM-DD

export class HttpError extends Error {
  constructor(status, message) { super(message); this.status = status; }
}

export async function gh(token, path, { method = 'GET', body } = {}) {
  const r = await fetch(API + path, {
    method,
    headers: {
      Authorization: `Bearer ${token}`,
      Accept: 'application/vnd.github+json',
      'X-GitHub-Api-Version': '2022-11-28',
      'User-Agent': 'nsc-quest-board',
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  if (r.status === 404 && method === 'GET') return null;
  const data = r.status === 204 ? null : await r.json().catch(() => null);
  if (!r.ok) {
    if (r.status === 409 || r.status === 422) throw new HttpError(409, 'มีคนแก้ไฟล์นี้ไปก่อน รีโหลดแล้วลองใหม่');
    if (r.status === 401) throw new HttpError(401, 'ล็อกอินหมดอายุ ล็อกอินใหม่');
    if (r.status === 403) throw new HttpError(403, 'บัญชีนี้ไม่มีสิทธิ์เขียน repo นี้');
    throw new HttpError(502, `GitHub ตอบ ${r.status}`);
  }
  return data;
}

// "### date — ID — title" then "- Key: value" lines
export function parse(text) {
  const lines = text.split(/\r?\n/);
  const head = lines.find((l) => l.startsWith('### ')) || '';
  const parts = head.slice(4).split(' — ');
  const field = (k) => {
    const l = lines.find((x) => x.startsWith(`- ${k}:`));
    return l ? l.slice(k.length + 3).trim() : '';
  };
  return {
    id: parts[1] || '',
    title: parts.slice(2).join(' — '),
    status: field('Status'),
    category: field('Category'),
    owner: field('Owner'),
    goal: field('Goal'),
    files: field('Files'),
    context: field('Context'),
    validation: field('Validation'),
    next: field('Next action'),
  };
}

export function setField(text, key, value) {
  const re = new RegExp(`^- ${key}:.*$`, 'm');
  if (!re.test(text)) throw new HttpError(422, `ไฟล์เควสไม่มีบรรทัด ${key}`);
  return text.replace(re, () => `- ${key}: ${value}`); // function form: a "$&" in a name stays literal
}

export const isFree = (owner) => owner.startsWith('ยังไม่มี');
export const ownedBy = (owner, login) => owner.includes(`(@${login})`);
// GitHub display names are user-controlled: one short line, and no ( ) @ so a name cannot fake someone else's "(@login)" tag
export const cleanName = (s) => String(s || '').replace(/[\s()@]+/g, ' ').trim().slice(0, 60); // \s also covers line/paragraph separators

const TREE = `... on Tree { entries { name type object { ... on Blob { text } } } }`;

export async function loadBoard(token) {
  const { owner, name, branch } = repo();
  const r = await fetch(`${API}/graphql`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${token}`, 'User-Agent': 'nsc-quest-board', 'Content-Type': 'application/json' },
    body: JSON.stringify({
      query: `query($o:String!,$n:String!,$a:String!,$b:String!){repository(owner:$o,name:$n){viewerPermission
        open:object(expression:$a){${TREE}} closed:object(expression:$b){${TREE}}}}`,
      variables: { o: owner, n: name, a: `${branch}:${OPEN_DIR}`, b: `${branch}:${ARCHIVE_DIR}` },
    }),
  });
  if (r.status === 401) throw new HttpError(401, 'ล็อกอินหมดอายุ ล็อกอินใหม่');
  const j = await r.json();
  const repoData = j.data && j.data.repository;
  if (!repoData) throw new HttpError(403, 'มองไม่เห็น repo — ติดตั้ง GitHub App บน repo แล้วหรือยัง');
  const quests = (tree) =>
    ((tree && tree.entries) || [])
      .filter((e) => e.type === 'blob' && e.name.endsWith('.md') && e.object && e.object.text)
      .map((e) => parse(e.object.text))
      .filter((q) => QUEST_ID.test(q.id));
  return {
    canWrite: ['ADMIN', 'MAINTAIN', 'WRITE'].includes(repoData.viewerPermission),
    branch,
    repo: `${owner}/${name}`,
    open: quests(repoData.open),
    closed: quests(repoData.closed).reverse(), // newest first: IDs start with the date
  };
}

async function readQuest(token, id, ref) {
  const { owner, name } = repo();
  const f = await gh(token, `/repos/${owner}/${name}/contents/${OPEN_DIR}/${id}.md?ref=${encodeURIComponent(ref)}`);
  if (!f || Array.isArray(f)) throw new HttpError(404, 'ไม่พบเควสนี้ในโฟลเดอร์เควสที่เปิดอยู่');
  return { text: Buffer.from(f.content, 'base64').toString('utf8'), sha: f.sha };
}

// claim / unclaim: one-file commit; the file sha makes a second concurrent click fail with 409
export async function changeOwner(token, user, id, action) {
  const { owner, name, branch } = repo();
  const { text, sha } = await readQuest(token, id, branch);
  const q = parse(text);
  let next;
  if (action === 'claim') {
    if (!isFree(q.owner)) throw new HttpError(409, `เควสนี้มีคนรับแล้ว: ${q.owner}`);
    const n = cleanName(user.name);
    const shown = n && !isFree(n) ? n : user.login; // a name starting "ยังไม่มี" would make the quest look unclaimed
    next = setField(setField(text, 'Owner', `${shown} (@${user.login}) — รับผ่านกระดาน ${today()}`), 'Status', 'active');
  } else {
    if (!ownedBy(q.owner, user.login)) throw new HttpError(403, 'ปล่อยคืนได้เฉพาะเควสที่ตัวเองรับไว้');
    next = setField(setField(text, 'Owner', `ยังไม่มี — รอทีมรับ (ปล่อยคืนโดย @${user.login} ${today()})`), 'Status', 'waiting');
  }
  await gh(token, `/repos/${owner}/${name}/contents/${OPEN_DIR}/${id}.md`, {
    method: 'PUT',
    body: {
      message: `quest: ${action === 'claim' ? 'claim' : 'unclaim'} ${id} (quest board)`,
      content: Buffer.from(next, 'utf8').toString('base64'),
      sha,
      branch,
    },
  });
}

// close: move the .md and its image folder to the archive in ONE commit, ref update without force
export async function closeQuest(token, user, id) {
  const { owner, name, branch } = repo();
  const base = `/repos/${owner}/${name}`;
  const ref = await gh(token, `${base}/git/ref/heads/${encodeURIComponent(branch)}`);
  if (!ref) throw new HttpError(404, `ไม่พบ branch ${branch}`);
  const head = ref.object.sha;
  const commit = await gh(token, `${base}/git/commits/${head}`);
  const { text } = await readQuest(token, id, head);
  const folder = (await gh(token, `${base}/contents/${OPEN_DIR}/${id}?ref=${head}`)) || [];
  if (!Array.isArray(folder)) throw new HttpError(409, 'โครงไฟล์เควสแปลก ปิดด้วยมือแทน');
  // shortcut: only moves files directly inside the quest folder; nested folders are refused, upgrade if quests ever nest
  if (folder.some((f) => f.type !== 'file')) throw new HttpError(409, 'โฟลเดอร์เควสมีโฟลเดอร์ย่อย ปิดด้วยมือแทน');
  const closed = setField(text, 'Status', `done — ปิดผ่านกระดาน โดย @${user.login} ${today()}`);
  const tree = [
    { path: `${ARCHIVE_DIR}/${id}.md`, mode: '100644', type: 'blob', content: closed },
    { path: `${OPEN_DIR}/${id}.md`, mode: '100644', type: 'blob', sha: null },
    ...folder.flatMap((f) => [
      { path: `${ARCHIVE_DIR}/${id}/${f.name}`, mode: '100644', type: 'blob', sha: f.sha },
      { path: f.path, mode: '100644', type: 'blob', sha: null },
    ]),
  ];
  const newTree = await gh(token, `${base}/git/trees`, { method: 'POST', body: { base_tree: commit.tree.sha, tree } });
  const newCommit = await gh(token, `${base}/git/commits`, {
    method: 'POST',
    body: { message: `quest: close ${id} (quest board)`, tree: newTree.sha, parents: [head] },
  });
  await gh(token, `${base}/git/refs/heads/${encodeURIComponent(branch)}`, { method: 'PATCH', body: { sha: newCommit.sha, force: false } });
}
