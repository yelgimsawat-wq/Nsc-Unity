using System.Collections;
using Nsc.Combat;
using Nsc.GameCore;
using Nsc.Robots;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using static NscGame.Enemy.KaijuUtil;

namespace NscGame.Enemy
{
    /// <summary>
    /// คอมโบพิเศษของแพนด้าไคจู (Q-20261028-kaiju-enemy-feel) — ใช้ตอนหุ่นอยู่ไกลกว่าระยะตีปกติ ผู้เล่นยืนห่างจะไม่ปลอดภัย
    /// 1) กลิ้งพุ่งชน: แนวแดงบนพื้นตามทางที่จะกลิ้ง → ขดตัวกลิ้งเลยตัวหุ่นไป (root motion ผ่าน KaijuRootMotion) ชนหุ่น = ดาเมจ + ล้ม
    /// 2) หันกลับหาหุ่น
    /// 3) ทุบพื้นปล่อยคลื่น: แนวแดงยาวไปหาหุ่น → ยกแขนทุบพื้น → คลื่นวิ่งไปตามแนว โดนหุ่น = ดาเมจ + ล้ม | หลบ = ก้าวออกด้านข้าง
    /// ใกล้เกิน (ต่ำกว่า rollRange.x): สุ่มกลิ้งหนีออกไป → หันกลับ → สุ่มทุบพื้นปล่อยคลื่น หรือกระโดดทับ (วงแดงที่จุดลงตั้งแต่เริ่มท่า)
    /// คลั่ง (เลือด ≤ enrageHpRatio): คำราม → กลิ้งใส่หุ่นรัว ๆ หลายลูก (เล็งใหม่ทุกลูก กลิ้งเสร็จกลิ้งต่อ)
    /// ทุบพื้น 3 ครั้ง: แต่ละครั้งปล่อยวงหนามขยายออกรอบตัวเต็มวง ไม่มีช่องหลบ — ต้องวิ่งออกนอกวงแดง (เตือนนาน + ทุบเต็มท่าทุกครั้ง)
    /// Server ตัดสิน (เลือกท่า, จับเวลา, ดาเมจ) ทุกเครื่องเล่นท่า/แนวเตือน/เอฟเฟกต์เองจาก RPC ครั้งเดียว
    /// ระหว่างท่าใช้สถานะ knockback เดิมของ EnemyController พัก AI + ล็อกการหัน (แนวที่เตือนต้องตรงกับทางจริง)
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class KaijuSpecials : NetworkBehaviour
    {
        private enum Special : byte { Roll, Pound, Roar, Rip, RipLeft, BearHug }

        [Header("ทั่วไป")]
        [SerializeField] private int attackLayer = 2;
        [Tooltip("พักระหว่างท่าพิเศษ (วิ) สุ่มในช่วงนี้")]
        [SerializeField] private Vector2 cooldown = new Vector2(8f, 12f);
        [Tooltip("คูณคูลดาวน์ตามเลือด: >66% / 33–66% / <33% — ยิ่งใกล้ตายยิ่งถี่")]
        [SerializeField] private Vector3 phaseCooldownScale = new Vector3(0.8f, 0.6f, 0.45f);
        [Tooltip("คูณดาเมจท่าพิเศษที่มีเตือน (กลิ้ง/คลื่น/วงหนาม/กระโดด) — หลบได้จึงแรงได้")]
        [SerializeField] private float specialDamageScale = 1.2f;
        [Tooltip("ท่าพิเศษที่มีเตือนเข้าเป้า = หักแกนพลังงานหุ่นเท่านี้ (โหมดบอส)")]
        [SerializeField] private float specialCoreDamage = 4f;
        [Tooltip("ทุ่มลงพื้นจากท่ากอด = กระแทกแกนพลังงานหุ่นเท่านี้ (โหมดบอส)")]
        [SerializeField] private float hugSlamCoreDamage = 12f;
        [Tooltip("หุ่นดิ้นหลุดจากกอด = ไคจูเซ หล่นเซลล์พลังงานเท่านี้")]
        [SerializeField] private int hugEscapeCells = 2;
        [Tooltip("รอหลังเริ่มเกมก่อนใช้ท่าพิเศษครั้งแรก")]
        [SerializeField] private float firstDelay = 6f;
        [SerializeField] private Material warningMaterial;
        [SerializeField] private Color warningColor = new Color(1f, 0.1f, 0.05f, 0.45f);
        [SerializeField] private float recoverTime = 0.8f;

        [Header("กลิ้งพุ่งชน (state ต้องมี tag RootMotion)")]
        [SerializeField] private string rollState = "Attack_Roll";
        [Tooltip("ระยะหุ่น (แนวราบ) ที่จะเลือกกลิ้ง")]
        [SerializeField] private Vector2 rollRange = new Vector2(10f, 30f);
        [Tooltip("ระยะที่ท่ากลิ้งพาไปจริง = ความยาวแนวเตือน (วัดจาก Play)")]
        [SerializeField] private float rollLength = 25f;
        [SerializeField] private float rollWidth = 8f;
        [Tooltip("ช่วงเวลาในท่า (วิ) ที่ตัวกำลังกลิ้ง = ช่วงที่ชนแล้วโดน")]
        [SerializeField] private Vector2 rollHitWindow = new Vector2(0.7f, 2.7f);
        [SerializeField] private float rollDuration = 3.5f;
        [SerializeField] private float rollHitRadius = 7f;
        [SerializeField] private float rollDamage = 35f;

        [Tooltip("เสียงลมวืดตอนกลิ้ง เล่นซ้ำทุก rollSfxInterval วิ ตลอดช่วงกลิ้ง (ใช้เสียงลมเดียวกับหมัด)")]
        [SerializeField] private AudioClip rollSfx;
        [Tooltip("ข้ามช่วงเงียบต้นไฟล์ (วิ)")]
        [SerializeField] private float rollSfxStart = 0.2f;
        [SerializeField] private float rollSfxInterval = 0.4f;

        [Header("เส้นหมุนแบบการ์ตูนตอนกลิ้ง (โค้งสั้นข้างลูกบอล วิ่งไปทางหมุน แล้วจางหาย มีเส้นใหม่มาแทน)")]
        [Tooltip("ว่าง = Sprites/Default")]
        [SerializeField] private Material spinLineMaterial;
        [SerializeField] private Color spinLineColor = Color.white;
        [Tooltip("ความหนาเส้น = รัศมีโค้ง × ค่านี้ (ตัวใหญ่ขึ้นเส้นหนาตาม)")]
        [SerializeField] private float spinLineWidth = 0.12f;
        [Tooltip("รัศมีโค้ง = ระยะสะโพก→หัว (ตอนขดตัว) × ค่านี้")]
        [SerializeField] private float spinLineRadiusScale = 1.5f;
        [Tooltip("เส้นหนึ่งเกิด→วิ่ง→หายในกี่วินาที (สั้น = ดูหมุนเร็ว)")]
        [SerializeField] private float spinLineLife = 0.3f;

        [Header("ทุบพื้นปล่อยคลื่นแนวตรง (ต่อจากกลิ้ง)")]
        [SerializeField] private string poundState = "Attack_Pound";
        [Tooltip("หลังกลิ้งจบ ใช้เวลาหันกลับหาหุ่นเท่านี้ (วิ) ก่อนทุบ")]
        [SerializeField] private float turnTime = 0.6f;
        [Tooltip("วินาทีในท่าที่มือถึงพื้น = คลื่นออกตัว")]
        [SerializeField] private float poundImpact = 2.56f;
        [SerializeField] private float poundDuration = 5.3f;
        [SerializeField] private float waveLength = 60f;
        [SerializeField] private float waveWidth = 6f;
        [SerializeField] private float waveSpeed = 30f;
        [SerializeField] private float waveDamage = 30f;
        [SerializeField] private GameObject[] waveVfx;
        [SerializeField] private float waveVfxScale = 4f;
        [SerializeField] private float waveVfxSpacing = 4f;
        [Tooltip("หนามดินโผล่ไล่ตามหน้าคลื่นเป็นชุด ๆ (PixPlays EarthBlast)")]
        [SerializeField] private PixPlays.ElementalVFX.BaseVfx earthSpikes;
        [Tooltip("ขนาดหนาม (radius ของ PixPlays) — 16 ≈ ชุดหนึ่งยาว 10 หน่วย สูงราวเข่าแพนด้า")]
        [SerializeField] private float earthSpikesRadius = 16f;
        [SerializeField] private float earthSpikesSpacing = 10f;
        [Tooltip("หนามกี่แถวเรียงขวางคลื่น (แบ่งความกว้าง waveWidth เท่า ๆ กัน) — คลื่นกว้างต้องหลายแถวถึงเต็มแนว")]
        [SerializeField] private int earthSpikesLanes = 2;
        [Tooltip("แต่ละชุดค้างกี่วินาทีก่อนยุบ")]
        [SerializeField] private float earthSpikesLife = 1.5f;
        [Tooltip("เสียงมือทุบถึงพื้น")]
        [SerializeField] private AudioClip poundSfx;
        [Tooltip("เสียงดินแหลมพุ่ง (เล่นครั้งเดียวตอนคลื่นออก ให้เสียงหางยาวตามแนวหนามเอง)")]
        [SerializeField] private AudioClip spikesSfx;

        [Header("ใกล้เกิน: กลิ้งหนีออกไป แล้วสุ่มทุบพื้นระยะไกล หรือกระโดดทับ (ผู้เล่นต้องเดินหลบ)")]
        [Tooltip("ท่าพิเศษพร้อมแล้วหุ่นอยู่ใกล้กว่า rollRange.x → โอกาสกลิ้งหนี (0–1) ไม่ออกก็ลองใหม่ทุก closeRetry วิ")]
        [Range(0f, 1f)] [SerializeField] private float closeChance = 0.35f;
        [SerializeField] private float closeRetry = 2f;
        [Tooltip("หลังกลิ้งหนี โอกาสเลือกกระโดดทับ (ที่เหลือ = ทุบพื้นปล่อยคลื่น)")]
        [Range(0f, 1f)] [SerializeField] private float leapChance = 0.5f;

        [Header("คลั่ง: คำราม แล้วกลิ้งใส่หุ่นรัว ๆ (กลิ้งเสร็จกลิ้งต่อ)")]
        [Tooltip("เลือดเหลือเท่านี้ (สัดส่วน) = คลั่ง — ใช้ทันทีครั้งแรก")]
        [Range(0f, 1f)] [SerializeField] private float enrageHpRatio = 0.5f;
        [Tooltip("หลังคลั่งแล้ว โอกาสใช้ซ้ำทุกครั้งที่ท่าพิเศษพร้อม")]
        [Range(0f, 1f)] [SerializeField] private float rampageChance = 0.3f;
        [SerializeField] private string roarState = "Roar";
        [Tooltip("คำรามนานเท่านี้ (วิ) ก่อนเริ่มกลิ้ง")]
        [SerializeField] private float roarDuration = 3.2f;
        [Tooltip("วินาทีที่อ้าปากคำรามสุด = จอสั่น")]
        [SerializeField] private float roarShakeTime = 0.9f;
        [SerializeField] private AudioClip roarSfx;
        [SerializeField] private int rampageRolls = 3;

        [Header("ทุบพื้น 3 ครั้ง: วงหนามขยายออกเต็มวงทีละครั้ง | หลบ: วิ่งออกนอกวงแดง")]
        [Tooltip("โอกาสเลือกท่านี้ทุกครั้งที่ท่าพิเศษพร้อม (หุ่นต้องอยู่ในรัศมีวง)")]
        [Range(0f, 1f)] [SerializeField] private float ringChance = 0.25f;
        [SerializeField] private int ringCount = 3;
        [Tooltip("เตือนเพิ่ม (วิ) ก่อนเริ่มยกแขนทุบครั้งแรก — วงแดงขึ้นตั้งแต่ตอนนี้")]
        [SerializeField] private float ringWarnTime = 2.5f;
        [Tooltip("ห่างกันกี่วินาทีระหว่างทุบแต่ละครั้ง — ตั้ง ≥ poundImpact แล้วทุบซ้ำทุกครั้งเล่นท่าทุบเต็มท่า (ยกแขนนาน วิ่งออกทัน)")]
        [SerializeField] private float ringSlamGap = 2.8f;
        [Tooltip("วงเริ่มขยายจากรัศมีนี้ (ใต้ตัวแพนด้า — ยืนชิดตัวก็โดน)")]
        [SerializeField] private float ringStartRadius = 4f;
        [SerializeField] private float ringMaxRadius = 50f;
        [SerializeField] private float ringSpeed = 22f;
        [Tooltip("ความหนาหน้าวง — หุ่นที่อยู่ในช่วงนี้ตอนวงวิ่งผ่าน = โดน")]
        [SerializeField] private float ringThickness = 6f;
        [SerializeField] private float ringDamage = 25f;
        [Tooltip("หนามขึ้นเป็นวงทุก ๆ เท่านี้ของรัศมี (ใช้หนามชุดเดียวกับคลื่น earthSpikes ขนาดเท่าเดิม)")]
        [SerializeField] private float ringVfxStep = 12f;
        [Tooltip("ระยะห่างชุดหนามรอบวง (ตามเส้นรอบวง)")]
        [SerializeField] private float ringVfxSpacing = 16f;

        [Header("กระโดดทับ: ท่ากระโดดทุบ (KaijuImpact ทำวงเตือน/ง้างช้า/สั่น) ขยายระยะให้ลงตรงจุดที่หุ่นยืนตอนเริ่ม")]
        [SerializeField] private string leapState = "Attack_Kick";
        [Tooltip("ระยะที่ท่ากระโดดพาไปเองที่ scale 1 (วัดจาก Play) — ใช้คำนวณว่าต้องขยายกี่เท่า")]
        [SerializeField] private float leapClipDistance = 11.8f;
        [SerializeField] private float leapMaxDistance = 45f;
        [Tooltip("รัศมีวงเตือน = รัศมีที่โดน")]
        [SerializeField] private float leapRadius = 18f;
        [SerializeField] private float leapDamage = 35f;

        [Header("ท่ากระแทกพื้น (คลื่น/วงหนาม/กระโดดทับ) ใส่หุ่นที่นอนอยู่")]
        [Tooltip("หุ่นนอนอยู่ = โดนทุกชิ้นที่ต่ออยู่ ชิ้นละ (ดาเมจท่า × ค่านี้) — 1 = ชิ้นละเต็ม | ยืนอยู่ = ชิ้นที่ใกล้สุดชิ้นเดียวตามเดิม")]
        [SerializeField] private float downGroundDamageScale = 1f;

        [Header("กระชากแขน (Q-20261104-kaiju-limb-rip): เลือดถึงเกณฑ์ = คำราม → พุ่งเข้าหา → คว้าแขนหุ่น → กระชากหลุด (โดนแน่)")]
        [Tooltip("เลือดเหลือเท่านี้ (สัดส่วน) = กระชากแขน ครั้งละเกณฑ์ เรียงจากมากไปน้อย")]
        [SerializeField] private float[] ripAtHp = { 0.66f, 0.33f };
        [SerializeField] private string ripState = "Attack_Rip";
        [Tooltip("ท่าเดียวกันแบบสลับซ้ายขวา — แขนซ้ายหุ่น = จับมือซ้าย (จับไขว้)")]
        [SerializeField] private string ripStateLeft = "Attack_RipL";
        [Tooltip("หุ่นห่างเกินนี้ (แนวราบ) ยังไม่กระชาก — รอเดินเข้ามาก่อน")]
        [SerializeField] private float ripRange = 30f;
        [Tooltip("คำรามเตือนนานเท่านี้ก่อนพุ่ง (ท่าคำรามเต็มยาว roarDuration)")]
        [SerializeField] private float ripRoarTime = 1.6f;
        [Tooltip("เวลาในท่า Attack_Rip ที่มือถึงแขนหุ่น = จับ (พุ่งเข้าหาเสร็จตอนนี้)")]
        [SerializeField] private float ripGrabTime = 0.6f;
        [Tooltip("เวลาในท่าที่กระชากหลุด")]
        [SerializeField] private float ripTearTime = 3.3f;
        [SerializeField] private float ripDuration = 5f;
        [Tooltip("หลังคำราม วิ่งเข้าหาด้วยความเร็วนี้ (m/s) จนเหลือระยะพุ่ง แล้วพุ่งสั้นๆ ตอนเอื้อมมือ")]
        [SerializeField] private float ripRunSpeed = 14f;
        [SerializeField] private float ripLungeDistance = 4f;
        [SerializeField] private float ripRunTimeout = 4f;
        [Tooltip("มือขวาตอนจับอยู่ห่างจากตัว (ขวา, หน้า) เท่านี้ — วัดจากคลิป Panda_LimbRip ใช้หาจุดยืนให้มือถึงแขนหุ่นพอดี")]
        [SerializeField] private Vector2 ripHandOffset = new Vector2(1.4f, 3.5f);
        [Tooltip("แรงตอนกระชากหลุด (เทียบดาเมจของ HitEffect — ตั้งแต่ heavyHitDamage = หนัก + หยุดภาพ + ซูม)")]
        [SerializeField] private float ripTearImpact = 60f;
        [Tooltip("เวลาในท่าที่เท้าถีบถึงตัวหุ่น (หลังกระชาก)")]
        [SerializeField] private float ripKickTime = 3.3f;
        [Tooltip("ตอนกระชาก ถีบตัวหุ่นกระเด็นออก: ความเร็วแนวราบ / พุ่งขึ้น (m/s)")]
        [SerializeField] private float ripKickSpeed = 22f;
        [SerializeField] private float ripKickLift = 7f;

        [Header("กอดยกทุ่ม (Q-20261105-kaiju-bear-hug): เตือน (เขตแดงหน้าตัว หลบได้) → รวบยก → บีบ → ทีมตีครบเกจ = หลุด / ไม่ทัน = ทุ่ม")]
        [Range(0f, 1f)] [SerializeField] private float hugChance = 0.3f;
        [Tooltip("หุ่นอยู่ใกล้กว่านี้ถึงเลือกท่านี้")]
        [SerializeField] private float hugRange = 14f;
        [SerializeField] private string hugState = "Attack_BearHug";
        [SerializeField] private string hugStaggerState = "HugStagger";
        [Tooltip("เขตแดงหน้าตัว: ยาว/กว้าง — หุ่นอยู่ในเขตตอนรวบ = โดน")]
        [SerializeField] private float hugZoneLength = 11f;
        [SerializeField] private float hugZoneWidth = 10f;
        [Tooltip("เวลาในคลิป Panda_BearHug: รวบ / จังหวะบีบ / ทุ่ม / จบ")]
        [SerializeField] private float hugGrabTime = 1.85f;
        [SerializeField] private float[] hugBeats = { 2.75f, 3.4f, 4.1f, 4.8f };
        [SerializeField] private float hugSlamTime = 5.85f;
        [SerializeField] private float hugDuration = 7.2f;
        [Tooltip("ไคจูโดนตีรวมเท่านี้ระหว่างกอด = หุ่นดิ้นหลุด")]
        [SerializeField] private float hugEscapeDamage = 60f;
        [SerializeField] private float hugSqueezeDamage = 8f;
        [SerializeField] private float hugSlamDamage = 60f;
        [Tooltip("โยน: ความเร็วตอนปล่อยหุ่นจากเหนือหัว (ไปหน้า / ขึ้น) — ดาเมจทุ่มเข้าตอนตกถึงพื้น")]
        [SerializeField] private Vector2 hugThrowVelocity = new Vector2(23f, 3f);
        [Tooltip("หุ่นดิ้นหลุด = ไคจูเซ ยืนมึนให้ตีฟรีกี่วินาที")]
        [SerializeField] private float hugStunTime = 2.5f;

        [Header("ถือแขนที่กระชากมาเป็นอาวุธ: ตีไกล/แรงขึ้น | ทิ้งเมื่อโดนตีครบหรือหมดเวลา แล้วหุ่นกด R ดึงกลับได้")]
        [SerializeField] private float ripHoldTime = 20f;
        [SerializeField] private int ripDropHits = 6;
        [SerializeField] private float ripWeaponReach = 6f;
        [SerializeField] private float ripWeaponDamage = 1.5f;

        // ทุกเครื่อง: หุ่นและช่องแขนที่มือไคจูจับอยู่ (-1 = ไม่ได้จับ) — Server เขียน
        private readonly NetworkVariable<NetworkObjectReference> ripRobot = new NetworkVariable<NetworkObjectReference>();
        private readonly NetworkVariable<sbyte> ripSlot = new NetworkVariable<sbyte>(-1);
        private readonly NetworkVariable<bool> ripLeft = new NetworkVariable<bool>(); // จับด้วยมือซ้าย (ท่าสลับข้าง)
        private readonly NetworkVariable<NetworkObjectReference> hugRobot = new NetworkVariable<NetworkObjectReference>(); // หุ่นที่กอดยกอยู่ (ทุกเครื่อง)
        private Robot hugged;
        private RobotLimb gripped;
        private Transform rightHand, leftHand;
        private EnemyCombat combat;
        private int ripPhase, ripHitsLeft;
        private bool ripHolding;
        private float ripHoldEnd, ripLastHp;

        private Animator animator;
        private NavMeshAgent agent;
        private EnemyController controller;
        private EnemyHealth health;
        private KaijuRootMotion rootMotion;
        private KaijuImpact impact;
        private float nextSpecial;
        private bool running, enraged;
        public bool Running => running;
        private Transform warnOuter, warnInner;
        private Coroutine visual;
        private AudioSource spikesAudio, rollAudio;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            agent = GetComponent<NavMeshAgent>();
            controller = GetComponent<EnemyController>();
            health = GetComponent<EnemyHealth>();
            rootMotion = GetComponent<KaijuRootMotion>();
            impact = GetComponent<KaijuImpact>();
            combat = GetComponent<EnemyCombat>();
            rightHand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : transform;
            leftHand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : transform;
        }

