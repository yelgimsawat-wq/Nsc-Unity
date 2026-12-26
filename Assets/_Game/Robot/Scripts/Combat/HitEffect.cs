using Nsc.GameCore;
using UnityEngine;

namespace Nsc.Robots
{
    /// <summary>ตอนโดนตีหรือกันหมัดได้: หยุดภาพ จอสั่น เสียงเหล็ก ประกายไฟ — ปรับค่าที่ Resources/HitEffect | ภาพและเสียงล้วน ไม่แตะดาเมจ</summary>
    [CreateAssetMenu(menuName = "NSC/HitEffect", fileName = "HitEffect")]
    public class HitEffect : SharedSettings<HitEffect>
    {
        [Header("ปะทะ (หมัด เตะ ดาบ / บอสตีหุ่น)")]
        [Tooltip("ดาเมจตั้งแต่ค่านี้ = ปะทะหนัก")]
        public float heavyHitDamage = 30f;
        [Tooltip("เสียงหลักตอนปะทะ — ควรเป็นเหล็กกระแทก ไม่ใช่เสียงหมัดคน (ฟังเป็นการ์ตูน)")]
        public AudioClip[] lightHitClips;
        public AudioClip[] heavyHitClips;
        [Range(0f, 1f)] public float hitVolume = 1f;
        public Vector2 hitPitch = new Vector2(0.8f, 0.95f);
        [Tooltip("ปะทะหนักใช้ pitch ต่ำกว่า ให้เสียงทุ้มหนัก")]
        public Vector2 heavyHitPitch = new Vector2(0.55f, 0.68f);
        [Tooltip("เสียงทุ้มซ้อนใต้ปะทะหนัก (เช่นระเบิดลด pitch) — ว่าง = ไม่ซ้อน")]
        public AudioClip[] heavyHitBoomClips;
        [Range(0f, 1f)] public float heavyHitBoomVolume = 0.45f;
        public Vector2 heavyHitBoomPitch = new Vector2(0.5f, 0.6f);
        [Tooltip("กล้องค้างนิ่งก่อนสั่น (วินาที) — hit-stop ฝั่งกล้อง ไม่แตะ Time.timeScale")]
        public float lightHitFreeze = 0.045f;
        public float heavyHitFreeze = 0.085f;
        public float lightHitShake = 0.7f;
        public float heavyHitShake = 1.25f;
        public float hitShakeDuration = 0.4f;
        [Tooltip("ซูมเข้าแวบหนึ่ง (องศา FOV)")]
        public float lightFovKick = 1.5f;
        public float heavyFovKick = 4f;
        public Material sparkMaterial;
        public int lightSparkCount = 18;
        public int heavySparkCount = 40;
        public float sparkSpeed = 32f;
        public float sparkSize = 0.7f;

        [Header("ตั้งการ์ดรับหมัด (หุ่น IK ยกแขนกัน)")]
        [Tooltip("เสียงหมัดกระทบ — เล่นซ้อนกับเสียงเหล็กปกติ (lightHitClips) ที่ blockHitPitch")]
        public AudioClip[] blockHitClips;
        [Range(0f, 1f)] public float blockHitVolume = 0.9f;
        [Tooltip("pitch ของเสียงเหล็กตอนกันได้ — สูงกว่าโดนเข้าตัว = ดังกริ๊ง ไม่ใช่ตูม")]
        public Vector2 blockHitPitch = new Vector2(1.3f, 1.5f);

        [Header("ลายแตกการ์ตูนตรงจุดกระทบ (หันเข้ากล้อง)")]
        [Tooltip("ปิด = เหลือประกายไฟแบบเดิม")]
        public bool comicBurst = true;
        public Material burstMaterial;
        [Tooltip("เศษแหลมกระเด็น + เส้นลมสะบัด")]
        public Material spikeMaterial;
        [Tooltip("ดาเมจตั้งแต่ค่านี้ = ระดับกลาง (หนัก = heavyHitDamage)")]
        public float mediumHitDamage = 18f;
        [Tooltip("ขนาดลาย (ม.) เบา / กลาง / หนัก")]
        public Vector3 burstSize = new Vector3(4f, 6f, 9f);
        [Tooltip("เด้งขยายแล้วหายในกี่วินาที")]
        public float burstLife = 0.2f;
        [Tooltip("เศษแหลมกระเด็น ระดับกลาง / หนัก (เบา = ไม่มี)")]
        public Vector2Int burstShards = new Vector2Int(5, 10);
        public float shardSpeed = 30f;
        public float shardSize = 0.5f;
        [Tooltip("กันหมัดได้ = ลายเบาย่อเหลือเท่านี้")]
        [Range(0f, 1f)] public float blockBurstScale = 0.55f;

