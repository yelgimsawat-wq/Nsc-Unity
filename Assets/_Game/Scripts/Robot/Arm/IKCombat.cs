using System;
using Nsc.GameCore;
using UnityEngine;

namespace Nsc.BoneLimb
{
    /// <summary>
    /// โหมดต่อสู้ของแขน IK (ยกมาจากหุ่นฟิสิกส์ใน TestItem): ท่าการ์ด, เล็งด้วยเคอร์เซอร์, ชาร์จหมัด, ลำตัวบิดตามหมัด
    /// ปิดทั้งหมด (pointAndClick/idleGuard = false) = แขนทำงานแบบเดิมของ <see cref="RobotIKControl"/>
    /// ทุกอย่างคำนวณจากเป้าในแกนตัวหุ่น จึงไม่ต้องซิงก์เพิ่ม — เครื่องอื่นเห็นหมัดจากเป้าที่ซิงก์อยู่แล้ว
    /// </summary>
    [Serializable]
    public class IKCombat
    {
        [Tooltip("เปิด = แขนอยู่ท่าการ์ด เคอร์เซอร์เล็งเป้า คลิกซ้ายค้าง = ชาร์จ ปล่อย = ต่อย | ปิด = มือตามเคอร์เซอร์แบบเดิม")]
        public bool pointAndClick;
        [Tooltip("แขนที่ไม่มีคนคุมยกการ์ดเอง")]
        public bool idleGuard;
        [Tooltip("ท่าการ์ด: มือเทียบไหล่ เป็นสัดส่วนความยาวแขน (x ลบ = เข้าหาลำตัว, y = บน, z = หน้า)")]
        public Vector3 guard = new Vector3(-0.25f, 0.18f, 0.42f);
        [Tooltip("ทิศศอกตอนคุมแบบต่อสู้ (แกนตัวหุ่น, x = ออกนอกตัว) — ศอกชี้ลงหุบเข้าแบบนักมวย | ศูนย์ = ทิศเดิมของ IK")]
        public Vector3 elbowPole = new Vector3(0.35f, -1f, -0.2f);
        [Tooltip("เปิด = หมัดพุ่งตรงไปหน้าจากท่าการ์ด (แนวลึกอย่างเดียว) | ปิด = พุ่งไปทางที่เคอร์เซอร์เล็ง")]
        public bool straightPunch;
        [Tooltip("หมัดตรงเบี่ยงไปทางที่เคอร์เซอร์เล็งได้ไม่เกินกี่องศา (ซ้าย-ขวา/บน-ล่าง) | 0 = ตรงไปหน้าอย่างเดียว")]
        public float aimCone = 45f;

        [Header("หมัด")]
        public float chargeTime = 0.8f;
        [Tooltip("ชาร์จเต็มแล้วค้างเกินนี้ (วินาที) ต่อยออกเอง")]
        public float autoFire = 2f;
        [Tooltip("ชาร์จเต็ม ง้างมือถอยจากเป้ากี่ส่วนของแขน")]
        public float windup = 0.25f;
        [Tooltip("เวลามือพุ่งถึงเป้า (วินาที): x = แตะ, y = ชาร์จเต็ม")]
        public Vector2 thrustTime = new Vector2(0.3f, 0.15f);
        [Tooltip("หมัดพุ่งไปไกลกี่เท่าของความยาวแขนตามทิศที่เล็ง — เกิน 1 = แขนเหยียดสุดเสมอ ทะลุเป้าไป")]
        public float punchReach = 1.15f;
        [Tooltip("ค้างที่ปลายหมัดก่อนดึงกลับ")]
        public float holdTime = 0.12f;
        public float recoverTime = 0.4f;

