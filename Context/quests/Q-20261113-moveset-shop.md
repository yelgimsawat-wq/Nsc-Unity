### 2026-11-13 — Q-20261113-moveset-shop — ลำดับ 4 — ร้าน waifu 2D + ช่องท่า 3 ช่อง
- Status: active
- Category: ความคืบหน้าและร้าน
- Owner: chatchanok0816-stack (@chatchanok0816-stack) — รับผ่านกระดาน 2026-12-07 · ทำโดย ช่าง UI NSC
- Goal: หน้าร้าน 2D ตามที่วาด (waifu ครึ่งตัว กล่องคำพูด ปุ่ม buy/sell/quit รายการท่าแยก Leg/Arm พร้อมราคา) ขาย moveset ไม่ใช่อาวุธ + หน้าจัดท่าคนละ 3 ช่อง ท่าที่ใครในทีมใส่ก็สุ่มได้ ใส่ซ้ำ 2 คน = เวอร์ชันแรง
- Files: UI ใหม่ใน Assets/_Game/Scripts/UI/Shop/, ภาพใน Assets/_Game/Art/Shop/, ข้อมูลใน Assets/_Game/Data/Shop/, prefab ใหม่ใน Assets/_Game/Prefabs/Shop/, ฉากทดสอบใหม่ใน Assets/_Game/Scenes/ShopPreview.unity, ต่อเข้าล็อบบี้ใน LobbyDirector.cs / Lobby.unity
- Context: แผนรวมและเหตุผลอยู่ใน Context/Game-Design.md หัวข้อ "ท่าพิเศษ + Spark + ร้าน" และ "ก่อนลงแรงหนัก ต้องพิสูจน์ 3 เรื่อง". ภาพ waifu แบบง่ายตามสเก็ตช์ผู้ใช้ · ร้านขายสีหุ่นด้วยไหม ยังไม่ตัดสิน
- Validation: รีวิวโค้ดแล้ว ต่อร้านเข้าล็อบบี้แล้ว — ยังไม่ได้เทสเล่นจริง (ปุ่ม E/Esc/คลิก, 2 ผู้เล่น); ท่าที่ใส่ยังไม่ถูกใช้ในแมตช์
- Next action: เทสเล่นจริงในล็อบบี้; ระบบสุ่มท่าในแมตช์รอผู้ใช้ตัดสินใจ
