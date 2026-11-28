# Edit Log

การแก้ไขล่าสุด 10 งาน (ใหม่สุดอยู่บน) งานละ 3 บรรทัด เขียนผ่าน `tools/context/log-edit.py` เท่านั้น ห้ามแก้มือ
รายการเก่ากว่าย้ายไป [archive/edit-log/](archive/edit-log/) อัตโนมัติ

<!-- entries: managed by tools/context/log-edit.py -->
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
- 2026-11-06 15:40 +07:00 · Q-20261106-turn-and-aim-assist · files: Assets/nok/BoneLimb/RobotIKControl.cs, Assets/nok/BoneLimb/IKFeel.cs, Assets/nok/BoneLimb/IKCombat.cs, Assets/_Game/Prefabs/Robot/IKRobotRig.prefab
  - แก้: ช่วยหัน/เล็งไม่เพิ่มปุ่ม: ก้าวหัน 40°/ก้าว ก้าวเฉียงถึง 135°, ลำตัวหันหาบอสใกล้ๆ เอง, หมัดเบี่ยงได้ 45° + ดูดเข้าเป้าในกรวย 35°
  - ตรวจ: 2026-11-06 Play RobotArena (reflection/สคริปต์): ก้าว 120° หัน 40°, หมัดดูดเมื่อไคจูในระยะต่อย, ตัวหันหาไคจู 90° ใน ~1.5 วิ (แรงกว่าตั้งใจ), คอมไพล์ 0 error; ยังไม่ได้ลองคนจริง
- 2026-11-06 15:10 +07:00 · Q-20261106-boss-hud-single-bar · files: Assets/nok/BoneLimb/UI/RobotArenaHud.cs, Assets/_Game/Scripts/Match/BossCoreView.cs
  - แก้: HUD โหมดบอส: ซ่อนการ์ดเลือดแขนขา 4 ใบ เหลือแถบ ROBOT ใหญ่แถบเดียว (แกนพลังงาน) + ท่อนสถานะแขนขา 4 ท่อนไม่มีตัวเลข; แถบ CORE เล็กเป็นแถบสำรองเฉพาะฉากไม่มี RobotArenaHud
  - ตรวจ: 2026-11-06 Play RobotArena (สคริปต์สั่งสถานะ) อัดจากกล้องเกม: ซ่อนการ์ด/แถบใหญ่/ท่อนสีตามสถานะ/แฟลช-เลขตอนโดน/ฮีลถูก คอมไพล์ 0 error; ยังไม่ได้ลอง PVP/คนจริง
- 2026-11-06 13:58 +07:00 · Q-20261106-boss-core-loop · files: Assets/_Game/Scripts/Match/BossModeRules.cs, Assets/_Game/Scripts/Match/BossCoreView.cs, Assets/_Game/Scripts/Robot/LimbHealth.cs, Assets/nok/Enemy/Scripts/Attacks/KaijuSpecials.cs, Assets/nok/BoneLimb/UI/RobotArenaHud.cs
  - แก้: โหมดบอส: แพ้เมื่อแกนพลังงานหมด, ปิดฟื้นเลือดเอง ฮีลด้วยเซลล์พลังงานที่บอสหล่น (มือแตะ = เก็บ), บอสถี่ขึ้นตามเฟส + ท่าพิเศษแรงขึ้น/หักแกน, HUD แถบ CORE
  - ตรวจ: 2026-11-06 Play RobotArena (ทีมจำลอง): ทีมเล่นดีชนะ 72 วิ แกน 87%, ทีมไม่ทำอะไรแพ้ 49 วิ, คอมไพล์ 0 error; ยังไม่ได้เล่นคนจริง/เครื่องที่สอง
- 2026-11-06 12:51 +07:00 · Q-20261105-kaiju-bear-hug · files: Assets/nok/Enemy/Scripts/Attacks/KaijuSpecials.cs, Assets/nok/BoneLimb/RobotIKControl.cs, Assets/_Game/Scripts/Robot/Robot.cs, Assets/nok/Enemy/Animations/Clips/Panda_BearHug.anim, Assets/nok/Enemy/Animations/Clips/Panda_HugStagger.anim, Assets/nok/Enemy/Animations/Controller/PandaKaiju.controller, Context/quests/Q-20261105-kaiju-bear-hug/, Context/quests/Q-20261105-kaiju-bear-hug/hug_slam.mp4, .claude/agents/anim-critic.md, Context/quests/Q-20261105-kaiju-bear-hug.md, Context/quests/Q-20261105-kaiju-bear-hug/hug_arms.mp4, Context/quests/Q-20261105-kaiju-bear-hug/hug_arms_sheet.png, Context/quests/Q-20261105-kaiju-bear-hug/hug_cam.mp4, Context/archive/quests/Q-20261104-kaiju-limb-rip.md, Context/archive/quests/Q-20261105-kaiju-bear-hug.md
  - แก้: ปิด Quest ไคจูกระชากแขน + ไคจูกอดยกขว้าง ย้ายเข้า archive ตามคำสั่งผู้ใช้
  - ตรวจ: 2026-11-06 board.py: Board ว่าง, ไม่มีลิงก์ relative ในสองไฟล์
- 2026-11-05 20:38 +07:00 · Q-20261104-kaiju-limb-rip · files: Assets/nok/Enemy/Scripts/Attacks/KaijuSpecials.cs, Assets/_Game/Scripts/Enemy/EnemyCombat.cs, Assets/_Game/Scripts/Robot/RobotLimb.cs, Assets/nok/BoneLimb/RobotIKControl.cs, Assets/nok/BoneLimb/IKDetach.cs, Assets/nok/Enemy/Animations/Clips/Panda_LimbRip.anim, Assets/nok/Enemy/Animations/Controller/PandaKaiju.controller, Context/quests/Q-20261104-kaiju-limb-rip.md, Context/quests/Q-20261104-kaiju-limb-rip/rip_clip.mp4, Assets/_Game/Scripts/Enemy/EnemyController.cs, Assets/_Game/Prefabs/Enemy/PandaKaiju.prefab, Assets/nok/Enemy/Animations/Clips/Panda_LimbRipL.anim
  - แก้: กล้องตอนโดนจับ: เห็นแนวดึงชัด เล็งแขนที่โดนดึง โค้งข้ามตอนเข้ามุม
  - ตรวจ: Play + อัดคลิปผ่าน MCP 2026-11-05