        [Header("หมัดหลายแบบ (ชาร์จน้อย = อัปเปอร์คัต | ชาร์จมาก ต่อยเป็นจังหวะ = ตรง ↔ ฮุก)")]
        [Tooltip("เปิด = หมัดเปลี่ยนแบบ | ปิด = หมัดตรงทุกครั้งแบบเดิม")]
        public bool varyPunches = true;
        [Tooltip("ปล่อยหมัดตอนชาร์จยังไม่ถึงสัดส่วนนี้ (0..1 ของ chargeTime) = อัปเปอร์คัต หมัดระยะประชิด")]
        [Range(0f, 1f)] public float uppercutCharge = 0.3f;
        [Tooltip("อัปเปอร์คัต: ยื่นได้ไกลสุดกี่เท่าของแขน — แขนงอ ไม่ยืดมากแบบหมัดอื่น")]
        public float uppercutReach = 0.65f;
        [Tooltip("ชาร์จมากแล้วต่อยหมัดใหม่ภายในกี่วินาทีหลังหมัดก่อนถึงปลาย = สลับ ตรง ↔ ฮุก เกินนี้ = เริ่มที่หมัดตรงใหม่")]
        public float chainWindow = 1f;
        [Tooltip("กดรัว: คลิกห่างจากคลิกก่อนน้อยกว่านี้ (วินาที) = หมัดตรงเสมอ (ไม่เป็นอัปเปอร์คัตแม้ชาร์จน้อย)")]
        public float mashGap = 0.3f;
        [Tooltip("เล็งต่ำกว่าแนวไหล่เกินนี้ (ค่า y ของทิศเล็ง −1..0 — −0.35 ≈ ก้ม 20°) = หมัดตรงพุ่งไปจุดที่เล็งพอดี ไม่เบนเข้ากรวย aimCone และไม่เป็นฮุก/อัปเปอร์คัต")]
        public float downAimY = -0.35f;
        [Tooltip("ฮุก: ง้างมือไปไว้ตรงไหนเทียบท่าการ์ด (สัดส่วนแขน x = ออกนอกตัว, y = บน, z = หน้า)")]
        public Vector3 hookCock = new Vector3(0.45f, 0.05f, -0.2f);
        [Tooltip("ฮุก: วงเหวี่ยงกว้างกี่ส่วนของแขน — หมัดเข้าเป้าแบบกวาดจากด้านข้าง (ทิศตอนปะทะ = ขวาง ไม่ใช่พุ่งตรง)")]
        public float hookArc = 0.6f;
        [Tooltip("ฮุก: ใช้เวลาเหวี่ยงนานกว่าหมัดตรงกี่เท่า (มาก = ช้า หนัก)")]
        public float hookTimeScale = 1.4f;
        [Tooltip("อัปเปอร์คัต: วงงัดขึ้นลึกกี่ส่วนของแขน — มือจุ่มลงก่อนแล้วพุ่งขึ้นเข้าเป้า (ทิศตอนปะทะ = ขึ้น)")]
        public float uppercutArc = 0.8f;
        [Tooltip("อัปเปอร์คัต: ใช้เวลานานกว่าหมัดตรงกี่เท่า — ต้องมีเวลาจุ่มหมัดลงก่อนงัด")]
        public float uppercutTimeScale = 1.5f;
        [Tooltip("ฮุก: ปลายหมัดไปจบที่จุดที่เล็ง แต่ยื่นได้ไกลสุดกี่เท่าของแขน (หมัดตรงเหยียดทะลุถึง punchReach)")]
        public float bentReach = 1f;
        [Tooltip("ฮุก: ลำตัวบิดมากกว่าหมัดตรงกี่เท่า")]
        public float hookTwist = 1.6f;

        [Header("ลำตัวตามหมัด (องศาตอนแขนเหยียดสุด)")]
        public float twist = 25f;
        public float lean = 8f;
        [Tooltip("ตัวพุ่งไปหน้ากี่หน่วยตอนแขนเหยียดสุด (ภาพเท่านั้น — เท้าอยู่ที่เดิม)")]
        public float lunge;
        public float bodySmoothing = 10f;

        [Header("น้ำหนักมือ")]
        [Tooltip("มือไหลตามท่าด้วยสปริง (Hz) — ต่ำ = มือหนัก ตามช้า เลยเป้านิดแล้วกลับ | 0 = มือไปตรงท่าทันที")]
        public float handFrequency;
        [Range(0.1f, 1f)] public float handDamping = 0.6f;

        public enum State { Guard, Charging, Punching, Recovering }
        /// <summary>แบบหมัด: ตรง / ฮุก (เหวี่ยงจากด้านข้าง) / อัปเปอร์คัต (งัดขึ้นจากด้านล่าง)</summary>
        public enum Style { Straight, Hook, Uppercut }

