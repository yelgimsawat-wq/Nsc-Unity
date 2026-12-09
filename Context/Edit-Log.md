# Edit Log

การแก้ไขล่าสุด 10 งาน (ใหม่สุดอยู่บน) งานละ 3 บรรทัด เขียนผ่าน `tools/context/log-edit.py` เท่านั้น ห้ามแก้มือ
รายการเก่ากว่าย้ายไป [archive/edit-log/](archive/edit-log/) อัตโนมัติ

<!-- entries: managed by tools/context/log-edit.py -->
- 2026-12-09 12:20 +07:00 · Q-20261113-spark-ultimate · files: Assets/_Game/Scripts/Match/MatchSession.cs, Assets/_Game/Scripts/Match/TeamComboCounter.cs, Assets/_Game/Scripts/Match/BossModeRules.cs, Assets/_Game/Scripts/Combat/DamageRouter.cs, Assets/_Game/Scripts/Combat/DamageSource.cs, Assets/_Game/Scripts/Robot/LimbHealth.cs, Assets/nok/BoneLimb/UI/RobotArenaHud.cs, Context/quests/Q-20261113-spark-ultimate.md, Assets/_Game/Scripts/Cinematics/AssemblyCutscene.cs, Assets/_Game/Scripts/UI/LoadingScreen.cs, ProjectSettings/EditorBuildSettings.asset, Assets/_Game/Scripts/Match/LimbSelection.cs, Assets/_Game/Scripts/Lobby/LobbyDirector.cs
  - แก้: LobbyChoices จำชิ้นรอบที่แล้ว (last) แล้ว SpawnPilot คืนชิ้นเดิมให้ถ้ายังว่าง — กลับจากด่านไม่ต้องเลือกใหม่
  - ตรวจ: 2026-12-09 Play Mode Host: Left Leg → ด่าน → HANGAR → ล็อบบี้ Limb=2 CanLaunch ผ่าน, 0 error
- 2026-12-08 16:00 +07:00 · Q-20261113-moveset-shop · files: Assets/_Game/Scripts/UI/Shop/, Assets/_Game/Art/Shop/, Assets/_Game/Data/Shop/, Assets/_Game/Prefabs/Shop/MovesetShop.prefab, Assets/_Game/Scenes/ShopPreview.unity, Assets/_Game/Scripts/Lobby/LobbyDirector.cs, Assets/_Game/Scenes/new/Lobby.unity, Assets/_Game/Scripts/UI/Shop/MovesetShopUI.cs
  - แก้: ผูกร้านขายท่ากับเคาน์เตอร์ผนังซ้ายในล็อบบี้ (E เปิด, E/Esc/Quit/เดินออกปิด) และ kill tween เก่าก่อนเปิดใหม่
  - ตรวจ: 2026-12-08 Play Host: เดินจากจุดเกิดถึงเคาน์เตอร์, เปิด/ซื้อ/ใส่ช่อง/ขาย/Quit/เดินออก ผ่านการเรียกเมธอด, tween 0 หลัง destroy, console 0 error; ยังไม่ได้กด E/Esc/คลิกเมาส์จริง และไม่ได้ทดสอบ client ที่สอง
- 2026-12-07 22:32 +07:00 · Q-20261207-shopkeeper-meshy · files: tools/blender/build_Shopkeeper_Head.py, tools/blender/fix_Shopkeeper_Meshy.py, tools/blender/Shopkeeper_Meshy_head.blend, Assets/_Game/Art/Models/Lobby/preview/Shopkeeper_Meshy_head_qa.json
  - แก้: ร่างหัว quad ใหม่ตามสเปกเพิ่มงบ มี eye/mouth loops และ smooth normals ส่งตรวจหัวก่อนทั้งตัว
  - ตรวจ: หัวคอ 1492 quads; ทุก mesh quad รวม 3826 tris; QA pass มี warning back-to-back 6 คู่และตำแหน่งคอลอยตามงานหัวแยก; ยังต้องเก็บรอยข้างศีรษะ ไม่ export
- 2026-12-06 22:17 +07:00 · Q-20261206-quest-board-web · files: tools/quest-board/, Context/quests/Q-20261206-quest-board-web.md, Context/quests/Q-20261113-*.md (Category), tools/quest-board/README.md, tools/quest-board/api/login.js, tools/quest-board/api/poll.js, tools/quest-board/api/callback.js (ลบ), tools/quest-board/public/app.js, tools/quest-board/public/app.css, tools/quest-board/.env.example, tools/quest-board/lib/quests.js
  - แก้: การ์ดเควสอ่านง่ายขึ้น: แก้บั๊กคำว่า false โผล่, แยกลำดับออกจากชื่อและเรียงตามลำดับ, เป้าหมายเป็นข้อความหลัก, ซ่อนข้อความ 'ถัดไป' ที่ซ้ำ, รายละเอียดเต็ม (ไฟล์/ข้อมูลประกอบ/ผลตรวจ/ลิงก์ GitHub) พับไว้
  - ตรวจ: 2026-12-06 node test.mjs ผ่าน, ดูหน้าจำลองในเครื่องด้วยข้อมูลจริง, redeploy แล้ว
- 2026-12-01 17:49 +07:00 · Q-20261113-sync-moves · files: Assets/_Game/Scripts/Cinematics/RocketFistMove.cs, Assets/_Game/Resources/RocketFistR.fbx, Assets/_Game/Resources/RocketFistL.fbx, Assets/_Game/Scripts/Feel/FeelConfig.cs, Assets/_Game/Resources/FeelConfig.asset
  - แก้: ผู้ใช้ไม่เอาท่ากำปั้นปล่อยในเกม — เอา RocketFistMove + คลิป + ช่อง FeelConfig ออก (ย้ายไป scratchpad)
  - ตรวจ: 2026-12-01 คอมไพล์ 0 error หลังเอาออก
