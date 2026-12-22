// =============================================================================
//  EnemyCombat.cs
//  Server-authoritative attack execution with client-side VFX/SFX
//
//  Features:
//  - Per-attack hitbox origins (separate transforms for punch/kick)
//  - VFX rotation matches enemy facing direction + optional offset
//  - One active VFX per attack type (old VFX destroyed when same attack triggers)
//  - Automatic VFX cleanup when particle system finishes
//  - Hits the target robot's nearest attached limb through DamageRouter
// =============================================================================

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Nsc.Combat;
using Nsc.Robots;
using UnityEngine;
using Unity.Netcode;

namespace NscGame.Enemy
{
    [RequireComponent(typeof(EnemyController))]
    [RequireComponent(typeof(AudioSource))]
    public class EnemyCombat : NetworkBehaviour
    {
        #region Inspector Fields

        [Header("Hitbox - Default Origin")]
        [Tooltip("Fallback origin if specific attack origin not set")]
        [SerializeField] private Transform hitboxOrigin;

        [Header("Hitbox - Per Attack Origin")]
        [Tooltip("Origin for Light Punch (e.g., hand bone)")]
        [SerializeField] private Transform lightPunchOrigin;

        [Tooltip("Origin for Barrage Punch (e.g., hand bone)")]
        [SerializeField] private Transform barragePunchOrigin;

        [Tooltip("Origin for Kick (e.g., foot bone)")]
        [SerializeField] private Transform kickOrigin;

        [Header("Hitbox Radius")]
        [SerializeField] private float lightPunchRadius = 4.0f;
        [SerializeField] private float barragePunchRadius = 3.0f;
        [SerializeField] private float kickRadius = 4f;

        [SerializeField] private LayerMask playerLayer;

        [Header("Simple Hit (ยึดตัวผู้เล่นเป็นศูนย์กลาง)")]
        [Tooltip("เพดานระยะที่หมัดถือว่า 'เอื้อมถึง' ผู้เล่น — วิ่งหนีพ้นระยะนี้ก่อนจังหวะกระแทก = หลบได้\nตั้งให้ ≈ Attack Range ของ EnemyController + เผื่อเล็กน้อย")]
        [SerializeField] private float maxStrikeReach = 16f;

        /// <summary>Server: ถือของเป็นอาวุธอยู่ (ไคจูถือแขนหุ่นที่กระชากมา — KaijuSpecials) = ตีไกลขึ้นเท่านี้ (เมตร) และแรงขึ้นเท่านี้เท่า</summary>
        public float WeaponReach { get; set; }
        public float WeaponDamageScale { get; set; } = 1f;

        [Tooltip("เปิด = อยู่ในระยะเอื้อมแล้วโดนแน่นอน (ตีชิ้นที่ใกล้จุดกระแทกสุด) — บอสไม่มีวันวืด\n" +
                 "ปิด = ต้องมีชิ้นส่วนอยู่ในรัศมีท่านั้นจริงถึงจะโดน — การวางตำแหน่งมีความหมาย หลบได้จริง")]
        [SerializeField] private bool guaranteeHitInReach = true;

        [Tooltip("เปิด = วัดรัศมีท่าจากจุดกระแทกหน้าตัวบอส (ห่างไปหน้า Strike Zone Forward) แบบแนวราบ ไม่สนความสูง\n" +
                 "ใช้กับบอสยักษ์ที่กำปั้นอยู่สูงเหนือหัวหุ่น (ไคจู vs หุ่น IK) — วัดจากกำปั้นจริงแล้ววืดตลอด\n" +
                 "หลบได้ด้วยการออกข้าง/อ้อมหลังบอส | ปิด = วัดระยะ 3D จากจุดเริ่มท่า (Origin) แบบเดิม")]
        [SerializeField] private bool flatStrikeZone = false;
        [SerializeField] private float strikeZoneForward = 6f;

        [Header("Hit Timing (วินาทีหลังเริ่มท่า → จังหวะคิดดาเมจ)")]
        [Tooltip("จูนให้ตรงเฟรมที่หมัดกระแทกในอนิเมชัน LightPunch")]
        [SerializeField] private float lightPunchHitDelay = 0.5f;

        [Tooltip("จูนให้ตรงเฟรมที่เท้ากระแทกในอนิเมชัน Kick")]
        [SerializeField] private float kickHitDelay = 0.8f;