        public override void OnNetworkSpawn()
        {
            nextSpecial = Time.time + firstDelay;
            ripRobot.OnValueChanged += OnRipRobotChanged;
            ripSlot.OnValueChanged += OnRipSlotChanged;
            ripLeft.OnValueChanged += OnRipLeftChanged;
            hugRobot.OnValueChanged += OnHugRobotChanged;
            ApplyGrip();
            ApplyHug(); // เข้าเกมกลางทาง: ไคจูถือแขนอยู่แล้ว
        }

        public override void OnNetworkDespawn()
        {
            ripRobot.OnValueChanged -= OnRipRobotChanged;
            ripSlot.OnValueChanged -= OnRipSlotChanged;
            ripLeft.OnValueChanged -= OnRipLeftChanged;
            hugRobot.OnValueChanged -= OnHugRobotChanged;
            if (hugged) hugged.HuggedBy = null;
            hugged = null;
            if (gripped) gripped.HeldBy = null;
            gripped = null;
            base.OnNetworkDespawn();
        }

        // ================================================================ Server: เลือกท่า

        private void Update()
        {
            if (!IsServer) return;
            if (ripHolding) ServerTickHeld();
            if (running || controller == null || !Nsc.Match.GameplayGate.CanAct) return;
            if (controller.IsBusy || controller.CurrentState == EnemyState.Dead) return;
            Transform target = controller.PlayerTarget;
            if (target == null || agent == null || !agent.enabled || !agent.isOnNavMesh) return;

            Vector3 to = target.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist <= ripRange && TryRip(target)) return; // เกณฑ์เลือด = event ไม่รอคูลดาวน์ท่าพิเศษ
            if (Time.time < nextSpecial) return;
            if (dist > rollRange.y || to.sqrMagnitude < 0.01f) return;

