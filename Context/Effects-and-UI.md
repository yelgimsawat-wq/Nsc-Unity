# เอฟเฟกต์และ UI — รายละเอียดที่มีอยู่ + ต้นแบบอ้างอิง

รวบรวม 2026-12-26 จากโค้ดใน `Assets/_Game` (ค่าที่เขียนคือค่าเริ่มต้นในสคริปต์ ค่าจริงอาจปรับใน `Resources/…` หรือ Inspector) และจากการค้นเว็บเพื่อหาต้นแบบ
ทิศทางเกมอยู่ที่ [Game-Design.md](Game-Design.md) · ไอเดียท่า/Spark/ร้านอยู่ที่ [Design.md](Design.md)
กติกาข้อเดียวที่ทุกเอฟเฟกต์ต้องทำตาม: **ห้ามแตะ `Time.timeScale`** (ทำให้ physics ค้าง และใน multiplayer จะหยุดฟิสิกส์ของทุกคนบน host) — hit-stop ทำฝั่งกล้องแทน

สถานะ: ✅ มีแล้วในโค้ด · 🟡 มีบางส่วน · 💡 ไอเดีย/ยังไม่มี (ต้องถามผู้ใช้ก่อนทำ)

---

## 1. เอฟเฟกต์ (Effects)

### 1.1 ปะทะ/โดนตี — `Robot/Scripts/Combat/HitEffect.cs` ✅
| รายการ | ค่าเริ่มต้น | หมายเหตุ |
|---|---|---|
| ตีเบา: กล้องค้าง (hit-stop ฝั่งกล้อง) | 0.045 วิ | ไม่แตะ timeScale |
| ตีหนัก: กล้องค้าง | 0.085 วิ | หนัก = ดาเมจ ≥ 30 (`heavyHitDamage`) |
| กล้องสั่น เบา / หนัก | 0.7 / 1.25 (นาน 0.4 วิ) | |
| FOV kick เบา / หนัก | 1.5 / 4 องศา | ซูมเข้าแวบแล้วคลาย |
| ประกายไฟ เบา / หนัก | 18 / 40 อนุภาค ความเร็ว 32 ขนาด 0.7 | กระเด็นตามทิศผิวที่โดน |
| เสียง | เบา/หนัก + เสียงบูมทุ้มซ้อนตอนหนัก (0.45) | |
| กันหมัด (ยกการ์ด) | เสียงกริ๊ง pitch สูง ส่วนสั่น/ไฟเบากว่าโดนจริง | ให้รู้ว่ารับไว้ได้ |
- ช่อง `impactVfx/Sfx` ใน `LimbStrike` ยังว่าง (เอฟเฟกต์ปะทะ 3 ระดับ 💡)

### 1.2 กล้อง — `GameCore/Scripts/Camera/CameraShake.cs`, `PlayerCam.cs`, `OrbitCamera.cs` ✅
- สั่นด้วย 2 ค่า: เลื่อน 0.6 + หมุน 1.4° ความถี่ 22 Hz แรงลดตามระยะ (45 ม.) และจางตามเวลา ใช้เวลาจริง (unscaled)
- "ค้างกล้อง" (Freeze) = hit-stop ฝั่งภาพ: กล้องหยุดตามเป้าแวบหนึ่ง แล้วค่อยสั่น
- ค่าปรับที่ `Resources/CameraShake`

### 1.3 เท้ายักษ์ — `Robot/Scripts/Leg/FootstepEffect.cs` ✅
- เท้าปักพื้น: เสียงเหล็ก (volume 0.9), กล้องสั่น 0.45 นาน 0.32 วิ, ฝุ่น prefab ขนาด ×6; แรงตามความเร็วตอนลง (เต็มที่ 12, ขั้นต่ำ 0.45); มือยันพื้นใช้ฝุ่นเล็กกว่า
- ค่าปรับที่ `Resources/FootstepEffect`