        [Tooltip("เปิด = ต่อยธรรมดา/เตะ คิดดาเมจตอนท่าแจ้งว่าถึงจังหวะ (KaijuImpact เรียก ServerAnimationHit ตอนหมัดสุด/เท้าลงพื้น) " +
                 "แทนการรอเวลาตายตัว — ปรับความเร็วท่าแล้วจังหวะโดนยังตรง | ปิด = ใช้ hit delay ด้านบนเหมือนเดิม")]
        [SerializeField] private bool hitOnAnimationEvent = false;
        private bool animationHit;

        [Tooltip("ความเร็วอนิเมชันท่าตี (1 = เดิม, 0.7 = ช้าลง 30% ผู้เล่นหลบทัน) — เวลาท่า/เวลาสำรองยืดตามให้เอง\n" +
                 "ใช้คู่กับ Hit On Animation Event: จังหวะดาเมจอ่านจากเวลาในคลิป จึงยังตรงกับภาพ")]
        [Range(0.3f, 1f)]
        [SerializeField] private float attackAnimSpeed = 1f;

        private EnemyController controller; // ใช้ดึงเป้าปัจจุบันสดๆ ทุกครั้งที่เช็คโดน

        [Header("Damage Values")]
        [SerializeField] private float lightPunchDamage = 10f;
        [SerializeField] private float kickDamage = 25f;

        [Header("Barrage - ดาเมจต่อเนื่อง")]
        [Tooltip("ดาเมจ 'รวมทั้งท่า' ของต่อยรัวหนึ่งครั้ง\nระบบจะหารเฉลี่ยลงทุก tick ให้เอง — ปรับ interval ไม่ทำให้ดาเมจรวมเปลี่ยน")]
        [SerializeField] private float barrageTotalDamage = 48f;

        [Tooltip("ถี่แค่ไหนถึงจะคิดดาเมจหนึ่งครั้ง (วินาที)\nยิ่งน้อยยิ่งรู้สึกต่อเนื่อง (0.1 = 10 ครั้ง/วินาที) แต่ดาเมจรวมเท่าเดิม")]
        [Range(0.02f, 0.5f)]
        [SerializeField] private float barrageHitInterval = 0.1f;

        [Header("Barrage Timing")]
        [Tooltip("ความยาวอนิเมชันต่อยรัว (วินาที) — ดาเมจทุกดอกกระจายเต็มช่วงนี้ และ VFX เล่นยาวจนจบท่า")]
        [SerializeField] private float barrageDuration = 1.5f;

        [Tooltip("ใช้เมื่อเปิด Hit On Animation Event: ต่อยรัวมีกี่หมัด (ต้องตรงกับจำนวน state ต่อยรัวใน Animator เช่น ขวา-ซ้าย-ขวา-ซ้าย = 4)\n" +
                 "ดาเมจรวมหารเท่าๆ กัน ลงทีละหมัดตอนท่าแจ้งว่าหมัดสุด")]
        [SerializeField] private int barragePunchCount = 4;
        [Tooltip("เวลาสำรองต่อหมัด (วิ) ถ้าท่าไม่แจ้งจังหวะหมัด (ถูกขัดกลางท่า)")]
        [SerializeField] private float barragePunchHitDelay = 0.8f;

        [Header("Attack Animation Reset")]
        [Tooltip("หน่วงหลังดาเมจดอกสุดท้าย ก่อนตัดอนิเมชันกลับท่าเริ่มต้น (ให้ภาพกระแทกค้างแป๊บนึง)")]
        [SerializeField] private float attackRecoverDelay = 0.25f;

        [Tooltip("ระยะเวลา crossfade ตอนตัดกลับท่าเริ่มต้น")]
        [SerializeField] private float attackResetFade = 0.15f;

        // คลิปอนิเมชันโจมตียาว 3-4 วิ แต่ดาเมจจบใน ~1 วิ — ดาเมจจบเมื่อไหร่
        // ตัดอนิเมชันกลับ state ว่าง (ท่าเริ่มต้น) ทันที ภาพ/ดาเมจ/VFX จะจบพร้อมกัน
        private const string AttackLayerName = " Attack layer"; // ชื่อจริงใน controller มี space นำหน้า
        private const string AttackIdleState = "New State";     // state ว่าง (default) ของ layer โจมตี
        private const string AttackEmptyState = "Empty";        // ชื่อ state ว่างของ controller ไคจู

