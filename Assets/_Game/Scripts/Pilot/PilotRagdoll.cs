using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nsc.Pilot
{
    /// <summary>
    /// นักบิน chibi แบบ active ragdoll: ทั้งตัวเป็นฟิสิกส์ แต่ทุกข้อต่อพยายามหมุนตามโครงกระดูกเงา
    /// (สำเนาที่มองไม่เห็น) ด้วยสปริง — ไม่มีท่าอัด: โค้ดเหวี่ยงขาของโครงเงาเป็นจังหวะก้าวเอง → เดินโยกๆ ยุ้ยๆ ล้มได้ ลุกเองได้
    ///
    /// วิธีใช้: ใส่บน GameObject ที่มีโมเดล Pilot (FBX ตั้งเป็น Humanoid) เป็นลูก — สร้าง Rigidbody/Collider/Joint เองตอนเริ่ม
    /// คุม: WASD/ลูกศร เดิน (ตามทิศกล้อง) — ใช้ใน Lobby เท่านั้น ไม่มีปุ่มล้มเอง (ล้มได้จากโดนชน/เอียงเกิน หรือเรียก Limp())
    /// ยังไม่มีออนไลน์ — เครื่องเดียว ผู้เล่นเดียว (ตามคำสั่งผู้ใช้ 2026-11-16)
    /// </summary>
    [DisallowMultipleComponent]
    public class PilotRagdoll : MonoBehaviour
    {
        [Header("โมเดล")]
        [Tooltip("Animator (Humanoid avatar) ของโมเดล Pilot ที่เป็นลูก — ว่าง = หาเอง")]
        [SerializeField] private Animator model;

        [Header("ก้าวขา")]
        [Tooltip("ระยะต่อหนึ่งก้าว (ม.) — สั้น = ก้าวถี่แบบเตาะแตะ")]
        [SerializeField] private float stepLength = 0.45f;
        [Tooltip("เหวี่ยงต้นขาหน้า-หลังกี่องศา")]
        [SerializeField] private float thighSwing = 35f;
        [Tooltip("งอเข่าตอนยกขาไปหน้ากี่องศา")]
        [SerializeField] private float kneeBend = 55f;

        [Header("เดิน")]
        [SerializeField] private float walkSpeed = 2.4f;
        [Tooltip("เร่ง/เบรกเร็วแค่ไหน (1/วินาที)")]
        [SerializeField] private float acceleration = 6f;
        [Tooltip("หันตัวตามทิศเดินเร็วแค่ไหน — ช้า = ค่อยๆ เลี้ยวแบบมีน้ำหนัก")]
        [SerializeField] private float turnSpeed = 6f;
        [Tooltip("เอนตัวไปทางที่เดิน/เร่ง กี่องศา (โน้มหน้าตอนออกตัว เอนหลังตอนเบรก)")]
        [SerializeField] private float leanAngle = 8f;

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

        [Header("ล้ม")]
        [Tooltip("ตัวเอียงเกินกี่องศาเป็นเวลา 0.3 วิ = ล้ม")]
        [SerializeField] private float fallAngle = 65f;
        [SerializeField] private float limpTime = 2.5f;
        [SerializeField] private float recoverTime = 1.2f;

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
        private float standHeight, carry;
        private Vector3 moveInput;
        private Quaternion heading = Quaternion.identity;
        private float strength = 1f, limpUntil = -1f, tiltTime;
        private float phase, gait;
        private Transform[] legs;            // โครงเงา: ต้นขาซ้าย, แข้งซ้าย, ต้นขาขวา, แข้งขวา
        private Quaternion[] legRest;        // ท่ายืนของแต่ละท่อน เทียบราก
        private PhysicsMaterial slick;

        public Rigidbody Hips => hips;

        private void Awake()
        {
            if (!model) model = GetComponentInChildren<Animator>();
            if (!model || !model.isHuman) { Debug.LogError("[PilotRagdoll] ต้องมีโมเดล Humanoid เป็นลูก", this); enabled = false; return; }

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
            Build(HumanBodyBones.Hips, 4f, 0.42f, 1f, 1f);
            Build(model.GetBoneTransform(HumanBodyBones.Chest) ? HumanBodyBones.Chest : HumanBodyBones.Spine, 3.5f, 0.42f, 1.2f, 1f);
            Build(HumanBodyBones.Head, 2.5f, 0.78f, 0.35f, 0.6f);   // upright ต้อง ≥ 0.5 ไม่งั้นหลุดจากแรงดึงเหนือสะโพก หัวโตทิ้งตัวคลาน
            // แขนแทบไม่มีแรง ห้อยแกว่งตามตัว (แขนเส้นก๋วยเตี๋ยวแบบเกมตัวยุ้ย)
            foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }) Build(b, 0.6f, 0.17f, 0.04f, 0f);
            foreach (var b in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) Build(b, 0.5f, 0.19f, 0.03f, 0f);
            foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }) Build(b, 1.2f, 0.21f, 1f, 0.5f);
            foreach (var b in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }) Build(b, 1.1f, 0.22f, 0.8f, 0.4f);
            model.enabled = false;                                             // ตัวจริงขยับด้วยฟิสิกส์เท่านั้น

            foreach (Collider a in own) foreach (Collider b in own) if (a != b) Physics.IgnoreCollision(a, b); // ร่างตัวเองไม่ชนกันเอง
            slick = new PhysicsMaterial("PilotBody") { dynamicFriction = 0.15f, staticFriction = 0.2f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (Collider c in own) c.sharedMaterial = slick;   // ลื่นพอให้ไถลไปตามแรงเดิน ไม่ติดพื้นจนล้มหน้าคะมำ
            float feet = float.MaxValue;
            foreach (Collider c in own) feet = Mathf.Min(feet, c.bounds.min.y);
            standHeight = hips.position.y - feet;
            carry = parts.Sum(p => p.rb.mass) / hips.mass * -Physics.gravity.y;   // ความเร่งที่สะโพกต้องดันเพื่อแบกทั้งตัว

            legs = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg }
                .Select(animTarget.GetBoneTransform).ToArray();
            legRest = legs.Select(l => Quaternion.Inverse(animTarget.transform.rotation) * l.rotation).ToArray();
            animTarget.enabled = false;                                        // โครงเงาขยับด้วยโค้ดข้างล่างเท่านั้น
        }

        private void Build(HumanBodyBones id, float mass, float radius, float springScale, float upright)
        {
            Transform phys = model.GetBoneTransform(id), anim = animTarget.GetBoneTransform(id);
            if (!phys || !anim) { Debug.LogWarning($"[PilotRagdoll] ไม่พบกระดูก {id}", this); return; }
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
                case HumanBodyBones.LeftLowerLeg: to = Child(HumanBodyBones.LeftFoot).position + Vector3.down * 0.02f; break;
                case HumanBodyBones.RightLowerLeg: to = Child(HumanBodyBones.RightFoot).position + Vector3.down * 0.02f; break;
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
                var foot = bone.gameObject.AddComponent<SphereCollider>();     // เท้ากลม รับพื้น
                foot.radius = 0.24f / scale;
                foot.center = bone.InverseTransformPoint(Child(id == HumanBodyBones.LeftLowerLeg ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position + Vector3.down * 0.06f);
                own.Add(foot);
            }
        }

        private Vector3 Tip(HumanBodyBones hand, float len)
        {
            Transform h = model.GetBoneTransform(hand), l = h.parent;
            return h.position + (h.position - l.position).normalized * len;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            Vector2 v = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            Transform cam = Camera.main ? Camera.main.transform : transform;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            moveInput = Vector3.ClampMagnitude(f * v.y + r * v.x, 1f);        }

        public void Limp() => limpUntil = Time.time + limpTime;

        private void FixedUpdate()
        {
            if (!hips) return;
            float dt = Time.fixedDeltaTime;
            // แรงกล้ามเนื้อ: ล้มอยู่ = เกือบปล่อยตัว แล้วค่อยๆ กลับมา
            float target = Time.time < limpUntil ? 0.02f : 1f;
            strength = Mathf.MoveTowards(strength, target, (target < strength ? 10f : 1f / recoverTime) * dt);

            if (moveInput.sqrMagnitude > 0.01f)
                heading = Quaternion.Slerp(heading, Quaternion.LookRotation(moveInput) * Quaternion.Euler(0f, modelYawOffset, 0f), 1f - Mathf.Exp(-turnSpeed * dt));

            // เอน: ตามความเร็ว + ตามแรงเร่ง (ออกตัวโน้มหน้า เบรกเอนหลัง) — หมุนโครงเงาทั้งตัวรอบเท้า
            Vector3 hv = Vector3.ProjectOnPlane(hips.linearVelocity, Vector3.up);
            // เอนเฉพาะหน้า-หลังตามทิศที่หันอยู่ (เอนข้างตอนเลี้ยวทำให้สะดุดล้มเอง)
            Vector3 fwd = heading * Quaternion.Euler(0f, -modelYawOffset, 0f) * Vector3.forward;
            float lean = Mathf.Clamp(Vector3.Dot(hv / walkSpeed + (moveInput - hv / walkSpeed) * 0.6f, fwd), -0.6f, 1f) * leanAngle;
            animTarget.transform.SetPositionAndRotation(transform.position, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, fwd)) * heading);

            // ก้าวขา: ครึ่งรอบ = หนึ่งก้าว ตามระยะที่ตัวไปจริง ขาซ้าย/ขวาสลับกันครึ่งรอบ
            // ต้นขาแกว่ง sin, เข่างอตอนขากำลังเหวี่ยงไปหน้า (cos > 0) = ยกเท้า; หยุดเดิน = ค่อยๆ หุบขาตรง
            bool walking = moveInput.sqrMagnitude > 0.01f && strength > 0.5f;
            gait = Mathf.MoveTowards(gait, walking ? 1f : 0f, 4f * dt);
            phase += Mathf.PI * Mathf.Max(hv.magnitude, walking ? 0.8f : 0f) / stepLength * dt;
            Quaternion root = animTarget.transform.rotation;
            for (int s = 0; s < 2; s++)
            {
                float ph = phase + s * Mathf.PI;
                float thigh = Mathf.Sin(ph) * thighSwing * gait;                // + = ขาไปหน้า
                float knee = Mathf.Max(0f, Mathf.Cos(ph)) * kneeBend * gait;
                legs[s * 2].rotation = root * Quaternion.AngleAxis(-thigh, Vector3.right) * legRest[s * 2];
                legs[s * 2 + 1].rotation = root * Quaternion.AngleAxis(-thigh + knee, Vector3.right) * legRest[s * 2 + 1];
            }

            foreach (Part p in parts)
            {
                if (!p.joint) continue;
                Quaternion local = Quaternion.Inverse(p.animParent.rotation) * p.anim.rotation;
                SetTargetRotationLocal(p.joint, local, p.startLocal);
                p.joint.slerpDrive = new JointDrive
                {
                    positionSpring = jointSpring * p.springScale * strength,
                    positionDamper = jointDamper * p.springScale * Mathf.Max(strength, 0.1f),
                    maximumForce = float.MaxValue
                };
            }

            // ทุกชิ้น: แรงบิด PD ดึงเข้าหาท่าของโครงเงาในโลก (สะโพก = ตั้งตรง + หันตามทิศเดิน)
            float angle = 0f;
            foreach (Part p in parts)
            {
                Quaternion err = p.anim.rotation * Quaternion.Inverse(p.rb.rotation);
                err.ToAngleAxis(out float a, out Vector3 axis);
                if (a > 180f) a -= 360f;
                if (p.rb == hips) angle = a;
                if (axis.sqrMagnitude < 1e-6f || float.IsNaN(axis.x)) continue;
                float k = p.upright * strength;
                p.rb.AddTorque((axis.normalized * (a * Mathf.Deg2Rad * uprightSpring) - p.rb.angularVelocity * uprightDamper) * k, ForceMode.Acceleration);
            }

            // อก/หัว: ดึงตำแหน่งให้อยู่เหนือสะโพกตามท่าของโครงเงา — ล้มแล้วก็ดึงลุกขึ้นได้เอง
            foreach (Part p in parts)
            {
                if (p.rb == hips || p.upright < 0.5f) continue;
                Vector3 want = hips.position + (p.anim.position - animHips.position);
                Vector3 pull = (want - p.rb.position) * stackSpring - (p.rb.linearVelocity - hips.linearVelocity) * stackDamper;
                p.rb.AddForce(pull * p.upright * strength, ForceMode.Acceleration);
                hips.AddForce(-pull * p.upright * strength * p.rb.mass / hips.mass * 0.5f, ForceMode.Acceleration); // แรงสะท้อนครึ่งหนึ่ง ไม่ลอยฟรี
            }

            // ความสูง: ดันสะโพกขึ้นเมื่อเท้าแตะพื้น
            if (GroundDistance(out float dist))
            {
                // สะโพกแบกน้ำหนักทั้งร่าง (carry) + สปริงรักษาความสูง → ขาไม่ต้องรับน้ำหนัก ว่างไว้ก้าวอย่างเดียว
                // (ถ้าให้ขารับ เข่างอตอนก้าวแล้วตัวทรุดลงคุกเข่า แข้งลากพื้น = ท่าเหาะ)
                float up = carry + (standHeight - dist) * heightSpring - hips.linearVelocity.y * heightDamper;
                if (up > 0f) hips.AddForce(Vector3.up * up * strength, ForceMode.Acceleration);
                // เดิน: เร่งทั้งร่างเท่ากัน (ดันแค่สะโพก = เท้าที่ติดพื้นถ่วงไว้ ตัวเอียงแต่ไม่ไป)
                Vector3 push = (moveInput * walkSpeed - hv) * acceleration * strength;
                foreach (Part p in parts) p.rb.AddForce(push, ForceMode.Acceleration);
            }

            // ล้มเอง: ตัวเอียงเกินมุมนานพอ
            tiltTime = Mathf.Abs(angle) > fallAngle && strength > 0.9f ? tiltTime + dt : 0f;
            if (tiltTime > 0.3f) { Limp(); tiltTime = 0f; }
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