### 1.4 ไคจู/บอส — `Monster/Scripts/Effect/KaijuImpact.cs` (592 บรรทัด), `Attack/*` ✅
- ก้าว: จอสั่น + ฝุ่น (สั่น ×2 ฝุ่น ×1.5) เสียงเท้าแพนด้าเอง
- ง้างช้า ตีเร็ว: ตอนง้างเล่นท่า 0.4× ตัวเรืองแดง พื้นสั่นเบา แล้วเร่ง 1.1× ตอนปล่อย (`AttackSpeed` ใน Animator)
- ทุบพื้น (Jump Attack ลงพื้น): สั่นแรง + ซูมแวบ
- โดนตี: เสียหลักถอยหนึ่งก้าว เล่นแค่ขา
- VFX: `Monster/VFX/Punch`, `blast` (charge/shoot/boss), `blackhole` (`BlackHoleProjectile`: ยิงโค้งกระสุน ความเร็ว ~55 ม./วิ ตรวจชนแบบ capsule sweep ฝั่ง Server เท่านั้น ฝั่ง client เป็นภาพ)

### 1.5 คัตซีนประกอบร่าง + superhero landing — `GameCore/Scripts/Cutscene/AssemblyCutscene.cs` ✅
- ลำตัวดิ่งจากฟ้า แขนขาพุ่งมากระแทกติดทีละชิ้น (สะบัดตามแรง) → ครบร่าง → กระแทกพื้น คุกเข่าหมัดปักพื้น เงยหน้า ลุก → กล้องกลับมุมเล่น
- ใช้ประกายไฟ/ฝุ่น/สั่น/เสียงหลักของ HitEffect; ฝุ่น/ลม/เมฆ/เสียงกลไกยังสร้างจากโค้ด (ควรย้ายเป็น prefab ถ้าจะให้คนไม่เขียนโค้ดปรับ)
- ท่าทั้งตัวเป็นคลิป `RobotLanding` (ปั้นใน Blender); ค่าเวลา/กล้อง/เสียงใน `Resources/AssemblyCutsceneData`

### 1.6 สภาพอากาศ — `World/Scripts/Weather/Sandstorm.cs` ✅
- พายุทราย: เริ่มตอนบอสเฟสสอง (HP ≤ 50%) สงบเมื่อบอสตาย; ลมกระทบหุ่น (เท้าไถล 0.6 ตัวเอน 4° แกว่ง 2°); หมอก 30–700 ม.; ลดแสง 0.3; desaturate −35; vignette 0.35; ทรายปลิว 55 ม./วิ; เสียงลม
- ปรับเฉดสีฉาก/มืดสว่าง: `Prefabs/Lobby/Lobby_ToonVolume.asset` (ล็อบบี้แบบตูน)

### 1.7 แพ็ก VFX สำเร็จรูปที่ติดตั้งแล้ว — `Assets/AssetPacks/VFX`
- Enemy, JMO Assets (Cartoon FX legacy: Electric ฯลฯ), PixPlays, msVFX Free Smoke Effects Pack

### 1.8 ยังไม่มี / ไอเดีย 💡
| เอฟเฟกต์ | อยู่ที่ไหนในแผน | ต้นแบบอ้างอิง |
|---|---|---|
| ชิ้นหลุดเป็นฉากใหญ่ (ประกายไฟ เสียงเตือน สโลว์) | Game-Design ข้อ 3 | ดูข้อ 3.1 / 3.2 |
| ท่าพิเศษสุ่ม (จับคอตีเข่า) + ปุ่มขึ้นให้คนที่เกี่ยว | Design.md | 3.4 |
| Spark/อัลติ QTE ทั้งทีม | Design.md | 3.4 |
| กล้องต่ำเงยตอนคัตซีน, สโลว์ตอนเข้าเป้า | Game-Design ข้อ 1 | 3.1 / 3.2 |
| กลางคืน ฝนตก นีออนสะท้อนพื้นเปียก (MAPBOSS) | Game-Design ข้อ 3 | 3.2 |
| ฟิลเตอร์วิทยุบนไมค์ ("แขนซ้ายหลุด!") | Game-Design ข้อ 2 | 3.2 |
| เสียงเตือน ARM OFFLINE ตอนชิ้นหลุด | Game-Design "เริ่มก่อน" | 3.2 |