        [Header("VFX Prefabs")]
        [SerializeField] private GameObject punchVfxPrefab;
        [SerializeField] private GameObject barrageVfxPrefab;
        [SerializeField] private GameObject kickVfxPrefab;
        [Tooltip("เล่น VFX ข้างบนที่มือ/เท้าตอนเริ่มท่าด้วย (ปิดได้ถ้าศัตรูเล่น VFX ตามจังหวะท่าเอง เช่น KaijuImpact) — ตอนตีโดนยังเล่นเสมอ")]
        [SerializeField] private bool vfxOnAttackStart = true;
        [Tooltip("ขยาย VFX ตามขนาดศัตรู")]
        [SerializeField] private float vfxScale = 1f;

        [Header("VFX Rotation Offset (degrees)")]
        [Tooltip("Additional rotation applied to VFX (X, Y, Z)")]
        [SerializeField] private Vector3 lightPunchRotationOffset = Vector3.zero;
        [SerializeField] private Vector3 barragePunchRotationOffset = Vector3.zero;
        [SerializeField] private Vector3 kickRotationOffset = Vector3.zero;

        [Header("Sound Effects")]
        [SerializeField] private AudioClip sfxPunch;
        [SerializeField] private AudioClip sfxBarrage;
        [SerializeField] private AudioClip sfxKick;
        [SerializeField] private AudioSource audioSource;

        #endregion

        #region Private Fields

        private Animator animator;

        /// <summary>Tracks currently playing VFX per attack type (max 1 per type)</summary>
        private readonly Dictionary<AttackType, GameObject> activeVfxByType = new Dictionary<AttackType, GameObject>();

        /// <summary>Tracks active VFX cleanup coroutines to prevent leaks</summary>
        private readonly Dictionary<AttackType, Coroutine> activeVfxCoroutines = new Dictionary<AttackType, Coroutine>();

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            animator = GetComponent<Animator>();
            // เคารพค่าที่ลากใส่ Inspector ก่อน — เดิมเขียนทับเสมอทำให้ลาก AudioSource อื่นมาใส่ไม่มีผล
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            controller = GetComponent<EnemyController>();

            if (hitboxOrigin == null)
                hitboxOrigin = transform;
        }

        // NetworkBehaviour.OnDestroy ทำ cleanup ภายในของ Netcode — ต้อง override + เรียก base เสมอ
        public override void OnDestroy()
        {
            // Clean up any running coroutines to prevent leaks
            foreach (var kvp in activeVfxCoroutines)
            {
                if (kvp.Value != null)
                    StopCoroutine(kvp.Value);
            }
            activeVfxCoroutines.Clear();

            // Destroy any remaining VFX objects
            foreach (var kvp in activeVfxByType)
            {
                if (kvp.Value != null)
                    Destroy(kvp.Value);
            }
            activeVfxByType.Clear();
            base.OnDestroy();
        }

        #endregion

        #region Helpers - Origin & Rotation

        private Transform GetOriginFor(AttackType type)
        {
            return type switch
            {
                AttackType.LightPunch => lightPunchOrigin != null ? lightPunchOrigin : hitboxOrigin,
                AttackType.BarragePunch => barragePunchOrigin != null ? barragePunchOrigin : hitboxOrigin,
                AttackType.Kick => kickOrigin != null ? kickOrigin : hitboxOrigin,
                _ => hitboxOrigin
            };
        }

        private Vector3 GetRotationOffsetFor(AttackType type)
        {
            return type switch
            {
                AttackType.LightPunch => lightPunchRotationOffset,
                AttackType.BarragePunch => barragePunchRotationOffset,
                AttackType.Kick => kickRotationOffset,
                _ => Vector3.zero
            };
        }

        private Quaternion GetVfxRotation(AttackType type)
        {
            return transform.rotation * Quaternion.Euler(GetRotationOffsetFor(type));
        }

        #endregion

        #region Server - Attack Execution

        /// <summary>
        /// [SERVER ONLY] Execute attack and return animation duration
        /// Called by EnemyController
        /// </summary>
        public float ServerExecuteAttack(AttackType type)
        {
            if (!IsServer) return 0f;

            // Stop any active VFX from previous attack before starting new one
            StopAllActiveVfxClientRpc();

            return type switch
            {
                AttackType.LightPunch => ExecuteLightPunch(),
                AttackType.BarragePunch => ExecuteBarragePunch(),
                AttackType.Kick => ExecuteKick(),
                _ => 0f
            };
        }