        /// <summary>สถานะหมัดของแขนหนึ่งข้าง (ไม่ซิงก์ — เฉพาะเครื่องที่คุมแขนนั้น)</summary>
        public class Arm
        {
            public State state;
            public float t, charge;
            public Vector3 from, dir;  // แกนตัวหุ่น: จุดเริ่มหมัด (ตอนดึงกลับ = ระยะจากไหล่), ทิศหมัด
            public Vector3 shoulder;   // ไหล่ตอนท่าตั้งต้น ในแกนตัวหุ่น — ไม่ขยับตามลำตัวบิด ท่าการ์ดจึงนิ่ง
            public Vector3 desired;    // ท่าที่ตรรกะหมัดอยากให้มืออยู่ (แกนตัวหุ่น) — มือจริงไหลตามด้วยสปริง
            public Vector3 world, velocity; // มือจริงในโลก — สปริงในโลกทำให้มือตามตัวช้าตอนตัวขยับ (มีแรงเฉื่อย)
            public bool hit;           // หมัดนี้โดนของไปแล้ว (เล่นเอฟเฟกต์ครั้งเดียว)
            public bool local;         // เครื่องนี้เดินท่าแขนนี้เอง (คุมอยู่/ยกการ์ดเอง) — ใช้ drive แทนการเดาจากเป้า
            public float drive;        // จังหวะหมัด -1 (ง้างสุด) .. 0 (การ์ด) .. 1 (เหยียดสุด) — ลำตัวบิดตามค่านี้
            public Style style;        // แบบของหมัดที่กำลังง้าง/ต่อย
            public Style chain, prevChain; // ลำดับหมัดชาร์จมาก ตรง ↔ ฮุก (อัปเปอร์คัตไม่นับ — ออกอัปเปอร์คัตแล้วคืนลำดับเดิม)
            public Vector3 aimRel;     // จุดที่เล็งตอนปล่อยหมัด เทียบไหล่ (แกนตัวหุ่น) — ฮุก/อัปเปอร์คัตวิ่งวงไปจบตรงนี้
            public float lastPunchTime = -100f; // เวลาที่หมัดก่อนถึงปลาย — ใช้นับจังหวะไล่แบบหมัด
            public float lastPress = -100f, pressGap = 100f; // คลิกล่าสุด + ระยะห่างจากคลิกก่อน (นับทุกคลิก แม้ตอนหมัดยังไม่จบ)
            public bool wasHeld;
        }

        public bool Enabled => pointAndClick || idleGuard;

        /// <summary>ลำตัวบิด/โน้มตอนนี้ (แกนตัวหุ่น) — ตั้งจาก RobotIKControl ทุกเฟรม ท่าการ์ดหมุนตามลำตัว มือไม่ค้างกลางอากาศตอนตัวบิด</summary>
        [NonSerialized] public Quaternion torsoTurn = Quaternion.identity;

        public float Charge01(Arm a) => a.state == State.Charging ? Mathf.Clamp01(a.t / chargeTime) : a.charge;

        private static Vector3 Shoulder(IKLimb arm, Transform body) => body.InverseTransformPoint(arm.root.position);

        /// <summary>ท่าการ์ดในแกนตัวหุ่น: จากไหล่จริงตอนนี้ (ขยับตามตัวพุ่ง/บิด) + ระยะการ์ดที่หมุนตามลำตัว</summary>
        public Vector3 GuardLocal(IKLimb arm, Arm a, Transform body) =>
            Shoulder(arm, body) + torsoTurn * (new Vector3(guard.x * arm.Side, guard.y, guard.z) * arm.Reach);