- 2026-11-22 16:08 +07:00 · Q-20261122-no-step-fall · files: Assets/nok/BoneLimb/RobotIKControl.cs
  - แก้: ตัดกฎล้มสองเท้ายก + อีกเท้ายังลอย = ยก/ถีบจากพื้นไม่ได้ (กดค้างรอได้)
  - ตรวจ: 2026-11-22 dotnet build ไม่มี error จาก RobotIKControl; ยังไม่ได้คอมไพล์ใน Unity/ลองเล่นจริง
- 2026-11-17 20:45 +07:00 · Q-20261113-landing-intro · files: Assets/_Game/Scripts/Cinematics/AssemblyCutscene.cs, Assets/_Game/Resources/RobotLanding.fbx, Assets/_Game/Scripts/Cinematics/AssemblyCutscene.Sound.cs, Assets/_Game/Scripts/Feel/FeelConfig.cs, Assets/_Game/Resources/FeelConfig.asset
  - แก้: เสียงคัตซีนชุดใหม่: ลมจริง, ตูมเบส+พื้นสะเทือน, มอเตอร์/ล็อก/ไฮดรอลิก/เครื่องยนต์, อู้เพลง, กันแตก
  - ตรวจ: 2026-11-17 คอมไพล์ 0 error, อัดพร้อมเสียง วัด RMS: ลงพื้นดังสุด, peak ในเกม ~0.98
- 2026-11-17 13:53 +07:00 · Q-20261116-pilot-ragdoll · files: Assets/_Game/Art/Models/Pilot/Pilot.fbx, Assets/_Game/Scripts/Pilot/PilotRagdoll.cs, Assets/_Game/Scripts/Pilot/PilotSuitColor.cs, Assets/_Game/Scripts/Pilot/PilotFollowCamera.cs, Assets/_Game/Editor/PilotSetup.cs, Assets/_Game/Prefabs/Pilot/Pilot.prefab, Assets/_Game/Scenes/new/PilotTest.unity, Assets/_Game/Art/Models/Pilot/Pilot_NoAnim.fbx, Assets/_Game/Art/Models/Pilot/M_PilotOutline.mat, Assets/_Game/Scripts/Pilot/BlackHolePortal.cs
  - แก้: นักบินเอนหลัง แขนห้อยแกว่ง ลบระบบล้ม เท้าแตะพื้น; กล้องเอียงจากหลัง ~60°; หลุมดำ BlackHolePortal โผล่ใต้เท้า (Enter) นักบินก้มมอง ย่อเข่า โดดลอยค้าง ดิ่งลงหลุม หลุมปิด+จอดับ แล้วโหลดด่านบอส RobotArena (ออฟไลน์) มีกล้องมุมต่ำ ฝุ่น แสงม่วง เสียงสังเคราะห์
  - ตรวจ: 2026-11-17 คอมไพล์ 0 error; play ผ่าน MCP สคริปต์เรียก Warp(): ท่าครบทั้งมุมข้างและกล้องเกม ฉากเปลี่ยนเป็น RobotArena; ยังไม่ได้กด Enter จริง ยังไม่ได้ฟังเสียง
- 2026-11-11 21:06 +07:00 · Q-20261111-arena-brightness · files: Assets/_Game/Scenes/new/RobotArena.unity, Assets/nok/scene/RobotArena/RobotArena_Volume.asset, Assets/nok/scene/RobotArena/Colosseum/Generated/Materials, Assets/nok/scene/RobotArena/Colosseum/Editor/ColosseumBuilder.cs, Assets/nok/scene/RobotArena/Colosseum/Generated/Textures/T_SandMacro.png, Assets/nok/scene/RobotArena/Colosseum/Editor/ColosseumTextures.cs, Assets/_Game/Scenes/new/RobotArena
  - แก้: ฉาก RobotArena มืด: ยกดวงอาทิตย์ 62 องศา สีเงา Toon อมฟ้าไม่ดำ ผ่อนเกรดสี+ยกโทนเงา ลดคราบดำในเท็กซ์เจอร์พื้น อบ lightmap ใหม่แยกชุดของฉากนี้
  - ตรวจ: 2026-11-11 Play จับภาพ: กล้องเล่นสว่างเฉลี่ย 0.10→0.42 มืด 86%→4%; พายุทรายอ่านได้; ยังไม่ได้ตรวจ PVP/build
- 2026-11-11 20:10 +07:00 · Q-20261111-assembly-cutscene · files: Assets/_Game/Scripts/Cinematics/AssemblyCutscene.cs, Assets/_Game/Scripts/Match/LimbSelection.cs, Assets/_Game/Scripts/UI/LobbyManager.cs, Assets/nok/BoneLimb/RobotIKControl.cs, Assets/_Game/Scripts/Feel/ImpactFeel.cs
  - แก้: คัตซีนประกอบร่างก่อนเฟส Playing: รอบ 2 ปรับเฟรมหุ่นให้เต็มจอ ช็อตแรกนิ่ง กล้องพุ่งเข้าข้อต่อ ท่ายืนแขนปล่อยข้างตัว เสียง+ประกายไฟ+ฝุ่นจาก ImpactFeel กล้องโคจรกลับมุมเล่น
  - ตรวจ: 2026-11-11 Unity คอมไพล์ 0 error; Play ใน RobotArena จับภาพกล้องคัตซีน 3 รอบ; ยังไม่ได้ฟังเสียงจริง/เครื่องที่สอง
