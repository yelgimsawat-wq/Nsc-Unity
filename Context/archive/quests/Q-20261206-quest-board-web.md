### 2026-12-06 — Q-20261206-quest-board-web — กระดานเควสบนเว็บสำหรับทีม (Vercel + GitHub login)
- Status: done — ปิดผ่านกระดาน โดย @yelgimsawat-wq 2026-12-07
- Category: เครื่องมือทีม
- Owner: Claude Code Opus 5.5 / session 7dac68ac-01f1-4873-8871-3b113a0a51d2 (ตามคำสั่งผู้ใช้ 2026-12-06)
- Goal: เว็บที่ทีมล็อกอินด้วย GitHub แล้วเห็นเควสเปิด/ปิด กดรับเควส ปล่อยคืน และปิดเควสได้ โดยทุกปุ่ม commit เข้า repo ตรง ๆ (ไฟล์ใน Context/quests ยังเป็นความจริงหนึ่งเดียว) deploy บน Vercel
- Files: tools/quest-board/ (ทั้งโฟลเดอร์), บรรทัด "- Category:" ในเควสที่เปิดอยู่ 5 ไฟล์ใน Context/quests/
- Context: ผู้ใช้ขอปุ่มรับเควส + GitHub login 2026-12-06 และเลือก Vercel; หน้า artifact เดิม https://claude.ai/artifact/PsfyVSKkQbqfbtJTcawKrN ใช้ login GitHub ไม่ได้
- Validation: 2026-12-06 node test.mjs ผ่าน (session เข้ารหัส/ปลอมไม่ได้, parse/setField, กันชื่อปลอม @login, regex รหัสเควส) + อ่าน GitHub จริงแบบอ่านอย่างเดียวได้ canWrite=true + ยิง handler ปลอม: origin ผิด 403, form 415, ไม่ล็อกอิน 401, id แปลก 422, state ผิด 400. ยังไม่ได้ทดสอบปุ่มเขียนจริง (claim/unclaim/close). deploy แล้ว https://nsc-quest-board.vercel.app (CLI ไม่ผูก Git) ล็อกอินเปลี่ยนเป็น GitHub Device Flow ไม่ต้องมี client secret; POST /api/login ได้รหัส device จริงแล้ว ผู้ใช้ล็อกอินครบรอบและเห็นเควสบนเว็บแล้ว 2026-12-06; App ติดตั้งเฉพาะ Nsc-Unity
- Next action: ลองกดรับ/ปล่อยคืนเควสจริงหนึ่งรอบ, commit โค้ด tools/quest-board + การย้ายเควสเมื่อผู้ใช้สั่ง แล้วชวนเพื่อนเป็น collaborator