        /// <summary>แขนที่ผู้เล่นคุม: การ์ด → (ค้าง) ง้าง → (ปล่อย) พุ่งไปที่ aim → ค้าง → ดึงกลับการ์ด</summary>
        public void Drive(IKLimb arm, Arm a, Transform body, Vector3 aim, bool held, float follow, float dt)
        {
            if (a.state == State.Punching && CameraShake.IsFrozen) return; // หยุดภาพตอนหมัดโดน: กำปั้นค้างที่จุดปะทะ
            Vector3 guardPos = GuardLocal(arm, a, body);
            float smooth = 1f - Mathf.Exp(-follow * dt);
            a.t += dt;
            if (held && !a.wasHeld) { a.pressGap = Time.time - a.lastPress; a.lastPress = Time.time; } // จับจังหวะคลิก (กดรัว = ถี่)
            a.wasHeld = held;
            switch (a.state)
            {
                case State.Guard:
                    a.desired = Vector3.Lerp(a.desired, guardPos, smooth);
                    a.drive = 0f;
                    if (held) BeginCharge(a);
                    break;

                case State.Charging:
                    Vector3 away = straightPunch ? -StraightDir(arm, a, body, aim) : -(body.InverseTransformPoint(aim) - a.shoulder).normalized;
                    // ฮุก = กางมือออกข้าง — เริ่มง้างหลังพ้นช่วงอัปเปอร์คัต (ปล่อยก่อนนั้น = อัปเปอร์คัต มือยังอยู่หน้าตัว)
                    float upTime = varyPunches ? uppercutCharge * chargeTime : 0f;
                    Vector3 cock = a.style == Style.Hook ? StyleOffset(arm, hookCock) * Mathf.Clamp01((a.t - upTime) / 0.12f) : Vector3.zero;
                    a.desired = Vector3.Lerp(a.desired, guardPos + cock + away * (windup * Charge01(a) * arm.Reach), smooth);
                    a.drive = -Charge01(a);
                    if (!held || a.t >= chargeTime + autoFire) Fire(arm, a, body, aim);
                    break;

                case State.Punching:
                    float d = Mathf.Lerp(thrustTime.x, thrustTime.y, a.charge) * (a.style == Style.Hook ? hookTimeScale : a.style == Style.Uppercut ? uppercutTimeScale : 1f);
                    float k = 1f - Mathf.Clamp01(a.t / d);
                    // ปลายหมัดนับจากไหล่ที่ขยับอยู่จริง — ตัวพุ่ง/บิดตามหมัดแล้วแขนยังเหยียดสุด ไม่งอเพราะไหล่ไล่ทันเป้า
                    float e = 1f - k * k; // ออกตัวแรง ชะลอตอนถึง
                    if (a.style == Style.Straight)
                    {
                        Vector3 to = Shoulder(arm, body) + a.dir * (arm.Reach * punchReach);
                        a.desired = Vector3.LerpUnclamped(a.from, to, e);
                    }
                    else
                    {
                        // ฮุก/อัปเปอร์คัตแบบนักมวย: แขนงอค้าง หมัดวิ่งเป็นวง (เส้นโค้ง Bézier) จุดคุมวางข้างตัว/ใต้เป้า
                        // = ทิศหมัดตอนถึงเป้าคือกวาดเข้าจากด้านข้าง / พุ่งขึ้นจากข้างล่าง ตลอดทางไม่กลายเป็นหมัดตรง
                        // ปลายหมัด = จุดที่เล็งจริง (ทะลุเข้าไปนิดให้กำปั้นชนแน่) แต่ไม่เกินระยะแขนงอ
                        float dist = Mathf.Min(a.aimRel.magnitude + 0.1f * arm.Reach,
                                               arm.Reach * (a.style == Style.Uppercut ? uppercutReach : bentReach)); // อัปเปอร์คัตแขนงอ ยื่นสั้น
                        Vector3 to = Shoulder(arm, body) + (a.aimRel.sqrMagnitude > 0.0001f ? a.aimRel.normalized : a.dir) * dist;
                        if (a.style == Style.Hook)
                        {
                            Vector3 c = to + StyleOffset(arm, new Vector3(hookArc, 0f, -0.1f));
                            float u = 1f - e;
                            a.desired = u * u * a.from + 2f * u * e * c + e * e * to;
                        }
                        else
                        {
                            // อัปเปอร์คัต: เอาหมัดลงไปข้างล่างก่อน แล้วงัดขึ้นเข้าเป้า (Bézier 3 จุดคุม: ใต้มือเริ่ม → ใต้เป้า)
                            // เดินเวลาแบบนุ่มหัวท้าย ให้เห็นจังหวะจุ่มลงชัด (ไม่พุ่งออกทันทีแบบหมัดตรง)
                            float s = Mathf.SmoothStep(0f, 1f, 1f - k);
                            Vector3 down = StyleOffset(arm, new Vector3(0f, -uppercutArc, 0f));
                            Vector3 p1 = a.from + down, p2 = to + down * 0.8f;
                            float v = 1f - s;
                            a.desired = v * v * v * a.from + 3f * v * v * s * p1 + 3f * v * s * s * p2 + s * s * s * to;
                        }
                    }
                    a.drive = Mathf.Lerp(a.drive, 1f, e);
                    if (a.t >= d + holdTime)
                    {
                        a.from = a.desired - Shoulder(arm, body);
                        a.lastPunchTime = Time.time;
                        Enter(a, State.Recovering);
                    }
                    break;

                case State.Recovering:
                    float r = Mathf.Clamp01(a.t / recoverTime);
                    // ดึงกลับตรงๆ เทียบไหล่ที่ขยับอยู่ (ไม่กวาดเข้ากลางตัวตอนลำตัวหมุนกลับ) หนักๆ แล้วนิ่ง
                    Vector3 sh = Shoulder(arm, body);
                    a.desired = sh + Vector3.Lerp(a.from, guardPos - sh, r * r * (3f - 2f * r));
                    a.drive = 1f - r * r * (3f - 2f * r);
                    if (r >= 1f) Enter(a, State.Guard); // ต้องดึงกลับถึงการ์ดก่อน ถึงต่อยหมัดใหม่ได้
                    break;
            }
            a.local = true;
            Settle(arm, a, body, dt);
        }