---

## 2. UI

### 2.1 สไตล์รวม (ทั้งเกม) — ธีมหุ่นยนต์/โฮโลแกรม
- สี (จาก `RobotArenaHud`): accent ฟ้าไซอัน `(0.25, 0.90, 1.00)` · warning เหลืองส้ม `(1.00, 0.72, 0.18)` · danger แดง `(1.00, 0.20, 0.22)` · พื้นแผง `(0.03, 0.06, 0.09, α0.82)` · ตัวหนังสือรอง `(0.75, 0.82, 0.88)`
- ผลชนะ เขียว `(0.30, 0.95, 0.55)` / แพ้ แดง `(0.95, 0.28, 0.32)` (`MatchResultPanel`); แถบ CORE บอส เต็ม ฟ้า → กลาง เหลือง → ต่ำ แดง
- ฟอนต์: Oswald (หัวข้อ/ตัวเลข) + Inter Bold (ตัวเล็ก); ข้อความใช้ TextMesh Pro
- รูปทรง: สี่เหลี่ยมด้านขนานเอียงขอบบน ~14° (`HudShape`) ไม่ใช้สไปรต์
- HUD ส่วนใหญ่สร้างจากโค้ดตอนเริ่มฉาก (ไม่ต้องวางในซีน)
- อนิเมชัน (DOTween ตาม CLAUDE.md): `SetUpdate(true)`, fade 0.22 วิ, scale จาก 0.96, `Ease.OutCubic`, kill tween/unbind event ใน `OnDestroy`
- โฟกัส: ใช้ `UiFocus` stack (Push/Pop) เวลาเปิดหน้าที่ต้องจับเมาส์/คีย์; ESC ปิดทีละชั้น

### 2.2 HUD ในแมตช์ — `UI/Scripts/HUD/RobotArenaHud.cs` (1,289 บรรทัด) ✅
| ส่วน | รายละเอียด |
|---|---|
| การ์ดเลือด 4 ใบ | หนึ่งใบต่อหนึ่งชิ้น/ผู้เล่น: ชื่อ, หลอดเลือดแบ่ง 10 ช่อง + หลอดดาเมจค้าง, สถานะหลุด/รอดึงกลับ; ของเราขอบ accent; เลือด < 30% = แดงกะพริบ "CRITICAL" |
| โดนตี | การ์ดสั่น + แฟลชแดง + เลขดาเมจ; ชิ้นของเราโดน = ขอบจอแดงวาบ (สูงสุด 0.55) |
| หุ่นล้ม | ขอบจอแดงเต้นเป็นจังหวะ (0.75) + เสียงเตือนทุก 0.9 วิ + ป้าย "SYSTEM DOWN" → "REBOOTING" + "READY n/n" นับโหวต (กด Q ลุก) |
| ภาพเรนเจอร์ | มุมซ้ายล่าง 210×220 |
| วง HP/Spark | มุมขวาล่าง แผง 260×264 (ตามสเก็ตช์ 3) |
| QTE | กล่องกลางจอ 720×242 + ปุ่มคีย์ 70×70 |
| ป้ายเตือนกลางจอ | ที่ ~66% ของความสูง 900×220 |
| แถบบอส | บนกลางจอ — `BossCoreView`: แถบ CORE + เซลล์พลังงานเรืองแสง (สร้างเอง อ่านจาก `BossModeRules` ที่ Server ตัดสิน) |
| จบแมตช์ | VICTORY / DEFEAT / MATCH OVER (+ "KAIJU NEUTRALIZED" / "CORE DEPLETED — ROBOT DESTROYED" / "ALL LIMBS LOST — ROBOT DESTROYED" / "<TEAM> TEAM WINS"); บรรทัดสรุป `GRADE x  COMBO xN  +M G`; ตัวอักษร GRADE เด้งกระแทก (Slam); เพลงเบาลงให้เสียงผลเด่น |

