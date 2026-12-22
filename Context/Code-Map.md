# Code Map — อยากแก้อะไร เปิดที่ไหน

## แก้ตัวเลข (ไม่ต้องเปิดโค้ด)
แก้ใน Inspector เท่านั้น Unity ใช้ค่าที่เซฟไว้ในไฟล์พวกนี้ก่อนตัวเลขในโค้ด

| อยากแก้ | เปิดไฟล์นี้ใน `Assets/_Game/` |
|---|---|
| เลือด ความเร็ว ดาเมจ ท่าพิเศษของบอส | `Monster/Prefabs/PandaKaiju` |
| ดาเมจหมัด/เตะ น้ำหนักตัว การเดินของหุ่น | `Robot/Prefabs/IKRobotRig` |
| แรงสั่น เสียง ฝุ่นตอนก้าวเท้า | `Robot/Resources/FootstepEffect` |
| หยุดภาพ จอสั่น เสียง ประกายไฟตอนโดนตี/กันหมัด | `Robot/Resources/HitEffect` |
| เสียงตอนฟาดอาวุธ | `Robot/Resources/SwingEffect` |
| ความแรงรวมของจอสั่นทั้งเกม | `GameCore/Resources/CameraShake` |
| เวลา มุมกล้อง แรงสั่น เสียงของคัตซีนประกอบร่าง | `GameCore/Resources/AssemblyCutsceneData` (ช่องที่มี ⚠ ต้องตรงกับคลิปจาก Blender) |
| แกนพลังงาน เซลล์ฮีล | ฉาก `RobotArena` → Boss Mode Rules |
| ท่าในร้านค้า | `UI/Data/Shop/` |

## ของทุกอย่างอยู่หมวดไหน (`Assets/_Game/`)
แยกตามเจ้าของ ไม่ใช่ตามชนิดไฟล์ เปิด `Monster/` แล้วเจอทุกอย่างของบอส ในแต่ละหมวดมีเท่าที่ใช้:
`Scripts/` โค้ด · `Prefabs/` · `Art/` โมเดล ท่า ภาพ · `VFX/` เอฟเฟกต์ · `Audio/` เสียง · `Resources/` ไฟล์ค่าปรับแต่ง · `Editor/` เครื่องมือใน Unity

สร้างไฟล์ใหม่ให้ไล่ถามจากบนลงล่าง ถ้าหลายหมวดใช้ร่วมกันค่อยไป GameCore

| โฟลเดอร์ | เป็นของ… | ใน Scripts/ มี |
|---|---|---|
| `Robot/` | หุ่นที่ผู้เล่นคุม | Core (RobotIKControl, ragdoll, น้ำหนักตัว), Limb (เลือด หลุด/ต่อ), Arm, Leg, Weapon, Combat |
| `Monster/` | บอส | AI, Attack, Health, Movement, Effect, Common |
| `Ranger/` | คนขับหุ่น | Body, Suit, Lobby |
| `World/` | ของในฉาก | Arena, Weather, Building, Checkpoint, Portal, Lobby |
| `UI/` | ของบนจอ | Menu, Lobby, HUD, Shop, Settings |
| `GameCore/` | ระบบกลาง | Match, Lobby, Network, Damage, Cutscene, Camera, Audio, Input, Common |

ฉากที่เล่นจริงอยู่ใน `Scenes/`: Menu, Lobby, RobotArena, RobotArenaPVP

## โฟลเดอร์อื่นใน `Assets/`
- `AssetPacks/` แพ็กสำเร็จรูปจาก Asset Store หยิบมาใช้ได้ แต่ไม่ต้องแก้ข้างใน: `Map/` เมือง ท้องฟ้า shader, `VFX/` เอฟเฟกต์, `Hierarchy Designer/`
- `Settings/`, `Plugins/`, `Resources/`, `TextMesh Pro/`, `DefaultNetworkPrefabs` ของ Unity และปลั๊กอิน ไม่ต้องยุ่ง

## `Assets/ตำนานบ้านดอย/`
ของที่ไม่ใช้แล้วแต่ไม่อยากลบ: หุ่นฟิสิกส์ตัวเก่า ไอเทมเก่า ฉากทดสอบ แก้ในนี้ไม่มีผลกับหุ่นที่เล่นอยู่
ยังลบทั้งโฟลเดอร์ไม่ได้ `Robot`, `RobotLimb`, `PlayerCam`, `LimbControlBinder`, `LimbSelection` ยังเรียกคลาสในนี้

## path เก่า → ใหม่ (สำหรับเควสที่เขียนก่อน 2026-12-22)
| เก่า | ใหม่ |
|---|---|
| `nok/BoneLimb/` | `Robot/Scripts/` (HUD → `UI/Scripts/HUD/`, Sandstorm → `World/Scripts/Weather/`) |
| `nok/Enemy/Scripts/`, `Scripts/Enemy/` | `Monster/Scripts/` |
| `Scripts/Match/` | `GameCore/Scripts/Match/` (MatchResultPanel, BossCoreView → `UI/Scripts/HUD/`, SessionService → `GameCore/Scripts/Network/`) |
| `Scripts/Lobby/` | `GameCore/Scripts/Lobby/`, `UI/Scripts/Lobby/`, `Ranger/Scripts/Lobby/` |
| `Scripts/Combat/` | `GameCore/Scripts/Damage/` |
| `Scripts/Cinematics/` | `GameCore/Scripts/Cutscene/` |
| `Scripts/Pilot/`, `Pilot*` | `Ranger/Scripts/`, `Ranger*` (LobbyPilot → LobbyRanger) |
| `ImpactFeel`, `FeelConfig` | `FootstepEffect`, `HitEffect`, `SwingEffect`, `CameraShake`, `WorldSound` |
| `IKFeel`, `KaijuFeel` | `IKWeight`, `KaijuImpact` |
| `Scripts/Limbs/`, `Scripts/Items/` | `ตำนานบ้านดอย/หุ่นเก่า/Scripts/` |
| `Art/Shop/`, `Prefabs/Shop/`, `Data/Shop/` | `UI/Art/Shop/`, `UI/Prefabs/Shop/`, `UI/Data/Shop/` |
| `Prefabs/Match/`, `Art/Cutscenes/` | `GameCore/Prefabs/Match/`, `GameCore/Cutscene/` |
| ฉาก `Scenes/new/-MenuNOk` | `Scenes/Menu` |
| `_Game/Editor/` | `Editor/` ในหมวดเจ้าของ ของกลางและ Tests อยู่ `GameCore/Editor/` |
| `Assets/map/`, `Assets/VFX/` | `Assets/AssetPacks/Map/`, `Assets/AssetPacks/VFX/` |