        /// <summary>
        /// [SERVER ONLY] Stop all active combat VFX/SFX on all clients.
        /// Called by EnemyController when a combo finishes or is aborted.
        /// </summary>
        public void ServerStopAllCombatEffects()
        {
            if (!IsServer) return;
            StopAllActiveVfxClientRpc();
        }

        /// <summary>
        /// [CLIENT] Stop all active combat VFX/SFX locally on this machine.
        /// Called by EnemyController's OnStateChanged callback on clients.
        /// </summary>
        public void StopAllCombatEffectsLocal()
        {
            if (animator != null) animator.speed = 1f; // ออกจากท่าตี (เดิน/กลิ้ง/ตาย/ท่าไม้ตาย) = ความเร็วปกติ
            foreach (var kvp in activeVfxByType.ToArray())
            {
                if (kvp.Value != null)
                {
                    ParticleSystem ps = kvp.Value.GetComponentInChildren<ParticleSystem>();
                    if (ps != null)
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                    if (activeVfxCoroutines.TryGetValue(kvp.Key, out Coroutine coroutine) && coroutine != null)
                    {
                        StopCoroutine(coroutine);
                        activeVfxCoroutines.Remove(kvp.Key);
                    }

                    Destroy(kvp.Value);
                    activeVfxByType.Remove(kvp.Key);
                }
            }
        }

        // ระยะเวลาท่าต้องยาวกว่า hit delay เสมอ — ไม่งั้น EnemyController จบท่า
        // แล้วเริ่มท่าใหม่ก่อนดาเมจท่าเก่าจะลง (delay เป็นค่าจูนได้ใน Inspector)
        // ท่าช้าลง (attackAnimSpeed < 1) = ทุกช่วงเวลาของท่ายาวขึ้นเท่ากัน
        private float Slow(float seconds) => seconds / Mathf.Max(0.05f, attackAnimSpeed);

        private float ExecuteLightPunch()
        {
            StartCoroutine(ServerLightPunchRoutine());
            return Slow(Mathf.Max(0.8f, lightPunchHitDelay + 0.2f));
        }

        private float ExecuteBarragePunch()
        {
            StartCoroutine(ServerBarrageRoutine());
            return Slow(barrageDuration + 0.3f);
        }

        private float ExecuteKick()
        {
            StartCoroutine(ServerKickRoutine());
            return Slow(Mathf.Max(1.2f, kickHitDelay + 0.2f));
        }

        #endregion

        #region Server - Attack Routines

        /// <summary>[SERVER] ท่าถึงจังหวะโดนแล้ว — เรียกจากสคริปต์ที่อ่านท่า (KaijuImpact)</summary>
        public void ServerAnimationHit() => animationHit = true;

        private IEnumerator WaitHitMoment(float delay)
        {
            delay = Slow(delay);
            if (!hitOnAnimationEvent)
            {
                yield return new WaitForSeconds(delay);
                yield break;
            }
            animationHit = false;
            // ท่าโดนตัดกลางคัน (ล้ม/ตาย) แล้วไม่มีสัญญาณ → คิดดาเมจตามเวลาสำรอง ไม่ค้าง
            float giveUp = Time.time + delay * 2f + 1f;
            while (!animationHit && Time.time < giveUp) yield return null;
        }

        private IEnumerator ServerLightPunchRoutine()
        {
            Transform origin = GetOriginFor(AttackType.LightPunch);

            PlayAttackEffectsClientRpc(AttackType.LightPunch, origin.position, GetVfxRotation(AttackType.LightPunch));

            yield return WaitHitMoment(lightPunchHitDelay);

            ProcessHitDetection(origin.position, lightPunchRadius, lightPunchDamage, AttackType.LightPunch);

            // ดาเมจจบแล้ว → ตัดอนิเมชันกลับท่าเริ่มต้น (คลิปยาว 4 วิ ปล่อยไว้ภาพจะค้างท่าต่อย)
            yield return new WaitForSeconds(attackRecoverDelay);
            ResetAttackLayerClientRpc();
        }

