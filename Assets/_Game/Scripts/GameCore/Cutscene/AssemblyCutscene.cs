using Nsc.BoneLimb;
using Nsc.GameCore;
using Nsc.Robots;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Nsc.Cinematics
{
    /// <summary>
    /// คัตซีนประกอบร่างก่อนเริ่มแมตช์ (LimbSelection เรียก Play บนทุกเครื่อง แล้วหน่วงเฟส Playing ไว้ <see cref="Duration"/> วิ)
    /// เรื่องเดียวต่อเนื่องในสนามจริง: ลำตัวดิ่งอยู่บนฟ้าเหนือสนาม แขนขาพุ่งตามมากระแทกติดทีละชิ้น (ตัวสะบัดตามแรง แล้วลองแรงชิ้นที่ติด)
    /// → ครบร่าง ทิ้งตัวดิ่ง → superhero landing: กระแทกพื้น คุกเข่าหมัดปักพื้น เงยหน้า ลุก → ยกการ์ดตามปกติ กล้องเลื่อนกลับมุมเล่น
    ///
    /// ไม่แตะเกมเพลย์/เน็ตเวิร์ก: ขยับแค่กระดูกที่มองเห็นหลัง IK ของ RobotIKControl ทุกเฟรม และใช้กล้องของตัวเอง — ตัวหุ่นจริงยืนอยู่ที่พื้นตลอด
    /// เวลา มุมกล้อง แรงสั่น เสียง อยู่ใน Resources/AssemblyCutsceneData
    /// ท่าทั้งตัว = คลิปคีย์เฟรม RobotLanding (ปั้นใน Blender: Documents\Blender\RobotLanding.blend) เล่นทับ IK ตั้งแต่วินาทีแรก
    /// ชิ้นส่วนที่ยังไม่ติดเลื่อนออกจากข้อต่อด้วยโค้ด แบบเดียวกับกด R ต่อคืน — เวลาติด (Snap) ต้องตรงกับเฟรมที่ตัวสะบัดในคลิป
    /// ประกายไฟ/ฝุ่น/กล้องสั่น/เสียงหลัก ใช้ของเกมเดิม (HitEffect) — เสียงที่ซ้อนเพิ่มอยู่ใน AssemblyCutscene.Sound.cs
    /// shortcut: หน้าตาฝุ่น/ลม/เมฆ และเสียงกลไกยังสร้างจากโค้ด — ย้ายเป็น prefab เมื่อต้องให้คนไม่เขียนโค้ดปรับเอง
    /// </summary>
    [DefaultExecutionOrder(2000)] // LateUpdate ต้องมาหลัง IK ของ RobotIKControl
    public partial class AssemblyCutscene : MonoBehaviour // เสียงแยกไว้ที่ AssemblyCutscene.Sound.cs
    {
        private AssemblyCutsceneData data; // ค่าทุกอย่างของคัตซีน (เวลา มุมกล้อง แรงสั่น เสียง) — ปรับใน Inspector

        private RobotIKControl robot;
        private IKLimb[] limbs;
        private ParticleSystem wind, clouds, dust;
        private AudioSource roar;              // เสียงลมกรรโชกตอนดิ่ง
        private AudioListener ear;             // หูของกล้องเล่น — ปิดไว้ระหว่างคัตซีน ให้ได้ยินจากมุมกล้องคัตซีน
        private Material softDot;
        private Camera cam;
        private Transform hips;
        private Transform[] bones;             // กระดูกทั้งตัว — คืนท่าก่อนคลิปทุกเฟรม และใช้ผสมท่าจากคลิปกลับเข้าท่า IK ตอนจบ
        private Vector3[] bonePosition, startPosition;
        private Quaternion[] boneRotation, startRotation;
        private float height, time, last = -1f;
        private readonly Vector3[] ikHand = new Vector3[4], clipHand = new Vector3[4]; // ปลายแขนขา ท่า IK / ท่าคลิป ช่วงผสมตอนจบ
        private bool cuesDue;                  // เวลาเดินแล้วในเฟรมนี้ — เล่นเอฟเฟกต์หลังจัดท่า (ใน LateUpdate)

        /// <summary>เวลาที่ server ต้องรอก่อนเริ่มแมตช์ — 0 = ฉากไม่มีหุ่น IK ไม่ต้องเล่น | เผื่อภาพหยุดแวบตอนกระแทก 5 ครั้ง</summary>
        public static float Duration() => CanPlay && FindFirstObjectByType<RobotIKControl>() ? AssemblyCutsceneData.Instance.length / AssemblyCutsceneData.Instance.speed + 0.5f : 0f;

        // ไม่มีไฟล์ค่าหรือไม่มีคลิปท่า = ไม่มีอะไรให้เล่น
        private static bool CanPlay => AssemblyCutsceneData.Instance && AssemblyCutsceneData.Instance.clip;

        public static void Play()
        {
            if (!CanPlay)
            {
                Debug.LogWarning("[AssemblyCutscene] ไม่พบ Resources/AssemblyCutsceneData หรือยังไม่ได้ใส่คลิป — ข้ามคัตซีน");
                return;
            }
            RobotIKControl target = FindFirstObjectByType<RobotIKControl>();
            if (!target || FindFirstObjectByType<AssemblyCutscene>()) return;
            new GameObject(nameof(AssemblyCutscene)).AddComponent<AssemblyCutscene>().robot = target;
        }

        private Vector3 Ground => robot.transform.position;
        /// <summary>จุดบนตัวหุ่นตอนยืนที่พื้น: สูงเป็นสัดส่วนของความสูงหุ่น (0 = พื้น, 1 = ยอดหัว)</summary>
        private Vector3 Body(float up) => Ground + Vector3.up * (height * up);
        /// <summary>กลางลำตัวของหุ่นตามท่าปัจจุบัน (ตามตัวขึ้นไปบนฟ้าด้วย)</summary>
        private Vector3 Chest => hips.position + Vector3.up * (height * 0.14f);

        private void Start()
        {
            data = AssemblyCutsceneData.Instance;
            limbs = robot.Limbs;
            for (int i = 0; i < limbs.Length; i++)
                Debug.Assert(data.snap[i] + data.seatTime < data.landStart, "[AssemblyCutscene] ชิ้นส่วนต้องเข้าที่ครบก่อนเริ่มลงพื้น");
            // ความสูงจากกระดูก ไม่ใช้ bounds ของ renderer (SkinnedMesh bounds บวมจนกล้องถอยไกลเกิน หุ่นเล็กในจอ)
            height = (limbs[0].root.position.y - Ground.y) * 1.3f;

            hips = limbs[2].root.parent;
            bones = hips.parent.GetComponentsInChildren<Transform>();
            bonePosition = new Vector3[bones.Length];
            boneRotation = new Quaternion[bones.Length];
            startPosition = new Vector3[bones.Length];
            startRotation = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) bones[i].GetLocalPositionAndRotation(out startPosition[i], out startRotation[i]);

            // กล้องคัตซีนเห็นสนามจริงทั้งหมด (ท้องฟ้า พื้น อัฒจันทร์) แบบเดียวกับกล้องเล่น
            cam = new GameObject("CutsceneCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.depth = 100f;
            cam.fieldOfView = data.fov;
            cam.nearClipPlane = height * 0.02f;
            Camera main = Camera.main;
            cam.farClipPlane = main ? main.farClipPlane : height * 40f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            // เสียง 3D ของเอฟเฟกต์เกิดที่หุ่นบนฟ้า ไกลจากกล้องเล่นบนพื้นจนแทบไม่ได้ยิน — ย้ายหูมาที่กล้องคัตซีน
            ear = FindFirstObjectByType<AudioListener>();
            if (ear) ear.enabled = false;
            cam.gameObject.AddComponent<AudioListener>();
            BuildWind();
            BuildSound();
        }

        // ลมตีขึ้นรอบตัว = รู้สึกว่ากำลังดิ่งลง: อนุภาคโปร่งแสงขอบนุ่ม ยืดตามความเร็ว พุ่งขึ้นในแนวโลก ห่อกล้องไว้
        // (โปร่งแสง = ไม่เขียน depth → เส้นขอบการ์ตูนของกล้องไม่ทาขอบดำ แบบแผ่นทึบที่ดูเป็นของปลอม)
        private void BuildWind()
        {
            const int n = 32;
            var dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - (n - 1) * 0.5f, y - (n - 1) * 0.5f).magnitude / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            dot.Apply();
            softDot = new Material(Shader.Find("Sprites/Default")) { mainTexture = dot };

            wind =new GameObject("Wind").AddComponent<ParticleSystem>();
            wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            wind.transform.SetParent(cam.transform, false);
            wind.transform.localPosition = Vector3.forward * (height * 1.6f);
            ParticleSystem.MainModule main = wind.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(height * 0.004f, height * 0.012f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.12f), new Color(0.85f, 0.93f, 1f, 0.3f));
            main.maxParticles = 300;
            ParticleSystem.ShapeModule shape = wind.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(height * 2.4f, height * 2f, height * 2.2f);
            ParticleSystem.EmissionModule emission = wind.emission;
            emission.rateOverTime = 160f;
            ParticleSystem.VelocityOverLifetimeModule velocity = wind.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(height * 5f, height * 9f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            ParticleSystem.ColorOverLifetimeModule fade = wind.colorOverLifetime; // ค่อยๆ โผล่แล้วค่อยๆ จาง ไม่วาบ
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var look = wind.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.025f;
            look.lengthScale = 1f;
            look.material = softDot;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wind.Play();

            // ปุยเมฆก้อนใหญ่จางๆ พุ่งผ่านกล้องขึ้นไป — ฟ้าโล่งไม่มีอะไรให้เทียบ ไม่มีเมฆผ่าน = ดูลอยค้าง
            clouds = Instantiate(wind, wind.transform.parent);
            main = clouds.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(height * 0.4f, height * 1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.12f), new Color(0.92f, 0.95f, 1f, 0.28f));
            main.maxParticles = 40;
            emission = clouds.emission;
            emission.rateOverTime = 9f;
            velocity = clouds.velocityOverLifetime;
            velocity.y = new ParticleSystem.MinMaxCurve(height * 6f, height * 8f);
            clouds.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
            clouds.Play();
        }

        // ฝุ่นวงแหวนตอนกระแทกพื้น: ก้อนฝุ่นทรายพุ่งออกรอบตัวเลียดพื้น แล้วหน่วงหยุดก่อนถึงกล้อง (~1 เท่าความสูงหุ่น) ไม่ฟุ้งบังท่า
        private void BurstDust()
        {
            dust = new GameObject("LandingDust").AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.SetParent(transform, false);
            dust.transform.position = Ground + Vector3.up * (height * 0.02f);
            ParticleSystem.MainModule main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(height * 1.2f, height * 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(height * 0.08f, height * 0.18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.62f, 0.44f, 0.45f), new Color(0.58f, 0.46f, 0.33f, 0.65f));
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 280) });
            ParticleSystem.ShapeModule shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle; // วงกลมนอนราบ พุ่งออกตามรัศมี
            shape.radius = height * 0.15f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.LimitVelocityOverLifetimeModule brake = dust.limitVelocityOverLifetime;
            brake.enabled = true;
            brake.drag = 2.5f; // ระยะไกลสุด ≈ ความเร็วต้น / 2.5 ≈ 1 เท่าความสูงหุ่น
            ParticleSystem.VelocityOverLifetimeModule rise = dust.velocityOverLifetime;
            rise.enabled = true;
            rise.space = ParticleSystemSimulationSpace.World;
            rise.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            rise.y = new ParticleSystem.MinMaxCurve(height * 0.01f, height * 0.05f); // ลอยต่ำ ไม่บังท่า
            rise.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            ParticleSystem.SizeOverLifetimeModule grow = dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.5f));
            ParticleSystem.RotationOverLifetimeModule spin = dust.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var look = dust.GetComponent<ParticleSystemRenderer>();
            look.material = softDot;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dust.Play();
        }

        private void Update()
        {
            if (!robot || !cam) { Destroy(gameObject); return; }
            // คืนท่าก่อนคลิปให้กระดูกทุกชิ้นก่อน IK ของเฟรมนี้ — กระดูกที่ IK ไม่ได้เขียนทุกเฟรม (สะโพก สันหลัง คอ หัว)
            // จะได้ไม่ค้างท่าจากคลิปเข้าไปในแมตช์ และโคนแขนขาที่ถูกเลื่อนออกจะไม่สะสม
            for (int i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(startPosition[i], startRotation[i]);

            if (!CameraShake.IsFrozen) // ภาพหยุดแวบตอนชิ้นส่วนกระแทก — เวลาของคัตซีนหยุดด้วย
            {
                last = time;
                time += Time.deltaTime * data.speed;
                cuesDue = true;
            }
            UpdateSound();
            if (time >= data.length) Destroy(gameObject);
        }

        private bool Crossed(float at) => last < at && time >= at;

        // เสียง + ประกายไฟ + ฝุ่น + กล้องสั่น ของเกมเดิม ตามจังหวะของภาพ
        private void PlayCues()
        {
            SoundCues();
            if (Crossed(0.1f)) Swing(1f);                                          // ชิ้นส่วนพุ่งเข้ามา
            for (int i = 0; i < limbs.Length; i++)
            {
                Vector3 joint = limbs[i].root.position;
                if (Crossed(data.cutStart[i])) Swing(0.7f);                             // กล้องพุ่งเข้าจุดเชื่อม
                // เริ่มกระชากชิ้นเข้ามา — แขนซ้ายเริ่มดึงที่ 0 วิพอดี แต่ Crossed ไม่จับเวลา 0 (เฟรมแรก last = 0) จึงกันขั้นต่ำไว้
                if (Crossed(Mathf.Max(0.01f, data.snap[i] - data.pullTime))) CameraShake.Add(joint, data.pullShake, 0.35f);
                if (Crossed(data.snap[i])) // เสียบเข้าล็อก
                {
                    Vector3 outward = Vector3.ProjectOnPlane(joint - hips.position, Vector3.up).normalized;
                    HitEffect.Play(joint, outward, data.reattachImpact);
                }
            }
            if (Crossed(data.complete)) Swing(1f);                                      // ครบร่าง ทิ้งตัวดิ่ง
            if (Crossed(data.landStart)) // ตัดลงมาที่พื้น — ลมหมดหน้าที่
            {
                wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (Crossed(data.landStart + data.landAt)) // ทั้งตัวกระแทกพื้น: ฝุ่น + ภาพหยุดแวบ + ประกายไฟตรงที่หมัดปัก
            {
                Vector3 fist = limbs[1].tip.position;
                FootstepEffect.Play(Ground, 1f); // ฝุ่นขนาดปกติ — ใหญ่กว่านี้ฟุ้งขาวเต็มจอจนบังท่า
                HitEffect.Play(new Vector3(fist.x, Ground.y, fist.z), Vector3.up, 999f);
                CameraShake.Add(Ground, data.impactShake, data.impactShakeDuration); // พื้นสะเทือนต่อยาวๆ หลังกระแทก = ของหนักหลายพันตัน
                CameraShake.KickFov(data.impactFovKick);
                BurstDust();
            }
            if (Crossed(data.landStart + data.riseAt))   // ยันตัวลุก
            {
                FootstepEffect.Play(Ground, 0.5f);
                CameraShake.Add(Ground, data.riseShake, data.riseShakeDuration);
            }
        }

        // ทิศที่ชิ้นส่วนลอยออกจากตัว (ไม่ normalize: ยาว = ระยะไกลสุดเป็นเท่าของความสูงหุ่น) — แขนมาจากข้าง ขามาจากข้างล่าง
        private Vector3 FarDirection(int i)
        {
            IKLimb limb = limbs[i];
            return robot.transform.rotation * (limb.isArm ? new Vector3(limb.Side * 2.5f, 0.5f, -0.3f) : new Vector3(limb.Side * 0.6f, -1.2f, -0.3f));
        }

        private void LateUpdate()
        {
            if (!robot || !cam) return;
            PlayClip();
            // ร่วงลงจริงระหว่างประกอบ (กล้องตามตัว พื้นข้างล่างค่อยๆ ขยับขึ้น)
            // ระยะร่วงเพิ่มนี้ค่อยๆ คืนหมดในช่วงที่คลิปดิ่งเร็วอยู่แล้ว (ตัวยังลงต่อเนื่อง) — ถึงจุดตัดลงพื้นจะตรงกับคลิปพอดี ไม่เด้งกลับขึ้นไปสูง
            if (time < data.landStart)
                hips.position += Vector3.down * (height * data.fallSpeed * Mathf.Min(time, data.fallUntil) * (1f - S(data.fallUntil, data.landStart, time)));
            // เอฟเฟกต์ต้องเล่นหลังคลิปจัดท่าแล้ว — ใน Update กระดูกยังเป็นท่ายืนบนพื้น (คืนท่าไว้ให้ IK) ประกายไฟ/จอสั่นจะไปเกิดที่พื้นนอกจอ ขณะที่หุ่นอยู่บนฟ้า
            if (cuesDue)
            {
                cuesDue = false;
                PlayCues();
            }
            // ชิ้นที่ยังไม่ติด: ลอยรออยู่ไกล หมุนเอียงไปมา → ถูกดึงพุ่งเข้าโคน หันตรงแนวก่อนถึง → เสียบแล้วเด้งเข้าที่
            Quaternion body = robot.transform.rotation;
            for (int i = 0; i < limbs.Length; i++)
            {
                IKLimb limb = limbs[i];
                float seat = (time - data.snap[i]) / data.seatTime;
                if (seat >= 0f)
                {
                    float punch = 1f - Mathf.Clamp01(seat);
                    limb.root.localScale = Vector3.one * (1f + data.seatPunch * punch * punch);
                    continue;
                }
                float pull = Mathf.Clamp01(1f - (data.snap[i] - time) / data.pullTime);
                float away = 1f - pull * pull;
                float loose = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, pull * 1.5f));
                limb.root.rotation = Quaternion.AngleAxis(Mathf.Sin(time * 1.7f + i * 1.3f) * 25f * loose, body * Vector3.forward) * limb.root.rotation;
                limb.root.position += FarDirection(i) * (height * away)
                                    + Vector3.up * (Mathf.Sin(time * 2.1f + i) * height * 0.03f * loose);
            }
            PlaceCamera(); // หลังจัดท่าของเฟรมนี้ — กล้องที่ตามกระดูกจะไม่ช้าไปหนึ่งเฟรมตอนตัดภาพ
        }

        // เล่นคลิปทับท่า IK ของหุ่นทั้งตัว แล้วครึ่งวิสุดท้ายค่อยผสมกลับเข้าท่า IK (ยกการ์ด)
        private void PlayClip()
        {
            if (time >= data.clip.length) return;
            float weight = 1f - S(data.clip.length - 0.5f, data.clip.length, time);
            Quaternion body = robot.transform.rotation;
            if (weight < 1f)
            {
                for (int i = 0; i < bones.Length; i++) bones[i].GetLocalPositionAndRotation(out bonePosition[i], out boneRotation[i]);
                for (int i = 0; i < limbs.Length; i++) ikHand[i] = limbs[i].tip.position;
            }
            data.clip.SampleAnimation(robot.Model, time);
            if (weight < 1f)
            {
                for (int i = 0; i < limbs.Length; i++) clipHand[i] = limbs[i].tip.position;
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i].GetLocalPositionAndRotation(out Vector3 p, out Quaternion r);
                    bones[i].SetLocalPositionAndRotation(Vector3.Lerp(bonePosition[i], p, weight), Quaternion.Slerp(boneRotation[i], r, weight));
                }
                // แขน: ผสมการหมุนรายกระดูกทำให้ต้นแขนกางบิดออกข้างกลางทาง — เลื่อนมือเป็นเส้นตรงจากท่าคลิปไปท่าการ์ด
                // แล้วแก้ IK ของหุ่นเอง (ศอกพับแบบบานพับ ทิศศอกเดียวกับตอนเล่น) ปลายทางตรงกับท่า IK พอดี
                for (int i = 0; i < limbs.Length; i++)
                {
                    IKLimb limb = limbs[i];
                    if (!limb.isArm) continue;
                    Vector3 keep = limb.target.position;
                    limb.target.position = Vector3.Lerp(ikHand[i], clipHand[i], weight);
                    limb.Solve(body);
                    limb.target.position = keep;
                }
            }
            // คลิปไม่ได้คีย์ข้อมือ/นิ้ว (มือคว่ำแบบท่าตั้งต้น เห็นแผ่นหลังมือ = ดูเหมือนมือแบ) — หมุนข้อมือเป็นกำปั้นแบบเดียวกับตอนเล่น แล้วกำนิ้วด้วยระบบของหุ่น
            foreach (IKLimb limb in limbs)
                if (limb.isArm)
                {
                    limb.OrientHand(body, limb.tip.position - limb.mid.position, body * new Vector3(-limb.Side, -0.4f, 0f));
                    limb.tip.rotation = Quaternion.Slerp(limb.tip.rotation, limb.target.rotation, weight);
                    limb.Grip = 1f;
                    limb.ApplyFingers();
                }
        }

        private static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        /// <summary>ระยะแบบใน AssemblyCutsceneData (X ขวา, Y ขึ้น, Z หน้าหุ่น เป็นเท่าของความสูง) → ระยะในโลก</summary>
        private Vector3 Offset(Vector3 v) => (robot.transform.right * v.x + Vector3.up * v.y + robot.transform.forward * v.z) * height;

        // เปิดเรื่อง: มุมเงยจากข้างล่างด้านหน้า เห็นลำตัวกับชิ้นส่วนที่กำลังพุ่งเข้ามา ดันเข้าช้าๆ
        private void WidePose(float k, out Vector3 position, out Quaternion rotation)
        {
            Vector3 look = Chest;
            position = look + Offset(Vector3.Lerp(data.openFrom, data.openTo, k)); // เงยชันพอให้เห็นแต่ฟ้า ไม่เห็นขอบฟ้า
            rotation = Quaternion.LookRotation(look - position);
        }

        // ระยะกลางเยื้องไปฝั่งของชิ้นที่กำลังมา: เห็นลำตัวครึ่งตัวกับชิ้นส่วนพุ่งเข้ามาติด เอียงสลับซ้ายขวา สะบัดเพิ่มตอนกระแทก
        // (ชิดข้อต่อแบบเดิมอ่านไม่ออกเมื่ออยู่กลางฟ้า — ไม่มีพื้นหลังเรียบให้เห็นรูปทรง)
        private void JointPose(int i, out Vector3 position, out Quaternion rotation)
        {
            IKLimb limb = limbs[i];
            float sign = i % 2 == 0 ? 1f : -1f;
            float hit = time < data.snap[i] ? 0f : 1f - Mathf.Clamp01((time - data.snap[i]) / 0.4f);
            Vector3 look = Vector3.Lerp(Chest, limb.root.position, 0.6f);
            Vector3 side = robot.transform.rotation * new Vector3(limb.Side * data.jointDirection.x, data.jointDirection.y, data.jointDirection.z).normalized; // กล้องอยู่ต่ำกว่าตัว เงยขึ้น = พื้นหลังเป็นฟ้า ไม่เห็นขอบฟ้า
            position = look + side * (height * Mathf.Lerp(data.jointFar, data.jointNear, time - data.cutStart[i]));
            rotation = Quaternion.LookRotation(look - position) * Quaternion.Euler(0f, 0f, sign * (data.jointTilt + data.jointHitTilt * hit));
        }

        // ครบร่าง: กล้องถอยขึ้นไปเหนือไหล่ด้านหลัง มองลงผ่านตัวหุ่นไปที่สนามข้างล่าง ตอนหุ่นทิ้งตัวดิ่ง
        private void DivePose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 look = Chest - Vector3.up * (height * data.diveLookDown);
            position = Chest + Offset(data.dive);
            rotation = Quaternion.LookRotation(look - position);
        }

        // ลงพื้น (ตัดภาพตรงๆ ระหว่างมุม): ตำแหน่งกล้องเป็นเท่าของความสูงหุ่น จากจุดยืนของหุ่น
        private void LandingPose(float t, out Vector3 position, out Quaternion rotation)
        {
            AssemblyCutsceneData.Shot shot;
            float k;
            if (t < data.cutImpact) { shot = data.landing; k = Mathf.InverseLerp(0f, data.cutImpact, t); }                    // มุมเงยจากพื้นหน้าจุดลง
            else if (t < data.cutHero) { shot = data.impact; k = Mathf.InverseLerp(data.cutImpact, data.cutHero, t); }         // ด้านข้างมุมต่ำ เห็นทั้งตัวกระแทกพื้น
            else if (t < data.riseAt) { shot = data.hero; k = Mathf.InverseLerp(data.cutHero, data.riseAt, t); }               // หน้าเฉียงมุมต่ำ ดันเข้าช้าๆ ตอนเงยหน้า
            else { shot = data.rise; k = S(data.riseAt, data.riseAt + 1.2f, t); }                                              // ลุก: กล้องถอยขึ้นตามตัว อ้อมมาอีกฝั่ง
            position = Ground + Offset(Vector3.Lerp(shot.from, shot.to, k));
            Vector3 look = t < data.cutImpact ? hips.position : Body(Mathf.Lerp(shot.lookFrom, shot.lookTo, k));
            rotation = Quaternion.LookRotation(look - position);
        }

        private void PlaceCamera()
        {
            Vector3 position, from;
            Quaternion rotation, fromRotation;
            float blend;

            if (time < data.cutStart[0])
            {
                WidePose(time / data.cutStart[0], out position, out rotation);
                from = position; fromRotation = rotation; blend = 1f;
            }
            else if (time < data.complete) // พุ่งจากมุมก่อนหน้าเข้าจุดเชื่อม (ไม่ตัดภาพ)
            {
                int i = data.cutStart.Length - 1;
                while (time < data.cutStart[i]) i--;
                JointPose(i, out position, out rotation);
                if (i == 0) WidePose(1f, out from, out fromRotation);
                else JointPose(i - 1, out from, out fromRotation);
                blend = (time - data.cutStart[i]) / data.whip;
            }
            else if (time < data.landStart) // ถอยออกจากจุดเชื่อมสุดท้ายไปมองหุ่นทิ้งตัวดิ่ง
            {
                DivePose(out position, out rotation);
                JointPose(data.cutStart.Length - 1, out from, out fromRotation);
                blend = (time - data.complete) / 0.45f;
            }
            else
            {
                LandingPose(time - data.landStart, out position, out rotation);
                from = position; fromRotation = rotation; blend = 1f;
            }
            blend = 1f - Mathf.Pow(1f - Mathf.Clamp01(blend), 3f);
            position = Vector3.Lerp(from, position, blend);
            rotation = Quaternion.Slerp(fromRotation, rotation, blend);

            float fov = data.fov;
            // มุมเงยจากพื้นตอนหุ่นยังอยู่สูง: ซูมตามตัวให้ขนาดในจอต่อจากช็อตก่อน — มุมกว้างเห็นตัวเล็กนิดเดียว ดูเหมือนเด้งกลับขึ้นฟ้า
            if (time >= data.landStart && time < data.landStart + data.cutImpact)
                fov = Mathf.Clamp(2f * Mathf.Atan(height * 0.9f / Vector3.Distance(position, hips.position)) * Mathf.Rad2Deg, 10f, data.fov);
            Camera main = Camera.main;
            if (time > data.cameraReturn && main)
            {
                float k = Mathf.SmoothStep(0f, 1f, (time - data.cameraReturn) / (data.length - data.cameraReturn));
                // กล้องเล่นอยู่หลังหุ่น กล้องคัตซีนอยู่หน้า — โคจรอ้อมรอบตัวในแนวราบ (ไม่ลากเส้นตรงทะลุหุ่น ไม่ข้ามหัว) และมองหุ่นตลอดทาง
                Vector3 pivot = Body(0.5f);
                Vector3 a = position - pivot, b = main.transform.position - pivot;
                float yaw = Mathf.LerpAngle(Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, k);
                position = pivot + new Vector3(Mathf.Sin(yaw) * radius, Mathf.Lerp(a.y, b.y, k), Mathf.Cos(yaw) * radius);
                Vector3 look = Vector3.Lerp(pivot, main.transform.position + main.transform.forward * b.magnitude, k * k); // ค้างมองหุ่นไว้นานหน่อย ไม่ให้หลุดขอบจอกลางทาง
                rotation = Quaternion.Slerp(Quaternion.LookRotation(look - position), main.transform.rotation, k * k * k);
                fov = Mathf.Lerp(data.fov, main.fieldOfView, k);
            }

            CameraShake.Sample(position, out Vector3 shake, out Vector3 shakeRotation);
            if (time >= data.landStart) { shake *= data.landShake; shakeRotation *= data.landShake; }
            cam.transform.SetPositionAndRotation(position + rotation * shake, rotation * Quaternion.Euler(shakeRotation));
            cam.fieldOfView = fov - CameraShake.FovOffset;
        }

        private void OnDestroy()
        {
            // หูกลับไปที่กล้องเล่น (หูของกล้องคัตซีนหายไปพร้อมกล้อง) — ยกเว้น PlayerCam เปิดหูของตัวเองไปแล้วระหว่างคัตซีน
            // ไม่งั้นมีหู 2 ตัว Unity เตือนทุกเฟรม (เจอตอนเทสต์ลูป 2026-12-09)
            if (ear && !System.Array.Exists(FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
                    l => l.enabled && l != ear && !l.transform.IsChildOf(transform))) ear.enabled = true;
            RestoreSound();
            if (limbs != null)
                foreach (IKLimb limb in limbs)
                    if (limb.root) limb.root.localScale = Vector3.one; // ตัวเด้งเข้าที่ถูกตัดกลางทาง — คืนขนาดจริง
            if (bones == null) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) bones[i].SetLocalPositionAndRotation(startPosition[i], startRotation[i]);
        }
    }
}