        /// <summary>แขนที่ไม่มีคนคุม: ไหลกลับท่าการ์ด</summary>
        public void Idle(IKLimb arm, Arm a, Transform body, float follow, float dt)
        {
            a.state = State.Guard;
            a.local = true;
            a.drive = 0f;
            a.desired = Vector3.Lerp(a.desired, GuardLocal(arm, a, body), 1f - Mathf.Exp(-follow * dt));
            Settle(arm, a, body, dt);
        }

        /// <summary>แขนที่เครื่องอื่นคุม: จำท่าปัจจุบันไว้ ตอนได้คุมคืนมือจะไม่กระโดดไปท่าเก่า</summary>
        public void Release(IKLimb arm, Arm a)
        {
            a.state = State.Guard;
            a.desired = arm.target.localPosition;
            a.world = arm.target.position;
            a.velocity = Vector3.zero;
            a.local = false;
        }

        // มือจริงตามท่าที่ต้องการ: สปริงในโลก (ตัวขยับแล้วมือตามช้า เลยนิดแล้วกลับ) | ตอนพุ่งหมัด = ตรงทันที ให้เหยียดสุดแบบรุนแรง
        private void Settle(IKLimb arm, Arm a, Transform body, float dt)
        {
            if (handFrequency <= 0f || a.state == State.Punching)
            {
                arm.target.localPosition = a.desired;
                a.world = arm.target.position;
                a.velocity = Vector3.zero;
                return;
            }
            IKWeight.Spring(ref a.world, ref a.velocity, body.TransformPoint(a.desired), handFrequency, handDamping, dt);
            arm.target.position = a.world;
        }

        /// <summary>
        /// ลำตัวบิด/โน้มตามแขนที่ยื่นออกจากท่าการ์ด (x = บิดรอบแกนตั้ง, y = โน้มไปหน้า, z = ตัวพุ่งไปหน้า)
        /// ดูจากเป้าเท่านั้น — ง้าง = ไหล่ข้างนั้นถอยหลัง, ต่อย = ไหล่ข้างนั้นพุ่งไปหน้า
        /// </summary>
        public Vector3 BodyPose(IKLimb[] limbs, Arm[] arms)
        {
            float yaw = 0f, pitch = 0f, reach = 0f;
            for (int i = 0; i < limbs.Length; i++)
            {
                if (arms[i] == null) continue;
                // วัดจากการ์ดท่าตั้งต้น ไม่ใช่การ์ดที่หมุนตามลำตัว — ไม่งั้นลำตัวบิดย้อนป้อนกลับมาเอง หมุนช้ากว่าหมัด
                float gz = arms[i].shoulder.z + guard.z * limbs[i].Reach;
                float ext = arms[i].local ? arms[i].drive : Mathf.Clamp((limbs[i].target.localPosition.z - gz) / (limbs[i].Reach * (1f - guard.z)), -1f, 1f);
                yaw -= limbs[i].Side * ext * twist * (arms[i].local && arms[i].style == Style.Hook ? hookTwist : 1f);
                pitch = Mathf.Max(pitch, ext * lean);
                reach = Mathf.Max(reach, ext);
            }
            return new Vector3(yaw, pitch, reach * lunge);
        }