        private IEnumerator ServerBarrageRoutine()
        {
            Transform origin = GetOriginFor(AttackType.BarragePunch);

            PlayAttackEffectsClientRpc(AttackType.BarragePunch, origin.position, GetVfxRotation(AttackType.BarragePunch));

            // ต่อยรัวแบบหมัดซ้าย-ขวาสลับ (Animator ต่อ state หมัดปกติ + mirror): แต่ละหมัดแจ้งหมัดสุดผ่าน ServerAnimationHit
            // → ดาเมจลงทีละหมัดตรงภาพ แทนการนับ tick ตามเวลา
            if (hitOnAnimationEvent)
            {
                int punches = Mathf.Max(1, barragePunchCount);
                float perPunch = barrageTotalDamage / punches;
                Debug.Log($"[EnemyCombat] 🌀 เริ่มต่อยรัว {punches} หมัด ซ้าย-ขวา — หมัดละ {perPunch:F1}");
                for (int i = 0; i < punches; i++)
                {
                    yield return WaitHitMoment(barragePunchHitDelay);
                    if (controller != null && controller.CurrentState == EnemyState.Dead) break;
                    ProcessHitDetection(origin.position, barragePunchRadius, perPunch, AttackType.BarragePunch);
                }
                yield return new WaitForSeconds(attackRecoverDelay);
                ResetAttackLayerClientRpc();
                yield break;
            }

            // ✅ [ดาเมจต่อเนื่อง] เดิมยิงดาเมจเป็นดอกๆ 6 ครั้ง (ทุก 0.25 วิ) รู้สึกเป็นจังหวะกระตุก
            // ใหม่: tick ถี่ตาม barrageHitInterval (0.1 = 10 ครั้ง/วินาที) ตลอดความยาวท่า
            // ดาเมจต่อ tick หารจากยอดรวม → ปรับ interval ให้ลื่นขึ้นได้โดยดาเมจรวมไม่บวม
            int tickCount = Mathf.Max(1, Mathf.RoundToInt(barrageDuration / Mathf.Max(0.02f, barrageHitInterval)));
            float damagePerTick = barrageTotalDamage / tickCount;
            float interval = Slow(barrageDuration / tickCount);

            Debug.Log($"[EnemyCombat] 🌀 เริ่มต่อยรัว — ดาเมจรวม {barrageTotalDamage} ÷ {tickCount} ครั้ง " +
                      $"= {damagePerTick:F2}/ครั้ง (ทุก {interval:F2} วิ)");

            if (barrageTotalDamage <= 0f)
            {
                Debug.LogWarning("[EnemyCombat] ⚠️ Barrage Total Damage = 0 → ต่อยรัวจะไม่ทำดาเมจเลย! " +
                                 "ไปตั้งค่าที่ Inspector ของ EnemyCombat บน prefab แพนด้า", this);
            }

            for (int i = 0; i < tickCount; i++)
            {
                yield return new WaitForSeconds(interval);

                // บอสตาย/ล้มกลางท่า → หยุดรัวทันที (ศพห้ามตีต่อ)
                if (controller != null && controller.CurrentState == EnemyState.Dead)
                {
                    ResetAttackLayerClientRpc();
                    yield break;
                }

                ProcessHitDetection(origin.position, barragePunchRadius, damagePerTick, AttackType.BarragePunch);
            }

            // ดาเมจครบทุกดอกแล้ว → ตัดอนิเมชันกลับท่าเริ่มต้น (คลิปต่อยรัวเป็น loop ปล่อยไว้จะรัวไม่หยุด)
            yield return new WaitForSeconds(attackRecoverDelay);
            ResetAttackLayerClientRpc();
        }

        private IEnumerator ServerKickRoutine()
        {
            Transform origin = GetOriginFor(AttackType.Kick);

            PlayAttackEffectsClientRpc(AttackType.Kick, origin.position, GetVfxRotation(AttackType.Kick));

            yield return WaitHitMoment(kickHitDelay);

            ProcessHitDetection(origin.position, kickRadius, kickDamage, AttackType.Kick);

            yield return new WaitForSeconds(attackRecoverDelay);
            ResetAttackLayerClientRpc();
        }

