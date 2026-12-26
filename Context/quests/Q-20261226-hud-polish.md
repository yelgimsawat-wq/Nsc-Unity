### 2026-12-26 — Q-20261226-hud-polish — ปรับ HUD หน้าเล่นเกมให้สวย (กติกาสี ฟ้า/เหลือง/แดง)
- Status: active
- Owner: ช่าง UI NSC (OpenBot, Claude Sonnet 5.5)
- Goal: HUD ในแมตช์อ่านง่ายขึ้น: ฟ้า = ของเรา / เหลือง = Spark เท่านั้น / แดง = อันตรายเท่านั้น / ขาว-เทา = ของคนอื่น; การ์ดเลือดเล็กลง 250×84 ตัวอักษรไม่ต่ำกว่า 18px; ป้าย SYSTEM DOWN เป็นแถบเดียว 800×96 สูงกว่ากลางจอไม่บังหุ่น; แถบบอสแดงล้วนบางลง; ช่องภาพตัวละครว่างรอ asset; โครงปุ่มท่า 3 ช่อง + NEURAL SYNC ซ่อนไว้จนมีข้อมูลจริง
- Files: Assets/_Game/UI/Scripts/HUD/RobotArenaHud.cs (ไฟล์เดียว; BossCoreView.cs / HudShape.cs / MatchResultPanel.cs ไม่ได้แก้)
- Context: HUD อ่านอย่างเดียว ไม่แตะค่า Server/netcode; DOTween มาตรฐาน (ป้ายล้ม scale 0.96→1 OutCubic 0.22 SetUpdate(true), kill ใน OnDestroy เดิม); ยังไม่ทำปุ่มซ่อน HUD; แบบอ้างอิง Shared/Transfers/nsc-hud-design/
  - ไม่ชน HitEffect/FootstepEffect/StrikeStreak/RobotIKControl/AssemblyCutscene/Robot VFX
- Validation: 2026-12-26 compile 0 error | ภาพเรนเดอร์ HUD จริงจากโค้ดเดียวกัน (สร้าง HUD ใน preview scene ตั้งค่าสถานะด้วยมือ ไม่ได้ Play) 7 สถานะ: ปกติ, เลือดต่ำ+ชิ้นหลุด, หุ่นล้ม (โหวต/รอทีม), บอส, บอสดุ, QTE, แพ้ → Shared/Transfers/nsc-hud-polish/ | ยังไม่ได้ทดสอบ: Play จริงใน RobotArena (ข้อมูลสดจากเกม), หลายผู้เล่น, ฟอนต์ไทยชื่อผู้เล่น, จอที่ไม่ใช่ 16:9
- Next action: หัวหน้างานรีวิว; ผู้ใช้ตัดสินเรื่องรูปตัวละคร (rangerPortrait) และเปิดโครงปุ่มท่า/SYNC เมื่อมีข้อมูล; รับเควสบน Quest Board ยังไม่ได้
