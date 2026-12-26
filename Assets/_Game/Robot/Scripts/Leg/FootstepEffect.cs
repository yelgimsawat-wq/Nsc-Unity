using Nsc.GameCore;
using UnityEngine;

namespace Nsc.Robots
{
    /// <summary>เท้ายักษ์ปักพื้น: จอสั่น เสียง ควันฝุ่น — ปรับค่าที่ Resources/FootstepEffect | ภาพและเสียงล้วน ไม่แตะเกมเพลย์</summary>
    [CreateAssetMenu(menuName = "NSC/FootstepEffect", fileName = "FootstepEffect")]
    public class FootstepEffect : SharedSettings<FootstepEffect>
    {
        [Header("ก้าวเท้า (ตอนเท้าปักพื้น)")]
        public AudioClip[] footstepClips;
        [Range(0f, 1f)] public float footstepVolume = 0.9f;
        public Vector2 footstepPitch = new Vector2(0.62f, 0.74f);
        public float footstepShake = 0.45f;
        public float footstepShakeDuration = 0.32f;
        [Tooltip("ความเร็วเท้าลงพื้นที่นับเป็นก้าวเต็มแรง (m/s)")]
        public float footstepFullSpeed = 12f;
        [Tooltip("ก้าวเบาสุดยังได้แรงเท่านี้ — กันก้าวช้าแล้วเงียบ")]
        [Range(0f, 1f)] public float footstepMinStrength = 0.45f;
        [Tooltip("ฝุ่นก้อนใหญ่แบบเดิม — ใช้เฉพาะตอนปิด stepHaze หรือไม่มี stepHazeMaterial (ไคจูยังใช้ที่ KaijuImpact)")]
        public GameObject dustPrefab;
        public float dustScale = 6f;

        [Header("ควันก้าวเดิน — หมอกบางสีดิน (แรงตามความเร็วเท้าลงพื้น)")]
        public bool stepHaze = true;
        [Tooltip("วัสดุหมอกนุ่ม ใช้ทั้งควันก้าวเดินและควันลงพื้น")]
        public Material stepHazeMaterial;
        [Tooltip("สีดิน | alpha = ความทึบตอนก้าวเต็มแรง (ก้าวเบาได้ alpha × footstepMinStrength)")]
        public Color stepHazeColor = new Color(0.8f, 0.72f, 0.6f, 0.3f);
        [Tooltip("จำนวนก้อนหมอกตอนก้าวเต็มแรง")]
        public int stepHazePuffs = 9;
        [Tooltip("รัศมีจุดเกิดหมอกรอบฝ่าเท้า (เมตร) — เกิดชิดเท้าแล้วกระจายออก")]
        public float stepHazeRadius = 1.2f;
        public Vector2 stepHazeSize = new Vector2(2.8f, 4.5f);
        public Vector2 stepHazeLife = new Vector2(0.8f, 1.2f);
        [Tooltip("ความเร็วกระจายออกด้านข้าง / ลอยขึ้น (m/s)")]
        public float stepHazeSpread = 1.6f;
        public float stepHazeRise = 0.6f;
        [Tooltip("ขนาดสูงสุดบนจอ (สัดส่วนความสูงจอ) กันกล้องอยู่ใกล้แล้วหมอกบังจอ")]
        [Range(0.02f, 0.5f)] public float stepHazeMaxScreen = 0.18f;

        [Header("ควันพุ่งลง/กระแทกพื้น — หมอกแบบเดียวกัน แต่ใหญ่และทึบกว่า (scale 1 = หุ่นทั้งตัวลงพื้น ต่อเท้าหนึ่งข้าง)")]
        [Tooltip("วัสดุหมอกเนื้อแน่นกว่า (soft particle จางสั้นกว่า) — ว่าง = ใช้ stepHazeMaterial")]
        public Material landingHazeMaterial;
        [Tooltip("สีดิน | alpha = ความทึบตอน scale 1 (scale น้อยลง = จางลงด้วย)")]
        public Color landingHazeColor = new Color(0.84f, 0.77f, 0.66f, 0.85f);
        [Tooltip("จำนวนก้อนวงนอก — วงในหนาแน่นเพิ่มอีกครึ่งหนึ่งซ้อนทับ")]
        public int landingHazePuffs = 18;
        [Tooltip("รัศมีจุดเกิดควันรอบฝ่าเท้า (เมตร) — เกิดชิดเท้าแล้วฟุ้งออกตาม landingHazeSpread")]
        public float landingHazeRadius = 1.5f;
        public Vector2 landingHazeSize = new Vector2(3.5f, 5.5f);
        public Vector2 landingHazeLife = new Vector2(1.2f, 1.6f);
        [Tooltip("ความเร็วฟุ้งออกด้านข้าง / ลอยขึ้น (m/s)")]
        public float landingHazeSpread = 8f;
        public float landingHazeRise = 0.6f;
        [Range(0.02f, 0.6f)] public float landingHazeMaxScreen = 0.35f;
        [Tooltip("กระทืบ (ยกเท้าค้างแล้วปล่อย) — เท่าของควันลงพื้น")]
        [Range(0f, 1f)] public float stompHazeScale = 0.45f;
        [Tooltip("ยันพื้น/ลุก/ดิ้นหลุดกอด (Play เดิม) — เท่าของควันลงพื้น ก่อนคูณแรงและ dust")]
        [Range(0f, 1f)] public float impactHazeScale = 0.4f;
        [Tooltip("ความทึบสูงสุดของควันกระทืบ/ยันพื้น (เกิดระหว่างเดินได้ ไม่ให้เข้มเท่าตอนพุ่งลง)")]
        [Range(0f, 1f)] public float lightImpactHazeAlpha = 0.5f;