        private void ProcessHitDetection(Vector3 origin, float radius, float damage, AttackType attackType)
        {
            radius += WeaponReach;
            damage *= WeaponDamageScale;
            // ✅ [Simple Hit v2] หุ่นผู้เล่นตัวใหญ่มาก (มือ/เท้าห่างลำตัว 15-18m) แต่ radius แค่ 5-7m
            // → OverlapSphere รอบลำตัวไม่มีทางแตะชิ้นที่มีเลือด (มือ/เท้า) เลย = โดน 0 ตลอด
            // แก้เป็น: ถามหุ่นเป้าหมายตรงๆ ว่ามีชิ้นไหนต่ออยู่ แล้วตีชิ้นที่ใกล้จุดกระแทกสุด
            // การหลบ = วิ่งออกนอก maxStrikeReach ก่อนจังหวะกระแทก
            // ✅ บอสตายระหว่างรอจังหวะกระแทก (ผู้เล่นต่อยตายทัน) → ศพห้ามคิดดาเมจ
            if (controller != null && controller.CurrentState == EnemyState.Dead)
            {
                Debug.Log($"[EnemyCombat] 💀 {attackType} ยกเลิก — บอสตายก่อนจังหวะกระแทก");
                return;
            }

            Transform playerTransform = controller != null ? controller.PlayerTarget : null;
            if (playerTransform == null)
            {
                Debug.Log($"[EnemyCombat] ⚠️ {attackType} ไม่มีเป้าหมาย (PlayerTarget null)");
                return;
            }

            // ✅ เช็คระยะ "แนวราบ" เท่านั้น — ลำตัวหุ่นลอยอยู่ y≈16 ระยะ 3D เกิน 16m ตลอด → วืดฟรี
            Vector3 flatSelf = transform.position;
            Vector3 flatTarget = playerTransform.position;
            flatSelf.y = 0f;
            flatTarget.y = 0f;
            if (Vector3.Distance(flatSelf, flatTarget) > maxStrikeReach + WeaponReach)
            {
                Debug.Log($"[EnemyCombat] 💨 {attackType} วืด — ผู้เล่นหนีพ้นระยะ");
                return;
            }

            // ชิ้นส่วนที่รับดาเมจได้ของหุ่นเป้าหมาย (เลือดอยู่บนมือ/เท้า)
            // ข้ามชิ้นที่หลุดไปแล้ว — ตีชิ้นที่กองพื้นอยู่ = ดาเมจฟรี ไม่มีความหมาย
            Robot robot = Robot.FromTransform(playerTransform);
            if (robot == null || robot.AttachedLimbCount == 0)
            {
                Debug.Log($"[EnemyCombat] 🏆 {attackType} — ชิ้นส่วนหุ่นหลุดหมดแล้ว ไม่เหลืออะไรให้ตี");
                return;
            }

            // ท่าเตะ (ไคจู = กระโดดทุบพื้น) ใส่หุ่นที่นอนอยู่ = ทั้งตัวแนบพื้น โดนทุกชิ้นที่ต่ออยู่ ชิ้นละเต็ม
            // (ท่านี้ทำหุ่นล้มตอนลงพื้นในเฟรมเดียวกัน — นับเฉพาะหุ่นที่นอนอยู่ก่อนแล้ว)
            if (attackType == AttackType.Kick && robot.DownFor > 0.2f)
            {
                int count = 0;
                foreach (RobotLimb limb in robot.AttachedLimbs())
                    if (limb.Health != null && DamageRouter.TryApply(limb.Health, new DamageInfo(damage, limb.Health.transform.position, transform.forward, DamageSource.EnemyMelee, Team.Enemy)))
                        count++;
                Debug.Log($"[EnemyCombat] 💥 {attackType} ทุบพื้นใส่หุ่นที่นอนอยู่ — โดน {count} ชิ้น ชิ้นละ {damage:F0}");
                return;
            }

            // Barrage ห้ามยิง hit-confirm รายดอก — VFX จำกัด 1 ตัว/ประเภท ดอกใหม่จะ
            // Destroy VFX หลักที่กำลังเล่นทุก interval → เอฟเฟคกระพริบไม่เคยเล่นจบท่า
            bool spawnHitVfx = attackType != AttackType.BarragePunch;

            // ✅ [Damage Stacking Fix] หนึ่งครั้งที่ตี = ดาเมจลงชิ้นเดียว (ชิ้นที่ใกล้จุดกระแทกที่สุด)
            // เดิมตีทุกชิ้นในรัศมีชิ้นละเต็มจำนวน ต่อยรัวเคยพุ่งได้ถึง 432 จากที่ตั้งใจไว้ 48
            LimbHealth target = null;
            float closestDist = float.MaxValue;

            Vector3 strikeCenter = origin;
            if (flatStrikeZone)
            {
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                strikeCenter = transform.position + forward * strikeZoneForward;
            }

            foreach (RobotLimb limb in robot.AttachedLimbs())
            {
                if (limb.Health == null) continue;
                Vector3 limbPos = limb.Health.transform.position;
                if (flatStrikeZone) limbPos.y = strikeCenter.y;
                float dist = Vector3.Distance(strikeCenter, limbPos);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    target = limb.Health;
                }
            }

