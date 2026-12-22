using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nsc.Ranger
{
    /// <summary>
    /// เรนเจอร์ chibi แบบ active ragdoll: ทั้งตัวเป็นฟิสิกส์ แต่ทุกข้อต่อพยายามหมุนตามโครงกระดูกเงา
    /// (สำเนาที่มองไม่เห็น) ด้วยสปริง — ไม่มีท่าอัด: โค้ดเหวี่ยงขา/แกว่งแขนของโครงเงาเป็นจังหวะก้าวเอง → เดินโยกๆ ยุ้ยๆ
    ///
    /// วิธีใช้: ใส่บน GameObject ที่มีโมเดล Ranger (FBX ตั้งเป็น Humanoid) เป็นลูก — สร้าง Rigidbody/Collider/Joint เองตอนเริ่ม
    /// คุม: WASD/ลูกศร เดิน (ตามทิศกล้อง) — ใช้ใน Lobby เท่านั้น ไม่มีระบบล้ม (ผู้ใช้สั่งตัดออก 2026-11-17)
    /// ยังไม่มีออนไลน์ — เครื่องเดียว ผู้เล่นเดียว (ตามคำสั่งผู้ใช้ 2026-11-16)
    /// </summary>
    [DisallowMultipleComponent]
    public class RangerRagdoll : MonoBehaviour
    {
        [Header("โมเดล")]
        [Tooltip("Animator (Humanoid avatar) ของโมเดล Ranger ที่เป็นลูก — ว่าง = หาเอง")]
        [SerializeField] private Animator model;

        [Header("ก้าวขา")]
        [Tooltip("ระยะต่อหนึ่งก้าว (ม.) — สั้น = ก้าวถี่แบบเตาะแตะ")]
        [SerializeField] private float stepLength = 1.0f;   // ตัวสูง ~3.5 ม. — 0.45 ก้าวถี่ 5 ก้าว/วิ ดูรีบเกิน
        [Tooltip("เหวี่ยงต้นขาหน้า-หลังกี่องศา")]
        [SerializeField] private float thighSwing = 30f;
        [Tooltip("งอเข่าตอนยกขาไปหน้ากี่องศา")]
        [SerializeField] private float kneeBend = 45f;
        [Tooltip("แกว่งแขนหน้า-หลังกี่องศา (สลับกับขาข้างเดียวกัน)")]
        [SerializeField] private float armSwing = 18f;

        [Header("เดิน")]
        [SerializeField] private float walkSpeed = 2.4f;
        [Tooltip("เร่ง/เบรกเร็วแค่ไหน (1/วินาที)")]
        [SerializeField] private float acceleration = 6f;
        [Tooltip("หันตัวตามทิศเดินเร็วแค่ไหน — ช้า = ค่อยๆ เลี้ยวแบบมีน้ำหนัก")]
        [SerializeField] private float turnSpeed = 6f;
        [Tooltip("เอนหลังตอนเดินเต็มสปีดกี่องศา (ยืนนิ่ง = ตรง)")]
        [SerializeField] private float leanAngle = 8f;

        [Header("วิ่ง (กด Shift)")]
        [SerializeField] private float runSpeed = 5.5f;
        [Tooltip("ระยะต่อก้าวตอนวิ่ง — ยาวกว่าเดิน ก้าวไม่ถี่จนดูรีบ")]
        [SerializeField] private float runStepLength = 1.7f;
        [Tooltip("คูณมุมเหวี่ยงขา/งอเข่า/แกว่งแขนตอนวิ่ง")]
        [SerializeField] private float runSwingScale = 1.6f;
        [SerializeField] private float runArmScale = 2.6f;
        [Tooltip("โน้มตัวไปหน้าตอนวิ่งเต็มสปีดกี่องศา")]
        [SerializeField] private float runLean = 10f;

        [Header("ความยุ้ย (ยิ่งน้อยยิ่งโยกเยก)")]
        [Tooltip("แรงสปริงข้อต่อที่ดึงตามท่าเดิน")]
        [SerializeField] private float jointSpring = 900f;
        [SerializeField] private float jointDamper = 40f;
        [Tooltip("แรงตั้งตัวตรง/หันตามทิศเดินของสะโพก")]
        [SerializeField] private float uprightSpring = 200f;
        [SerializeField] private float uprightDamper = 18f;
        [Tooltip("แรงยกสะโพกให้ยืนที่ความสูงเดิม (กันขาพับ)")]
        [SerializeField] private float heightSpring = 120f;
        [SerializeField] private float heightDamper = 14f;
        [Tooltip("แรงดึงอก/หัวให้อยู่เหนือสะโพกตามท่า (ตัวหลักที่ทำให้ยืนได้ — ตัวหัวโตขาสั้นล้มง่าย)")]
        [SerializeField] private float stackSpring = 80f;
        [SerializeField] private float stackDamper = 12f;

        [Tooltip("หมุนทิศหน้าของโมเดลเทียบแกน +Z (ถ้าโมเดลเดินถอยหลัง ใส่ 180)")]
        [SerializeField] private float modelYawOffset = 0f;

        private class Part
        {
            public Transform phys, anim, animParent;
            public Rigidbody rb;
            public ConfigurableJoint joint;
            public Quaternion startLocal;
            public float springScale, upright;
        }

        private readonly List<Part> parts = new List<Part>();
        private readonly HashSet<Collider> own = new HashSet<Collider>();
        private Animator animTarget;
        private Rigidbody hips;
        private Transform animHips;
        private float standHeight, carry, soleY;
        private Vector3 moveInput;
        private Quaternion heading = Quaternion.identity;
        private float phase, gait, run;
        private Transform[] legs, arms;      // โครงเงา: [ต้นซ้าย, ปลายซ้าย, ต้นขวา, ปลายขวา] ของขา/แขน
        private Quaternion[] legRest, armRest; // ท่ายืนของแต่ละท่อน เทียบราก (แขน = ห้อยข้างตัวแล้ว)
        private PhysicsMaterial slick;

        public Rigidbody Hips => hips;

        // ---- ทางเข้าสำหรับล็อบบี้ออนไลน์ (LobbyRanger): เจ้าของส่งทิศเดินเอง, เครื่องอื่นได้ทิศ+แรงดึงเข้าตำแหน่งจริงจากเน็ต
        /// <summary>false = ไม่อ่านคีย์บอร์ดเอง ให้ผู้เรียกตั้ง MoveInput</summary>
        public bool ReadKeyboard { get; set; } = true;
        public Vector3 MoveInput { get => moveInput; set => moveInput = Vector3.ClampMagnitude(value, 1f); }
        /// <summary>ความเร็ว (m/s) ที่บวกเข้าทิศเดิน — ใช้ดึงร่างบนเครื่องอื่นเข้าหาตำแหน่งของเจ้าของ</summary>
        public Vector3 Steer { get; set; }
        /// <summary>true = วิ่ง (เร็วขึ้น ก้าวยาว แกว่งแรง โน้มหน้า)</summary>
        public bool Running { get; set; }

        /// <summary>ย้ายทั้งร่างไปทันที (ระยะเพี้ยนมากเกินจะดึงทัน)</summary>
        public void Teleport(Vector3 hipsPosition)
        {
            if (!hips) return;
            Vector3 delta = hipsPosition - hips.position;
            foreach (Part p in parts)
            {
                p.rb.position += delta;
                p.rb.linearVelocity = Vector3.zero;
                p.rb.angularVelocity = Vector3.zero;
            }
        }

        private void Awake()
        {
            if (!model) model = GetComponentInChildren<Animator>();
            if (!model || !model.isHuman) { Debug.LogError("[RangerRagdoll] ต้องมีโมเดล Humanoid เป็นลูก", this); enabled = false; return; }

            // โครงกระดูกเงา: สำเนาที่มองไม่เห็นเล่นท่าเดิน ตัวจริงหมุนตามด้วยข้อต่อสปริง
            animTarget = Instantiate(model.gameObject, model.transform.position, model.transform.rotation).GetComponent<Animator>();
            animTarget.name = name + "_AnimTarget";
            foreach (Renderer r in animTarget.GetComponentsInChildren<Renderer>()) r.enabled = false;
            animTarget.applyRootMotion = false;
            animTarget.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            heading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            // บอดี้: (กระดูก, มวล, รัศมี, ความแรงสปริงเทียบ)
            // (กระดูก, มวล, รัศมี, สปริงข้อต่อ, แรงตั้งตรงในโลก) — chibi หัวโตขาสั้น ทรงตัวด้วยขาจริงไม่ไหว
            // จึงให้ทุกชิ้นมีแรงบิดดึงเข้าหาท่าของโครงเงาในโลกด้วย (แบบเกมตัวยุ้ยทั่วไป) หัวกับแขนแรงน้อย = โยกเยก
            soleY = float.MaxValue;                                            // ฝ่าเท้า = จุดต่ำสุดของโมเดลในท่ายืน
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(baked);
                foreach (Vector3 v in baked.vertices) soleY = Mathf.Min(soleY, r.transform.TransformPoint(v).y);
            }
            Destroy(baked);

            Build(HumanBodyBones.Hips, 4f, 0.42f, 1f, 1f);
            Build(model.GetBoneTransform(HumanBodyBones.Chest) ? HumanBodyBones.Chest : HumanBodyBones.Spine, 3.5f, 0.42f, 1.2f, 1f);
            Build(HumanBodyBones.Head, 2.5f, 0.78f, 0.35f, 0.6f);   // upright ต้อง ≥ 0.5 ไม่งั้นหลุดจากแรงดึงเหนือสะโพก หัวโตทิ้งตัวคลาน
            // แขน: สปริงพอให้ห้อยข้างตัวและแกว่งตามจังหวะเดิน แต่ยังนิ่มโยกตามตัวได้
            foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }) Build(b, 0.6f, 0.17f, 0.4f, 0f);
            foreach (var b in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) Build(b, 0.5f, 0.19f, 0.3f, 0f);
            foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }) Build(b, 1.2f, 0.21f, 1f, 0.5f);
            foreach (var b in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }) Build(b, 1.1f, 0.22f, 0.8f, 0.4f);
            model.enabled = false;                                             // ตัวจริงขยับด้วยฟิสิกส์เท่านั้น

            foreach (Collider a in own) foreach (Collider b in own) if (a != b) Physics.IgnoreCollision(a, b); // ร่างตัวเองไม่ชนกันเอง
            slick = new PhysicsMaterial("RangerBody") { dynamicFriction = 0.15f, staticFriction = 0.2f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (Collider c in own) c.sharedMaterial = slick;   // ลื่นพอให้ไถลไปตามแรงเดิน ไม่ติดพื้นจนล้มหน้าคะมำ
            float feet = float.MaxValue;
            foreach (Collider c in own) feet = Mathf.Min(feet, c.bounds.min.y);
            standHeight = hips.position.y - feet;
            carry = parts.Sum(p => p.rb.mass) / hips.mass * -Physics.gravity.y;   // ความเร่งที่สะโพกต้องดันเพื่อแบกทั้งตัว

            legs = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg }
                .Select(animTarget.GetBoneTransform).ToArray();
            legRest = legs.Select(l => Quaternion.Inverse(animTarget.transform.rotation) * l.rotation).ToArray();

            // แขนในโมเดลกางออก (ท่า A) → หมุนต้นแขนลงให้ห้อยข้างตัว เฉียงออกนิดกันจมเข้าพุง
            arms = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm }
                .Select(animTarget.GetBoneTransform).ToArray();
            Quaternion toRoot = Quaternion.Inverse(animTarget.transform.rotation);
            armRest = new Quaternion[4];
            for (int s = 0; s < 2; s++)
            {
                Vector3 dir = toRoot * (arms[s * 2 + 1].position - arms[s * 2].position);
                Quaternion hang = Quaternion.FromToRotation(dir, new Vector3(Mathf.Sign(dir.x) * 0.4f, -1f, 0f));
                armRest[s * 2] = hang * toRoot * arms[s * 2].rotation;
                armRest[s * 2 + 1] = hang * toRoot * arms[s * 2 + 1].rotation;
            }
            animTarget.enabled = false;                                        // โครงเงาขยับด้วยโค้ดข้างล่างเท่านั้น
        }

        private void Build(HumanBodyBones id, float mass, float radius, float springScale, float upright)
        {
            Transform phys = model.GetBoneTransform(id), anim = animTarget.GetBoneTransform(id);
            if (!phys || !anim) { Debug.LogWarning($"[RangerRagdoll] ไม่พบกระดูก {id}", this); return; }
            var p = new Part { phys = phys, anim = anim, springScale = springScale, upright = upright };
            p.rb = phys.gameObject.AddComponent<Rigidbody>();
            p.rb.mass = mass;
            p.rb.interpolation = RigidbodyInterpolation.Interpolate;
            p.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            p.rb.angularDamping = 2f;
            AddCollider(id, phys, radius);

            Part parent = null;
            for (Transform t = phys.parent; t && parent == null; t = t.parent) parent = parts.Find(x => x.phys == t);
            if (parent == null) { hips = p.rb; animHips = anim; }
            else
            {
                p.animParent = parent.anim;
                p.startLocal = Quaternion.Inverse(parent.phys.rotation) * phys.rotation;
                var j = phys.gameObject.AddComponent<ConfigurableJoint>();
                j.connectedBody = parent.rb;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                j.lowAngularXLimit = new SoftJointLimit { limit = -120f };
                j.highAngularXLimit = new SoftJointLimit { limit = 120f };
                j.angularYLimit = new SoftJointLimit { limit = 90f };
                j.angularZLimit = new SoftJointLimit { limit = 90f };
                j.rotationDriveMode = RotationDriveMode.Slerp;
                j.enablePreprocessing = false;
                p.joint = j;
            }
            parts.Add(p);
        }

        // ขนาด collider ตามตัว chibi: คิดจากตำแหน่งกระดูกในท่า T ตอนเริ่ม
        private void AddCollider(HumanBodyBones id, Transform bone, float radius)
        {
            Vector3 from = bone.position, to = from + Vector3.up * radius;
            Transform Child(HumanBodyBones b) => model.GetBoneTransform(b);
            switch (id)
            {
                case HumanBodyBones.Hips: to = from + Vector3.up * 0.15f; break;
                case HumanBodyBones.Chest: case HumanBodyBones.Spine:
                    to = (Child(HumanBodyBones.Neck) ? Child(HumanBodyBones.Neck) : Child(HumanBodyBones.Head)).position; break;
                case HumanBodyBones.Head:
                    var s = bone.gameObject.AddComponent<SphereCollider>();      // หัวโต: ทรงกลมใหญ่ ศูนย์กลางสูงกว่ากระดูกคอ
                    s.radius = radius / bone.lossyScale.x; s.center = bone.InverseTransformPoint(from + Vector3.up * 0.85f); own.Add(s); return;
                case HumanBodyBones.LeftUpperArm: to = Child(HumanBodyBones.LeftLowerArm).position; break;
                case HumanBodyBones.RightUpperArm: to = Child(HumanBodyBones.RightLowerArm).position; break;
                case HumanBodyBones.LeftLowerArm: to = Tip(HumanBodyBones.LeftHand, 0.17f); break;
                case HumanBodyBones.RightLowerArm: to = Tip(HumanBodyBones.RightHand, 0.17f); break;
                case HumanBodyBones.LeftUpperLeg: to = Child(HumanBodyBones.LeftLowerLeg).position; break;
                case HumanBodyBones.RightUpperLeg: to = Child(HumanBodyBones.RightLowerLeg).position; break;
                case HumanBodyBones.LeftLowerLeg: to = OnSole(HumanBodyBones.LeftFoot, radius); break;   // ปลายแข้งไม่ต่ำกว่าฝ่าเท้า
                case HumanBodyBones.RightLowerLeg: to = OnSole(HumanBodyBones.RightFoot, radius); break;
            }
            var c = bone.gameObject.AddComponent<CapsuleCollider>();
            Vector3 a = bone.InverseTransformPoint(from), b2 = bone.InverseTransformPoint(to);
            Vector3 d = b2 - a;
            c.direction = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (Mathf.Abs(d.x) > Mathf.Abs(d.z) ? 0 : 2) : (Mathf.Abs(d.y) > Mathf.Abs(d.z) ? 1 : 2);
            float scale = bone.lossyScale.x;
            c.radius = radius / scale;
            c.height = d.magnitude + 2f * c.radius;
            c.center = (a + b2) * 0.5f;
            own.Add(c);
            if (id == HumanBodyBones.LeftLowerLeg || id == HumanBodyBones.RightLowerLeg)
            {
                // เท้ากลม รับพื้น: ก้นลูกกลมอยู่ที่ฝ่าเท้าจริงของโมเดล (เดิมต่ำกว่า 17 ซม. ตัวเลยดูลอย)
                var foot = bone.gameObject.AddComponent<SphereCollider>();
                foot.radius = 0.24f / scale;
                Vector3 ankle = Child(id == HumanBodyBones.LeftLowerLeg ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                foot.center = bone.InverseTransformPoint(new Vector3(ankle.x, soleY + 0.24f, ankle.z));
                own.Add(foot);
            }
        }

        private Vector3 OnSole(HumanBodyBones foot, float radius)
        {
            Vector3 p = model.GetBoneTransform(foot).position;
            return new Vector3(p.x, soleY + radius, p.z);
        }

        private Vector3 Tip(HumanBodyBones hand, float len)
        {
            Transform h = model.GetBoneTransform(hand), l = h.parent;
            return h.position + (h.position - l.position).normalized * len;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (!ReadKeyboard || kb == null) return;
            Vector2 v = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            Running = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            Transform cam = Camera.main ? Camera.main.transform : transform;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            moveInput = Vector3.ClampMagnitude(f * v.y + r * v.x, 1f);        }

        private void FixedUpdate()
        {
            if (!hips) return;
            float dt = Time.fixedDeltaTime;

            if (moveInput.sqrMagnitude > 0.01f)
                heading = Quaternion.Slerp(heading, Quaternion.LookRotation(moveInput) * Quaternion.Euler(0f, modelYawOffset, 0f), 1f - Mathf.Exp(-turnSpeed * dt));

            // เอนหลังตามความเร็วเดินไปข้างหน้า (เดินแบบอกผาย) — หมุนโครงเงาทั้งตัว เฉพาะแกนหน้า-หลัง
            Vector3 hv = Vector3.ProjectOnPlane(hips.linearVelocity, Vector3.up);
            Vector3 fwd = heading * Quaternion.Euler(0f, -modelYawOffset, 0f) * Vector3.forward;
            bool walking = moveInput.sqrMagnitude > 0.01f;
            run = Mathf.MoveTowards(run, Running && walking ? 1f : 0f, 3f * dt);   // ค่อยๆ เปลี่ยนท่าเดิน↔วิ่ง
            float speed = Mathf.Lerp(walkSpeed, runSpeed, run);
            float lean = Mathf.Clamp01(Vector3.Dot(hv, fwd) / speed) * Mathf.Lerp(-leanAngle, runLean, run);
            animTarget.transform.SetPositionAndRotation(transform.position, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, fwd)) * heading);

            // ก้าวขา: ครึ่งรอบ = หนึ่งก้าว ตามระยะที่ตัวไปจริง ขาซ้าย/ขวาสลับกันครึ่งรอบ
            // ต้นขาแกว่ง sin, เข่างอตอนขากำลังเหวี่ยงไปหน้า (cos > 0) = ยกเท้า; หยุดเดิน = ค่อยๆ หุบขาตรง
            // แขนแกว่งสวนกับขาข้างเดียวกัน (แขนซ้ายไปหน้าพร้อมขาขวา)
            gait = Mathf.MoveTowards(gait, walking ? 1f : 0f, 4f * dt);
            phase += Mathf.PI * Mathf.Max(hv.magnitude, walking ? 0.8f : 0f) / Mathf.Lerp(stepLength, runStepLength, run) * dt;
            float swing = Mathf.Lerp(1f, runSwingScale, run), armAmp = armSwing * Mathf.Lerp(1f, runArmScale, run);
            Quaternion root = animTarget.transform.rotation;
            for (int s = 0; s < 2; s++)
            {
                float ph = phase + s * Mathf.PI;
                float thigh = Mathf.Sin(ph) * thighSwing * swing * gait;                // + = ขาไปหน้า
                float knee = Mathf.Max(0f, Mathf.Cos(ph)) * kneeBend * swing * gait;
                legs[s * 2].rotation = root * Quaternion.AngleAxis(-thigh, Vector3.right) * legRest[s * 2];
                legs[s * 2 + 1].rotation = root * Quaternion.AngleAxis(-thigh + knee, Vector3.right) * legRest[s * 2 + 1];
                Quaternion arm = root * Quaternion.AngleAxis(Mathf.Sin(ph) * armAmp * gait, Vector3.right);  // สวนกับขา
                arms[s * 2].rotation = arm * armRest[s * 2];
                arms[s * 2 + 1].rotation = arm * armRest[s * 2 + 1];
            }

            foreach (Part p in parts)
            {
                if (!p.joint) continue;
                Quaternion local = Quaternion.Inverse(p.animParent.rotation) * p.anim.rotation;
                SetTargetRotationLocal(p.joint, local, p.startLocal);
                p.joint.slerpDrive = new JointDrive
                {
                    positionSpring = jointSpring * p.springScale,
                    positionDamper = jointDamper * p.springScale,
                    maximumForce = float.MaxValue
                };
            }

            // ทุกชิ้น: แรงบิด PD ดึงเข้าหาท่าของโครงเงาในโลก (สะโพก = ตั้งตรง + หันตามทิศเดิน)
            foreach (Part p in parts)
            {
                Quaternion err = p.anim.rotation * Quaternion.Inverse(p.rb.rotation);
                err.ToAngleAxis(out float a, out Vector3 axis);
                if (a > 180f) a -= 360f;
                if (axis.sqrMagnitude < 1e-6f || float.IsNaN(axis.x)) continue;
                p.rb.AddTorque((axis.normalized * (a * Mathf.Deg2Rad * uprightSpring) - p.rb.angularVelocity * uprightDamper) * p.upright, ForceMode.Acceleration);
            }

            // อก/หัว: ดึงตำแหน่งให้อยู่เหนือสะโพกตามท่าของโครงเงา
            foreach (Part p in parts)
            {
                if (p.rb == hips || p.upright < 0.5f) continue;
                Vector3 want = hips.position + (p.anim.position - animHips.position);
                Vector3 pull = (want - p.rb.position) * stackSpring - (p.rb.linearVelocity - hips.linearVelocity) * stackDamper;
                p.rb.AddForce(pull * p.upright, ForceMode.Acceleration);
                hips.AddForce(-pull * p.upright * p.rb.mass / hips.mass * 0.5f, ForceMode.Acceleration); // แรงสะท้อนครึ่งหนึ่ง ไม่ลอยฟรี
            }

            // ความสูง: ดันสะโพกขึ้นเมื่อเท้าแตะพื้น
            if (GroundDistance(out float dist))
            {
                // สะโพกแบกน้ำหนักทั้งร่าง (carry) + สปริงรักษาความสูง → ขาไม่ต้องรับน้ำหนัก ว่างไว้ก้าวอย่างเดียว
                // (ถ้าให้ขารับ เข่างอตอนก้าวแล้วตัวทรุดลงคุกเข่า แข้งลากพื้น = ท่าเหาะ)
                float up = carry + (standHeight - dist) * heightSpring - hips.linearVelocity.y * heightDamper;
                if (up > 0f) hips.AddForce(Vector3.up * up, ForceMode.Acceleration);
                // เดิน: เร่งทั้งร่างเท่ากัน (ดันแค่สะโพก = เท้าที่ติดพื้นถ่วงไว้ ตัวเอียงแต่ไม่ไป)
                Vector3 push = (moveInput * speed + Steer - hv) * acceleration;
                foreach (Part p in parts) p.rb.AddForce(push, ForceMode.Acceleration);
            }
        }

        private bool GroundDistance(out float dist)
        {
            dist = 0f;
            float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(hips.position, Vector3.down, standHeight + 0.6f, ~0, QueryTriggerInteraction.Ignore))
                if (!own.Contains(h.collider) && h.distance < best) best = h.distance;
            if (best == float.MaxValue) return false;
            dist = best; return true;
        }

        // ตั้งเป้าหมุนของ ConfigurableJoint จาก local rotation (สูตรมาตรฐาน: แปลงเข้าแกนของข้อต่อ)
        private static void SetTargetRotationLocal(ConfigurableJoint joint, Quaternion targetLocal, Quaternion startLocal)
        {
            Vector3 right = joint.axis;
            Vector3 forward = Vector3.Cross(joint.axis, joint.secondaryAxis).normalized;
            Vector3 up = Vector3.Cross(forward, right).normalized;
            Quaternion worldToJoint = Quaternion.LookRotation(forward, up);
            joint.targetRotation = Quaternion.Inverse(worldToJoint) * (Quaternion.Inverse(targetLocal) * startLocal) * worldToJoint;
        }

        private void OnDestroy()
        {
            if (animTarget) Destroy(animTarget.gameObject);
            if (slick) Destroy(slick);
        }
    }
}