        [Header("เส้นลมสะบัดตามมือ/เท้าที่พุ่งเร็ว (ทุกเครื่อง — ดูจากตำแหน่งที่ซิงก์อยู่แล้ว)")]
        public bool strikeStreak = true;
        [Tooltip("ความเร็วปลายแขนเทียบไหล่ (เท่าของความยาวแขนต่อวินาที) ที่เริ่มมีเส้น — หมัดเบาพุ่งสูงสุด ≈ 4.7, ชาร์จเต็ม ≈ 9 (คำนวณจาก IKCombat ยังไม่ได้วัดจากการต่อยจริง)")]
        public float streakMinSpeed = 3f;
        [Tooltip("เกณฑ์ของขา (เท่าของความยาวขาต่อวินาที) — ถีบ ≈ 6, ก้าวเดินไม่ควรถึง")]
        public float legStreakMinSpeed = 4.5f;
        [Tooltip("เส้นยาวตามหลังกี่วินาที (เร็ว = ยาว)")]
        public float streakTime = 0.16f;
        [Tooltip("ความกว้างหัวเส้น (เท่าของความยาวแขน)")]
        public float streakWidth = 0.45f;

        /// <summary>ระหว่างคัตซีน (AssemblyCutscene ตั้ง) — ปิดลายแตกและเส้นลม เหลือประกายไฟ/เสียง/สั่นเดิม (ควันลงพื้นอยู่ที่ FootstepEffect.PlayLandingHaze)</summary>
        public static bool ComicSuppressed;

        /// <summary>หมัด/เตะ/ดาบเข้าเป้า หรือบอสตีโดนหุ่น — surfaceNormal ชี้ออกจากผิวที่โดน (ทางที่ประกายไฟกระเด็น)</summary>
        public static void Play(Vector3 position, Vector3 surfaceNormal, float damage)
        {
            HitEffect config = Instance;
            if (config == null || Application.isBatchMode) return;

            bool heavy = damage >= config.heavyHitDamage;
            CameraShake.Freeze(heavy ? config.heavyHitFreeze : config.lightHitFreeze);
            CameraShake.Add(position, heavy ? config.heavyHitShake : config.lightHitShake, config.hitShakeDuration);
            CameraShake.KickFov(heavy ? config.heavyFovKick : config.lightFovKick);

            AudioClip[] clips = heavy && config.heavyHitClips != null && config.heavyHitClips.Length > 0
                ? config.heavyHitClips : config.lightHitClips;
            WorldSound.Play(clips, position, config.hitVolume, heavy ? config.heavyHitPitch : config.hitPitch);
            if (heavy) WorldSound.Play(config.heavyHitBoomClips, position, config.heavyHitBoomVolume, config.heavyHitBoomPitch);
            SpawnSparks(config, position, surfaceNormal, heavy ? config.heavySparkCount : config.lightSparkCount, heavy);
            SpawnBurst(config, position, heavy ? 2 : damage >= config.mediumHitDamage ? 1 : 0, 1f);
        }

        /// <summary>
        /// ตั้งการ์ดรับหมัด: เสียงหมัดกระทบเหล็ก (blockHitClips) ซ้อนเสียงเหล็กปกติแบบ pitch สูง (ดังกริ๊ง ต่างจากโดนเข้าตัวที่ทุ้ม)
        /// กล้องสั่น/ประกายไฟเบากว่าโดนจริง — ให้รู้สึกว่ารับไว้ได้
        /// </summary>
        public static void PlayBlock(Vector3 position, Vector3 surfaceNormal)
        {
            HitEffect config = Instance;
            if (config == null || Application.isBatchMode) return;

            CameraShake.Freeze(config.lightHitFreeze);
            CameraShake.Add(position, config.lightHitShake * 0.6f, config.hitShakeDuration * 0.6f);
            WorldSound.Play(config.blockHitClips, position, config.blockHitVolume, config.hitPitch);
            WorldSound.Play(config.lightHitClips, position, config.blockHitVolume, config.blockHitPitch);
            SpawnSparks(config, position, surfaceNormal, config.lightSparkCount, false);
            SpawnBurst(config, position, 0, config.blockBurstScale);
        }

