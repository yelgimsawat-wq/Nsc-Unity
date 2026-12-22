using System;
using UnityEngine;

namespace Nsc.Cinematics
{
    /// <summary>
    /// ค่าทั้งหมดของคัตซีนประกอบร่าง — ปรับที่ Resources/AssemblyCutsceneData โดยไม่ต้องแก้โค้ด
    /// เวลาทุกช่องเป็นวินาทีของคลิป (เวลาจริง = เวลาคลิป / speed) | ระยะทุกช่องเป็นเท่าของความสูงหุ่น
    /// แขนขาเรียงตาม LimbSlot: แขนซ้าย แขนขวา ขาซ้าย ขาขวา
    /// </summary>
    [CreateAssetMenu(menuName = "NSC/AssemblyCutsceneData", fileName = "AssemblyCutsceneData")]
    public class AssemblyCutsceneData : SharedSettings<AssemblyCutsceneData>
    {
        /// <summary>มุมกล้องหนึ่งช็อต เลื่อนจาก from ไป to ระหว่างช็อต — X = ขวาของหุ่น, Y = ขึ้น, Z = หน้าหุ่น</summary>
        [Serializable]
        public struct Shot
        {
            public Vector3 from, to;
            [Tooltip("กล้องมองที่ความสูงเท่านี้ของตัวหุ่น (0 = พื้น, 1 = ยอดหัว) ตอนเริ่ม / ตอนจบช็อต")]
            public float lookFrom, lookTo;

            public Shot(Vector3 from, Vector3 to, float lookFrom, float lookTo)
            {
                this.from = from; this.to = to; this.lookFrom = lookFrom; this.lookTo = lookTo;
            }
        }

        [Header("ท่าและความเร็ว")]
        [Tooltip("ท่าทั้งตัวจาก Blender (RobotLanding.fbx) — ว่าง = ข้ามคัตซีน")]
        public AnimationClip clip;
        [Tooltip("ความเร็วเล่นทั้งคัตซีน — 1 เร็วเกินจนดูไม่ทัน")]
        [Range(0.2f, 2f)] public float speed = 0.82f;
        [Tooltip("ความยาวทั้งคัตซีน")]
        public float length = 9.1f;

        [Header("ประกอบร่างกลางอากาศ")]
        [Tooltip("⚠ เวลาที่ชิ้นเสียบเข้าล็อก ต้องตรงกับเฟรมที่ตัวสะบัดในคลิป (30/54/78/96) — แก้ช่องนี้ต้องแก้คลิปใน Blender ด้วย")]
        public float[] snap = { 1f, 1.8f, 2.6f, 3.2f };
        [Tooltip("เวลาที่กล้องพุ่งไปหาชิ้นนั้น")]
        public float[] cutStart = { 0.7f, 1.5f, 2.3f, 2.95f };
        [Tooltip("ชิ้นส่วนใช้เวลาพุ่งเข้าหาตัวนานเท่านี้")]
        public float pullTime = 1f;
        public float pullShake = 0.35f;
        [Tooltip("แรงกระแทกตอนเสียบเข้าล็อก (เทียบดาเมจของ HitEffect — ตั้งแต่ 30 = หนัก)")]
        public float reattachImpact = 45f;
        [Tooltip("ชิ้นเด้งใหญ่ขึ้นตอนเสียบ (สัดส่วน) แล้วยุบกลับใน seatTime วิ")]
        public float seatPunch = 0.12f;
        public float seatTime = 0.25f;
        [Tooltip("ตัวร่วงลงช้าๆ ระหว่างประกอบ (เท่าความสูงหุ่นต่อวินาที)")]
        public float fallSpeed = 0.6f;
        [Tooltip("⚠ เวลาที่คลิปเริ่มดิ่งเร็ว — ต้องตรงกับคลิป")]
        public float fallUntil = 3.75f;
        [Tooltip("⚠ ครบร่าง ทิ้งตัวดิ่ง — ต้องตรงกับคลิป")]
        public float complete = 3.5f;

