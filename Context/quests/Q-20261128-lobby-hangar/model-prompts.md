# Prompt ปั้นโมเดลล็อบบี้ใน Blender (ให้ Codex ทำ)

ทุกโมเดลสร้างใน **Blender** โดย Codex เขียนสคริปต์ Python ของ Blender แล้วรัน
ทุกงานมี **2 รอบ**: รอบ 1 ทำตัวอย่างหยาบ (blockout) + ภาพ preview ให้คุณดูก่อน → คุณตอบ "ผ่าน" หรือสั่งแก้ → รอบ 2 ค่อยปั้นละเอียดและ export FBX
นักบินจิ๋วมีแล้ว ไม่ต้องปั้น

## วิธีส่งให้ Codex
1. เครื่องต้องมี Blender 4.x (ตอนนี้ไม่เจอที่ `C:\Program Files\Blender Foundation\` ถ้าติดตั้งที่อื่นให้บอก path ใน prompt)
2. เปิด Codex ในโฟลเดอร์ repo `Nsc-Unity` (Codex อ่านไฟล์นี้เองได้)
3. ก๊อปก้อน "Prompt หลักสำหรับ Codex" ไปวางทั้งก้อน แล้วต่อท้ายด้วยงานที่จะเอา เช่น
   `Start with item 1 (the lobby room).`
4. Codex จะส่งภาพ preview รอบ 1 มาแล้วหยุดรอ ดูภาพแล้วตอบ `Approved, do the full build.` หรือบอกจุดที่อยากแก้
5. แนะนำลำดับ: **ข้อ 1 ห้องล็อบบี้** → ข้อ 2 waifu → ข้อ 3 หุ่น (ทีหลัง) ถ้าอยากให้ Codex เห็นแบบ แนบรูปสเก็ตช์จาก PDF (หน้า 2 ผังล็อบบี้, หน้า 3 waifu, หน้า 5 หุ่น) — ภาพเดียวกันอยู่ใน branch yelmee ที่ `Context/sketches/2026-11-13/`

ได้ FBX แล้วบอกฉัน ฉันจะเอาเข้าฉาก `Lobby` ให้ตรงกับโค้ด (จุดกด E ที่ลูกโลก, จุดเกิด, ผนังกันเดินออก)

---

## Prompt หลักสำหรับ Codex (ก๊อปทั้งก้อน)

```
You are building 3D assets in Blender for a Unity 6 (URP) co-op robot game.
The full spec is in Context/quests/Q-20261128-lobby-hangar/model-prompts.md (read it first).
Every model must be made in Blender with Python scripts (no other 3D tools, no AI mesh
generators). Work only inside Assets/_Game/Art/Models/Lobby/ and tools/blender/ of this
repo. Do not touch any .cs, .unity or .prefab file. The chibi pilot model already exists:
never rebuild or replace it.

Work in TWO STAGES for every item, and stop between them:

STAGE 1 - PREVIEW (blockout, do this first)
- Write tools/blender/build_<name>.py with a flag STAGE = "preview".
- Rough shapes only (boxes, cylinders, spheres), correct sizes, correct positions,
  correct colors. No bevels, no small details. Should take minutes, not hours.
- Render preview PNGs to Assets/_Game/Art/Models/Lobby/preview/:
  <name>_front.png (3/4 front view). For the room also <name>_top.png (top-down) and
  <name>_player.png (in-game camera: inside the room, 5 m high, 7.5 m behind the
  player spawn, looking toward the back wall). The room is closed on all 4 sides.
  Add a 3.5 m tall white capsule at the player spawn (the pilot is ~3.5 m tall) so scale
  is easy to judge.
- Do NOT export FBX in this stage.
- Show me the PNGs, list what you made, then STOP and wait for my answer.

STAGE 2 - FULL BUILD (only after I reply "Approved")
- Same script with STAGE = "full": add bevels, panel lines, trims and the details
  in the spec, and apply any changes I asked for.
- Export FBX to Assets/_Game/Art/Models/Lobby/<name>.fbx
  Run with: blender --background --python tools/blender/build_<name>.py
- Re-render the preview PNGs from the final model.

Export rules (must follow exactly):
- 1 Blender unit = 1 meter. Apply all transforms before export.
- Pivot/origin at the bottom center (feet on y=0 in Unity).
- Front faces Unity +Z (Blender -Y). Unity position (x, y, z) = Blender (x, -z, y).
  FBX: axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
  bake_space_transform=True.
- Style: stylized low-poly, chunky bevels, flat colors (no textures needed),
  friendly toy / anime mecha look. Keep under the triangle budget given.
- Material names exactly as listed in the spec (the game tints by name).
- Name the root object the same as the file name.
When an item is done, list each FBX with triangle count, size in meters and material
names. Do not invent extra assets. If something in the spec is unclear, ask first.
```

---

## สเปกรายโมเดล

### 0. นักบินจิ๋ว — **มีแล้ว อยู่ในเกมแล้ว ห้ามปั้นใหม่**
โมเดลของเยลมี `Assets/_Game/Art/Models/Pilot/Pilot_NoAnim.fbx` (prefab `Assets/_Game/Prefabs/Pilot/Pilot.prefab`) ใช้ในล็อบบี้ออนไลน์แล้ว
- **สูงประมาณ 3.5 ม.** — ทุกอย่างในห้องต้องออกแบบตามขนาดนี้ (ประตู เคาน์เตอร์ โซฟา ต้องพอดีตัวนักบิน)
- สีชุดเปลี่ยนตามผู้เล่นผ่าน material ชื่อ `Suit_Main`

### 1. ห้องล็อบบี้ "ห้องนั่งเล่นลูกเรือ" — `Lobby_Room` ⭐ ทำก่อน
ห้องทั้งห้องประกอบเสร็จใน Blender ไฟล์เดียว (`build_Lobby_Room.py`) ตามผังด้านล่าง
**ห้องเก่า (โรงเก็บหุ่น 36×24) ปั้นเสร็จไปแล้วด้วยสคริปต์นี้** — แก้สคริปต์เดิมเป็นห้องใหม่ ไม่ต้องเริ่มจากศูนย์ ชิ้นที่ตารางเขียนว่า "ใช้ของเดิม" ห้ามออกแบบใหม่ ชิ้นอื่นของห้องเก่าที่ไม่อยู่ในตารางให้เอาออก
ภาพ preview รอบ 1 ของห้องให้มี 3 ภาพ: `_top.png` (มุมบน), `_front.png` และ `_player.png` (มุมกล้องเกม: สูง 5 ม. หลังจุดเกิด 7.5 ม. หันไปทางผนังหลัง)
รอบ 2 export **2 แบบ**: `Lobby_Room.fbx` (ทั้งห้องรวม วางที่ 0,0,0 **ไม่รวมลูกโลก**) และของแต่ละชิ้นแยกไฟล์ตามตาราง (จุดหมุนที่ฐานของชิ้นนั้น)

**ห้องจัตุรัสปิดผนัง 4 ด้าน** ขนาด **28×28 ม. สูง 12 ม.** กล้องในเกมเป็นมุมบุคคลที่สาม อยู่ในห้องหลังตัวละคร ทุกอย่างต้องดูดีจากระดับสายตานี้
บรรยากาศ: ห้องนั่งเล่นของลูกเรือในฐานทัพ — อบอุ่น เป็นกันเอง แบบการ์ตูน (ไม่ใช่โรงเก็บหุ่นเย็นชา) พื้นเรียบสีอ่อน, พรมกลม, ไฟเพดานกลม, ผนังไล่สีโทนอวกาศ (ม่วง-น้ำเงิน) มีดาวประปราย, ของใช้วางเกะกะนิดหน่อยให้ดูมีคนอยู่ (เบาะ แผ่นเกม กล่องขนม) — ออกแบบเอง ห้ามลอกห้องจากการ์ตูน/เกมที่มีลิขสิทธิ์

**4 จุดหลัก (ต้องมี ตำแหน่งต้องตรง เพราะโค้ดผูกไว้):**
1. **ผนังหลัง กลาง — ทีวีใหญ่ = จอเลือกชิ้นส่วน:** จอแบน 10.4×5.85 ม. (ขอบล่างสูง ~2.5 ม.) บนตู้วางของยาว มีลิ้นชัก/ชั้นวางแผ่นเกม เกมเอา UI เลือกแขนขาไปแปะทับผิวจอเอง ผิวจอให้ใช้ material `Screen` เรียบๆ
2. **กลางห้อง — โต๊ะกลมซ่อนลูกโลก:** โต๊ะกลมเตี้ยบนพรมกลม กลางโต๊ะมี **ฝาวงกลมเรืองแสง (ช่องเปิด)** ที่ลูกโลกจะลอยขึ้นมาตอนกด E ลูกโลก **แยกไฟล์** (`Prop_HoloGlobe`) โค้ดจะดันขึ้น-ลง/หมุน/ย่อขยายเอง — ใต้ผิวโต๊ะต้องกลวงพอให้ลูกโลก (Ø3 ม.) ซ่อนได้ หรือเป็นแค่ฝาบาง
3. **กลางห้องค่อนมาหน้า — โซฟาโค้งหันหน้าไปทางทีวี:** โซฟาผ้าตัวใหญ่ โค้งเป็นวงรอบโต๊ะ (รัศมี ~7 ม. จากศูนย์กลางโต๊ะ กวาด ±60°) ปลายสองข้างเว้นทางเดินเข้าไปหาโต๊ะ
4. **ประตูสองข้างทีวี:** ซ้าย = ประตูไปโรงเก็บหุ่น (ตกแต่ง), ขวา = **ห้องน้ำ** — หน้าประตูห้องน้ำเป็นจุดเลือกสีชุด ใส่กระจก + แผงจานสีเรืองแสงข้างประตู

งบรวม ≤ 80,000 tris, Material: `Wall` (ม่วงน้ำเงิน ไล่สีได้ด้วย vertex color), `Floor` (ฟ้าเทาอ่อน #B9C6D6), `Rug` (ฟ้า #4FB6E0), `Fabric_Red` (โซฟา #D8434F), `Wood` (#8A5A3C), `MetalDark` (#2B2F36), `Glow_Cyan` (emission #4FD8FF), `Screen` (emission #2EA3FF), `Sign` (ขาว)

ผัง (มองจากบน, ตำแหน่ง Unity x,z หน่วยเมตร, ผู้เล่นเกิดด้านหน้า −Z หันหน้าเข้าหาผนังหลัง +Z):
```
 z=+14 ┌──────[ประตูโรงเก็บหุ่น]────[ ทีวี + ตู้วางของ ]────[ประตูห้องน้ำ]──────┐
       │       (-8.5,13.8)           (0,12) จอหันมา −Z      (8.5,13.8)           │
       │                                                   จุดเลือกสี (8.5,10.8) │
       │                                                                        │
       │                          ( โต๊ะกลม Ø5 + พรม )                          │
       │                               (0,3)                                    │
       │                ╲                                    ╱                  │
       │                  ╲___ โซฟาโค้ง รัศมี 7 หันเข้าโต๊ะ ___╱                    │
       │                                                                        │
     [SHOP ฝังผนัง   จุดเกิด P1–P4 (x −4.5…4.5, z −9.5) ← เว้นว่าง              │
      (-14,-8) หันขวา]                                                         │
 z=-14 └────────────────────────────── ผนังหน้า ──────────────────────────────────┘
      x=-14                                                                 x=+14
```
⚠️ ตรวจในภาพ top-down: ยืนที่จุดเกิดหันไปทางผนังหลัง **ทีวีอยู่ตรงหน้า, ประตูห้องน้ำอยู่ขวาของทีวี** ถ้ากลับด้านแปลว่าแปลงแกน x ผิด

| ชิ้น | ตำแหน่ง Unity (x,z) / หันหน้า | ขนาด (กว้าง×ลึก×สูง ม.) | รายละเอียด |
|---|---|---|---|
| `Room_Shell` | 0,0 | 28×28×12 | พื้น, ผนัง 4 ด้านไล่สีโทนอวกาศมีดาว, บัวผนัง, ไฟเพดานกลมกลางห้อง |
| `Prop_TV` | 0,12 หันหน้า −Z | 11×2.2×8.5 | ตู้วางของยาว 11×2.2 สูง 1.8 (ลิ้นชัก ชั้นวางแผ่นเกม ลำโพงสองข้าง) + จอแบน 10.4×5.85 กรอบบาง ลอยเหนือตู้ (ศูนย์กลางจอสูง 5.4) ผิวจอ `Screen` |
| `Prop_RoundTable` | 0,3 | Ø5 × 0.62 | โต๊ะกลมเตี้ย ขอบไม้/โลหะ กลางโต๊ะเป็นฝาวงกลม Ø3.2 เรืองแสง `Glow_Cyan` (ลูกโลกโผล่จากตรงนี้) + พรมกลม Ø9 ใต้โต๊ะ |
| `Prop_HoloGlobe` | แยกไฟล์ จุดหมุนที่ **ศูนย์กลางลูกโลก** | Ø3 | **ใช้ลูกโลกตัวที่ปั้นไว้แล้ว** (`Prop_HoloGlobe` ของห้องเก่า พร้อม shader `Nsc/Lobby/Hologram`) แค่ย้ายจุดหมุนมาไว้กลางลูก — ไม่ต้องทำลำแสง โค้ดทำเอง |
| `Prop_Sofa` | 0,3 (ศูนย์กลางวง) | โค้งรัศมี 7, กวาด ±60°, สูง 2.4 | โซฟาผ้าแดงโค้งตัวเดียว เบาะนั่งสูง 1.2 ลึก 2 พนักพิงด้านนอกวง มีเบาะอิงสองสามใบ หันหน้าเข้าหาโต๊ะ/ทีวี |
| `Prop_HangarDoor` | -8.5,13.8 หันหน้า −Z | 3.2×0.3×6 | ประตูบานเลื่อนกลไก + ป้ายรูปหุ่นเรืองแสง |
| `Prop_ToiletDoor` | 8.5,13.8 หันหน้า −Z | 3.2×0.3×6 | ประตูห้องน้ำ ป้าย "WC" + กระจกบานสูงข้างประตู + แผงจานสีเรืองแสงบนผนัง (บอกว่าเป็นจุดแต่งตัว) |
| `Prop_ShopBooth` | ฝังผนังซ้าย มุมหน้า ศูนย์กลางหน้าร้าน (-14,-8) หันหน้า +X | ตามของเดิม | **ใช้ร้านตัวที่ปั้นไว้แล้ว ห้ามออกแบบใหม่** — `Prop_ShopBooth` ใน `tools/blender/build_Lobby_Room.py` / `Prop_ShopBooth.fbx` ของห้องเก่า: ช่องร้านเว้าเข้าไปในผนัง ป้าย "SHOP" เหนือช่อง ประตูม้วนเหล็กเปิดขึ้น (คลิปเปิด 1 วิ ในไฟล์แยกเหมือนเดิม) เคาน์เตอร์ไม้มีตัวหนังสือ "MOVESETS" ที่ว่างหลังเคาน์เตอร์ให้ waifu ยืน — แค่ย้ายตำแหน่ง/หมุนให้ฝังผนังซ้าย ช่องเว้าลึกเข้าไปในผนังด้าน −X (ต่อกล่องผนังด้านนอกห้องให้ปิด) |
| `Prop_Clutter` | ตามสวย ห้ามขวางทางเดิน | เล็ก | แผ่นเกม กล่องขนม เบาะ ต้นไม้กระถาง โคมไฟตั้งพื้น 2–3 ชิ้น |

กฎของห้อง (ต้องคง): ห้อง 28×28×12 ผนังปิด 4 ด้าน, ทีวีที่ (0,12) ผนังหลัง, โต๊ะกลมที่ (0,3), โซฟาโค้งรอบโต๊ะด้านหน้า, ประตูห้องน้ำ (8.5,13.8), ร้านฝังผนังซ้ายมุมหน้า (-14,-8) ใช้ของเดิม, พื้นที่จุดเกิด (x −6…6, z −12…−8) โล่ง, ทางเดินกว้างอย่างน้อย 3 ม. จากจุดเกิดอ้อมปลายโซฟาไปถึงโต๊ะ ทีวี และห้องน้ำ, รอบโต๊ะเว้นที่ยืนอย่างน้อย 3 ม. (ระหว่างโต๊ะกับโซฟา), ของทุกชิ้นวางบนพื้น y=0

> มุมกาแฟกับช่องจอดหุ่นจากสเก็ตช์เดิมไม่อยู่ในห้องนี้แล้ว (ผู้ใช้เปลี่ยนเป็นห้องนั่งเล่น 2026-11-28) ส่วนร้านยังอยู่ ย้ายมามุมซ้ายหน้า

### 2. เจ้าของร้าน — `Shopkeeper_Waifu`
- ใช้: ยืนในที่ว่างหลังเคาน์เตอร์ร้าน (ร้านฝังผนังซ้าย หน้าร้านที่ (-14,-8)) หันหน้า +X เข้ากลางห้อง (ไม่ต้องเดิน)
- ขนาด: สูง **~4 ม.** (นักบินสูง 3.5 ม.) สไตล์ chibi กึ่งอนิเมะ ให้เข้ากับนักบิน
- งบ: ≤ 8,000 tris
- รูปร่าง (จากสเก็ตช์หน้า 3): ผมสั้นยุ่งๆ ปอยข้างแก้ม, ตาโตแบบอนิเมะ, หมวกทรงสูงกล่องสี่เหลี่ยมมีตราวงกลมด้านหน้า, เสื้อเชิ้ตแขนสั้นซิปหน้ามีตราประแจที่อก, กางเกงทำงานขายาวหลวม, รองเท้าผ้าใบ, ยืนตรงมือข้างลำตัว
- สร้างด้วยทรงพื้นฐาน + bevel ตา/ปากเป็นชิ้นแบนแปะ (ไม่ต้อง sculpt ละเอียด) ใส่ armature ง่ายๆ ถ้าทำได้
- Material: `Skin`, `Hair` (น้ำตาลเข้ม #3A2A22), `Shirt` (ขาวครีม), `Pants` (กรมท่า #2C3A55), `Hat` (แดง #D8433B), `Shoes`
- ⚠️ ร้านขาย moveset ไม่ขายอาวุธ (ตาม PDF) ห้ามใส่ปืน/ดาบ

### 3. (ทีหลัง) หุ่นประกอบร่าง — `Robot_Hero`
ใช้กับคัตซีน superhero landing ในเฟสถัดไป ยังไม่ต้องทำตอนนี้
- สเก็ตช์หน้า 5: หัวหงอนแหลมหลายแฉกคล้ายนักบินแต่ดุกว่า ไหล่เกราะใหญ่ ท่าคุกเข่าข้างเดียวมือเท้าพื้น
- ⚠️ ห้ามให้ดีไซน์เหมือนหุ่นในหนัง/การ์ตูนที่มีลิขสิทธิ์ (ดู Context/Game-Design.md หัวข้อลิขสิทธิ์)

---

## เช็กลิสต์ก่อนส่งกลับมา
- [ ] รอบ 1 มี preview PNG ใน `Assets/_Game/Art/Models/Lobby/preview/` และผู้ใช้ตอบ "ผ่าน" แล้วก่อนเริ่มรอบ 2
- [ ] FBX อยู่ใน `Assets/_Game/Art/Models/Lobby/` ชื่อไฟล์ตรงตาราง (ห้อง: ทั้ง `Lobby_Room.fbx` และแยกชิ้น)
- [ ] ขนาดตรงสเปก จุดหมุนอยู่ที่ฐาน หันหน้าตามตาราง
- [ ] ภาพ top-down: ทีวีผนังหลัง ประตูห้องน้ำขวาของทีวี โต๊ะกลมกลาง โซฟาโค้งหันเข้าทีวี ร้านมุมซ้ายหน้า, จุดเกิดโล่ง
- [ ] ลูกโลกเป็นไฟล์แยก จุดหมุนกลางลูก ไม่อยู่ใน `Lobby_Room.fbx`
- [ ] ชื่อ material ตรงตามสเปก
- [ ] มีสคริปต์ `tools/blender/build_<ชื่อ>.py` ทุกงาน (แก้แล้วรันใหม่ได้)
