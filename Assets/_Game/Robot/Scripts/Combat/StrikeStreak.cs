using Nsc.BoneLimb;
using UnityEngine;

namespace Nsc.Robots
{
    /// <summary>
    /// เส้นลมสะบัดตามหลังมือ/เท้าที่พุ่งเร็ว (หมัด เตะ) — ภาพล้วน ทุกเครื่อง
    /// ดูจากความเร็วปลายแขน/ขาเทียบไหล่/สะโพก (ตำแหน่งซิงก์อยู่แล้ว) จึงไม่ต้องรู้สถานะหมัดหรือเพิ่มของซิงก์ | ปรับ/ปิดที่ Resources/HitEffect
    /// </summary>
    public class StrikeStreak : MonoBehaviour
    {
        private IKLimb limb;
        private Transform tip, root;
        private float reach;
        private bool isArm;
        private TrailRenderer trail;
        private Vector3 lastRel;
        private bool primed;
        private float fastTime;
        private const float StreakHoldTime = 0.05f;

        /// <summary>ติดเส้นที่ปลายแขน/ขา — เรียกซ้ำได้ ไม่ติดซ้อน | ขามีเส้นเฉพาะช่วงถีบ (limb.Kick ที่ซิงก์อยู่แล้ว) ก้าวเดินไม่มีเส้น</summary>
        public static void Attach(IKLimb limb)
        {
            HitEffect config = HitEffect.Instance;
            if (config == null || Application.isBatchMode || !config.strikeStreak || config.spikeMaterial == null) return;
            if (limb == null || limb.tip == null || limb.root == null || limb.Reach <= 0f || limb.tip.GetComponentInChildren<StrikeStreak>() != null) return;

            var go = new GameObject("StrikeStreak");
            go.transform.SetParent(limb.tip, false);
            var streak = go.AddComponent<StrikeStreak>();
            streak.limb = limb;
            streak.tip = limb.tip;
            streak.root = limb.root;
            streak.reach = limb.Reach;
            streak.isArm = limb.isArm;
            streak.Build(config);
        }

        private void Build(HitEffect config)
        {
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = config.spikeMaterial;
            trail.time = config.streakTime;
            trail.minVertexDistance = reach * 0.05f;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthMultiplier = reach * config.streakWidth;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.8f), new Keyframe(1f, 0f)); // หัวอ้วน หางแหลม
            var color = new Gradient();
            color.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.85f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = color;
            trail.emitting = false;
        }

        private void LateUpdate()
        {
            HitEffect config = HitEffect.Instance;
            if (trail == null) return;
            // คัตซีน: ชิ้นส่วนพุ่งเข้าตัวเร็ว ไม่ต้องมีเส้น — ปิดตัววาดทั้งอัน (รวมช่วงภาพหยุดแวบ deltaTime = 0)
            bool suppressed = HitEffect.ComicSuppressed;
            if (suppressed == trail.enabled)
            {
                trail.emitting = false;
                trail.Clear();
                trail.enabled = !suppressed;
                primed = false;
            }
            if (suppressed || tip == null || root == null || config == null || Time.deltaTime <= 0f) return;

            Vector3 rel = tip.position - root.position;
            Vector3 move = primed ? rel - lastRel : Vector3.zero;
            float speed = move.magnitude / Time.deltaTime / reach; // เท่าของความยาวแขนต่อวินาที
            lastRel = rel;
            primed = true;

            // เปิด/ปิดแบบมีช่วงกัน ไม่ให้เส้นกะพริบตอนความเร็วแกว่งรอบเกณฑ์ | ชิ้นหลุดลอยออกจากตัว = ไม่มีเส้น
            bool attached = rel.magnitude <= reach * 1.3f;
            float min = isArm ? config.streakMinSpeed : config.legStreakMinSpeed;
            bool striking = isArm || limb == null || limb.Kick; // ขา: เฉพาะช่วงถีบ — ผู้ใช้ 2026-12-26 เดินแล้วต้องไม่มีเส้นลม
            // พุ่งออกจากไหล่/สะโพก ต่อเนื่องเกิน streakHoldTime — ตัวยวบตอนเท้าลงทำมือ IK ไหลกระตุกแวบเดียว ไม่นับเป็นหมัด
            bool fast = speed >= (trail.emitting ? min * 0.7f : min) && (trail.emitting || Vector3.Dot(move, rel) > 0f);
            fastTime = fast ? fastTime + Time.deltaTime : 0f;
            bool on = config.strikeStreak && striking && attached && fast && (trail.emitting || fastTime >= StreakHoldTime);
            if (on != trail.emitting) trail.emitting = on;
            if (!on) return;
            trail.time = config.streakTime;
            trail.widthMultiplier = reach * config.streakWidth * Mathf.Clamp(speed / (min * 2f), 0.6f, 1.3f); // พุ่งแรง (ชาร์จเต็ม) = เส้นหนา + ยาวขึ้นเอง
        }

        private void OnDisable()
        {
            if (trail != null) { trail.emitting = false; trail.Clear(); }
            primed = false;
        }
    }
}