            // คลั่งครั้งแรกทันทีที่เลือดถึงเกณฑ์ หลังจากนั้นสุ่มใช้ซ้ำ
            bool rage = health != null && health.GetHpPercent() <= enrageHpRatio;
            float pick = Random.value;
            if (rage && (!enraged || pick < rampageChance))
            {
                Debug.Log($"[KaijuSpecials] คลั่ง! คำราม → กลิ้งรัว {rampageRolls} ลูก (เลือด {health.GetHpPercent():P0})");
                StartCoroutine(Perform(Rampage()));
                return;
            }
            if (dist <= ringMaxRadius && pick < (rage ? rampageChance : 0f) + ringChance)
            {
                Debug.Log($"[KaijuSpecials] ทุบพื้น {ringCount} ครั้ง วงหนามขยาย — หุ่นห่าง {dist:F1}");
                StartCoroutine(Perform(RingSlam()));
                return;
            }
            if (dist <= hugRange && !ripHolding && Random.value < hugChance)
            {
                Robot hugTarget = Robot.FromTransform(target);
                if (hugTarget != null && !hugTarget.IsDown)
                {
                    Debug.Log($"[KaijuSpecials] กอดยกทุ่ม — หุ่นห่าง {dist:F1}");
                    StartCoroutine(Perform(BearHug(hugTarget, to.normalized)));
                    return;
                }
            }
            if (dist >= rollRange.x)
            {
                Debug.Log($"[KaijuSpecials] เริ่มคอมโบ กลิ้ง→ทุบ — หุ่นห่าง {dist:F1}");
                StartCoroutine(Perform(Combo(to.normalized, false)));
                return;
            }
            // ใกล้เกิน: ทอยครั้งเดียวต่อรอบ ไม่ทอยทุกเฟรม
            if (Random.value > closeChance) { nextSpecial = Time.time + closeRetry; return; }
            Debug.Log($"[KaijuSpecials] หุ่นใกล้ {dist:F1} → กลิ้งหนี แล้วตีระยะไกล");
            StartCoroutine(Perform(Combo(-to.normalized, true)));
        }

        // ครอบทุกท่าพิเศษ: AI หยุดคิด (สถานะ knockback เดิมของ EnemyController) + ล็อกการหัน → เล่นท่า → คืน AI + พักท่า
        private IEnumerator Perform(IEnumerator body)
        {
            running = true;
            controller.ServerBeginKnockback();
            controller.ServerRotationLocked = true;  // หันตามเป้าไม่ได้ ทางจริงต้องตรงกับแนวเตือน
            agent.isStopped = true;
            agent.velocity = Vector3.zero;

            yield return body;

            yield return new WaitForSeconds(recoverTime);
            controller.ServerRotationLocked = false;
            controller.ServerEndKnockback();
            float hp = health != null ? health.GetHpPercent() : 1f;
            float phase = hp > 0.66f ? phaseCooldownScale.x : hp > 0.33f ? phaseCooldownScale.y : phaseCooldownScale.z;
            nextSpecial = Time.time + Random.Range(cooldown.x, cooldown.y) * phase;
            running = false;
        }

        // ================================================================ Server: กระชากแขน

        // เลือดถึงเกณฑ์ถัดไป + ไม่ได้ถือชิ้นไหนอยู่ + หุ่นมีแขนต่ออยู่ = เริ่ม event (แขนหลุดหมดแล้ว = ข้ามเกณฑ์นี้)
        private bool TryRip(Transform target)
        {
            if (ripHolding || health == null || ripPhase >= ripAtHp.Length || health.GetHpPercent() > ripAtHp[ripPhase]) return false;
            ripPhase++;
            Robot robot = Robot.FromTransform(target);
            RobotLimb arm = null;
            if (robot != null)
                foreach (RobotLimb limb in robot.AttachedLimbs())
                    if ((limb.Slot == LimbSlot.LeftArm || limb.Slot == LimbSlot.RightArm) && limb.Attachment != null
                        && (arm == null || FlatDistance(limb.transform.position, transform.position) < FlatDistance(arm.transform.position, transform.position)))
                        arm = limb;
            if (arm == null) return false;
            Debug.Log($"[KaijuSpecials] กระชากแขน {arm.Slot} ของ {robot.name} (เลือด {health.GetHpPercent():P0})");
            StartCoroutine(Perform(Rip(robot, arm)));
            return true;
        }

        // คำราม → พุ่งเข้าจุดที่มือขวาถึงแขนหุ่นพอดีระหว่างง้าง → จับ (แขนหุ่นถูกลากตามมือ) → กระชากหลุด → ถือไว้
        private IEnumerator Rip(Robot robot, RobotLimb arm)
        {
            Vector3 face = Flat(arm.transform.position - transform.position);
            StartSpecialClientRpc(Special.Roar, transform.position, face.sqrMagnitude > 0.01f ? face.normalized : transform.forward);
            for (float t = 0f; t < ripRoarTime && !Dead(); t += Time.deltaTime) yield return null;
            if (Dead() || !Alive(robot) || !arm.IsAttached) yield break;

            // วิ่งเข้าหา (ท่าวิ่ง) จนเหลือระยะพุ่งสุดท้าย — เดิมพุ่งทีเดียวทั้งระยะ ไถมาเร็วเกิน (~33 m/s)
            controller.ServerSetMoveAnim(1f);
            for (float t = 0f; t < ripRunTimeout && !Dead() && Alive(robot); t += Time.deltaTime)
            {
                Vector3 to = Flat(arm.transform.position - transform.position);
                if (to.magnitude <= ripHandOffset.y + ripLungeDistance) break;
                agent.Move(to.normalized * ripRunSpeed * Time.deltaTime);
                transform.rotation = Quaternion.LookRotation(to.normalized);
                yield return null;
            }
            controller.ServerSetMoveAnim(0f);
            if (Dead() || !Alive(robot) || !arm.IsAttached) yield break;

            // เลือกมือ (ท่าเดียวกันแบบสลับซ้ายขวา) | จุดยืน: มือที่จับ (ripHandOffset ข้าง/หน้า) ตรงกับแขนหุ่น — ก้าวพุ่งสั้นๆ ถึงตอนมือเอื้อมสุด
            Vector3 dir = Flat(arm.transform.position - transform.position);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 from = transform.position;
            bool left = arm.Slot == LimbSlot.LeftArm; // จับไขว้แบบจับมือทักทาย: แขนขวาหุ่น = มือขวาไคจู — กระชากแล้วบิดตัวช่วยดึง แขนหุ่นโดนลากพาดข้ามตัว
            Vector3 goal = Flat(arm.transform.position) - dir * ripHandOffset.y - right * (left ? -ripHandOffset.x : ripHandOffset.x) + Vector3.up * from.y;
            ripLeft.Value = left;
            StartSpecialClientRpc(left ? Special.RipLeft : Special.Rip, from, dir);
            float t0 = Time.time;
            while (Time.time - t0 < ripGrabTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, (Time.time - t0) / ripGrabTime);
                agent.Move(Vector3.Lerp(from, goal, k) - transform.position);
                transform.rotation = Quaternion.LookRotation(dir);
                yield return null;
            }

            ripRobot.Value = robot.NetworkObject;
            ripSlot.Value = (sbyte)arm.Slot; // ทุกเครื่อง: แขนหุ่นถูกลากตามมือไคจู (โดนแน่ — ไม่มีการเช็คระยะ)
            while (Time.time - t0 < ripTearTime) yield return null;
            if (Dead() || !Alive(robot)) { ServerDropLimb(); yield break; }

            if (arm.IsAttached) arm.Attachment.ServerDetach();
            ripHolding = true;
            // ถีบตัวหุ่นกระเด็นตามจังหวะเท้าในคลิป (หลังกระชาก ~0.25 วิ — สองจังหวะแยกกันให้อ่านออก) แขนค้างในมือ ตัวปลิวไปอีกทาง
            while (Time.time - t0 < ripKickTime && !Dead()) yield return null;
            if (!Dead() && Alive(robot)) // ตายระหว่างรอถีบ = ไม่ถีบ
            {
                Vector3 away = Flat(robot.transform.position - transform.position);
                away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                if (robot.TryGetComponent(out Nsc.BoneLimb.RobotIKControl ik)) ik.ServerKickAway(away * ripKickSpeed + Vector3.up * ripKickLift);
                else robot.ServerKnockDown(FallReason.KnockedDown);
            }
            ripHoldEnd = Time.time + ripHoldTime;
            ripHitsLeft = ripDropHits;
            ripLastHp = health.CurrentHp.Value;
            if (combat != null) { combat.WeaponReach = ripWeaponReach; combat.WeaponDamageScale = ripWeaponDamage; }
            while (Time.time - t0 < ripDuration && !Dead()) yield return null;
        }

        // ถืออยู่: นับครั้งที่โดนตี (เลือดลด) — ครบ/หมดเวลา/ตาย/ชิ้นถูกต่อกลับทางอื่น (เกิดใหม่) = ทิ้ง
        private void ServerTickHeld()
        {
            float hp = health.CurrentHp.Value;
            if (hp < ripLastHp - 0.01f) ripHitsLeft--;
            ripLastHp = hp;
            if (ripHitsLeft <= 0 || Time.time > ripHoldEnd || Dead() || gripped == null || gripped.IsAttached)
                ServerDropLimb();
        }

        private void ServerDropLimb()
        {
            Debug.Log($"[KaijuSpecials] ทิ้งแขนที่ถืออยู่ (โดนตีเหลือ {ripHitsLeft} ครั้ง)");
            ripHolding = false;
            ripSlot.Value = -1;
            ripRobot.Value = default;
            if (combat != null) { combat.WeaponReach = 0f; combat.WeaponDamageScale = 1f; }
        }

        // ================================================================ Server: กอดยกทุ่ม

        // เตือน (กางแขน + เขตแดงหน้าตัว) → ก้าวพุ่งสั้นๆ แล้วรวบ: หุ่นยังอยู่ในเขต = โดน ไม่งั้นวืด
        // โดน: ตัวหุ่นลอยตามมือ (Robot.HuggedBy ทุกเครื่อง) บีบตามจังหวะ — ไคจูโดนตีครบ hugEscapeDamage = หุ่นหลุด ไคจูเซ | ไม่ทัน = ทุ่มลงพื้น
        private IEnumerator BearHug(Robot robot, Vector3 dir)
        {
            StartSpecialClientRpc(Special.BearHug, transform.position, dir);
            float t0 = Time.time;
            Vector3 from = transform.position;
            while (Time.time - t0 < hugGrabTime && !Dead())
            {
                float k = Mathf.InverseLerp(hugGrabTime - 0.35f, hugGrabTime, Time.time - t0); // ก้าวพุ่งสั้นๆ ตอนโอบเข้า
                agent.Move(from + dir * (2.5f * Mathf.SmoothStep(0f, 1f, k)) - transform.position);
                yield return null;
            }
            if (Dead()) yield break;
            Vector3 rel = robot.transform.position - transform.position;
            float along = Vector3.Dot(rel, transform.forward), side = Mathf.Abs(Vector3.Dot(rel, transform.right));
            if (!Alive(robot) || robot.IsDown || along < 0f || along > hugZoneLength || side > hugZoneWidth * 0.5f)
            {
                Debug.Log("[KaijuSpecials] กอดวืด — หุ่นหลบพ้นเขต");
                HugEndClientRpc(false);
                yield break;
            }

            hugRobot.Value = robot.NetworkObject; // ทุกเครื่อง: ตัวหุ่นลอยตามมือไคจู
            float hp0 = health.CurrentHp.Value;
            int beat = 0;
            bool escaped = false;
            while (Time.time - t0 < hugSlamTime && !Dead() && Alive(robot) && !robot.IsDown) // ขาหลุดจากแรงบีบแล้วล้มกลางอ้อมกอด = ปล่อย ไม่งั้นลุกแล้วถูกดูดกลับเข้ามือ
            {
                if (hp0 - health.CurrentHp.Value >= hugEscapeDamage) { escaped = true; break; }
                if (beat < hugBeats.Length && Time.time - t0 >= hugBeats[beat])
                {
                    beat++;
                    foreach (RobotLimb limb in robot.AttachedLimbs())
                        if (limb.Health != null) DamageRouter.TryApply(limb.Health, new DamageInfo(hugSqueezeDamage, limb.Health.transform.position, transform.forward, DamageSource.EnemyMelee, Team.Enemy));
                    HugSqueezeClientRpc();
                }
                yield return null;
            }
            hugRobot.Value = default;
            if (Dead() || !Alive(robot)) yield break;
            if (escaped)
            {
                Debug.Log("[KaijuSpecials] หุ่นดิ้นหลุด — ไคจูเซ");
                HugEndClientRpc(true);
                if (Nsc.Match.BossModeRules.Current) Nsc.Match.BossModeRules.Current.ServerDropCells(hugEscapeCells); // รางวัลที่ทั้งทีมช่วยกันตีให้หลุด
                for (float t = 0f; t < hugStunTime && !Dead(); t += Time.deltaTime) yield return null; // ยืนมึน (AI ยังพักอยู่ใน Perform)
                yield break;
            }
            // โยน: ปล่อยหุ่นที่นอนแนวนอนเหนือหัวพุ่งไปข้างหน้า → ตกถึงพื้น = ทุกชิ้นโดนหนัก + แรงกระแทก ณ จุดตก
            Vector3 toss = transform.forward * hugThrowVelocity.x + Vector3.up * hugThrowVelocity.y;
            Rigidbody hips = null;
            if (robot.TryGetComponent(out Nsc.BoneLimb.RobotIKControl ik)) { ik.ServerKickAway(toss); hips = ik.RagdollHips; }
            else robot.ServerKnockDown(FallReason.KnockedDown);
            ThrowClientRpc();
            float tossT = Time.time;
            bool falling = false;
            while (hips && Alive(robot) && Time.time - tossT < 3f) // ตกถึงพื้น = เคยร่วงเร็วแล้วหยุดร่วง
            {
                float vy = hips.linearVelocity.y;
                if (Time.time - tossT < 0.25f) { yield return null; continue; } // ช่วงแรกความเร็วยังเป็นของท่าเหวี่ยง ไม่ใช่ตก
                if (vy < -4f) falling = true;
                else if (falling && vy > -1.5f) break;
                yield return null;
            }
            if (!Alive(robot)) yield break; // หุ่นหายระหว่างปลิว (ผู้เล่นออก/despawn)
            if (Nsc.Match.BossModeRules.Current) Nsc.Match.BossModeRules.Current.ServerDamageCore(hugSlamCoreDamage);
            foreach (RobotLimb limb in robot.AttachedLimbs())
                if (limb.Health != null) DamageRouter.TryApply(limb.Health, new DamageInfo(hugSlamDamage, limb.Health.transform.position, Vector3.down, DamageSource.EnemyMelee, Team.Enemy));
            HugSlamClientRpc(hips ? hips.position : robot.transform.position);
            while (Time.time - t0 < hugDuration && !Dead()) yield return null;
        }

        private void OnHugRobotChanged(NetworkObjectReference _, NetworkObjectReference __) => ApplyHug();

        // ทุกเครื่อง: บอกหุ่นว่าโดนกอด — ตัวคุมหุ่นยึดตัวไว้ที่มือไคจูเอง
        private void ApplyHug()
        {
            if (hugged) hugged.HuggedBy = null;
            hugged = null;
            if (!hugRobot.Value.TryGet(out NetworkObject no)) return;
            hugged = no.GetComponentInChildren<Robot>();
            if (hugged) hugged.HuggedBy = animator;
        }

        [ClientRpc]
        private void HugSqueezeClientRpc()
        {
            if (hugged && hugged.TryGetComponent(out Nsc.BoneLimb.RobotIKControl ik)) ik.HugSqueeze();
            CameraShake.Add(transform.position + Vector3.up * 8f, 0.6f, 0.3f);
        }

        // จบกอดไม่ทุ่ม: escaped = หุ่นหลุด → ไคจูเซหงาย | ไม่งั้นวืด → ตัดท่ากลับ
        [ClientRpc]
        private void HugEndClientRpc(bool escaped)
        {
            animator.CrossFadeInFixedTime(escaped ? hugStaggerState : "Empty", 0.15f, attackLayer, 0f);
            if (escaped) HitEffect.Play(rightHand.position, transform.forward, ripTearImpact);
        }

        [ClientRpc]
        private void ThrowClientRpc() // ปล่อยมือขว้าง: จอกระชาก + FOV ถีบออกนิดให้รู้สึกถึงแรงเหวี่ยง
        {
            CameraShake.Add(rightHand.position, 1.2f, 0.4f);
            CameraShake.KickFov(5f);
        }

        [ClientRpc]
        private void HugSlamClientRpc(Vector3 at)
        {
            Vector3 ground = new Vector3(at.x, transform.position.y, at.z);
            HitEffect.Play(ground, Vector3.up, 90f);
            CameraShake.Add(ground, 2f, 1f);
            CameraShake.KickFov(10f);
        }

        private void OnRipRobotChanged(NetworkObjectReference _, NetworkObjectReference __) => ApplyGrip();
        private void OnRipSlotChanged(sbyte _, sbyte __) => ApplyGrip();
        private void OnRipLeftChanged(bool _, bool __) => ApplyGrip();

        // ทุกเครื่อง: บอกช่องแขนนั้นว่ามือไคจูจับอยู่ — ตัวคุมหุ่นลากแขน/ถือชิ้นตามมือเอง
        private Transform GripHand => ripLeft.Value ? leftHand : rightHand;

        private void ApplyGrip()
        {
            if (gripped) gripped.HeldBy = null;
            gripped = null;
            if (ripSlot.Value < 0 || !ripRobot.Value.TryGet(out NetworkObject no)) return;
            Robot robot = no.GetComponentInChildren<Robot>();
            gripped = robot ? robot.GetLimb((LimbSlot)ripSlot.Value) : null;
            if (gripped) gripped.HeldBy = GripHand;
        }

        // คำราม (จอสั่น) → กลิ้งใส่หุ่น rampageRolls ลูก เล็งใหม่ทุกลูก ตัดท้ายท่ากลิ้งให้ลูกต่อไปออกทันที
        private IEnumerator Rampage()
        {
            enraged = true;
            StartSpecialClientRpc(Special.Roar, transform.position, transform.forward);
            for (float t = 0f; t < roarDuration && !Dead(); t += Time.deltaTime) yield return null;

            if (rootMotion != null) rootMotion.PassThroughTarget = true;
            for (int i = 0; i < rampageRolls && !Dead(); i++)
            {
                Transform target = controller.PlayerTarget;
                if (target == null) break;
                Vector3 dir = Flat(target.position - transform.position);
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                bool last = i == rampageRolls - 1;
                yield return Run(Special.Roll, dir.normalized, true, last ? -1f : rollHitWindow.y + 0.1f); // +0.1 ให้ภาพกลิ้งลูกก่อนเก็บเส้นหมุนเสร็จก่อน
            }
            if (rootMotion != null) rootMotion.PassThroughTarget = false;
        }

        // ทุบ ringCount ครั้ง ห่างกัน ringSlamGap — ทุกครั้งปล่อยวงหนามขยายจาก ringStartRadius ถึง ringMaxRadius
        private IEnumerator RingSlam()
        {
            Vector3 center = transform.position;
            StartRingsClientRpc(center);
            float start = Time.time;
            for (int k = 0; k < ringCount && !Dead(); k++)
            {
                while (Time.time - start < RingImpact(k) && !Dead()) yield return null;
                if (!Dead()) StartCoroutine(RingDamage(center));
            }
            float end = RingImpact(ringCount - 1) + (ringMaxRadius - ringStartRadius) / ringSpeed;
            while (Time.time - start < end && !Dead()) yield return null;
        }

        private float RingImpact(int k) => ringWarnTime + poundImpact + k * ringSlamGap;

        // หน้าวงวิ่งออก — หุ่นที่อยู่ในความหนาหน้าวงตอนวงผ่าน (และอยู่นอกกลางวงที่โล่ง) โดนครั้งเดียวต่อวง
        private IEnumerator RingDamage(Vector3 center)
        {
            var done = new System.Collections.Generic.HashSet<Robot>();
            for (float r = ringStartRadius; r < ringMaxRadius && !Dead(); r += ringSpeed * Time.deltaTime)
            {
                foreach (Robot robot in Robot.All)
                {
                    if (!Alive(robot) || done.Contains(robot)) continue;
                    Vector3 rel = Flat(BodyPos(robot) - center);
                    float d = rel.magnitude;
                    if (d >= ringStartRadius && d <= r && d > r - ringThickness)
                    {
                        done.Add(robot);
                        HitRobot(robot, ringDamage, rel.normalized, ground: true);
                    }
                }
                yield return null;
            }
        }

        // คอมโบ: กลิ้ง (เลยตัวหุ่น หรือหนีออกจากหุ่น) → หันกลับ → ทุบพื้นปล่อยคลื่น / กระโดดทับ (เฉพาะหลังกลิ้งหนี)
        private IEnumerator Combo(Vector3 dir, bool away)
        {
            if (rootMotion != null) rootMotion.PassThroughTarget = true; // กลิ้งเลยหุ่น ไม่หยุดหน้าหุ่น
            yield return Run(Special.Roll, dir, !away); // กลิ้งหนีไม่ชน — หุ่นอยู่ข้างหลังตอนออกตัว
            if (rootMotion != null) rootMotion.PassThroughTarget = false;

            Transform target = controller.PlayerTarget;
            if (!Dead() && target != null)
            {
                Vector3 back = Flat(target.position - transform.position);
                if (back.sqrMagnitude < 0.01f) back = -dir;
                Quaternion from = transform.rotation, to = Quaternion.LookRotation(back.normalized);
                for (float t = 0f; t < turnTime && !Dead(); t += Time.deltaTime)
                {
                    transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / turnTime));
                    yield return null;
                }
                if (!Dead())
                {
                    if (away && Random.value < leapChance) yield return Leap();
                    else yield return Run(Special.Pound, back.normalized);
                }
            }
        }

        private IEnumerator Run(Special special, Vector3 dir, bool rollHits = true, float rollEnd = -1f)
        {
            transform.rotation = Quaternion.LookRotation(dir);
            Vector3 origin = transform.position;
            StartSpecialClientRpc(special, origin, dir);

            float start = Time.time;
            bool hit = false;
            if (special == Special.Roll)
            {
                float end = rollEnd > 0f ? rollEnd : rollDuration;
                while (Time.time - start < end && !Dead())
                {
                    float t = Time.time - start;
                    if (rollHits && !hit && t >= rollHitWindow.x && t <= rollHitWindow.y)
                        foreach (Robot robot in Robot.All)
                            if (Alive(robot) && Flat(BodyPos(robot) - transform.position).magnitude <= rollHitRadius)
                            {
                                hit = true;
                                HitRobot(robot, rollDamage, dir);
                            }
                    yield return null;
                }
            }
            else
            {
                while (Time.time - start < poundImpact && !Dead()) yield return null;
                if (!Dead())
                {
                    CameraShakeClientRpc(origin);
                    // คลื่นวิ่งไปตามแนว โดนหุ่นที่หน้าคลื่นผ่าน (ครั้งเดียวต่อท่า)
                    float travelled = 0f;
                    while (travelled < waveLength && !Dead())
                    {
                        travelled = Mathf.Min(waveLength, travelled + waveSpeed * Time.deltaTime);
                        if (!hit)
                            foreach (Robot robot in Robot.All)
                            {
                                if (!Alive(robot)) continue;
                                Vector3 rel = Flat(BodyPos(robot) - origin);
                                float along = Vector3.Dot(rel, dir);
                                float side = (rel - dir * along).magnitude;
                                if (along >= 0f && along <= travelled && side <= waveWidth * 0.5f)
                                {
                                    hit = true;
                                    HitRobot(robot, waveDamage, dir, ground: true);
                                }
                            }
                        yield return null;
                    }
                    foreach (Robot robot in Robot.All)
                        if (Alive(robot))
                        {
                            Vector3 rel = Flat(robot.transform.position - origin);
                            float along = Vector3.Dot(rel, dir);
                            Debug.Log($"[KaijuSpecials] คลื่นจบ โดน={hit} — {robot.name} ตามแนว {along:F1}/{waveLength} ห่างแนว {(rel - dir * along).magnitude:F1}/{waveWidth * 0.5f}");
                        }
                }
                while (Time.time - start < poundDuration && !Dead()) yield return null;
            }
        }

        // กระโดดทับ: ล็อกจุดลง = ที่หุ่นยืนตอนเริ่ม (ไกลสุด leapMaxDistance) ขยาย root motion ให้ไปถึง
        // วงเตือนขึ้นที่จุดนั้นตั้งแต่เริ่มง้าง (ง้างช้าของ KaijuImpact) → ลงพื้นตาม SlamTime ของท่า = ดาเมจในรัศมี
        private IEnumerator Leap()
        {
            Transform target = controller.PlayerTarget;
            if (target == null) yield break;
            Vector3 to = Flat(target.position - transform.position);
            Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
            float dist = Mathf.Min(to.magnitude, leapMaxDistance);
            Vector3 land = transform.position + dir * dist;
            land.y = GroundY(land);
            transform.rotation = Quaternion.LookRotation(dir);

            float baseScale = rootMotion != null ? rootMotion.JumpDistanceScale : 1f;
            if (rootMotion != null)
            {
                rootMotion.PassThroughTarget = true; // ลงทับตัวหุ่น ไม่หยุดหน้าหุ่น
                rootMotion.JumpDistanceScale = dist / Mathf.Max(0.1f, leapClipDistance);
            }
            StartLeapClientRpc(dir, land);
            Debug.Log($"[KaijuSpecials] กระโดดทับ ระยะ {dist:F1} (×{dist / leapClipDistance:F1}) รัศมี {leapRadius}");

            float start = Time.time;
            bool entered = false;
            while (!Dead() && Time.time - start < 8f)
            {
                bool inLeap = LeapClipTime(out float clipTime);
                if (inLeap) entered = true;
                else if (entered) break; // ท่าจบ/โดนตัดก่อนลง
                if (inLeap && impact != null && clipTime >= impact.SlamTime)
                {
                    foreach (Robot robot in Robot.All)
                        if (Alive(robot) && Flat(BodyPos(robot) - transform.position).magnitude <= leapRadius)
                            HitRobot(robot, leapDamage, dir, ground: true);
                    break;
                }
                yield return null;
            }
            while (!Dead() && LeapClipTime(out _) && Time.time - start < 8f) yield return null; // รอท่าจบก่อนคืน AI

            if (rootMotion != null)
            {
                rootMotion.JumpDistanceScale = baseScale;
                rootMotion.PassThroughTarget = false;
            }
        }

        private bool LeapClipTime(out float clipTime)
        {
            bool entering = animator.IsInTransition(attackLayer);
            AnimatorStateInfo s = entering ? animator.GetNextAnimatorStateInfo(attackLayer) : animator.GetCurrentAnimatorStateInfo(attackLayer);
            AnimatorClipInfo[] clips = entering ? animator.GetNextAnimatorClipInfo(attackLayer) : animator.GetCurrentAnimatorClipInfo(attackLayer);
            clipTime = clips.Length > 0 ? s.normalizedTime * clips[0].clip.length : 0f;
            return s.IsName(leapState);
        }

        private bool Dead() => controller.CurrentState == EnemyState.Dead || (health != null && health.CurrentHp.Value <= 0f);

        private static bool Alive(Robot robot) => robot != null && robot.isActiveAndEnabled;


        private static bool IsDown(Robot robot) => robot.IsDown;

        // จุดวัดระยะของหุ่น — นอนอยู่ = กลางชิ้นที่ต่ออยู่ (หุ่น IK: ตัวจริงไถล/คลานไปกับ ragdoll แต่ root ค้างจุดที่ล้ม)
        private static Vector3 BodyPos(Robot robot)
        {
            if (!IsDown(robot)) return robot.transform.position;
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (RobotLimb limb in robot.AttachedLimbs()) { sum += limb.transform.position; n++; }
            return n > 0 ? sum / n : robot.transform.position;
        }

        // ดาเมจผ่าน DamageRouter (ด่านเดียวกับ EnemyCombat: ทีม/เริ่มเกมแล้ว) + หุ่นล้ม
        // ปกติลงชิ้นที่ใกล้สุดชิ้นเดียว | ท่ากระแทกพื้น (ground) ใส่หุ่นที่นอนอยู่ = ทั้งตัวแนบพื้น โดนทุกชิ้นที่ต่ออยู่
        private void HitRobot(Robot robot, float damage, Vector3 dir, bool ground = false)
        {
            damage *= specialDamageScale;
            if (ground && robot.DownFor > 0.2f) // นอนอยู่ก่อนแล้ว (ไม่ใช่วงก่อนหน้าเพิ่งทำล้มเฟรมนี้)
            {
                int count = 0;
                foreach (RobotLimb limb in robot.AttachedLimbs())
                    if (limb.Health != null && DamageRouter.TryApply(limb.Health, new DamageInfo(damage * downGroundDamageScale, limb.Health.transform.position, dir, DamageSource.EnemyMelee, Team.Enemy)))
                        count++;
                Debug.Log($"[KaijuSpecials] 💥 กระแทกพื้นใส่ {robot.name} ที่นอนอยู่ — โดน {count} ชิ้น ชิ้นละ {damage * downGroundDamageScale:F0}");
                if (count > 0) HitCore();
                return;
            }

            LimbHealth target = null;
            float best = float.MaxValue;
            foreach (RobotLimb limb in robot.AttachedLimbs())
            {
                if (limb.Health == null) continue;
                float d = Vector3.Distance(transform.position, limb.Health.transform.position);
                if (d < best) { best = d; target = limb.Health; }
            }
            bool applied = target != null && DamageRouter.TryApply(target, new DamageInfo(damage, target.transform.position, dir, DamageSource.EnemyMelee, Team.Enemy));
            Debug.Log($"[KaijuSpecials] 💥 โดน {robot.name} ({(target ? target.name : "ไม่มีชิ้น")}) dmg {damage} ลงจริง={applied}");
            if (applied) HitCore();
            if (Nsc.Match.GameplayGate.CanDamage) robot.ServerKnockDown(FallReason.KnockedDown);
        }

        // ท่าพิเศษเข้าเป้า = แรงกระแทกถึงแกนพลังงานหุ่นด้วย (โหมดบอส) — โดนบ่อย แกนลดแม้ต่อชิ้นทัน
        private void HitCore()
        {
            if (Nsc.Match.BossModeRules.Current) Nsc.Match.BossModeRules.Current.ServerDamageCore(specialCoreDamage);
        }

        // ================================================================ ทุกเครื่อง: ท่า + แนวเตือน + คลื่น

        [ClientRpc]
        private void StartSpecialClientRpc(Special special, Vector3 origin, Vector3 dir)
        {
            transform.rotation = Quaternion.LookRotation(dir);
            animator.speed = 1f; // ท่าตีปกติชะลอ animator (EnemyCombat.attackAnimSpeed) — ท่าพิเศษจับเวลาตามคลิปความเร็วปกติ
            string state = special switch { Special.Roll => rollState, Special.Roar => roarState, Special.Rip => ripState, Special.RipLeft => ripStateLeft, Special.BearHug => hugState, _ => poundState };
            animator.CrossFadeInFixedTime(state, 0.15f, attackLayer, 0f);
            // หยุดแค่ภาพของท่าก่อน (host มี Run ของ server วิ่งอยู่ด้วย ห้าม StopAllCoroutines)
            if (visual != null) StopCoroutine(visual);
            EndWarning();
            visual = StartCoroutine(special switch
            {
                Special.Roll => RollVisual(origin, dir),
                Special.Roar => RoarVisual(origin),
                Special.Rip or Special.RipLeft => RipVisual(special == Special.RipLeft ? leftHand : rightHand),
                Special.BearHug => HugVisual(origin, dir),
                _ => PoundVisual(origin, dir),
            });
        }

        [ClientRpc]
        private void StartRingsClientRpc(Vector3 center)
        {
            if (visual != null) StopCoroutine(visual);
            EndWarning();
            visual = StartCoroutine(RingsVisual(center));
        }

        [ClientRpc]
        private void StartLeapClientRpc(Vector3 dir, Vector3 land)
        {
            transform.rotation = Quaternion.LookRotation(dir);
            animator.speed = 1f; // เหมือน StartSpecialClientRpc — ท่าตีปกติอาจค้างความเร็วช้าไว้
            if (impact != null) impact.SetSlamOverride(land, leapRadius);
            if (visual != null) StopCoroutine(visual);
            animator.CrossFadeInFixedTime(leapState, 0.15f, attackLayer, 0f);
        }

        [ClientRpc]
        private void CameraShakeClientRpc(Vector3 at)
        {
            CameraShake.Add(at, 1.2f, 0.6f);
            CameraShake.KickFov(6f);
        }

        // จังหวะกระชากหลุด: หนัก + ประกายไฟที่มือ + หยุดภาพ + ซูม + จอสั่นแรง (หุ่นเองเล่นประกายที่ไหล่ตอนแขนหลุดอยู่แล้ว)
        // เตือนกอด: เขตแดงหน้าตัวไล่เติมจนถึงจังหวะรวบ + คำราม
        private IEnumerator HugVisual(Vector3 origin, Vector3 dir)
        {
            if (roarSfx != null && TryGetComponent(out AudioSource source)) source.PlayOneShot(roarSfx);
            BeginWarning(origin, dir, hugZoneLength, hugZoneWidth);
            for (float t = 0f; t < hugGrabTime; t += Time.deltaTime)
            {
                UpdateWarning(origin, dir, hugZoneLength, hugZoneWidth, Mathf.Clamp01(t / hugGrabTime));
                yield return null;
            }
            EndWarning();
        }

        private IEnumerator RipVisual(Transform hand)
        {
            yield return new WaitForSeconds(ripTearTime);
            HitEffect.Play(hand.position, -transform.forward, ripTearImpact);
            CameraShake.Add(hand.position, 1.4f, 0.7f);
        }

        private IEnumerator RoarVisual(Vector3 at)
        {
            if (roarSfx != null && TryGetComponent(out AudioSource source)) source.PlayOneShot(roarSfx);
            yield return new WaitForSeconds(roarShakeTime);
            CameraShake.Add(at, 1.6f, 1.2f);
            CameraShake.KickFov(8f);
        }

        // วงแดงเต็มวง = เขตที่วงหนามวิ่งผ่าน (ไม่มีที่ปลอดภัยในวง) — เตือน ringWarnTime ก่อนเริ่มท่า
        // ทุบซ้ำ: ย้อนท่าทุบไปก่อนจังหวะกระแทก (gap ≥ poundImpact = เล่นใหม่ทั้งท่า)
        private IEnumerator RingsVisual(Vector3 center)
        {
            center.y = GroundY(center);
            Color c = warningColor;
            c.a *= 0.6f;
            warnOuter = MakeWarningShape(PrimitiveType.Cylinder, warningMaterial, c);
            warnOuter.SetPositionAndRotation(center + Vector3.up * 0.05f, Quaternion.identity);
            warnOuter.localScale = new Vector3(ringMaxRadius * 2f, 0.01f, ringMaxRadius * 2f);

            float start = Time.time;
            AudioSource source = GetComponent<AudioSource>();
            while (Time.time - start < ringWarnTime) yield return null;
            animator.CrossFadeInFixedTime(poundState, 0.15f, attackLayer, 0f);
            for (int k = 0; k < ringCount; k++)
            {
                float impact = RingImpact(k);
                if (k > 0)
                {
                    // ย้อนท่าทุบไปก่อนจังหวะกระแทก lead วิ (คิดตามความเร็วท่าตอนนี้) ให้ยกแขนแล้วทุบลงพอดี
                    // gap ≥ poundImpact → lead = ทั้งท่า: เล่นใหม่ตั้งแต่ต้น โดยเริ่มให้มือถึงพื้นตรงจังหวะหนามขึ้น
                    float lead = Mathf.Min(ringSlamGap, poundImpact);
                    while (Time.time - start < impact - lead) yield return null;
                    float speed = Mathf.Max(0.1f, animator.GetFloat("AttackSpeed"));
                    animator.CrossFadeInFixedTime(poundState, 0.1f, attackLayer, (poundImpact - lead) * speed);
                }
                while (Time.time - start < impact) yield return null;
                CameraShake.Add(center, 1.2f, 0.6f);
                CameraShake.KickFov(6f);
                if (source != null && poundSfx != null) source.PlayOneShot(poundSfx);
                StartCoroutine(RingSpikes(center));
            }
            float end = RingImpact(ringCount - 1) + (ringMaxRadius - ringStartRadius) / ringSpeed;
            while (Time.time - start < end) yield return null;
            EndWarning();
        }

        private const int RingSpawnsPerFrame = 6;

        // หนามดินขึ้นเป็นวงตามหน้าวงที่ขยาย (ตรงกับ RingDamage) — ชุดหนามชี้ออกนอกวง ขนาดเท่าหนามคลื่น
        // (EarthSlamSpikesAoe ขยายหนามตามขนาดวง วงกว้างแล้วหนามยักษ์บังจอ จึงไม่ใช้)
        private IEnumerator RingSpikes(Vector3 center)
        {
            if (earthSpikes == null) yield break;
            for (float r = ringStartRadius; r <= ringMaxRadius; r += ringVfxStep)
            {
                int count = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * r / ringVfxSpacing));
                for (int i = 0; i < count; i++)
                {
                    // กระจายการสร้างไปหลายเฟรม — สร้างทั้งวงในเฟรมเดียวเคยกระตุก 200ms
                    if (i > 0 && i % RingSpawnsPerFrame == 0) yield return null;
                    float a = (i + Random.value * 0.3f) / count * Mathf.PI * 2f;
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = center + outward * r;
                    p.y = GroundY(p);
                    Instantiate(earthSpikes).Play(new PixPlays.ElementalVFX.VfxData(p, p + outward, earthSpikesLife * 0.8f, earthSpikesRadius));
                }
                yield return new WaitForSeconds(ringVfxStep / ringSpeed);
            }
        }


        private IEnumerator RollVisual(Vector3 origin, Vector3 dir)
        {
            BeginWarning(origin, dir, rollLength, rollWidth);
            var spin = new KaijuSpinLines(transform, animator, spinLineMaterial, spinLineColor, spinLineWidth, spinLineRadiusScale, spinLineLife);
            float start = Time.time, nextWhoosh = rollHitWindow.x;
            while (Time.time - start < rollHitWindow.y)
            {
                float t = Time.time - start;
                UpdateWarning(origin, dir, rollLength, rollWidth, Mathf.Clamp01(t / rollHitWindow.x));
                spin.Update(t >= rollHitWindow.x, t);
                if (rollSfx != null && t >= nextWhoosh)
                {
                    PlayFrom(gameObject, ref rollAudio, rollSfx, rollSfxStart, 1f, Random.Range(0.9f, 1.1f));
                    nextWhoosh = t + rollSfxInterval;
                }
                yield return null;
            }
            EndWarning();
            spin.Destroy();
        }

        private IEnumerator PoundVisual(Vector3 origin, Vector3 dir)
        {
            BeginWarning(origin, dir, waveLength, waveWidth);
            float start = Time.time;
            while (Time.time - start < poundImpact)
            {
                UpdateWarning(origin, dir, waveLength, waveWidth, (Time.time - start) / poundImpact);
                yield return null;
            }
            if (TryGetComponent(out AudioSource source) && poundSfx != null) source.PlayOneShot(poundSfx);
            PlayFrom(gameObject, ref spikesAudio, spikesSfx, 0f); // ช่องเสียงแยก ไว้หรี่ทีหลัง (PlayOneShot หยุดกลางทางไม่ได้)
            // คลื่น: เอฟเฟกต์ที่พื้นทีละจุดตามความเร็วคลื่น แนวเตือนหดตามหน้าคลื่น
            float travelled = 0f, nextVfx = 0f, nextSpikes = 0f;
            while (travelled < waveLength)
            {
                travelled = Mathf.Min(waveLength, travelled + waveSpeed * Time.deltaTime);
                while (nextVfx <= travelled)
                {
                    Vector3 p = origin + dir * nextVfx;
                    p.y = GroundY(p);
                    foreach (GameObject v in waveVfx) SpawnVfx(v, p, waveVfxScale);
                    nextVfx += waveVfxSpacing;
                }
                while (earthSpikes != null && nextSpikes <= travelled)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    for (int lane = 0; lane < earthSpikesLanes; lane++)
                    {
                        Vector3 p = origin + dir * nextSpikes + side * (((lane + 0.5f) / earthSpikesLanes - 0.5f) * waveWidth);
                        p.y = GroundY(p);
                        // PixPlays หันหนามไปทาง target − source แล้วขยายตาม radius
                        Instantiate(earthSpikes).Play(new PixPlays.ElementalVFX.VfxData(p, p + dir, earthSpikesLife, earthSpikesRadius));
                    }
                    nextSpikes += earthSpikesSpacing;
                }
                UpdateWarning(origin + dir * travelled, dir, waveLength - travelled, waveWidth, 1f);
                yield return null;
            }
            EndWarning();
            // เสียงดินเงียบสนิทพอดีตอนหนามชุดสุดท้ายหายไป (ชุดสุดท้ายเพิ่งเกิดตอนคลื่นถึงปลาย)
            if (spikesAudio != null && spikesAudio.isPlaying)
            {
                float fade = Mathf.Min(0.4f, earthSpikesLife);
                yield return new WaitForSeconds(earthSpikesLife - fade);
                for (float t = 0f; t < fade; t += Time.deltaTime)
                {
                    spikesAudio.volume = 1f - t / fade;
                    yield return null;
                }
                spikesAudio.Stop();
            }
        }

        // ================================================================ แนวเตือน (กล่องแบนบนพื้น: ชั้นนอกจาง ชั้นในยาวขึ้นจนเต็มตอนโดน)

        private void BeginWarning(Vector3 origin, Vector3 dir, float length, float width)
        {
            EndWarning();
            if (warningMaterial == null) return;
            warnOuter = MakeStrip(0.5f);
            warnInner = MakeStrip(1f);
            UpdateWarning(origin, dir, length, width, 0f);
        }

        private Transform MakeStrip(float alphaScale)
        {
            Color c = warningColor;
            c.a *= alphaScale;
            return MakeWarningShape(PrimitiveType.Cube, warningMaterial, c);
        }

        private void UpdateWarning(Vector3 from, Vector3 dir, float length, float width, float fill)
        {
            if (!warnOuter) return;
            float y = GroundY(from) + 0.06f;
            Quaternion rot = Quaternion.LookRotation(dir);
            Vector3 a = new Vector3(from.x, y, from.z);
            warnOuter.SetPositionAndRotation(a + dir * (length * 0.5f), rot);
            warnOuter.localScale = new Vector3(width, 0.02f, Mathf.Max(0.01f, length));
            float l = length * Mathf.Clamp01(fill);
            warnInner.SetPositionAndRotation(a + dir * (l * 0.5f) + Vector3.up * 0.02f, rot);
            warnInner.localScale = new Vector3(width, 0.02f, Mathf.Max(0.01f, l));
        }

        private void EndWarning()
        {
            if (warnOuter) Destroy(warnOuter.gameObject);
            if (warnInner) Destroy(warnInner.gameObject);
            warnOuter = warnInner = null;
        }

        private float GroundY(Vector3 at) => KaijuUtil.GroundY(at, transform, transform.position.y);

        private static void SpawnVfx(GameObject prefab, Vector3 position, float scale)
        {
            if (prefab == null) return;
            GameObject vfx = Instantiate(prefab, position, Quaternion.identity);
            vfx.transform.localScale *= scale;
            float life = 1f;
            foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.loop = false;
                life = Mathf.Max(life, main.duration + main.startLifetime.constantMax);
            }
            Destroy(vfx, life + 0.5f);
        }

        public override void OnDestroy()
        {
            EndWarning();
            base.OnDestroy();
        }
    }
}