        private bool UseHaze => stepHaze && stepHazeMaterial != null;

        /// <summary>เท้าปักพื้นตอนเดิน — จอสั่น/เสียงเท่าเดิม ควันเป็นหมอกบางรอบเท้า แรงตามความเร็วเท้าลง (m/s)</summary>
        public static void PlayStep(Vector3 position, float landingSpeed)
        {
            FootstepEffect config = Instance;
            if (config == null || Application.isBatchMode) return;

            CameraShake.Add(position, config.footstepShake, config.footstepShakeDuration);
            WorldSound.Play(config.footstepClips, position, config.footstepVolume, config.footstepPitch);
            float strength = Mathf.Lerp(config.footstepMinStrength, 1f, config.footstepFullSpeed > 0f ? Mathf.Clamp01(landingSpeed / config.footstepFullSpeed) : 1f);
            if (!config.UseHaze) { SpawnDust(config, position, strength, strength); return; }
            float size = Mathf.Lerp(0.75f, 1f, strength);
            Color color = config.stepHazeColor;
            color.a *= strength;
            SpawnHaze("StepHaze", config, config.stepHazeMaterial, 0.8f, position, color,
                Mathf.Max(2, Mathf.RoundToInt(config.stepHazePuffs * Mathf.Lerp(0.6f, 1f, strength))),
                config.stepHazeRadius, config.stepHazeSize * size, config.stepHazeLife,
                config.stepHazeSpread * size, 1f, config.stepHazeRise, config.stepHazeMaxScreen);
        }