        // ลายแตกทรงแหลมก้อนเดียว เด้งขยายแล้วหาย + เศษแหลมกระเด็น (ระดับกลาง/หนัก) — level 0 เบา / 1 กลาง / 2 หนัก
        private static void SpawnBurst(HitEffect config, Vector3 position, int level, float scale)
        {
            if (ComicSuppressed || !config.comicBurst || config.burstMaterial == null || scale <= 0f) return;

            float size = (level == 2 ? config.burstSize.z : level == 1 ? config.burstSize.y : config.burstSize.x) * scale;
            // ยกออกมาทางกล้องนิดหนึ่ง ไม่ให้จมในผิวเกราะที่โดน
            Camera cam = Camera.main;
            if (cam != null) position += (cam.transform.position - position).normalized * (size * 0.3f);

            ParticleSystem burst = NewBurst("HitBurst", position, Quaternion.identity, config.burstMaterial, level == 2 ? 2 : 1);
            ParticleSystem.MainModule main = burst.main;
            main.duration = 0.05f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(config.burstLife * 0.85f, config.burstLife * 1.15f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.ShapeModule shape = burst.shape;
            shape.enabled = false;
            SizeCurve(burst, new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1.15f), new Keyframe(1f, 0.95f));
            FadeOut(burst, 0.55f);
            burst.Play();

            int shards = level == 2 ? config.burstShards.y : level == 1 ? config.burstShards.x : 0;
            if (shards <= 0 || config.spikeMaterial == null) return;
            ParticleSystem spikes = NewBurst("HitBurstShards", position, Quaternion.identity, config.spikeMaterial, shards);
            ParticleSystem.MainModule sm = spikes.main;
            sm.duration = 0.05f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(config.shardSpeed * 0.6f, config.shardSpeed * (level == 2 ? 1.3f : 1f));
            sm.startSize = new ParticleSystem.MinMaxCurve(config.shardSize * 0.6f, config.shardSize * (level == 2 ? 1.4f : 1f));
            ParticleSystem.ShapeModule ss = spikes.shape;
            ss.shapeType = ParticleSystemShapeType.Sphere;
            ss.radius = size * 0.15f;
            Stretch(spikes, 5f);
            FadeOut(spikes, 0.5f);
            spikes.Play();
        }

        // ระบบอนุภาคแบบยิงครั้งเดียว ลบตัวเองเมื่อจบ (ไม่ค้างในฉาก)
        private static ParticleSystem NewBurst(string name, Vector3 position, Quaternion rotation, Material material, int count)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(position, rotation);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 2;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return ps;
        }

        private static void SizeCurve(ParticleSystem ps, params Keyframe[] keys)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
        }

        // คงความทึบเต็มจน fadeFrom ของอายุ แล้วจางหาย — ลายการ์ตูนไม่ควรจางตั้งแต่แรก
        private static void FadeOut(ParticleSystem ps, float fadeFrom)
        {
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeFrom), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        // อนุภาคยืดตามทิศที่พุ่ง — ภาพ ComicSpike หัวอยู่ซ้าย
        private static void Stretch(ParticleSystem ps, float length)
        {
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = length;
            renderer.velocityScale = 0f;
        }

        private static void SpawnSparks(HitEffect config, Vector3 position, Vector3 normal, int count, bool heavy)
        {
            if (count <= 0) return;
            if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;

            var go = new GameObject("HitSparks");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, heavy ? 0.5f : 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(config.sparkSpeed * 0.35f, config.sparkSpeed * (heavy ? 1.3f : 1f));
            main.startSize = new ParticleSystem.MinMaxCurve(config.sparkSize * 0.4f, config.sparkSize);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.55f), new Color(1f, 0.5f, 0.12f));
            main.gravityModifier = 3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 4;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = heavy ? 55f : 40f;
            shape.radius = 0.4f;

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1.2f;
            if (config.sparkMaterial != null) renderer.sharedMaterial = config.sparkMaterial;

            ps.Play();

            // แสงวาบที่จุดปะทะ — อนุภาคใหญ่ก้อนเดียว อายุสั้นมาก
            if (config.sparkMaterial != null)
            {
                var flashGo = new GameObject("HitFlash");
                flashGo.transform.position = position;
                ParticleSystem flash = flashGo.AddComponent<ParticleSystem>();
                flash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule fm = flash.main;
                fm.duration = 0.1f;
                fm.loop = false;
                fm.startLifetime = 0.08f;
                fm.startSpeed = 0f;
                fm.startSize = config.sparkSize * (heavy ? 14f : 8f);
                fm.startColor = new Color(1f, 0.85f, 0.6f, 0.9f);
                fm.maxParticles = 1;
                fm.stopAction = ParticleSystemStopAction.Destroy;
                ParticleSystem.EmissionModule fe = flash.emission;
                fe.rateOverTime = 0f;
                fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                ParticleSystem.ShapeModule fs = flash.shape;
                fs.enabled = false;
                flashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = config.sparkMaterial;
                flash.Play();
            }
        }
    }
}
