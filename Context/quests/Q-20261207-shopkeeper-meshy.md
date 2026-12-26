### 2026-12-07 — Q-20261207-shopkeeper-meshy — เจ้าของร้าน Meshy แบบ quad
- Status: waiting
- Owner: ช่างฉาก Unity NSC
- Goal: ตรวจหัวก่อนทั้งตัว: หัว+คอ 1,200–1,800 quads, eye/mouth loops และ smooth shading; ทั้งตัว Mirror ไม่เกิน 20,000 tris ตามสเปกใหม่ 2026-12-07 รอรีวิวก่อน export
- Files: tools/blender/fix_Shopkeeper_Meshy.py, tools/blender/build_Shopkeeper_Head.py, tools/blender/Shopkeeper_Meshy_preview.blend, tools/blender/Shopkeeper_Meshy_head.blend, Assets/_Game/Art/Models/Lobby/preview/Shopkeeper_Meshy_*
- Context: คำสั่งผู้ใช้ผ่านหัวหน้างาน NSC 2026-12-07; ต่อจาก [ข้อกำหนดล็อบบี้](Q-20261128-lobby-hangar/model-prompts.md)
- Validation: 2026-12-07 หัวรอบใหม่ Head_Quad 1,300 quads + Neck_Quad 192 quads; ทุก mesh เป็น quad รวม 3,826 tris (รวมหู ตา ปาก ขนตา); Mirror X หัว/คอ applied; qa_check game pass=true errors=[] ที่ contact tolerance 0.025m สำหรับชิ้นหน้าซ้อนสี มี warning back-to-back 6 คู่ต้องตรวจต่อ และฐานคอ z=2.35 เพราะเป็นหัวแยกตามตำแหน่งตัวละคร; ดูภาพ smooth/wire แล้ว ยังต้องเก็บรอยด้านข้างศีรษะ ไม่ถือว่าพร้อม export
- Next action: ส่งภาพหัว 3/4 ให้หัวหน้าตรวจตามคำสั่งล่าสุด รอผลก่อนทำทั้งตัว; ไม่แตะ Unity ไม่ export ไม่ commit