        [Header("ลงพื้น (landAt, riseAt, cut... นับจาก landStart)")]
        [Tooltip("⚠ เริ่มท่าลงพื้น — ต้องตรงกับคลิป")]
        public float landStart = 4.2f;
        [Tooltip("⚠ หมัดถึงพื้น — ต้องตรงกับคลิป")]
        public float landAt = 0.87f;
        [Tooltip("⚠ เริ่มลุก — ต้องตรงกับคลิป")]
        public float riseAt = 2.35f;
        [Tooltip("ตัดกล้องไปช็อตกระแทก / ช็อตเงยหน้า")]
        public float cutImpact = 0.55f, cutHero = 1.55f;
        [Tooltip("จอสั่นช่วงลงพื้นแรงกว่าในเกมกี่เท่า")]
        public float landShake = 2.2f;
        [Tooltip("พื้นสะเทือนหลังกระแทก: แรง / นานกี่วินาที / ซูมแวบ (องศา)")]
        public float impactShake = 1.5f, impactShakeDuration = 1.8f, impactFovKick = 8f;
        [Tooltip("จอสั่นตอนยันตัวลุก: แรง / นานกี่วินาที")]
        public float riseShake = 0.6f, riseShakeDuration = 0.6f;

        [Header("กล้อง")]
        public float fov = 40f;
        [Tooltip("เวลาที่กล้องพุ่งจากมุมก่อนหน้าไปถึงจุดเชื่อม")]
        public float whip = 0.22f;
        [Tooltip("เริ่มเลื่อนกล้องกลับไปมุมเล่น")]
        public float cameraReturn = 7.4f;
        [Tooltip("เปิดเรื่อง: ระยะจากกลางอก (มองที่อกเสมอ)")]
        public Vector3 openFrom = new Vector3(0.25f, -0.65f, 1.35f), openTo = new Vector3(0.25f, -0.65f, 1.15f);
        [Tooltip("ช็อตชิ้นส่วน: ทิศของกล้อง (X = ฝั่งของชิ้นนั้น) และระยะตอนเริ่ม / ตอนจบ")]
        public Vector3 jointDirection = new Vector3(0.55f, -0.4f, 1f);
        public float jointFar = 1.15f, jointNear = 0.95f;
        [Tooltip("กล้องเอียงสลับซ้ายขวา (องศา) และสะบัดเพิ่มตอนกระแทก")]
        public float jointTilt = 8f, jointHitTilt = 3f;
        [Tooltip("ทิ้งตัวดิ่ง: ระยะจากกลางอก และมองต่ำกว่าอกเท่าไหร่")]
        public Vector3 dive = new Vector3(0.35f, 1.1f, -0.9f);
        public float diveLookDown = 0.5f;
        [Tooltip("มองหุ่นดิ่งลงมา (กล้องตามตัวหุ่น ไม่ใช้ look)")]
        public Shot landing = new Shot(new Vector3(0.35f, 0.08f, 0.9f), new Vector3(0.35f, 0.08f, 0.9f), 0f, 0f);
        public Shot impact = new Shot(new Vector3(1.5f, 0.2f, 0.45f), new Vector3(1.5f, 0.2f, 0.45f), 0.3f, 0.3f);
        public Shot hero = new Shot(new Vector3(-0.3f, 0.16f, 1.35f), new Vector3(-0.3f, 0.16f, 1.1f), 0.36f, 0.36f);
        public Shot rise = new Shot(new Vector3(-0.3f, 0.16f, 1.1f), new Vector3(0.4f, 0.3f, 1.5f), 0.36f, 0.55f);

        [Header("เสียง")]
        [Tooltip("ลมตอนดิ่งจากฟ้า — วนลูป")]
        public AudioClip wind;
        [Tooltip("พื้นสะเทือน/หินร่วงหลังกระแทกพื้น — จางลงเองใน ~2 วิ")]
        public AudioClip rumble;
        [Tooltip("ลดเสียงรวมระหว่างคัตซีน — เสียงหลายชั้นตอนลงพื้นรวมกันสูงสุด ~1.8 เท่า ไม่ลดแล้วแตก")]
        [Range(0f, 1f)] public float headroom = 0.5f;
        [Tooltip("เงียบสนิทก่อนกระแทกพื้น (วินาที)")]
        public float hush = 0.15f;
    }
}