### 2.3 หน้าจบแมตช์ — `MatchResultPanel.cs` ✅
- ตัวเดียวของทุกโหมด อ่านจาก `MatchSession`; Host เห็นปุ่มเล่นใหม่/กลับเมนู, client เห็น "รอ Host"; มี cutscene ชนะก่อนโชว์ (ไม่บังคับ)
- เกรดนับจากจำนวนคอมโบ ได้เงินตามเกรด (ตามสเก็ตช์ 5: END + A+)

### 2.4 ล็อบบี้ — `UI/Scripts/Lobby/*`, `GameCore/.../LobbyDirector.cs` ✅
- เลือกสี (`LobbyColorPicker`), เลือกภารกิจที่โฮโลแกรมลูกโลกกด E (`LobbyMissionPicker`: การ์ดแมพแนวนอน เลื่อนได้ Host คลิกเลือกแล้วกด LAUNCH ด้านล่างแสดงว่าลูกเรือเลือกชิ้นครบไหม — ไม่ครบออกไม่ได้), ทีม PVP (`PvpTeamSelectUI`), ป้ายรหัสห้อง (`RoomCodeBadge`)
- ร้าน: กด E ที่เคาน์เตอร์ ("[E] MOVE SHOP") ปิดด้วย E/Esc/เดินออก (ยังไม่เทสเล่นจริงทุกปุ่ม)

### 2.5 ร้านท่า — `UI/Scripts/Shop/*`, `Prefabs/Shop/MovesetShop.prefab` 🟡
- waifu ครึ่งตัว + กล่องคำพูด + ปุ่ม buy/sell/quit + รายการท่าแยก Leg/Arm พร้อมราคา (`MovePart { Leg, Arm }`, ราคาเริ่ม 100) + ช่องท่า 3 ช่อง; `MoveProgress` เก็บสิ่งที่ซื้อ
- ท่าที่ใส่ยังไม่ถูกใช้ในแมตช์ (ระบบสุ่มท่ารอผู้ใช้ตัดสินใจ)

### 2.6 เมนู/อื่นๆ ✅
- `InMatchMenu` (ESC): เสียง master/voice, อุปกรณ์เสียง, ปิดเสียงรายคน, ยืนยันออกห้อง — **ไม่ใช่ Pause**
- `LoadingScreen`: ธีมหุ่นยนต์ ข้ามซีน ขึ้นอย่างน้อย `minShowTime` ทุกเครื่องพร้อมกันผ่าน Netcode
- `SettingsManager`, `GraphicsQualityManager`, `VoiceLevelMeter`, `OnlineNetworkUI`, `MenuRobotDisplay`

### 2.7 ยังไม่มี / ไอเดีย 💡
- เกจ "NEURAL SYNC 87%" กลางจอ · แจ้งเตือน "LEFT ARM — OFFLINE" แบบโฮโลแกรมห้องนักบิน (ต่อยอด `HullRingUI`, `LimbStatusUI`) · เป้าเล็งบอกระยะเอื้อม · วงล้อสั่งการเร็ว · ปุ่มคำสั่งท่าข้างวง HP · ตัวนับ Spark · รีเพลย์ 10 วิสุดท้าย · รางวัลหลังเกม

---

## 3. ต้นแบบอ้างอิง (ได้จากการค้นเว็บ 2026-12-26)

> ข้อมูลข้างล่างมาจากบทความรอง ตัวเลขอาจไม่เป๊ะ ตรวจแหล่งก่อนอ้างต่อสาธารณะ ห้ามก๊อปชื่อ/ดีไซน์หนัง (ดู Game-Design ข้อ 5)

