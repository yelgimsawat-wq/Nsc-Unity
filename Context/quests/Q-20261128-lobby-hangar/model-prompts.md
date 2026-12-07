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

## รอบแก้ 3 (2026-11-29) — อิงห้องในฉาก Unity ตอนนี้ ⭐ ล่าสุด

**ใช้กับ:** ห้องที่ Codex ส่งออกล่าสุด (`Lobby_Room.fbx` 2026-11-29 19:18) ตามที่อยู่ในฉาก `Lobby` ตอนนี้ — **ผังในตาราง "สเปกรายโมเดล" ด้านล่างเก่ากว่าฉากจริงแล้ว** (เช่น ประตูโรงเก็บหุ่นย้ายไปผนังหน้า, ร้านไปอยู่ผนังหลังซ้าย, มีตู้เสื้อผ้า) ถ้าขัดกันให้ยึดรอบแก้นี้ + ฉาก Unity
**ภาพอ้างอิงจากฉาก Unity (Play, toon shader):** `Context/quests/Q-20261128-lobby-hangar/ref/` — `unity_now_front.png` (มองไปทางทีวี: ทีวีบังร้าน), `unity_now_tv_side.png` (ทีวีลอยเหนือตู้ ไม่มีอะไรยึด), `unity_now_top.png` (ผังจริงมุมบน) — จอทีวีเป็นสีฟ้าล้วนเพราะถ่ายตอนไม่มี UI

**สิ่งที่ฉันแก้ใน Unity ไปแล้ว (Codex ต้องทำในสคริปต์ให้ตรง ไม่งั้นส่งออกใหม่แล้วจะกลับมา):** เอาหมอนอิงสีฟ้า 3 ใบบนโซฟาออก, เอาป้ายรูปหุ่น + ไฟฟ้าแนวตั้งบนประตูโรงเก็บหุ่นออก, เอาตัวหนังสือทุกอัน (WC, SUIT, CREW / 02, SHOP, ตัวหนังสือเคาน์เตอร์ร้าน) ออก, จุดแต่งตัว (เลือกสีชุด) ย้ายไปหน้าตู้เสื้อผ้าแล้ว, วัสดุทั้งห้องเปลี่ยนเป็น toon ใน Unity เอง (Codex ไม่ต้องทำ แค่ใช้ชื่อวัสดุเดิม)
**ของผู้ใช้ที่ห้ามแตะ:** หมอนขาว 5 ใบบนโซฟา (`Prop_Extras.fbx` ส่งออกจาก `lobby.blend` ของผู้ใช้ ด้วย `tools/blender/export_lobby_extras.py`) — ห้ามเปลี่ยนรูปทรงโซฟา ไม่งั้นหมอนลอย

**สิ่งที่ผู้ใช้สั่งแก้รอบนี้:**
1. **ร้าน** — เตี้ยลง (ตอนนี้รวมกล่องประตูม้วนสูง ~7 ม.), เลิกใช้ไม้สีน้ำตาล เปลี่ยนเป็นแนวไฮเทค (โลหะเข้ม แผงเหลี่ยม ไฟเส้นฟ้าเรือง) และ **ย้ายไม่ให้ทีวีบัง** — ฉันเลือกให้กลับไปฝังผนังซ้าย (หันหน้า +X) ตามผังเดิม เพราะอยู่ผนังเดียวกับทีวียังไงก็โดนจอบังเวลามองเฉียง
2. **แผงเลือกสีข้างประตูห้องน้ำ** — เอาออกทั้งชุด (เลือกสีที่ตู้เสื้อผ้าแล้ว) รวมกระจกบานสูงกับวงกลมฟ้าบนพื้นหน้าห้องน้ำที่เป็นของจุดเดิม
3. **ทีวีลอย** — ตอนนี้จอลอยเหนือตู้ ~0.7 ม. ห่างผนัง ~0.8 ม. ไม่มีอะไรยึด ให้แขวนผนังจริงมีขายึด และดันตู้ชิดผนัง

**ส่งให้ Codex:** ก๊อปก้อนด้านล่างทั้งก้อน (ต่อจาก "Prompt หลัก" ก็ได้ หรือส่งก้อนนี้ก้อนเดียวก็พอ เพราะในก้อนบอกให้อ่านไฟล์นี้แล้ว)