        /// <summary>หุ่นพุ่งลง/กระแทกพื้น: ควันหมอกฟุ้งเป็นวงแบนรอบจุด (เรียกทีละเท้า) ไม่มีเสียง/สั่น — ผู้เรียกเล่นเอง | scale 1 = ลงทั้งตัว</summary>
        public static void PlayLandingHaze(Vector3 ground, float scale = 1f, bool dense = true)
        {
            FootstepEffect config = Instance;
            if (config == null || Application.isBatchMode || !config.UseHaze || scale <= 0f) return;

            float size = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(scale));
            Color color = config.landingHazeColor;
            color.a *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(scale));
            Material material = dense && config.landingHazeMaterial ? config.landingHazeMaterial : config.stepHazeMaterial;
            if (!dense) color.a = Mathf.Min(color.a, config.lightImpactHazeAlpha); // กระทืบ/ยันพื้น: เกิดระหว่างเดินได้ — คงความบาง
            int count = Mathf.Max(4, Mathf.RoundToInt(config.landingHazePuffs * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(scale))));
            // วงนอกฟุ้งออก + วงในแน่นกว่าซ้อนทับรอบเท้า (ชุดเดียวกัน เกิดพร้อมกัน ไม่ใช่ละลอกสอง) — ผู้ใช้ 2026-12-26: ตอนพุ่งลงต้องเข้มพอให้เห็น
            SpawnHaze("LandingHaze", config, material, 0.9f, ground, color, count,
                config.landingHazeRadius * size, config.landingHazeSize * size, config.landingHazeLife,
                config.landingHazeSpread * size, 0.25f, config.landingHazeRise, config.landingHazeMaxScreen);
            if (dense) SpawnHaze("LandingHazeCore", config, material, 0.9f, ground, color, Mathf.Max(3, count / 2),
                config.landingHazeRadius * size * 0.45f, config.landingHazeSize * (size * 0.8f), config.landingHazeLife,
                config.landingHazeSpread * size * 0.45f, 0.25f, config.landingHazeRise, config.landingHazeMaxScreen);
        }

        /// <summary>กระทืบ — ควันลงพื้นขนาด stompHazeScale (ไม่มีประกายไฟ/ลายแตก)</summary>
        public static void PlayStompHaze(Vector3 ground)
        {
            FootstepEffect config = Instance;
            if (config != null) PlayLandingHaze(ground, config.stompHazeScale, false);
        }

        // ก้อนหมอกนุ่มขอบเบลอเกิดรอบวง ฟุ้งออกด้านข้าง ค่อย ๆ จางเข้า-ออก ลอยขึ้นช้า ๆ แล้วลบตัวเอง
        // วัสดุเปิด soft particle — ตรงที่ชนพื้น/ตัวหุ่นจางเอง ไม่เห็นขอบตัด
        private static void SpawnHaze(string name, FootstepEffect config, Material material, float holdAlpha, Vector3 position, Color color, int count,
            float radius, Vector2 size, Vector2 life, float spread, float settle, float riseSpeed, float maxScreen)
        {
            var go = new GameObject(name);
            go.transform.position = position + Vector3.up * 0.1f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spread * 0.5f, spread);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.maxParticles = count;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f); // วงนอนราบกับพื้น พุ่งออกด้านข้าง
            shape.radius = radius;
            shape.radiusThickness = 1f;               // เกิดใต้/รอบฝ่าเท้า (ไม่เกินราวหนึ่งช่วงเท้า) แล้วฟุ้งออกด้านข้างตามเวลา — ผู้ใช้ 2026-12-26

            ParticleSystem.VelocityOverLifetimeModule rise = ps.velocityOverLifetime;
            rise.enabled = true;
            rise.space = ParticleSystemSimulationSpace.World;
            rise.x = new ParticleSystem.MinMaxCurve(0f);
            rise.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.6f, riseSpeed);
            rise.z = new ParticleSystem.MinMaxCurve(0f);

            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = new ParticleSystem.MinMaxCurve(spread * settle); // settle < 1 = พุ่งออกเร็วตอนแรกแล้วหน่วงลงเหลือเท่านี้
            drag.dampen = 0.08f;

            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.35f)));

            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(holdAlpha, 0.55f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.pivot = new Vector3(0f, 0.5f, 0f);   // ยกก้อนขึ้นให้ขอบล่างแตะพื้น ไม่จมพื้น
            renderer.maxParticleSize = maxScreen;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            ps.Play();
            Object.Destroy(go, life.y + 0.5f); // กันค้าง แม้ stopAction ไม่ทำงาน
        }

        /// <summary>เท้า/มือยักษ์ปักพื้นแรง (ยันพื้น ลุก ดิ้นหลุด) — strength 0..1 | dust = คูณขนาดควัน (0 = เสียง/สั่นอย่างเดียว)</summary>
        public static void Play(Vector3 position, float strength, float dust = 1f)
        {
            FootstepEffect config = Instance;
            if (config == null || Application.isBatchMode) return;

            strength = Mathf.Clamp01(strength);
            CameraShake.Add(position, config.footstepShake * strength, config.footstepShakeDuration);
            WorldSound.Play(config.footstepClips, position, config.footstepVolume * Mathf.Lerp(0.65f, 1f, strength), config.footstepPitch);
            if (dust <= 0f) return;
            if (config.UseHaze) PlayLandingHaze(position, config.impactHazeScale * dust * Mathf.Lerp(0.7f, 1f, strength), false);
            else SpawnDust(config, position, strength, dust);
        }

        private static void SpawnDust(FootstepEffect config, Vector3 position, float strength, float scale)
        {
            if (config.dustPrefab == null || scale <= 0f) return;

            // สองก้อนซ้ายขวา ให้ดูเป็นฝุ่นกระจายรอบเท้า ไม่ใช่ควันจุดเดียว
            Vector3 side = Random.insideUnitSphere; side.y = 0f;
            side = side.sqrMagnitude > 0.001f ? side.normalized : Vector3.right;
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = position + side * ((i == 0 ? 2.5f : -2.5f) * scale);
                GameObject dust = Object.Instantiate(config.dustPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                dust.transform.localScale = Vector3.one * config.dustScale * scale * Mathf.Lerp(0.7f, 1f, strength);
                float life = 0f;
                foreach (ParticleSystem ps in dust.GetComponentsInChildren<ParticleSystem>())
                {
                    ParticleSystem.MainModule main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.loop = false;
                    life = Mathf.Max(life, main.duration + main.startLifetime.constantMax);
                    ps.Play();
                }
                Object.Destroy(dust, Mathf.Max(1f, life));
            }
        }
    }
}
