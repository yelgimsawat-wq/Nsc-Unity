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
    /// ท่าทั้งตัว = คลิปคีย์เฟรม Resources/RobotLanding (ปั้นใน Blender: Documents\Blender\RobotLanding.blend) เล่นทับ IK ตั้งแต่วินาทีแรก
    /// ชิ้นส่วนที่ยังไม่ติดเลื่อนออกจากข้อต่อด้วยโค้ด แบบเดียวกับกด R ต่อคืน — เวลาติด (Snap) ต้องตรงกับเฟรมที่ตัวสะบัดในคลิป
    /// ประกายไฟ/ฝุ่น/กล้องสั่น/เสียงหลัก ใช้ของเกมเดิม (HitEffect) — เสียงที่ซ้อนเพิ่มอยู่ใน AssemblyCutscene.Sound.cs
    /// shortcut: มุมกล้องยังมาจากโค้ด — เปลี่ยนเป็น Timeline เมื่อต้องให้คนตัดต่อปรับเอง
    /// </summary>
    [DefaultExecutionOrder(2000)] // LateUpdate ต้องมาหลัง IK ของ RobotIKControl
    public partial class AssemblyCutscene : MonoBehaviour // เสียงแยกไว้ที่ AssemblyCutscene.Sound.cs
    {
        private const float Length = 9.1f;
        // คลิป: 0–4.2 วิ ประกอบร่างกลางอากาศ แล้วเป็นท่าลงพื้น | Complete = ครบร่าง กล้องถอยออกมองหุ่นทิ้งตัวดิ่ง
        private const float Complete = 3.5f, LandStart = 4.2f, CameraReturn = 7.4f;
        // ช่วงลงพื้น นับจาก LandStart (วิ): เฟรมที่หมัดถึงพื้น / เริ่มลุก และจุดตัดกล้อง ดิ่ง → กระแทก → เงยหน้า → ลุก
        private const float LandAt = 0.87f, RiseAt = 2.35f;
        private const float CutImpact = 0.55f, CutHero = 1.55f;
        // ชิ้นส่วนเข้าที่แบบเดียวกับกด R ต่อคืนในเกม (ค่าเดียวกับ IKDetach): ดึงพุ่งเร่งเข้าโคน pullTime วิ จอกระตุกตอนเริ่มดึง
        // เสียบแล้ว = เสียงเหล็กหนัก+บูม+ประกายไฟ+หยุดภาพ+ซูม (HitEffect ด้วย reattachImpact) แล้วชิ้นเด้งใหญ่ขึ้นก่อนยุบเข้าที่
        private const float PullTime = 1f, PullShake = 0.35f, ReattachImpact = 45f, SeatPunch = 0.12f, SeatTime = 0.25f;
        private const float Whip = 0.22f;      // เวลาที่กล้องพุ่งจากมุมก่อนหน้าไปถึงจุดเชื่อม
        private const float Fov = 40f;
        private const float Speed = 0.82f;     // ความเร็วเล่นทั้งคัตซีน (เวลาทุกค่าในไฟล์นี้เป็นเวลาคลิป) — 1 เร็วเกินจนดูไม่ทัน
        private const float FallSpeed = 0.6f;  // ช่วงประกอบร่าง ทั้งตัวร่วงลงจริง (เท่าความสูงหุ่น/วิ) ไม่ลอยค้างกลางฟ้า
        private const float FallUntil = 3.75f; // คลิปเริ่มดิ่งเร็ว — จากนี้ถึง LandStart ระยะร่วงเพิ่มค่อยๆ คืน
        // ลำดับ = LimbSlot: แขนซ้าย แขนขวา ขาซ้าย ขาขวา — Snap ตรงกับเฟรม 30/54/78/96 ของคลิป
        private static readonly float[] CutStart = { 0.7f, 1.5f, 2.3f, 2.95f };
        private static readonly float[] Snap = { 1f, 1.8f, 2.6f, 3.2f };

        private RobotIKControl robot;
        private IKLimb[] limbs;
        private ParticleSystem wind, clouds, dust;
        private AudioSource roar;              // เสียงลมกรรโชกตอนดิ่ง
        private AudioListener ear;             // หูของกล้องเล่น — ปิดไว้ระหว่างคัตซีน ให้ได้ยินจากมุมกล้องคัตซีน
        private Material softDot;
        private const float LandShake = 2.2f; // ช่วงลงพื้น: จอสั่นแรงกว่าในเกม — กล้องอยู่ใกล้หุ่นยักษ์ ระยะสั่นปกติดูเบาไป
        private Camera cam;
        private AnimationClip clip;
        private Transform hips;
        private Transform[] bones;             // กระดูกทั้งตัว — คืนท่าก่อนคลิปทุกเฟรม และใช้ผสมท่าจากคลิปกลับเข้าท่า IK ตอนจบ
        private Vector3[] bonePosition, startPosition;
        private Quaternion[] boneRotation, startRotation;
        private float height, time, last = -1f;
        private readonly Vector3[] ikHand = new Vector3[4], clipHand = new Vector3[4]; // ปลายแขนขา ท่า IK / ท่าคลิป ช่วงผสมตอนจบ
        private bool cuesDue;                  // เวลาเดินแล้วในเฟรมนี้ — เล่นเอฟเฟกต์หลังจัดท่า (ใน LateUpdate)

        /// <summary>เวลาที่ server ต้องรอก่อนเริ่มแมตช์ — 0 = ฉากไม่มีหุ่น IK ไม่ต้องเล่น | เผื่อภาพหยุดแวบตอนกระแทก 5 ครั้ง</summary>
        public static float Duration() => FindFirstObjectByType<RobotIKControl>() ? Length / Speed + 0.5f : 0f;

        public static void Play()
        {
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
            limbs = robot.Limbs;
            for (int i = 0; i < limbs.Length; i++)
                Debug.Assert(Snap[i] + SeatTime < LandStart, "[AssemblyCutscene] ชิ้นส่วนต้องเข้าที่ครบก่อนเริ่มลงพื้น");
            // ความสูงจากกระดูก ไม่ใช้ bounds ของ renderer (SkinnedMesh bounds บวมจนกล้องถอยไกลเกิน หุ่นเล็กในจอ)
            height = (limbs[0].root.position.y - Ground.y) * 1.3f;

            // คลิปอยู่ใน FBX (sub-asset) — ไม่มีคลิป = ไม่มีท่าให้เล่น ข้ามคัตซีน
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>("RobotLanding");
            if (clips.Length == 0)
            {
                Debug.LogWarning("[AssemblyCutscene] ไม่พบคลิป Resources/RobotLanding — ข้ามคัตซีน");
                Destroy(gameObject);
                return;
            }
            clip = clips[0];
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
            cam.fieldOfView = Fov;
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
                time += Time.deltaTime * Speed;
                cuesDue = true;
            }
            UpdateSound();
            if (time >= Length) Destroy(gameObject);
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
                if (Crossed(CutStart[i])) Swing(0.7f);                             // กล้องพุ่งเข้าจุดเชื่อม
                // เริ่มกระชากชิ้นเข้ามา — แขนซ้ายเริ่มดึงที่ 0 วิพอดี แต่ Crossed ไม่จับเวลา 0 (เฟรมแรก last = 0) จึงกันขั้นต่ำไว้
                if (Crossed(Mathf.Max(0.01f, Snap[i] - PullTime))) CameraShake.Add(joint, PullShake, 0.35f);
                if (Crossed(Snap[i])) // เสียบเข้าล็อก
                {
                    Vector3 outward = Vector3.ProjectOnPlane(joint - hips.position, Vector3.up).normalized;
                    HitEffect.Play(joint, outward, ReattachImpact);
                }
            }
            if (Crossed(Complete)) Swing(1f);                                      // ครบร่าง ทิ้งตัวดิ่ง
            if (Crossed(LandStart)) // ตัดลงมาที่พื้น — ลมหมดหน้าที่
            {
                wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (Crossed(LandStart + LandAt)) // ทั้งตัวกระแทกพื้น: ฝุ่น + ภาพหยุดแวบ + ประกายไฟตรงที่หมัดปัก
            {
                Vector3 fist = limbs[1].tip.position;
                FootstepEffect.Play(Ground, 1f); // ฝุ่นขนาดปกติ — ใหญ่กว่านี้ฟุ้งขาวเต็มจอจนบังท่า
                HitEffect.Play(new Vector3(fist.x, Ground.y, fist.z), Vector3.up, 999f);
                CameraShake.Add(Ground, 1.5f, 1.8f); // พื้นสะเทือนต่อยาวๆ หลังกระแทก = ของหนักหลายพันตัน
                CameraShake.KickFov(8f);
                BurstDust();
            }
            if (Crossed(LandStart + RiseAt))   // ยันตัวลุก
            {
                FootstepEffect.Play(Ground, 0.5f);
                CameraShake.Add(Ground, 0.6f, 0.6f);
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
            if (time < LandStart)
                hips.position += Vector3.down * (height * FallSpeed * Mathf.Min(time, FallUntil) * (1f - S(FallUntil, LandStart, time)));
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
                float seat = (time - Snap[i]) / SeatTime;
                if (seat >= 0f)
                {
                    float punch = 1f - Mathf.Clamp01(seat);
                    limb.root.localScale = Vector3.one * (1f + SeatPunch * punch * punch);
                    continue;
                }
                float pull = Mathf.Clamp01(1f - (Snap[i] - time) / PullTime);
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
            if (time >= clip.length) return;
            float weight = 1f - S(clip.length - 0.5f, clip.length, time);
            Quaternion body = robot.transform.rotation;
            if (weight < 1f)
            {
                for (int i = 0; i < bones.Length; i++) bones[i].GetLocalPositionAndRotation(out bonePosition[i], out boneRotation[i]);
                for (int i = 0; i < limbs.Length; i++) ikHand[i] = limbs[i].tip.position;
            }
            clip.SampleAnimation(robot.Model, time);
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

        // เปิดเรื่อง: มุมเงยจากข้างล่างด้านหน้า เห็นลำตัวกับชิ้นส่วนที่กำลังพุ่งเข้ามา ดันเข้าช้าๆ
        private void WidePose(float k, out Vector3 position, out Quaternion rotation)
        {
            Vector3 look = Chest;
            position = look + (robot.transform.forward * Mathf.Lerp(1.35f, 1.15f, k) + robot.transform.right * 0.25f - Vector3.up * 0.65f) * height; // เงยชันพอให้เห็นแต่ฟ้า ไม่เห็นขอบฟ้า
            rotation = Quaternion.LookRotation(look - position);
        }

        // ระยะกลางเยื้องไปฝั่งของชิ้นที่กำลังมา: เห็นลำตัวครึ่งตัวกับชิ้นส่วนพุ่งเข้ามาติด เอียงสลับซ้ายขวา สะบัดเพิ่มตอนกระแทก
        // (ชิดข้อต่อแบบเดิมอ่านไม่ออกเมื่ออยู่กลางฟ้า — ไม่มีพื้นหลังเรียบให้เห็นรูปทรง)
        private void JointPose(int i, out Vector3 position, out Quaternion rotation)
        {
            IKLimb limb = limbs[i];
            float sign = i % 2 == 0 ? 1f : -1f;
            float hit = time < Snap[i] ? 0f : 1f - Mathf.Clamp01((time - Snap[i]) / 0.4f);
            Vector3 look = Vector3.Lerp(Chest, limb.root.position, 0.6f);
            Vector3 side = robot.transform.rotation * new Vector3(limb.Side * 0.55f, -0.4f, 1f).normalized; // กล้องอยู่ต่ำกว่าตัว เงยขึ้น = พื้นหลังเป็นฟ้า ไม่เห็นขอบฟ้า
            position = look + side * (height * Mathf.Lerp(1.15f, 0.95f, time - CutStart[i]));
            rotation = Quaternion.LookRotation(look - position) * Quaternion.Euler(0f, 0f, sign * (8f + 3f * hit));
        }

        // ครบร่าง: กล้องถอยขึ้นไปเหนือไหล่ด้านหลัง มองลงผ่านตัวหุ่นไปที่สนามข้างล่าง ตอนหุ่นทิ้งตัวดิ่ง
        private void DivePose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 look = Chest - Vector3.up * (height * 0.5f);
            position = Chest + (-robot.transform.forward * 0.9f + robot.transform.right * 0.35f + Vector3.up * 1.1f) * height;
            rotation = Quaternion.LookRotation(look - position);
        }

        // ลงพื้น (ตัดภาพตรงๆ ระหว่างมุม): ตำแหน่งกล้องเป็นเท่าของความสูงหุ่น จากจุดยืนของหุ่น
        private void LandingPose(float t, out Vector3 position, out Quaternion rotation)
        {
            Vector3 right = robot.transform.right, forward = robot.transform.forward, look;
            if (t < CutImpact) // มุมเงยจากพื้นหน้าจุดลง มองหุ่นดิ่งลงมาจากฟ้า
            {
                position = Ground + (forward * 0.9f + right * 0.35f + Vector3.up * 0.08f) * height;
                look = hips.position;
            }
            else if (t < CutHero) // ด้านข้างมุมต่ำ เห็นทั้งตัวกระแทกพื้น
            {
                position = Ground + (right * 1.5f + forward * 0.45f + Vector3.up * 0.2f) * height;
                look = Body(0.3f);
            }
            else if (t < RiseAt) // หน้าเฉียงมุมต่ำ ดันเข้าช้าๆ ตอนเงยหน้า
            {
                position = Ground + (forward * Mathf.Lerp(1.35f, 1.1f, Mathf.InverseLerp(CutHero, RiseAt, t)) - right * 0.3f + Vector3.up * 0.16f) * height;
                look = Body(0.36f);
            }
            else // ลุก: กล้องถอยขึ้นตามตัว อ้อมมาอีกฝั่ง
            {
                float k = S(RiseAt, RiseAt + 1.2f, t);
                position = Ground + (forward * Mathf.Lerp(1.1f, 1.5f, k) + right * Mathf.Lerp(-0.3f, 0.4f, k) + Vector3.up * Mathf.Lerp(0.16f, 0.3f, k)) * height;
                look = Body(Mathf.Lerp(0.36f, 0.55f, k));
            }
            rotation = Quaternion.LookRotation(look - position);
        }

        private void PlaceCamera()
        {
            Vector3 position, from;
            Quaternion rotation, fromRotation;
            float blend;

            if (time < CutStart[0])
            {
                WidePose(time / CutStart[0], out position, out rotation);
                from = position; fromRotation = rotation; blend = 1f;
            }
            else if (time < Complete) // พุ่งจากมุมก่อนหน้าเข้าจุดเชื่อม (ไม่ตัดภาพ)
            {
                int i = CutStart.Length - 1;
                while (time < CutStart[i]) i--;
                JointPose(i, out position, out rotation);
                if (i == 0) WidePose(1f, out from, out fromRotation);
                else JointPose(i - 1, out from, out fromRotation);
                blend = (time - CutStart[i]) / Whip;
            }
            else if (time < LandStart) // ถอยออกจากจุดเชื่อมสุดท้ายไปมองหุ่นทิ้งตัวดิ่ง
            {
                DivePose(out position, out rotation);
                JointPose(CutStart.Length - 1, out from, out fromRotation);
                blend = (time - Complete) / 0.45f;
            }
            else
            {
                LandingPose(time - LandStart, out position, out rotation);
                from = position; fromRotation = rotation; blend = 1f;
            }
            blend = 1f - Mathf.Pow(1f - Mathf.Clamp01(blend), 3f);
            position = Vector3.Lerp(from, position, blend);
            rotation = Quaternion.Slerp(fromRotation, rotation, blend);

            float fov = Fov;
            // มุมเงยจากพื้นตอนหุ่นยังอยู่สูง: ซูมตามตัวให้ขนาดในจอต่อจากช็อตก่อน — มุมกว้างเห็นตัวเล็กนิดเดียว ดูเหมือนเด้งกลับขึ้นฟ้า
            if (time >= LandStart && time < LandStart + CutImpact)
                fov = Mathf.Clamp(2f * Mathf.Atan(height * 0.9f / Vector3.Distance(position, hips.position)) * Mathf.Rad2Deg, 10f, Fov);
            Camera main = Camera.main;
            if (time > CameraReturn && main)
            {
                float k = Mathf.SmoothStep(0f, 1f, (time - CameraReturn) / (Length - CameraReturn));
                // กล้องเล่นอยู่หลังหุ่น กล้องคัตซีนอยู่หน้า — โคจรอ้อมรอบตัวในแนวราบ (ไม่ลากเส้นตรงทะลุหุ่น ไม่ข้ามหัว) และมองหุ่นตลอดทาง
                Vector3 pivot = Body(0.5f);
                Vector3 a = position - pivot, b = main.transform.position - pivot;
                float yaw = Mathf.LerpAngle(Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, k);
                position = pivot + new Vector3(Mathf.Sin(yaw) * radius, Mathf.Lerp(a.y, b.y, k), Mathf.Cos(yaw) * radius);
                Vector3 look = Vector3.Lerp(pivot, main.transform.position + main.transform.forward * b.magnitude, k * k); // ค้างมองหุ่นไว้นานหน่อย ไม่ให้หลุดขอบจอกลางทาง
                rotation = Quaternion.Slerp(Quaternion.LookRotation(look - position), main.transform.rotation, k * k * k);
                fov = Mathf.Lerp(Fov, main.fieldOfView, k);
            }

            CameraShake.Sample(position, out Vector3 shake, out Vector3 shakeRotation);
            if (time >= LandStart) { shake *= LandShake; shakeRotation *= LandShake; }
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