```
Revision 3 of the lobby room (Lobby_Room). Read
Context/quests/Q-20261128-lobby-hangar/model-prompts.md first (the "Prompt หลัก" export rules
still apply), then look at the reference screenshots in
Context/quests/Q-20261128-lobby-hangar/ref/ (unity_now_front.png, unity_now_tv_side.png,
unity_now_top.png). They are the room as it is in Unity right now.

BASELINE: start from the room you exported last (tools/blender/build_Lobby_Room.py,
Lobby_Room.fbx of 2026-11-29 19:18). That layout is now the truth. It overrides the older
layout table in the spec. Change ONLY what is listed below and keep everything else
exactly where it is: room shell 28x28x12, round table + globe in the centre, curved red
sofa, wardrobe on the right wall, hangar door on the front wall, clutter.
All coordinates below are Unity world metres (x, y, z), measured in the current scene.
Back wall inner face is z=+14, left wall x=-14, front wall z=-14. The player spawns at
z=-9.5 and looks toward +z.

A. Bake in the edits already made in Unity, so a re-export does not bring them back:
  1. Remove the 3 blue Loose_Cushion objects (material Rug) from Prop_Sofa. Do NOT change
     the sofa shape: the user's own white pillows (Prop_Extras.fbx, made from the user's
     lobby.blend) sit on it. Never touch Prop_Extras.fbx or export_lobby_extras.py.
  2. Prop_HangarDoor: remove the robot pictogram (Robot_Sign_Plaque, Robot_Icon_*) and
     the vertical cyan Hangar_Door_Light strips. No Glow_Cyan anywhere on that door.
  3. NO TEXT anywhere in the room: remove every sign() / FONT object (BAY, WC, SUIT,
     CREW / 02, SHOP, the counter lettering, any other). Do not add new text or
     pictograms. Signage is shape and light only.

B. Remove the old suit-colour station next to the toilet door. Suit colour is now chosen
   at the wardrobe. Delete Colour_Selector_Base, Suit_Palette_Button x4,
   Palette_Status_Light, Mirror_Frame, Mirror_Placeholder and Suit_Selection_Marker (the
   blue floor disc in front of the toilet door, about (8.5, 0, 10.8)). Patch the wall so
   no holes remain.

C. TV must not float. Right now the display (10.4 x 5.85, bottom edge y=2.47) hangs about
   0.7 m above the cabinet top (y=1.8) and about 0.8 m in front of the back wall, with
   nothing holding it. Fix:
   - Push the whole TV cabinet back so its back touches the back wall (z=14). It keeps
     its 11 m width and 2.2 m depth.
   - Wall-mount the display flat on the back wall with a visible chunky mount (back plate
     plus arms or rails) so it clearly hangs from the wall.
   - Keep the display size 10.4 x 5.85, centre x=0 and centre height y=5.4. Keep it as
     its own renderer Prop_TV_TV_Display with 0..1 UVs and material Screen, facing -z.
     The game fits its part-select UI to that renderer's bounds.
   - Report the new z of the display surface.

D. Shop (Prop_ShopBooth): redesign it, and move it off the back wall. Seen from the room,
   the 8.4 m tall TV hides it.
   - New place: recessed into the LEFT wall (x=-14), front facing +x into the room,
     centred at z=-6 (the empty stretch between the bookshelf/pinboard and the front
     wall). Move the loose clutter boxes that are there now. Close the old back-wall
     recess at x=-11..-5 so that wall is flat again, and extend the outer wall box behind
     the new recess so the room stays closed.
   - Lower: total height at most 5.0 m including the shutter housing (now about 7 m).
     Clear opening at least 4.3 m (the shopkeeper behind the counter is about 4 m tall).
     Counter top about 1.6 m (the pilot is 3.5 m tall). Width about 6 m, at least 1.5 m
     of standing room behind the counter.
   - No brown wood (no material Wood on the shop). High-tech look that matches the
     mission table and the hangar door: dark metal (MetalDark, Metal) with chamfered
     panels and panel lines, Sign (white) trim, thin Glow_Cyan light strips along the
     counter edge and the opening frame, a sleek holographic-style top fascia. Must read
     as a shop without any text.
   - Keep the rolling shutter as a separate object named Shop_Shutter, and keep the 1 s
     Shop_Open lift clip, as before.

Keep material names exactly as in the spec. Unity converts them to toon by name. Use only
existing names (Wall, Floor, Rug, Fabric_Red, Wood, MetalDark, Metal, Paint_Yellow,
Glow_Cyan, Screen, Sign). Do not open, edit or save any .unity, .prefab or .cs file.

Stage 1 first: preview PNGs (top, front, player view, plus a close 3/4 view of the new
shop and of the TV wall), then STOP and wait for "Approved". Stage 2: full build, export
Lobby_Room.fbx and the split files (Prop_TV, Prop_ShopBooth, Prop_ToiletDoor,
Prop_HangarDoor, Room_Shell, Prop_Clutter, Prop_Sofa), re-render the previews, and list
for each file the tris, size, materials and the new positions of the TV display and the
shop opening.
```