        private void Fire(IKLimb arm, Arm a, Transform body, Vector3 aim)
        {
            a.charge = Charge01(a);
            a.hit = false;
            a.from = a.desired;
            a.aimRel = body.InverseTransformPoint(aim) - Shoulder(arm, body);
            // เล็งลงต่ำ = หมัดตรงพุ่งตรงไปจุดเล็ง (ฮุก/อัปเปอร์คัตวาดวงตามแนวพื้น พอเป้าอยู่ต่ำวงจะเบี้ยว)
            bool aimDown = a.aimRel.sqrMagnitude > 0.0001f && a.aimRel.normalized.y < downAimY;
            if (aimDown) a.style = Style.Straight;
            // ชาร์จน้อย (แตะสั้นๆ แต่ไม่ใช่กดรัว) = อัปเปอร์คัต หมัดระยะประชิด แขนงอ
            else if (varyPunches && a.pressGap >= mashGap && a.charge < uppercutCharge)
            {
                a.style = Style.Uppercut;
                a.chain = a.prevChain;
            }
            // จำกัดเทียบไหล่ท่าตั้งต้น ไม่ใช่ไหล่ที่บิดถอยตอนง้าง — ไม่งั้นหมัดชาร์จเต็มยื่นสั้นกว่าหมัดแตะ
            if (aimDown) a.dir = a.aimRel.normalized;
            else if (straightPunch) a.dir = StraightDir(arm, a, body, aim);
            else
            {
                Vector3 shift = arm.root.position - body.TransformPoint(a.shoulder);
                a.dir = (body.InverseTransformPoint(arm.Limits.Limit(arm, body.rotation, aim + shift) - shift) - a.shoulder).normalized;
            }
            Enter(a, State.Punching);
        }

        /// <summary>
        /// เริ่มง้าง — หมัดที่ชาร์จมากต่อยเป็นจังหวะ = สลับ ตรง ↔ ฮุก | กดรัวถี่ หรือเว้นนาน = หมัดตรง
        /// (ปล่อยตอนชาร์จน้อย Fire เปลี่ยนเป็นอัปเปอร์คัตเอง โดยไม่ทำให้ลำดับตรง ↔ ฮุกเลื่อน)
        /// </summary>
        private void BeginCharge(Arm a)
        {
            a.prevChain = a.chain;
            a.chain = !varyPunches || a.pressGap < mashGap ? Style.Straight
                : Time.time - a.lastPunchTime <= chainWindow ? (a.chain == Style.Straight ? Style.Hook : Style.Straight)
                : Style.Straight;
            a.style = a.chain;
            Enter(a, State.Charging);
        }

        /// <summary>ระยะในแกนตัวหุ่นจากสัดส่วนแขน (x คูณข้างแขน = ออกนอกตัว) หมุนตามลำตัว</summary>
        private Vector3 StyleOffset(IKLimb arm, Vector3 v) =>
            torsoTurn * (new Vector3(v.x * arm.Side, v.y, v.z) * arm.Reach);

        // ตรงไปหน้าจากท่าการ์ด (ระดับ/ฝั่งเดียวกับกำปั้น แค่ลึกออกไปจนแขนเหยียดสุด) แล้วเบี่ยงไปทางที่เล็งได้ไม่เกิน aimCone
        private Vector3 StraightDir(IKLimb arm, Arm a, Transform body, Vector3 aim)
        {
            Vector3 sh = Shoulder(arm, body);
            Vector3 g = GuardLocal(arm, a, body) - sh;
            float r = arm.Reach * punchReach;
            Vector3 straight = new Vector3(g.x, g.y, Mathf.Sqrt(Mathf.Max(0f, r * r - g.x * g.x - g.y * g.y))).normalized;
            return Vector3.RotateTowards(straight, (body.InverseTransformPoint(aim) - sh).normalized, aimCone * Mathf.Deg2Rad, 0f);
        }

        private static void Enter(Arm a, State s)
        {
            if (s == State.Charging) a.charge = 0f;
            a.state = s;
            a.t = 0f;
        }
    }
}
