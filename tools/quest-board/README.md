# กระดานเควสทีม (Vercel + GitHub login)

เว็บเล็ก ๆ สำหรับดูเควสใน `Context/quests/` มีปุ่ม **รับเควส**, **ปล่อยคืน** และ **ปิดเควส**
ทุกปุ่มจะ commit เข้า repo โดยใช้บัญชี GitHub ของคนที่กด ข้อมูลจริงอยู่ในไฟล์เควสใน repo ที่เดียว เว็บไม่มีฐานข้อมูลของตัวเอง

- คนที่ล็อกอินได้แต่ไม่มีสิทธิ์ push จะดูได้อย่างเดียว เพราะ GitHub เป็นคนเช็กสิทธิ์
- **รับเควส**: เขียนชื่อลงบรรทัด `Owner` แล้วตั้ง `Status: active` กดได้เฉพาะเควสที่ `Owner` ขึ้นต้นด้วย "ยังไม่มี" ถ้ากดพร้อมกันสองคน คนที่สองจะได้ error
- **ปล่อยคืน**: กดได้เฉพาะคนที่รับเควสนั้นไว้
- **ปิดเควส**: ย้ายไฟล์ `.md` และโฟลเดอร์รูปไป `Context/archive/quests/` ใน commit เดียว แล้วตั้ง `Status: done — ปิดผ่านกระดาน …`
- จัดหมวดตามบรรทัด `- Category:` ในไฟล์เควส (ไม่ใส่ก็ได้)

## ตั้งค่าครั้งเดียว (เจ้าของ repo ทำ) — ทำไปแล้ว 2026-12-06

ล็อกอินใช้ **GitHub Device Flow**: กดล็อกอิน เว็บจะให้รหัส 8 ตัว เปิด github.com/login/device พิมพ์รหัส แล้วกด Authorize จบ
วิธีนี้ไม่มี client secret เลย ค่าที่ต้องตั้งมีแค่ Client ID ซึ่งไม่ใช่ความลับ

1. GitHub App `nsc-quest-board` (https://github.com/settings/apps/nsc-quest-board) ตั้งไว้ว่า:
   **Enable Device Flow** ติ๊กอยู่, Webhook ปิด, Repository permissions มีแค่ **Contents = Read and write** (Metadata อ่านอย่างเดียว), ใช้ได้เฉพาะบัญชีนี้
2. App ต้อง **Install** บน repo `Nsc-Unity` (Install App → Only select repositories → Nsc-Unity) ไม่งั้นล็อกอินได้แต่มองไม่เห็น repo
3. Vercel env (ดูตัวอย่างใน `.env.example`): `GITHUB_CLIENT_ID`, `SESSION_SECRET` (สุ่มยาวอย่างน้อย 32 ตัว), `REPO_OWNER`, `REPO_NAME`, `QUEST_BRANCH=yelmee` (ถ้าย้ายเควสไป `main` ให้เปลี่ยนค่านี้) แก้ env แล้วต้อง deploy ใหม่ถึงจะมีผล
4. **เพื่อนในทีม**: เพิ่มเป็น collaborator ของ repo แบบ Write แล้วส่งลิงก์ให้

ห้ามเอา secret ใส่ในไฟล์หรือในแชต

## ที่ใช้จริงตอนนี้: deploy ด้วย CLI โดยไม่ผูก Vercel กับ Git

เว็บอยู่ที่ https://nsc-quest-board.vercel.app ตั้งโปรเจกต์ Vercel ชื่อ `nsc-quest-board` แบบไม่ผูกกับ repo (`ignoreCommand` ใน vercel.json มีผลเฉพาะถ้าวันหลังเปลี่ยนไป deploy จาก Git)
ถ้าแก้โค้ดแล้วอยากอัปเดตเว็บ ให้ copy โฟลเดอร์นี้ไปไว้ที่อื่นนอก repo (กัน CLI ไปผูกกับ Git) แล้วรันในโฟลเดอร์ที่ copy ไป:

```
vercel link --yes --project nsc-quest-board
vercel deploy --prod
```

## ทดสอบในเครื่อง

```
node test.mjs                          # ไม่ต่อเน็ต
GH_TOKEN=$(gh auth token) node test.mjs   # อ่าน GitHub จริงแบบอ่านอย่างเดียว ไม่เขียนอะไร
```

## ข้อจำกัด

- ถ้าคุณ pull มาแล้วแก้ไฟล์เควสในเครื่องค้างไว้ ตอนกดปุ่มบนเว็บพร้อมกันอาจ conflict ได้ ให้ `git pull` ก่อนแก้เควสด้วยมือ
- ปิดเควสที่มีโฟลเดอร์ย่อยซ้อนอยู่ข้างในไม่ได้ ต้องย้ายเอง