**หลัง Codex ส่ง FBX กลับมา (ฝั่งฉัน):** สร้างฉากใหม่ด้วย Tools ▸ NSC ▸ Lobby ▸ Build Lobby Scene — ตัวตัดหมอน/ป้าย/ตัวหนังสือใน builder จะไม่เจออะไรให้ตัด (ไม่เสียหาย), จอ UI ทีวีวางตาม bounds ใหม่เอง, เช็กจุดกด E ของจอ (`PartTerminal` (0,0,12) รัศมี 3.8) ว่ายังยืนถึงหลังดันตู้ชิดผนัง; ระวังฉากตอนนี้มีการแก้มือ (โต๊ะกลมเปิด แผงควบคุมเก่าปิด) ที่ builder ยังไม่รู้ — ต้องตกลงกับผู้ใช้ก่อนสร้างทับ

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
2. **กลางห้อง — แผงควบคุมภารกิจตัวเก่า (ไม่มีโต๊ะกลมแล้ว):** **ใช้ `Prop_MissionProjector` ตัวที่ปั้นไว้แล้ว ห้ามออกแบบใหม่** (แท่นกลม Ø~7 สูง ~2.3 รอบขอบมีแผงจอ+ปุ่มหมุน+ปุ่มเหลือง กลางเป็นเลนส์ฉาย) วางนิ่งๆ บนพื้น ลูกโลก **แยกไฟล์** (`Prop_HoloGlobe`) โค้ดดันลอยขึ้นจากเลนส์เอง — โค้ด Blender ของแผงนี้ถูกลบออกจาก `build_Lobby_Room.py` แล้ว ถ้าต้องแก้แผงให้กู้จาก git commit `a58e118d` (`git show a58e118d:tools/blender/build_Lobby_Room.py`)
3. **กลางห้องค่อนมาหน้า — โซฟาโค้งหันหน้าไปทางทีวี:** โซฟาผ้าตัวใหญ่ โค้งเป็นวงรอบแผงควบคุม (รัศมี ~8 ม. จากศูนย์กลางแผง กวาด ±60° — เว้นที่ยืนรอบแผง) ปลายสองข้างเว้นทางเดินเข้าไปหาแผง
4. **ประตูสองข้างทีวี:** ซ้าย = ประตูไปโรงเก็บหุ่น (ตกแต่ง), ขวา = **ห้องน้ำ** — หน้าประตูห้องน้ำเป็นจุดเลือกสีชุด ใส่กระจก + แผงจานสีเรืองแสงข้างประตู