### 3.1 ฟีลปะทะ (juice) — hit-stop, กล้องสั่น
- **Vlambeer – "The Art of Screenshake"** (Jan Willem Nijman, 2013): ปรับ 30 จุดเล็กๆ ให้เกมยิงธรรมดารู้สึกดีขึ้น; อ้างว่าค้างภาพ ~10–20 ms ตอนโดน และสั่นกล้องแบบแรงสะบัดแล้วจางเร็ว (ตัวเลขนี้เป็นการอ้างต่อของบทความรอง) → เทียบกับของเรา: ค้าง 45/85 ms ซึ่งนานกว่าเพราะเป็นหุ่นยักษ์ — เป็นเหตุผลที่ต้องเทสว่ารู้สึกหน่วงไหมตอนออนไลน์
  - [Making Game "Feel" (infovore)](https://infovore.org/?p=5275) · [Vlambeer co-founder advice (Game Developer)](https://gamedeveloper.com/design/vlambeer-co-founder-shares-advice-on-building-better-action-games) · [Screen shake guide](https://gamejuice.pages.dev/articles/screen-shake-guide) · [Hit-stop = หยุด + สั่น + สเกล (wikidocs, เกาหลี)](https://wikidocs.net/461505)
- แนวคิดที่ควรนำมาใช้ต่อ: สั่นแบบ "เตะกล้องแล้วจาง" ไม่ใช่สั่นสุ่มคงที่; ตีหนักค้างนานกว่า; อย่าซ้อนสั่น+ซูม+ค้างพร้อมกันทุกครั้ง (ใช้เฉพาะตีหนัก/ชิ้นหลุด)

### 3.2 ฟีลหุ่นยักษ์/ไคจู และ HUD ห้องนักบิน
- **Pacific Rim** (ฟีลหลักตาม Game-Design): ห้อง Conn-Pod และห้องควบคุมใช้จอโฮโลแกรม วินิจฉัยและข้อมูลรบ; ผู้ผลิตกราฟิกให้แต่ละประเทศ/หุ่นมีสีและสไตล์ของตัวเอง → ใช้เป็นแนวสำหรับ "LEFT ARM — OFFLINE" และสีประจำนักบินแต่ละคน
  - [Pacific Rim – Holographic UIs (HUDS+GUIS)](https://www.hudsandguis.com/2014/07/30/pacific-rim-holographic-uis/) · [Hybride – Pacific Rim](https://hybride.com/en/pacific-rim) · [Territory Studio – Pacific Rim Uprising](https://territorystudio.com/project/pacific-rim-uprising/)
- **Titanfall 2**: HUD แบบ diegetic (เหมือนเป็นหมวกนักบิน) ช่วยผูกนักบินกับหุ่น; ทีมงานได้ฟีดแบ็กว่า HUD รก จึงเพิ่มตัวเลือกเปิด/ปิดส่วนต่างๆ → ข้อคิดสำหรับเรา: HUD 4 การ์ด + วง + แถบบอส + QTE ควรมีตัวเลือกซ่อน/ลดรายละเอียด
  - [Kotaku – Titanfall 2 crosshairs](https://kotaku.com/im-loving-titanfall-2s-crosshairs-1788237294) · [EA – tech test and feedback](https://ea.com/games/titanfall/titanfall-2/amp/news/tech-test-and-feedback)

### 3.3 ความวุ่นวายแบบร่วมมือ (ตัวตนเกม "4 คน 1 ร่าง")
- **Octodad: Dadliest Catch** — แต่ละผู้เล่นคุมแขนขาชุดหนึ่งของตัวละครเดียว (ใกล้เกมเรามากที่สุด)
- **Gang Beasts / Heave Ho / Human Fall Flat / Overcooked** — ฟิสิกส์เงอะงะโดยตั้งใจ ความฮามาจากการประสานกันไม่ได้ ตรงกับหลัก "ผู้เล่นขัดกันเอง ไม่ใช่ระบบขัดผู้เล่น"
  - [Nintendo Life – wacky physics games](https://www.nintendolife.com/guides/best-nintendo-switch-wacky-physics-games) · [Octodad: Dadliest Catch](https://nodal.gg/game/octodad-dadliest-catch-224480) · [Gang Beasts](https://nodal.gg/game/gang-beasts-285900) · [Heave Ho](https://nodal.gg/game/heave-ho-905340)

### 3.4 ท่าพิเศษ/Spark (QTE ร่วมกัน)
- ยังไม่ได้ค้นหาต้นแบบเฉพาะ (การค้นรอบนี้ไม่ได้ผลลัพธ์ตรงเรื่อง QTE) — **ต้องค้นเพิ่ม** ก่อนออกแบบ เช่น ท่าจบร่วมกัน/ปุ่มพร้อมกันในเกมร่วมมือ

### 3.5 UI สไตล์จัด/หน้าจบเกรด
- **Persona 5**: สไตล์ UI ยึดสีเดียวเด่น (แดง) ไม่ใช้สีรอง ยกเว้น HP/MP, ใช้เส้นนำสายตา, เมนูมีอนิเมชัน; ผู้กำกับยอมรับว่าเวอร์ชันแรกอ่านยากมากต้องปรับหลายรอบ และตัวหนาจัดกระทบการอ่านตอนแปลภาษา → บทเรียน: ธีมเราใช้ฟ้าไซอัน/แดงเตือน ควรคุมให้เหลือสีเด่นสีเดียว และเช็กความอ่านออกในภาษาไทย
  - [Siliconera – Atlus UI design secrets](https://www.siliconera.com/atlus-reveals-design-secrets-behind-persona-5s-distinctive-ui/) · [PC Gamer – flashy menus annoying to design](https://www.pcgamer.com/games/rpg/persona-series-director-says-atluss-flashy-menus-are-actually-really-annoying-to-design) · [GamesRadar – Persona UI](https://www.gamesradar.com/games/jrpg/persona-director-and-jrpg-veteran-says-the-amazing-menus-in-metaphor-refantazio-were-really-annoying-to-make-just-as-persona-5s-were-impossible-to-read-at-first)
- **Devil May Cry 5** (เกรด D→C→B→A→S→SS→SSS ขึ้นตามสไตล์ระหว่างสู้ รับโทษเมื่อโดนตี) และ **Bayonetta 2** (เหรียญ Stone→Bronze→Silver→Gold→Platinum เฉลี่ยจาก Score/Time/Damage; ใช้ Continue หักหนึ่งขั้น) → ต้นแบบสำหรับเกรดตอนจบ (ตอนนี้นับแค่คอมโบ) ถ้าจะเพิ่มปัจจัยเวลา/ดาเมจที่รับ ให้ถามผู้ใช้ก่อน
  - [Shacknews – Style ranks DMC5](https://shacknews.com/article/110322/stylish-points-and-style-ranks-in-devil-may-cry-5) · [HyperX – All style ranks DMC5](https://blog.hyperx.com/article/7224/all-style-ranks-in-devil-may-cry-5) · [Prima – Bayonetta 2 Pure Platinum](https://primagames.com/eguides/bayonetta-2-eguide/chapter-iv-know-your-potential-combat-primer-advanced/the-quest-for-pure-platinum) · [Giant Bomb – letter grade at end of level](https://giantbomb.com/wiki/Concepts/Letter_Grade_at_the_End_of_a_Level)

### 3.6 ช่องว่างที่ยังหาต้นแบบไม่ได้ (ควรค้นต่อ)
- ร้านค้าแบบตัวละครพูดกับผู้เล่น (waifu shop) · ล็อบบี้โรงเก็บหุ่น/โฮโลแกรมลูกโลก · QTE ทีม/Spark · เสียงไฮดรอลิก/เหล็กกระทบ (ใช้แพ็กเสียงที่มีสิทธิ์ใช้ได้) · ฝนตก/นีออนเปียก