            bool insideRadius = closestDist <= radius;

            // นอกรัศมีท่า: ตีติดไหมขึ้นกับสวิตช์ guaranteeHitInReach
            // เปิด = บอสไม่มีวันวืดถ้าผู้เล่นยังอยู่ในระยะเอื้อม (ฟีลเดิม)
            // ปิด = ต้องเข้ารัศมีจริงถึงโดน → ผู้เล่นหลบด้วยการวางตำแหน่งได้
            if (!insideRadius && !guaranteeHitInReach)
            {
                Debug.Log($"[EnemyCombat] 💨 {attackType} วืด — ไม่มีชิ้นไหนอยู่ในรัศมี {radius:F1} (ใกล้สุด {closestDist:F1})");
                return;
            }

            if (target == null) return;

            Transform targetT = target.transform;
            var info = new DamageInfo(damage, targetT.position, transform.forward, DamageSource.EnemyMelee, Team.Enemy);
            if (!DamageRouter.TryApply(target, info)) return;

            if (spawnHitVfx)
                SpawnHitConfirmClientRpc(attackType, targetT.position, GetVfxRotation(attackType));

            Debug.Log($"[EnemyCombat] 👊 {attackType} โดน {targetT.name} " +
                      $"(dmg {damage:F1} | ระยะ {closestDist:F1}/{radius:F1}{(insideRadius ? "" : " ← นอกรัศมี ตีติดเพราะ guaranteeHitInReach")})");
        }

        #endregion

        #region Client RPC - Visual Effects

        [ClientRpc]
        private void StopAllActiveVfxClientRpc()
        {
            // Stop all active VFX when switching to a new attack
            foreach (var kvp in activeVfxByType.ToArray())
            {
                if (kvp.Value != null)
                {
                    // Stop particle emission immediately
                    ParticleSystem ps = kvp.Value.GetComponentInChildren<ParticleSystem>();
                    if (ps != null)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }

                    // Stop cleanup coroutine
                    if (activeVfxCoroutines.TryGetValue(kvp.Key, out Coroutine coroutine) && coroutine != null)
                    {
                        StopCoroutine(coroutine);
                        activeVfxCoroutines.Remove(kvp.Key);
                    }

                    // Destroy immediately
                    Destroy(kvp.Value);
                    activeVfxByType.Remove(kvp.Key);
                }
            }
        }

        [ClientRpc]
        private void PlayAttackEffectsClientRpc(AttackType type, Vector3 vfxPosition, Quaternion vfxRotation)
        {
            // ทุกเครื่องเล่นท่าช้าเท่ากัน (บอสยืนนิ่งตอนตี ทั้งตัวช้าลงได้) — คืน 1 ตอนตัดท่า/เปลี่ยนสถานะ
            animator.speed = attackAnimSpeed;
            switch (type)
            {
                case AttackType.LightPunch:
                    animator.SetTrigger(EnemyAnimParam.LightPunch);
                    if (vfxOnAttackStart) SpawnVfx(type, punchVfxPrefab, vfxPosition, vfxRotation);
                    PlaySfx(sfxPunch);
                    break;

                case AttackType.BarragePunch:
                    animator.SetTrigger(EnemyAnimParam.BarragePunch);
                    if (vfxOnAttackStart) SpawnVfx(type, barrageVfxPrefab, vfxPosition, vfxRotation);
                    PlaySfx(sfxBarrage);
                    break;

                case AttackType.Kick:
                    animator.SetTrigger(EnemyAnimParam.Kick);
                    if (vfxOnAttackStart) SpawnVfx(type, kickVfxPrefab, vfxPosition, vfxRotation);
                    PlaySfx(sfxKick);
                    break;
            }
        }

        [ClientRpc]
        private void ResetAttackLayerClientRpc()
        {
            if (animator == null) return;
            animator.speed = 1f;

            // ✅ [Stuck Trigger Fix] trigger ใน Unity ค้างอยู่จนกว่าจะมี transition มากิน
            // เราตัดกลับท่าว่างด้วย CrossFade ก่อน transition จะได้ใช้ → trigger ค้างในคิว
            // แล้วเด้งท่าโจมตีขึ้นมาเองแบบไม่มีสาเหตุตอนหลัง ต้องล้างทิ้งทุกครั้ง
            animator.ResetTrigger(EnemyAnimParam.LightPunch);
            animator.ResetTrigger(EnemyAnimParam.BarragePunch);
            animator.ResetTrigger(EnemyAnimParam.Kick);

            int layer = animator.GetLayerIndex(AttackLayerName);
            if (layer < 0) layer = 2; // fallback: layer โจมตีคือ index 2 ใน controller ปัจจุบัน

            // state ว่างชื่อไม่ตรงกันทุก controller (แพนด้า = "Empty") — ชื่อไม่มีจริง CrossFade ไม่ทำอะไรแล้วฟ้อง error
            int idle = Animator.StringToHash(AttackIdleState);
            if (!animator.HasState(layer, idle)) idle = Animator.StringToHash(AttackEmptyState);
            if (animator.HasState(layer, idle)) animator.CrossFade(idle, attackResetFade, layer);
        }

        [ClientRpc]
        private void SpawnHitConfirmClientRpc(AttackType type, Vector3 impactPoint, Quaternion impactRotation)
        {
            GameObject prefab = type switch
            {
                AttackType.LightPunch => punchVfxPrefab,
                AttackType.BarragePunch => barrageVfxPrefab,
                AttackType.Kick => kickVfxPrefab,
                _ => null
            };

            SpawnVfx(type, prefab, impactPoint, impactRotation);
        }

        #endregion

        #region Client - VFX Management

        /// <summary>
        /// Spawn VFX with automatic cleanup, limiting to one active VFX per attack type
        /// Old VFX of same type is destroyed immediately when new one spawns
        /// </summary>
        private void SpawnVfx(AttackType type, GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return;

            // Destroy old VFX of this type if still playing
            if (activeVfxByType.TryGetValue(type, out GameObject oldVfx) && oldVfx != null)
            {
                // Stop old cleanup coroutine
                if (activeVfxCoroutines.TryGetValue(type, out Coroutine oldCoroutine) && oldCoroutine != null)
                {
                    StopCoroutine(oldCoroutine);
                    activeVfxCoroutines.Remove(type);
                }

                Destroy(oldVfx);
            }

            // Spawn new VFX
            GameObject vfx = Instantiate(prefab, position, rotation);
            if (!Mathf.Approximately(vfxScale, 1f))
            {
                vfx.transform.localScale *= vfxScale;
                foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>())
                {
                    ParticleSystem.MainModule main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
            activeVfxByType[type] = vfx;

            // Start cleanup coroutine and track it
            Coroutine cleanupCoroutine = StartCoroutine(DestroyWhenParticleFinished(type, vfx));
            activeVfxCoroutines[type] = cleanupCoroutine;
        }

        private IEnumerator DestroyWhenParticleFinished(AttackType type, GameObject vfx)
        {
            ParticleSystem ps = vfx.GetComponentInChildren<ParticleSystem>();

            if (ps == null)
            {
                // No particle system found, fallback timeout
                yield return new WaitForSeconds(3f);
                FinishVfx(type, vfx);
                yield break;
            }

            // Wait until all particles are finished (including children)
            while (vfx != null && ps.IsAlive(true))
            {
                yield return null;
            }

            FinishVfx(type, vfx);
        }

        private void FinishVfx(AttackType type, GameObject vfx)
        {
            if (vfx == null) return;

            // Clear tracking only if this VFX is still the active one
            if (activeVfxByType.TryGetValue(type, out GameObject current) && current == vfx)
            {
                activeVfxByType.Remove(type);
            }

            if (activeVfxCoroutines.ContainsKey(type))
            {
                activeVfxCoroutines.Remove(type);
            }

            Destroy(vfx);
        }

        private void PlaySfx(AudioClip clip)
        {
            if (clip == null || audioSource == null) return;
            audioSource.PlayOneShot(clip);
        }

        #endregion

        #region Debug Gizmos

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Transform lpOrigin = GetOriginFor(AttackType.LightPunch);
            if (lpOrigin != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(lpOrigin.position, lightPunchRadius);
            }

            Transform bpOrigin = GetOriginFor(AttackType.BarragePunch);
            if (bpOrigin != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f);
                Gizmos.DrawWireSphere(bpOrigin.position, barragePunchRadius);
            }

            Transform kOrigin = GetOriginFor(AttackType.Kick);
            if (kOrigin != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(kOrigin.position, kickRadius);
            }
        }
#endif

        #endregion
    }
}