งบรวม ≤ 80,000 tris, Material: `Wall` (ม่วงน้ำเงิน ไล่สีได้ด้วย vertex color), `Floor` (ฟ้าเทาอ่อน #B9C6D6), `Rug` (ฟ้า #4FB6E0), `Fabric_Red` (โซฟา #D8434F), `Wood` (#8A5A3C), `MetalDark` (#2B2F36), `Glow_Cyan` (emission #4FD8FF), `Screen` (emission #2EA3FF), `Sign` (ขาว)

ผัง (มองจากบน, ตำแหน่ง Unity x,z หน่วยเมตร, ผู้เล่นเกิดด้านหน้า −Z หันหน้าเข้าหาผนังหลัง +Z):
```
 z=+14 ┌──────[ประตูโรงเก็บหุ่น]────[ ทีวี + ตู้วางของ ]────[ประตูห้องน้ำ]──────┐
       │       (-8.5,13.8)           (0,12) จอหันมา −Z      (8.5,13.8)           │
       │                                                   จุดเลือกสี (8.5,10.8) │
       │                                                                        │
       │                          ( แผงควบคุมเก่า Ø7 )                          │
       │                               (0,3)                                    │
       │                ╲                                    ╱                  │
       │                  ╲___ โซฟาโค้ง รัศมี 8 หันเข้าแผง ___╱                    │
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
| `Prop_MissionProjector` | 0,3 | ตามของเดิม (Ø~7 × 2.3) | **ใช้ของเดิม ห้ามออกแบบใหม่ ไม่ต้องแก้** วางนิ่งกลางห้อง (ไฟล์เดิมยังอยู่ ไม่ต้อง export ใหม่) — `Prop_RoundTable` ไม่ใช้แล้ว เอาออกจาก `Lobby_Room.fbx` |
| `Prop_HoloGlobe` | แยกไฟล์ จุดหมุนที่ **ศูนย์กลางลูกโลก** | Ø3 | **ใช้ลูกโลกตัวที่ปั้นไว้แล้ว** (`Prop_HoloGlobe` ของห้องเก่า พร้อม shader `Nsc/Lobby/Hologram`) แค่ย้ายจุดหมุนมาไว้กลางลูก — ไม่ต้องทำลำแสง โค้ดทำเอง |
| `Prop_Sofa` | 0,3 (ศูนย์กลางวง) | โค้งรัศมี 8, กวาด ±60°, สูง 2.4 | โซฟาผ้าแดงโค้งตัวเดียว เบาะนั่งสูง 1.2 ลึก 2 พนักพิงด้านนอกวง มีเบาะอิงสองสามใบ หันหน้าเข้าหาแผง/ทีวี |
| `Prop_HangarDoor` | -8.5,13.8 หันหน้า −Z | 3.2×0.3×6 | ประตูบานเลื่อนกลไก + ป้ายรูปหุ่นเรืองแสง |
| `Prop_ToiletDoor` | 8.5,13.8 หันหน้า −Z | 3.2×0.3×6 | ประตูห้องน้ำ ป้าย "WC" + กระจกบานสูงข้างประตู + แผงจานสีเรืองแสงบนผนัง (บอกว่าเป็นจุดแต่งตัว) |
| `Prop_ShopBooth` | ฝังผนังซ้าย มุมหน้า ศูนย์กลางหน้าร้าน (-14,-8) หันหน้า +X | ตามของเดิม | **ใช้ร้านตัวที่ปั้นไว้แล้ว ห้ามออกแบบใหม่** — `Prop_ShopBooth` ใน `tools/blender/build_Lobby_Room.py` / `Prop_ShopBooth.fbx` ของห้องเก่า: ช่องร้านเว้าเข้าไปในผนัง ป้าย "SHOP" เหนือช่อง ประตูม้วนเหล็กเปิดขึ้น (คลิปเปิด 1 วิ ในไฟล์แยกเหมือนเดิม) เคาน์เตอร์ไม้มีตัวหนังสือ "MOVESETS" ที่ว่างหลังเคาน์เตอร์ให้ waifu ยืน — แค่ย้ายตำแหน่ง/หมุนให้ฝังผนังซ้าย ช่องเว้าลึกเข้าไปในผนังด้าน −X (ต่อกล่องผนังด้านนอกห้องให้ปิด) |
| `Prop_Clutter` | ตามสวย ห้ามขวางทางเดิน | เล็ก | แผ่นเกม กล่องขนม เบาะ ต้นไม้กระถาง โคมไฟตั้งพื้น 2–3 ชิ้น |

กฎของห้อง (ต้องคง): ห้อง 28×28×12 ผนังปิด 4 ด้าน, ทีวีที่ (0,12) ผนังหลัง, แผงควบคุมเก่าที่ (0,3), โซฟาโค้งรัศมี 8 รอบแผงด้านหน้า, ประตูห้องน้ำ (8.5,13.8), ร้านฝังผนังซ้ายมุมหน้า (-14,-8) ใช้ของเดิม, พื้นที่จุดเกิด (x −6…6, z −12…−8) โล่ง, ทางเดินกว้างอย่างน้อย 3 ม. จากจุดเกิดอ้อมปลายโซฟาไปถึงแผง ทีวี และห้องน้ำ, รอบแผงเว้นที่ยืนอย่างน้อย 3 ม. (ระหว่างแผงกับโซฟา), ของทุกชิ้นวางบนพื้น y=0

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
- [ ] ภาพ top-down: ทีวีผนังหลัง ประตูห้องน้ำขวาของทีวี แผงควบคุมเก่ากลาง โซฟาโค้งหันเข้าทีวี ร้านมุมซ้ายหน้า, จุดเกิดโล่ง
- [ ] ลูกโลกเป็นไฟล์แยก จุดหมุนกลางลูก ไม่อยู่ใน `Lobby_Room.fbx`
- [ ] ชื่อ material ตรงตามสเปก
- [ ] มีสคริปต์ `tools/blender/build_<ชื่อ>.py` ทุกงาน (แก้แล้วรันใหม่ได้)
