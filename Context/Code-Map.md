# Code Map — อยากแก้อะไร เปิดที่ไหน

## แก้ตัวเลข (ไม่ต้องเปิดโค้ด)
แก้ใน Inspector เท่านั้น Unity ใช้ค่าที่เซฟไว้ในไฟล์พวกนี้ก่อนตัวเลขในโค้ด

| อยากแก้ | เปิดไฟล์นี้ใน Unity |
|---|---|
| เลือด ความเร็ว ดาเมจ ท่าพิเศษของบอส | `_Game/Prefabs/Monster/PandaKaiju` |
| ดาเมจหมัด/เตะ น้ำหนักตัว การเดินของหุ่น | `_Game/Prefabs/Robot/IKRobotRig` |
| แรงสั่น เสียง ฝุ่นตอนก้าวเท้า | `_Game/Resources/FootstepEffect` |
| หยุดภาพ จอสั่น เสียง ประกายไฟตอนโดนตี/กันหมัด | `_Game/Resources/HitEffect` |
| เสียงตอนฟาดอาวุธ | `_Game/Resources/SwingEffect` |
| ความแรงรวมของจอสั่นทั้งเกม | `_Game/Resources/CameraShake` |
| เวลา มุมกล้อง แรงสั่น เสียงของคัตซีนประกอบร่าง | `_Game/Resources/AssemblyCutsceneData` (ช่องที่มี ⚠ ต้องตรงกับคลิปจาก Blender) |
| แกนพลังงาน เซลล์ฮีล | ฉาก `RobotArena` → Boss Mode Rules |
| ท่าในร้านค้า | `_Game/Data/Shop/` |

## โค้ดอยู่หมวดไหน (`Assets/_Game/Scripts/`)
ไล่ถามจากบนลงล่าง ไม่เข้าข้อไหนเลยค่อยไป GameCore และห้ามวางไฟล์ลอยนอกโฟลเดอร์ย่อย

| โฟลเดอร์ | เป็นของ… | ข้างใน |
|---|---|---|
| `Robot/` | หุ่นที่ผู้เล่นคุม | Core (RobotIKControl, ragdoll, น้ำหนักตัว), Limb (เลือด หลุด/ต่อ), Arm, Leg, Weapon, Combat |
| `Monster/` | บอส | AI, Attack, Health, Movement, Effect, Common |
| `Ranger/` | คนขับหุ่น | Body, Suit, Lobby |
| `World/` | ของในฉาก | Arena, Weather, Building, Checkpoint, Portal, Lobby |
| `UI/` | ของบนจอ | Menu, Lobby, HUD, Shop, Settings |
| `GameCore/` | ระบบกลาง | Match, Lobby, Network, Damage, Cutscene, Camera, Audio, Input, Common |

`Prefabs/` และ `Art/` ใช้ชื่อหมวดชุดเดียวกัน ฉากที่เล่นจริงอยู่ใน `Scenes/`: Menu, Lobby, RobotArena, RobotArenaPVP

## `Assets/ตำนานบ้านดอย/`
ของที่ไม่ใช้แล้วแต่ไม่อยากลบ: หุ่นฟิสิกส์ตัวเก่า ไอเทมเก่า ฉากทดสอบ แก้ในนี้ไม่มีผลกับหุ่นที่เล่นอยู่
ยังลบทั้งโฟลเดอร์ไม่ได้ `Robot`, `RobotLimb`, `PlayerCam`, `LimbControlBinder`, `LimbSelection` ยังเรียกคลาสในนี้

## path เก่า → ใหม่ (สำหรับเควสที่เขียนก่อน 2026-12-22)
| เก่า | ใหม่ |
|---|---|
| `nok/BoneLimb/` | `_Game/Scripts/Robot/` (HUD → `UI/HUD/`, Sandstorm → `World/Weather/`) |
| `nok/Enemy/Scripts/`, `Scripts/Enemy/` | `Scripts/Monster/` |
| `Scripts/Match/` | `Scripts/GameCore/Match/` (MatchResultPanel, BossCoreView → `UI/HUD/`, SessionService → `GameCore/Network/`) |
| `Scripts/Lobby/` | `GameCore/Lobby/`, `UI/Lobby/`, `Ranger/Lobby/` |
| `Scripts/Combat/` | `GameCore/Damage/` |
| `Scripts/Cinematics/` | `GameCore/Cutscene/` |
| `Scripts/Pilot/`, `Pilot*` | `Scripts/Ranger/`, `Ranger*` (LobbyPilot → LobbyRanger) |
| `ImpactFeel`, `FeelConfig` | `FootstepEffect`, `HitEffect`, `SwingEffect`, `CameraShake`, `WorldSound` |
| `IKFeel`, `KaijuFeel` | `IKWeight`, `KaijuImpact` |
| `Scripts/Limbs/`, `Scripts/Items/` | `ตำนานบ้านดอย/หุ่นเก่า/Scripts/` |
| `Art/Shop/`, `Prefabs/Shop/` | `Art/UI/Shop/`, `Prefabs/UI/Shop/` |
| `Prefabs/Match/`, `Art/Cutscenes/` | `Prefabs/GameCore/Match/`, `Art/Cutscene/` |
| ฉาก `Scenes/new/-MenuNOk` | `Scenes/Menu` |
