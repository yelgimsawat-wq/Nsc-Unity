using DG.Tweening;
using Nsc.Combat;
using Nsc.Match;
using Nsc.Robots;
using NscUnity.Items;
using NscGame.Enemy;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace Nsc.BoneLimb
{
    /// <summary>
    /// HUD ของฉาก RobotArena (หุ่น IK ตัวเดียว ผู้เล่นคนละชิ้น) — สร้าง Canvas เองตอนเริ่ม ไม่ต้องวาง UI ในฉาก
    /// - การ์ดเลือด 4 ใบ (หนึ่งใบต่อหนึ่งชิ้น = ผู้เล่นหนึ่งคน): ชื่อผู้เล่น, หลอดเลือดแบ่งช่อง + หลอดดาเมจค้าง, หลุด/รอดึงกลับ
    /// - โดนตี: การ์ดสั่น + แฟลชแดง + เลขดาเมจ | ชิ้นของเราโดน = ขอบจอแดงวาบ
    /// - หุ่นล้ม: ขอบจอแดงเต้นเป็นจังหวะ + เสียงเตือน + ป้าย SYSTEM DOWN บอกให้กด Q ลุก (นับโหวตทุกคน)
    /// อ่านอย่างเดียว — เลือด/ล้ม/โหวตจริงอยู่ที่ LimbHealth / RobotIKControl (ซิงก์แล้วทุกเครื่อง)
    /// </summary>
    public class RobotArenaHud : MonoBehaviour
    {
        [Tooltip("ว่าง = หาหุ่น IK ในฉากเอง")]
        [SerializeField] private RobotIKControl control;
        [Tooltip("ฟอนต์หัวข้อ/ตัวเลข (Oswald)")]
        [SerializeField] private TMP_FontAsset headFont;
        [Tooltip("ฟอนต์ตัวเล็ก (Inter Bold)")]
        [SerializeField] private TMP_FontAsset bodyFont;
        [Tooltip("ภาพเรนเจอร์มุมซ้ายล่าง (ว่าง = ใช้ไอคอนหุ่นที่สร้างจาก UI)")]
        [SerializeField] private Sprite rangerPortrait;

        [Header("สี")]
        [SerializeField] private Color accent = new Color(0.25f, 0.9f, 1f);
        [SerializeField] private Color warning = new Color(1f, 0.72f, 0.18f);
        [SerializeField] private Color danger = new Color(1f, 0.2f, 0.22f);
        [SerializeField] private Color panel = new Color(0.03f, 0.06f, 0.09f, 0.82f);
        private static readonly Color CardPanel = new Color(0.03f, 0.06f, 0.09f, 0.94f); // การ์ดเลือด: ทึบขึ้น ไม่ให้สีกรอบทะลุพื้น

        [Header("เลือด")]
        [Tooltip("เลือดต่ำกว่านี้ (สัดส่วน) = หลอดแดงกะพริบ CRITICAL")]
        [Range(0f, 1f)] [SerializeField] private float lowHp = 0.3f;
        [Tooltip("จำนวนช่องในหลอดเลือด")]
        [SerializeField] private int segments = 10;

        [Header("โดนตี")]
        [Tooltip("ขอบจอแดงสูงสุดตอนชิ้นของเราโดนตี")]
        [Range(0f, 1f)] [SerializeField] private float hitVignette = 0.55f;

        [Header("หุ่นล้ม")]
        [Tooltip("ขอบจอแดงตอนนอน (เต้นตามจังหวะเตือน)")]
        [Range(0f, 1f)] [SerializeField] private float downVignette = 0.75f;
        [Tooltip("เสียงเตือนดังทุกกี่วินาที")]
        [SerializeField] private float alarmInterval = 0.9f;
        [Range(0f, 1f)] [SerializeField] private float alarmVolume = 0.25f;

        [Header("เพลงด่าน")]
        [Tooltip("เพลงต่อสู้ วนตลอดด่าน (ดังตาม Master Volume ในเมนู ESC)")]
        [SerializeField] private AudioClip music;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.45f;
        [Tooltip("จบแมตช์แล้วเพลงเบาลงเหลือเท่านี้ (สัดส่วน) ให้เสียงชนะ/แพ้เด่น")]
        [Range(0f, 1f)] [SerializeField] private float musicEndedScale = 0.35f;

        private static readonly string[] SlotTags = { "L-ARM", "R-ARM", "L-LEG", "R-LEG" };
        private const float CardWidth = 250f, CardHeight = 84f, CardGap = 16f, MidGap = 56f;

        private class Card
        {
            public RectTransform rect;
            public Vector2 home;
            public HudShape frame, back, fill, trail, flash;
            public TMP_Text tag, hp, max, status, damage;
            public Text player;
            public LimbHealth health;
            public float shown = 1f, lag = 1f, lagHold, lastHp = -1f, flashT, damageSum, damageT;
            public int shownHp = -1, shownMax = -1;
            public string shownStatus, shownName;
            public Tween shake;
        }

        private readonly Card[] cards = new Card[4];
        private CanvasGroup root;
        private RawImage vignette;
        private Image redWash;
        private HudShape barTop, barBottom;
        private CanvasGroup warn;
        private RectTransform warnRect, keyRect;
        private TMP_Text warnTitle, warnKey;
        private TMP_Text warnSub, warnVotes;
        private readonly HudShape[] votePips = new HudShape[4];
        private AudioSource audioSource;
        private AudioClip alarmClip, onlineClip;
        private Font thaiFont;
        private Tween warnPop;

        private float myHit, downWeight, fallFlash, alarmTimer, nextNames;
        private bool wasDown;

        // โหมดบอส: แถบเลือดหุ่นใหญ่แถบเดียวกลางล่าง (แกนพลังงาน BossModeRules) + แถบสถานะแขนขา 4 ท่อน ไม่มีตัวเลข — การ์ด 4 ใบซ่อน
        private const float CoreBarWidth = 900f, CoreBarHeight = 44f;
        private const float WarnY = 0.8f; // ป้ายเตือนล้ม: สูงกว่ากลางจอ ไม่บังหุ่นที่นอนอยู่
        private RectTransform coreRect;
        private HudShape coreFill, coreLag, coreFlash;
        private TMP_Text corePct, coreHit;
        private readonly HudShape[] coreSeg = new HudShape[4];
        private readonly TMP_Text[] coreSegTag = new TMP_Text[4];
        private float coreShown = 1f, coreLagValue = 1f, coreLagHold, coreLast = -1f, coreFlashT, coreHitSum, coreHitT;
        private int corePctShown = -1;
        private Color coreFlashColor;
        private Tween coreShake;

        // HUD วงตามภาพร่าง: HP วงใน, Spark วงนอก, ภาพเรนเจอร์ซ้ายล่าง
        private GameObject skillRow, syncRoot; // โครงเปล่า ซ่อนไว้จนมีข้อมูลจริง (ปุ่มท่า / NEURAL SYNC)
        private HudArc hpRing, sparkRing;
        private TMP_Text ringHpText, sparkText, sparkPrompt;
        private HudShape qteShade;
        private RectTransform qteRect;
        private HudShape qteProgress;
        private TMP_Text qteTitle, qteHint, qteScore;
        private byte lastSubmittedBeat = byte.MaxValue;

        // หลอดเลือดบอส (บนกลางจอ)
        private const float BossBarWidth = 860f;
        private EnemyHealth boss;
        private CanvasGroup bossGroup;
        private RectTransform bossRect;
        private HudShape bossFill, bossLag, bossFlash;
        private TMP_Text bossHp, bossRage;
        private Vector2 bossHome;
        private float bossShown = 1f, bossLagValue = 1f, bossLagHold, bossLastHp = -1f, bossFlashT;
        private int bossShownHp = -1;
        private Tween bossShake;

        // หน้าชนะ/แพ้ (Canvas แยก กดปุ่มได้)
        private CanvasGroup result;
        private RectTransform resultTitleRect;
        private TMP_Text resultTitle, resultTime;
        private TMP_Text resultSub, resultWait;
        private TMP_Text clientExitText, hostExitText;
        private HudShape resultBand;
        private GameObject hostButtons, clientButtons;
        private bool resultShown;
        private Sequence resultSeq;
        private Tween resultDelay;
        [Header("ฉากจบตอนชนะ (ว่าง = โชว์ผลทันที)")]
        [SerializeField] private PlayableDirector endingCutscene;
        [SerializeField] private float victoryPanelDelay;
        // เกรดนับคอมโบสูงสุดของทีม (ผู้ใช้ตัดสิน 2026-11-13) — ตัวเลขปรับได้ที่นี่ที่เดียว
        private static readonly (int minCombo, string grade, int money)[] Grades =
        {
            (30, "A+", 500), (20, "A", 350), (12, "B", 250), (6, "C", 150), (0, "D", 80)
        };
        private AudioClip winClip, loseClip;
        private AudioSource musicSource;

        private void Awake()
        {
            thaiFont = Font.CreateDynamicFontFromOSFont(new[] { "Leelawadee UI", "Tahoma", "Arial" }, 32); // ฟอนต์ TMP ในโปรเจกต์ไม่มีอักษรไทย
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            alarmClip = Tones("HudAlarm", new[] { 880f, 660f }, 0.11f);
            onlineClip = Tones("HudOnline", new[] { 520f, 780f, 1040f }, 0.07f);
            winClip = Tones("HudWin", new[] { 523f, 659f, 784f, 1047f }, 0.13f);
            loseClip = Tones("HudLose", new[] { 392f, 330f, 262f, 196f }, 0.18f);
            Build();
            BuildResult();

            if (music)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.clip = music;
                musicSource.loop = true;
                musicSource.spatialBlend = 0f;
                musicSource.volume = 0f; // ค่อยๆ ดังขึ้นใน Update
                musicSource.priority = 0;
                musicSource.Play();
            }
        }

        private void OnDestroy()
        {
            foreach (Card c in cards)
                if (c != null && c.shake != null && c.shake.IsActive()) c.shake.Kill(false);
            if (warnPop != null && warnPop.IsActive()) warnPop.Kill(false);
            if (bossShake != null && bossShake.IsActive()) bossShake.Kill(false);
            if (coreShake != null && coreShake.IsActive()) coreShake.Kill(false);
            if (resultSeq != null && resultSeq.IsActive()) resultSeq.Kill(false);
            if (resultDelay != null && resultDelay.IsActive()) resultDelay.Kill(false);
            if (resultShown) UiFocus.Pop(this);
            if (vignette && vignette.texture) Destroy(vignette.texture);
            foreach (AudioClip clip in new[] { alarmClip, onlineClip, winClip, loseClip })
                if (clip) Destroy(clip);
        }

        // ================================================================ ต่อเฟรม

        private void Update()
        {
            if (!control || (control.IsOnline && !control.IsLocalRobot)) control = LocalControl();
            bool show = control && (!control.IsOnline || (MatchSession.Current != null && MatchSession.Current.IsPlaying));
            float dt = Time.unscaledDeltaTime; // หยุดภาพตอนหมัดโดน (timeScale) — HUD ยังขยับ
            TickResult();
            if (musicSource) // เข้าด่าน = ดังขึ้นใน ~2 วิ | จบแมตช์ = เบาลง
                musicSource.volume = Mathf.MoveTowards(musicSource.volume, musicVolume * (resultShown ? musicEndedScale : 1f), dt * 0.25f);
            root.alpha = Mathf.MoveTowards(root.alpha, show ? 1f : 0f, dt * 4f);
            if (!show) { wasDown = false; return; }
            TickBoss(dt);

            if (Time.unscaledTime >= nextNames) { nextNames = Time.unscaledTime + 0.5f; RefreshNames(); }
            for (int i = 0; i < cards.Length && i < control.LimbCount; i++) TickCard(i, dt); // โหมดบอสก็ยังคำนวณ (ขอบจอแดงตอนชิ้นเราโดนมาจากตรงนี้) แค่ไม่แสดง
            TickCore(dt);
            TickRingHud();
            TickQte();
            TickDown(dt);
        }

        // โหมดบอส (มี BossModeRules ในฉาก) = แถบใหญ่แทนการ์ด | ไม่มี (PVP ฯลฯ) = การ์ดเดิม
        private void TickCore(float dt)
        {
            BossModeRules rules = BossModeRules.Current;
            bool on = rules != null;
            if (!on) return;

            float core = rules.Core01;
            if (coreLast >= 0f)
            {
                float d = core - coreLast;
                if (d < -0.015f) OnCoreHit(-d); // ครั้งละก้อน (ท่าบอส) ไม่ใช่รั่วทีละนิดจากชิ้นหลุด
                else if (d > 0.01f) { coreFlashT = 1f; coreFlashColor = accent; } // ฮีล (เซลล์/ต่อชิ้น)
            }
            coreLast = core;

            coreShown = Mathf.Lerp(coreShown, core, 1f - Mathf.Exp(-18f * dt));
            if (core >= coreLagValue) coreLagValue = core;
            else if (Time.unscaledTime > coreLagHold) coreLagValue = Mathf.MoveTowards(coreLagValue, core, 0.5f * dt);
            bool low = core <= 0.25f;
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            Color bar = core > 0.25f ? accent : danger;
            if (low) bar.a = Mathf.Lerp(0.55f, 1f, blink);
            coreFill.color = bar;
            coreFill.Fill = coreShown;
            coreLag.Fill = coreLagValue;

            int pct = Mathf.CeilToInt(core * 100f);
            if (pct != corePctShown) { corePctShown = pct; corePct.text = pct + "%"; }
            corePct.color = low ? Color.Lerp(danger, Color.white, 1f - blink) : Color.white;

            coreFlashT = Mathf.MoveTowards(coreFlashT, 0f, dt * 3.5f);
            coreFlash.color = new Color(coreFlashColor.r, coreFlashColor.g, coreFlashColor.b, coreFlashT * 0.5f);
            coreHitT = Mathf.MoveTowards(coreHitT, 0f, dt);
            coreHit.alpha = Mathf.Clamp01(coreHitT * 2f);
            coreHit.rectTransform.anchoredPosition = new Vector2(CoreBarWidth - 40f, 142f + (1f - coreHitT) * 26f);
            if (coreHitT <= 0f) coreHitSum = 0f;

            for (int i = 0; i < coreSeg.Length && i < control.LimbCount; i++) TickCoreSeg(i, blink);
        }

        private void OnCoreHit(float amount)
        {
            coreFlashT = 1f;
            coreFlashColor = danger;
            coreLagHold = Time.unscaledTime + 0.45f;
            coreHitSum += amount * 100f;
            coreHitT = 1f;
            coreHit.text = "-" + Mathf.CeilToInt(coreHitSum);
            if (coreShake != null && coreShake.IsActive()) coreShake.Kill(false);
            coreRect.anchoredPosition = new Vector2(0f, 34f);
            coreShake = coreRect.DOShakeAnchorPos(0.32f, new Vector2(14f, 8f) * Mathf.Clamp(amount * 12f, 0.4f, 1.6f), 40, 90f, false, true)
                .SetUpdate(true)
                .OnComplete(() => coreRect.anchoredPosition = new Vector2(0f, 34f));
            myHit = Mathf.Clamp01(myHit + 0.3f + amount * 2f); // ขอบจอแดงวาบ
        }

        // ท่อนสถานะแขนขา: ดี / ใกล้พัง / หลุด (กะพริบ + บอกปุ่มดึงกลับเฉพาะชิ้นของเรา) — ไม่มีตัวเลข
        private void TickCoreSeg(int i, float blink)
        {
            Card c = cards[i];
            bool attached = control.IsLimbAttached(i), mine = control.IsLimbMine(i);
            float pct = c.health ? c.health.HpPercent : 1f;
            Color col = pct > lowHp ? accent : danger;
            coreSeg[i].color = attached ? col : new Color(danger.r, danger.g, danger.b, Mathf.Lerp(0.18f, 0.5f, blink));
            string tag = SlotTags[i] + (!attached ? (mine ? "  OFF [R]" : "  OFF") : "");
            if (coreSegTag[i].text != tag) coreSegTag[i].text = tag;
            coreSegTag[i].color = !attached ? danger : mine ? accent : new Color(0.75f, 0.82f, 0.88f);
        }

        /// <summary>หุ่นของผู้เล่นเครื่องนี้ — ฉาก PVP มีหุ่นสองตัว HUD ต้องโชว์ฝั่งเราเท่านั้น (ยังไม่เลือกทีม = ตัวแรกที่เจอ)</summary>
        private static RobotIKControl LocalControl()
        {
            RobotIKControl first = null;
            foreach (RobotIKControl candidate in FindObjectsByType<RobotIKControl>(FindObjectsSortMode.None))
            {
                if (candidate.IsLocalRobot) return candidate;
                if (first == null) first = candidate;
            }
            return first;
        }

        private void TickCard(int i, float dt)
        {
            Card c = cards[i];
            if (!c.health && control.Robot) c.health = control.Robot.GetLimb((LimbSlot)i)?.Health;
            bool attached = control.IsLimbAttached(i), mine = control.IsLimbMine(i);
            float hp = c.health ? c.health.Hp : 0f, max = c.health ? c.health.MaxHp : 0f;
            float pct = c.health ? c.health.HpPercent : 1f;

            // เลือดลด (ฟื้นทีละ 2/วิ เพิ่มขึ้นทีละนิด) = โดนตี
            if (c.lastHp >= 0f && hp < c.lastHp - 0.5f) OnHit(c, c.lastHp - hp, mine);
            c.lastHp = hp;

            c.shown = Mathf.Lerp(c.shown, pct, 1f - Mathf.Exp(-18f * dt));
            if (pct >= c.lag) c.lag = pct;
            else if (Time.unscaledTime > c.lagHold) c.lag = Mathf.MoveTowards(c.lag, pct, 0.7f * dt); // หลอดดาเมจค้างแป๊บแล้วไหลตาม

            bool low = attached && pct <= lowHp;
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            Color bar = pct > lowHp ? (mine ? accent : new Color(0.82f, 0.88f, 0.94f)) : danger; // ฟ้า = ของเรา, เทาขาว = ของคนอื่น, แดง = อันตราย
            if (low) bar.a = Mathf.Lerp(0.55f, 1f, blink);
            c.fill.color = bar;
            c.fill.Fill = attached ? c.shown : 0f;
            c.trail.Fill = attached ? c.lag : 0f;

            int hpInt = attached ? Mathf.CeilToInt(hp) : -1, maxInt = Mathf.CeilToInt(max);
            if (hpInt != c.shownHp) { c.shownHp = hpInt; c.hp.text = hpInt < 0 ? "--" : hpInt.ToString(); }
            if (maxInt != c.shownMax) { c.shownMax = maxInt; c.max.text = "/" + maxInt; }
            c.hp.color = attached ? (low ? danger : Color.white) : new Color(1f, 1f, 1f, 0.35f);

            string status;
            if (!attached)
            {
                float wait = control.ReattachCooldown(i);
                status = wait > 0f ? $"OFF  {wait:0.0}s" : mine ? "OFF  HOLD [R]" : "OFF";
            }
            else status = low ? "CRITICAL" : "";
            if (status != c.shownStatus) { c.shownStatus = status; c.status.text = status; }
            c.player.enabled = status.Length == 0; // สถานะเข้าแทนที่ชื่อผู้เล่นในแถวบน (การ์ดเล็ก)
            c.status.color = !attached ? new Color(danger.r, danger.g, danger.b, Mathf.Lerp(0.6f, 1f, blink)) : danger;

            c.flashT = Mathf.MoveTowards(c.flashT, 0f, dt * 3.5f);
            c.flash.color = new Color(danger.r, danger.g, danger.b, c.flashT * 0.55f);
            Color edge = !attached ? new Color(danger.r, danger.g, danger.b, 0.85f) : mine ? accent : new Color(1f, 1f, 1f, 0.14f);
            c.frame.color = Color.Lerp(edge, Color.white, c.flashT * 0.8f);
            c.back.color = attached ? CardPanel : new Color(0.22f, 0.03f, 0.05f, 0.92f);
            c.tag.color = mine ? accent : new Color(0.75f, 0.82f, 0.88f);

            c.damageT = Mathf.MoveTowards(c.damageT, 0f, dt);
            c.damage.alpha = Mathf.Clamp01(c.damageT * 2f);
            c.damage.rectTransform.anchoredPosition = new Vector2(CardWidth - 40f, CardHeight + 6f + (1f - c.damageT) * 26f);
            if (c.damageT <= 0f) c.damageSum = 0f;
        }

        private void OnHit(Card c, float amount, bool mine)
        {
            c.flashT = 1f;
            c.lagHold = Time.unscaledTime + 0.45f;
            c.damageSum += amount;
            c.damageT = 1f;
            c.damage.text = "-" + Mathf.CeilToInt(c.damageSum);

            if (c.shake != null && c.shake.IsActive()) c.shake.Kill(false);
            c.rect.anchoredPosition = c.home;
            float power = Mathf.Clamp(amount / 40f, 0.4f, 1.6f);
            c.shake = c.rect.DOShakeAnchorPos(0.32f, new Vector2(14f, 8f) * power, 40, 90f, false, true)
                .SetUpdate(true)
                .OnComplete(() => c.rect.anchoredPosition = c.home);

            if (mine) myHit = Mathf.Clamp01(myHit + 0.35f + amount / 150f);
        }

        private void TickDown(float dt)
        {
            bool down = control.IsDown, gettingUp = control.IsGettingUp;
            if (down && !wasDown) OnFallen();
            if (!down && wasDown && audioSource) audioSource.PlayOneShot(onlineClip, alarmVolume);
            wasDown = down;

            downWeight = Mathf.MoveTowards(downWeight, down ? 1f : 0f, dt * (down ? 5f : 1.6f));
            float pulse = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.2f, alarmInterval));

            if (down)
            {
                alarmTimer -= dt;
                if (alarmTimer <= 0f)
                {
                    alarmTimer = alarmInterval;
                    if (audioSource) audioSource.PlayOneShot(alarmClip, alarmVolume);
                }
            }

            myHit = Mathf.MoveTowards(myHit, 0f, dt * 1.8f);
            fallFlash = Mathf.MoveTowards(fallFlash, 0f, dt * 1.5f);
            float downA = downWeight * downVignette * Mathf.Lerp(0.55f, 1f, pulse);
            vignette.color = new Color(danger.r, 0.02f, 0.03f, Mathf.Max(downA, myHit * hitVignette));
            redWash.color = new Color(0.9f, 0f, 0.02f, downWeight * 0.07f * pulse + fallFlash * 0.4f);
            Color bars = new Color(danger.r, danger.g, danger.b, downWeight * Mathf.Lerp(0.35f, 0.9f, pulse));
            barTop.color = bars;
            barBottom.color = bars;

            warn.alpha = downWeight;
            if (downWeight <= 0f) return;
            warnTitle.text = gettingUp ? "REBOOTING" : "SYSTEM DOWN";
            bool legs = control.LegsReady, voted = control.VotedStand;
            int need = Mathf.Max(1, control.StandVotesNeeded), votes = control.StandVotes;
            warnSub.text = !legs ? "LEG DETACHED — HOLD [R] TO REATTACH"
                         : voted ? "WAITING FOR TEAM TO PRESS [Q]"
                         : ""; // ปุ่ม Q บอกอยู่แล้ว
            keyRect.gameObject.SetActive(legs && !voted);
            keyRect.localScale = Vector3.one * (1f + 0.06f * pulse);
            warnKey.color = Color.Lerp(Color.white, danger, pulse * 0.4f);

            bool team = control.IsOnline && need > 1;
            for (int i = 0; i < votePips.Length; i++)
            {
                bool used = team && i < need, done = i < votes;
                votePips[i].gameObject.SetActive(used);
                if (used) votePips[i].color = done ? accent : new Color(1f, 1f, 1f, 0.18f);
            }
            if (team) // ช่องที่ใช้อยู่กลางจอ
                for (int i = 0; i < need && i < votePips.Length; i++)
                    votePips[i].rectTransform.anchoredPosition = new Vector2((i - (need - 1) * 0.5f) * 40f, -66f);
            warnVotes.text = team ? $"READY {votes}/{need}" : "";
        }

        private void OnFallen()
        {
            fallFlash = 1f;
            alarmTimer = 0f;
            if (warnPop != null && warnPop.IsActive()) warnPop.Kill(false);
            warnRect.localScale = Vector3.one * 0.96f;
            warnPop = warnRect.DOScale(Vector3.one, 0.22f).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void RefreshNames()
        {
            LimbSelection selection = LimbSelection.Current;
            Robot robot = control.Robot;
            var players = selection != null && robot != null && robot.IsSpawned ? selection.PlayersOn(robot.NetworkObjectId) : null;
            for (int i = 0; i < cards.Length && i < control.LimbCount; i++)
            {
                string name;
                if (!control.IsOnline) name = control.IsLimbMine(i) ? "YOU" : "—";
                else
                {
                    ulong id = control.LimbController(i);
                    name = id == LimbSelection.NoClient ? "— EMPTY —" : "P" + (id + 1);
                    if (players != null && id != LimbSelection.NoClient)
                        foreach (SelectionPlayer p in players)
                            if (p.clientId == id) { name = p.playerName.ToString(); break; }
                }
                if (name.Length > 9) name = name.Substring(0, 8) + "…";
                if (control.IsLimbMine(i) && name != "YOU") name = "» " + name;
                if (name == cards[i].shownName) continue;
                cards[i].shownName = name;
                cards[i].player.text = name;
            }
            for (int i = 0; i < cards.Length && i < control.LimbCount; i++)
                cards[i].player.color = control.IsLimbMine(i) ? accent : new Color(1f, 1f, 1f, 0.85f);
        }

        // ================================================================ สร้าง UI

        private void Build()
        {
            var canvasGo = new GameObject("RobotArenaHUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = canvasGo.GetComponent<CanvasGroup>();
            root.alpha = 0f;
            root.interactable = false;
            root.blocksRaycasts = false;
            Transform c = canvasGo.transform;

            // ชั้นหลัง: ขอบจอแดง + จอแดงจาง + แถบเตือนบน/ล่าง
            redWash = New<Image>(c, "RedWash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            redWash.color = Color.clear;
            vignette = New<RawImage>(c, "Vignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vignette.texture = VignetteTexture();
            vignette.color = Color.clear;
            barTop = New<HudShape>(c, "AlertTop", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -14f), Vector2.zero);
            barTop.slant = 0f;
            barTop.color = Color.clear;
            barBottom = New<HudShape>(c, "AlertBottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 14f));
            barBottom.slant = 0f;
            barBottom.color = Color.clear;

            // การ์ด 4 ใบกลางล่างจอ: แขนซ้าย-ขวา | ขาซ้าย-ขวา
            float total = CardWidth * 4f + CardGap * 2f + MidGap;
            float x = -total * 0.5f;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = BuildCard(c, i, new Vector2(x, 34f));
                x += CardWidth + (i == 1 ? MidGap : CardGap);
            }

            BuildCore(c);
            BuildWarning(c);
            BuildBoss(c);
            BuildRingHud(c);
            BuildQte(c);
            foreach (Card card in cards) card.rect.gameObject.SetActive(false);
            coreRect.gameObject.SetActive(false);
        }

        private void BuildRingHud(Transform parent)
        {
            // ช่องภาพตัวละคร 200×200 — ใส่ rangerPortrait (Sprite) ภายหลังได้ ถ้าว่างโชว์กรอบเปล่า ไม่วาดรูปด้วยโค้ด
            var frame = new GameObject("RangerPortrait", typeof(RectTransform));
            var portrait = (RectTransform)frame.transform;
            portrait.SetParent(parent, false);
            portrait.anchorMin = portrait.anchorMax = portrait.pivot = Vector2.zero;
            portrait.anchoredPosition = new Vector2(36f, 34f);
            portrait.sizeDelta = new Vector2(200f, 200f);
            Shape(portrait, "PortraitBack", Vector2.zero, portrait.sizeDelta, panel);
            Shape(portrait, "PortraitEdge", new Vector2(0f, 196f), new Vector2(200f, 4f), accent);
            if (rangerPortrait)
            {
                Image picture = New<Image>(portrait, "Ranger", Vector2.zero, Vector2.one,
                    new Vector2(8f, 34f), new Vector2(-8f, -12f));
                picture.sprite = rangerPortrait;
                picture.preserveAspect = true;
            }
            else Shape(portrait, "PortraitEmpty", new Vector2(8f, 34f), new Vector2(184f, 154f), new Color(1f, 1f, 1f, 0.05f));
            TMP_Text portraitName = Tmp(portrait, "RangerLabel", bodyFont, 20f, TextAlignmentOptions.Center,
                new Vector2(8f, 4f), new Vector2(184f, 28f));
            portraitName.text = "RANGER";
            portraitName.color = accent;

            BuildFutureSlots(parent);

            var circle = new GameObject("HpSparkRings", typeof(RectTransform));
            RectTransform rt = (RectTransform)circle.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-36f, 30f);
            rt.sizeDelta = new Vector2(260f, 296f);
            Shape(rt, "RingPanel", Vector2.zero, rt.sizeDelta, panel);

            HudArc outerBack = New<HudArc>(rt, "SparkBack", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(outerBack.rectTransform, new Vector2(15f, 49f), new Vector2(230f, 230f));
            outerBack.Thickness = 12f;
            outerBack.color = new Color(1f, 1f, 1f, 0.12f);
            sparkRing = New<HudArc>(rt, "Spark", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(sparkRing.rectTransform, new Vector2(15f, 49f), new Vector2(230f, 230f));
            sparkRing.Thickness = 13f;
            sparkRing.color = warning;

            HudArc innerBack = New<HudArc>(rt, "HpBack", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(innerBack.rectTransform, new Vector2(39f, 73f), new Vector2(182f, 182f));
            innerBack.Thickness = 18f;
            innerBack.color = new Color(1f, 1f, 1f, 0.12f);
            hpRing = New<HudArc>(rt, "Hp", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(hpRing.rectTransform, new Vector2(39f, 73f), new Vector2(182f, 182f));
            hpRing.Thickness = 19f;
            hpRing.color = accent;
            ringHpText = Tmp(rt, "HpPct", headFont, 45f, TextAlignmentOptions.Center,
                new Vector2(51f, 138f), new Vector2(158f, 54f));
            sparkText = Tmp(rt, "SparkPct", bodyFont, 18f, TextAlignmentOptions.Center,
                new Vector2(50f, 112f), new Vector2(160f, 26f));
            sparkPrompt = Tmp(rt, "UltimatePrompt", bodyFont, 18f, TextAlignmentOptions.Center,
                new Vector2(28f, 8f), new Vector2(204f, 32f));
        }

        // โครงเปล่า: ปุ่มท่า 3 ช่อง (ซ้ายวง HP) + NEURAL SYNC (บนซ้าย) — ซ่อนไว้ ยังไม่มีข้อมูลจริงให้โชว์ (ห้ามใส่ค่าปลอม)
        private void BuildFutureSlots(Transform parent)
        {
            skillRow = new GameObject("SkillKeys", typeof(RectTransform));
            var row = (RectTransform)skillRow.transform;
            row.SetParent(parent, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(1f, 0f);
            row.anchoredPosition = new Vector2(-312f, 30f);
            row.sizeDelta = new Vector2(3f * 72f + 2f * 10f, 72f);
            for (int i = 0; i < 3; i++)
            {
                HudShape chip = Shape(row, "Key" + (i + 1), new Vector2(i * 82f, 0f), new Vector2(72f, 72f), panel);
                chip.slant = 0.12f;
                TMP_Text key = Tmp(chip.transform, "Label", headFont, 26f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(72f, 72f));
                key.text = (i + 1).ToString();
                key.color = accent;
            }
            skillRow.SetActive(false);

            syncRoot = new GameObject("NeuralSync", typeof(RectTransform));
            var sync = (RectTransform)syncRoot.transform;
            sync.SetParent(parent, false);
            sync.anchorMin = sync.anchorMax = sync.pivot = new Vector2(0f, 1f);
            sync.anchoredPosition = new Vector2(36f, -28f);
            sync.sizeDelta = new Vector2(360f, 56f);
            Shape(sync, "Back", Vector2.zero, sync.sizeDelta, panel);
            TMP_Text label = Tmp(sync, "Label", bodyFont, 18f, TextAlignmentOptions.BottomLeft, new Vector2(14f, 28f), new Vector2(300f, 24f));
            label.text = "NEURAL SYNC";
            label.characterSpacing = 4f;
            label.color = accent;
            Shape(sync, "BarBack", new Vector2(14f, 10f), new Vector2(332f, 12f), new Color(1f, 1f, 1f, 0.12f));
            syncRoot.SetActive(false);
        }

        private void BuildQte(Transform parent)
        {
            qteShade = New<HudShape>(parent, "UltimateShade", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            qteShade.color = new Color(0.01f, 0.02f, 0.05f, 0.88f);
            qteShade.slant = 0f;
            qteShade.gameObject.SetActive(false);
            var go = new GameObject("UltimateQTE", typeof(RectTransform));
            qteRect = (RectTransform)go.transform;
            qteRect.SetParent(parent, false);
            qteRect.anchorMin = qteRect.anchorMax = qteRect.pivot = new Vector2(0.5f, 0.5f);
            qteRect.anchoredPosition = Vector2.zero;
            qteRect.sizeDelta = new Vector2(720f, 242f);
            Shape(qteRect, "Back", Vector2.zero, qteRect.sizeDelta, new Color(0.02f, 0.04f, 0.08f, 0.92f));
            Shape(qteRect, "Edge", new Vector2(0f, 237f), new Vector2(720f, 5f), warning);
            qteTitle = Tmp(qteRect, "Title", headFont, 54f, TextAlignmentOptions.Center,
                new Vector2(30f, 163f), new Vector2(660f, 66f));
            qteScore = Tmp(qteRect, "Score", bodyFont, 22f, TextAlignmentOptions.Center,
                new Vector2(30f, 136f), new Vector2(660f, 32f));
            Shape(qteRect, "BarBack", new Vector2(50f, 84f), new Vector2(620f, 22f), new Color(1f, 1f, 1f, 0.13f));
            qteProgress = Shape(qteRect, "Progress", new Vector2(50f, 84f), new Vector2(620f, 22f), accent);
            qteProgress.slant = 0f;
            qteHint = Tmp(qteRect, "Hint", bodyFont, 25f, TextAlignmentOptions.Center,
                new Vector2(40f, 22f), new Vector2(640f, 40f));
            qteRect.gameObject.SetActive(false);
        }

        private void TickRingHud()
        {
            float hp = 1f;
            BossModeRules bossRules = BossModeRules.Current;
            if (bossRules != null) hp = bossRules.Core01;
            else if (control.Robot != null)
            {
                float sum = 0f;
                int count = 0;
                foreach (LimbSlot slot in LimbSlots.All)
                {
                    RobotLimb limb = control.Robot.GetLimb(slot);
                    if (limb == null || limb.Health == null) continue;
                    sum += limb.IsAttached ? limb.Health.HpPercent : 0f;
                    count++;
                }
                if (count > 0) hp = sum / count;
            }
            MatchSession session = MatchSession.Current;
            Team team = control.Robot != null ? control.Robot.GetTeam() : Team.None;
            float spark = session != null ? session.Spark01(team) : 0f;
            hpRing.Fill = hp;
            hpRing.color = hp > 0.25f ? accent : danger;
            sparkRing.Fill = spark;
            sparkRing.color = spark >= 1f ? Color.Lerp(warning, Color.white,
                0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f)) : warning;
            ringHpText.text = Mathf.CeilToInt(hp * 100f) + "%";
            sparkText.text = "SPARK  " + Mathf.FloorToInt(spark * 100f) + "%";
            sparkPrompt.text = spark >= 1f ? "[U] ULTIMATE" : "COMBO  x" + (session != null ? session.Combo(team) : 0);
            sparkPrompt.color = spark >= 1f ? warning : accent;
        }

        private void TickQte()
        {
            MatchSession session = MatchSession.Current;
            if (session == null)
            {
                qteRect.gameObject.SetActive(false);
                qteShade.gameObject.SetActive(false);
                return;
            }
            Team team = control.Robot != null ? control.Robot.GetTeam() : Team.None;
            UltimateQteState state = session.Ultimate;
            if (!state.active)
            {
                qteRect.gameObject.SetActive(false);
                qteShade.gameObject.SetActive(false);
                lastSubmittedBeat = byte.MaxValue;
                if (session.IsPlaying && session.Spark01(team) >= 1f && !UiFocus.IsCaptured &&
                    InputCompat.GetKeyDown(KeyCode.U)) session.RequestUltimateRpc();
                return;
            }
            qteRect.gameObject.SetActive(true);
            qteShade.gameObject.SetActive(true);
            bool mine = state.team == (byte)team;
            double elapsed = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time - state.beatStart : 0;
            float progress = Mathf.Clamp01((float)(elapsed / MatchSession.BeatSeconds));
            qteProgress.Fill = elapsed < 0 ? 1f : 1f - progress; // เวลาที่เหลือให้กด
            qteTitle.text = mine ? "ULTIMATE QTE" : "OPPONENT ULTIMATE";
            qteScore.text = $"BEAT {state.beat + 1}/{MatchSession.UltimateBeats}     HIT {state.hits}";
            qteHint.text = mine ? "PRESS [SPACE]!" : "DEFEND AFTER THE QTE";
            if (mine && elapsed >= 0 && lastSubmittedBeat != state.beat &&
                InputCompat.GetKeyDown(KeyCode.Space))
            {
                lastSubmittedBeat = state.beat;
                session.SubmitUltimateBeatRpc(state.beat);
            }
        }

        private void BuildCore(Transform parent)
        {
            var go = new GameObject("CoreBar", typeof(RectTransform));
            coreRect = (RectTransform)go.transform;
            coreRect.SetParent(parent, false);
            coreRect.anchorMin = coreRect.anchorMax = new Vector2(0.5f, 0f);
            coreRect.pivot = new Vector2(0.5f, 0f);
            coreRect.sizeDelta = new Vector2(CoreBarWidth + 40f, 160f);
            coreRect.anchoredPosition = new Vector2(0f, 34f);
            Transform t = coreRect;
            const float x = 20f, segY = 6f, segH = 12f, barY = 58f;

            Shape(t, "Back", new Vector2(0f, 0f), new Vector2(CoreBarWidth + 40f, 132f), panel);
            var name = Tmp(t, "Name", headFont, 26f, TextAlignmentOptions.BottomLeft, new Vector2(24f, 100f), new Vector2(300f, 34f));
            name.text = "ROBOT";
            name.characterSpacing = 10f;
            name.color = accent;
            corePct = Tmp(t, "Pct", headFont, 46f, TextAlignmentOptions.BottomRight, new Vector2(CoreBarWidth - 260f, 88f), new Vector2(300f, 44f));

            Shape(t, "BarBack", new Vector2(x, barY), new Vector2(CoreBarWidth, CoreBarHeight), new Color(1f, 1f, 1f, 0.07f));
            coreLag = Shape(t, "BarLag", new Vector2(x, barY), new Vector2(CoreBarWidth, CoreBarHeight), new Color(1f, 0.92f, 0.85f, 0.85f));
            coreFill = Shape(t, "BarFill", new Vector2(x, barY), new Vector2(CoreBarWidth, CoreBarHeight), accent);
            const int seg = 20;
            float span = CoreBarWidth - CoreBarHeight * 0.25f;
            for (int s = 1; s < seg; s++)
                Shape(t, "Gap", new Vector2(x + span * s / seg - 1.5f, barY), new Vector2(3f + CoreBarHeight * 0.25f, CoreBarHeight), new Color(0.03f, 0.06f, 0.09f, 0.9f));
            coreFlash = Shape(t, "Flash", new Vector2(x, barY), new Vector2(CoreBarWidth, CoreBarHeight), Color.clear);

            // 4 ท่อน: แขนซ้าย-ขวา | ขาซ้าย-ขวา
            const float gap = 10f, mid = 30f;
            float segW = (CoreBarWidth - gap * 2f - mid) / 4f, sx = x;
            for (int i = 0; i < coreSeg.Length; i++)
            {
                coreSeg[i] = Shape(t, $"Seg_{SlotTags[i]}", new Vector2(sx, segY + 30f), new Vector2(segW, segH), accent);
                coreSegTag[i] = Tmp(t, $"SegTag_{SlotTags[i]}", bodyFont, 20f, TextAlignmentOptions.BottomLeft, new Vector2(sx, segY), new Vector2(segW + 60f, 28f));
                coreSegTag[i].characterSpacing = 3f;
                sx += segW + (i == 1 ? mid : gap);
            }

            coreHit = Tmp(t, "Hit", headFont, 34f, TextAlignmentOptions.Center, new Vector2(CoreBarWidth - 40f, 142f), new Vector2(120f, 44f));
            coreHit.rectTransform.pivot = new Vector2(0.5f, 0f);
            coreHit.color = danger;
            coreHit.alpha = 0f;
            coreRect.gameObject.SetActive(false);
        }

        private Card BuildCard(Transform parent, int index, Vector2 pos)
        {
            var card = new Card();
            var go = new GameObject($"Card_{SlotTags[index]}", typeof(RectTransform));
            card.rect = (RectTransform)go.transform;
            card.rect.SetParent(parent, false);
            card.rect.anchorMin = card.rect.anchorMax = new Vector2(0.5f, 0f);
            card.rect.pivot = Vector2.zero;
            card.rect.sizeDelta = new Vector2(CardWidth, CardHeight);
            card.rect.anchoredPosition = card.home = pos;
            Transform t = card.rect;

            card.frame = Shape(t, "Frame", new Vector2(-3f, -3f), new Vector2(CardWidth + 6f, CardHeight + 6f), Color.white);
            card.back = Shape(t, "Back", Vector2.zero, new Vector2(CardWidth, CardHeight), CardPanel);
            Shape(t, "Stripe", new Vector2(4f, CardHeight - 6f), new Vector2(CardWidth * 0.42f, 3f), new Color(1f, 1f, 1f, 0.08f));

            // แถวบน: ชื่อชิ้น | ชื่อผู้เล่น หรือสถานะ (OFF / CRITICAL แทนที่ชื่อ) — แถวล่าง: หลอดเลือด + ตัวเลข (ตัวอักษรไม่ต่ำกว่า 18)
            card.tag = Tmp(t, "Tag", headFont, 26f, TextAlignmentOptions.BottomLeft, new Vector2(22f, 46f), new Vector2(90f, 32f));
            card.tag.text = SlotTags[index];
            card.tag.characterSpacing = 3f;
            card.player = Legacy(t, "Player", 18, TextAnchor.LowerRight, new Vector2(104f, 48f), new Vector2(CardWidth - 116f, 26f));
            card.player.text = "—";
            card.status = Tmp(t, "Status", bodyFont, 18f, TextAlignmentOptions.BottomRight, new Vector2(88f, 48f), new Vector2(CardWidth - 100f, 26f));
            card.status.characterSpacing = 1f;

            // หลอดเลือด: พื้น → หลอดดาเมจค้าง → หลอดจริง → ร่องแบ่งช่อง
            const float barX = 14f, barY = 12f, barH = 22f, barW = CardWidth - 28f - 76f;
            Shape(t, "BarBack", new Vector2(barX, barY), new Vector2(barW, barH), new Color(1f, 1f, 1f, 0.07f));
            card.trail = Shape(t, "BarTrail", new Vector2(barX, barY), new Vector2(barW, barH), new Color(1f, 0.92f, 0.85f, 0.85f));
            card.fill = Shape(t, "BarFill", new Vector2(barX, barY), new Vector2(barW, barH), accent);
            float span = barW - barH * 0.25f;
            for (int s = 1; s < Mathf.Max(1, segments); s++)
                Shape(t, "Gap", new Vector2(barX + span * s / segments - 1.5f, barY), new Vector2(3f + barH * 0.25f, barH), new Color(0.03f, 0.06f, 0.09f, 0.9f));

            card.hp = Tmp(t, "Hp", headFont, 30f, TextAlignmentOptions.BottomRight, new Vector2(CardWidth - 82f, 6f), new Vector2(70f, 38f));
            card.max = Tmp(t, "Max", bodyFont, 18f, TextAlignmentOptions.BottomLeft, new Vector2(CardWidth - 36f, 12f), new Vector2(40f, 20f));
            card.max.gameObject.SetActive(false); // ค่าเลือดสูงสุดไม่โชว์ (การ์ดเล็ก) — คงฟิลด์ไว้ให้โค้ดเดิมไม่พัง

            card.flash = Shape(t, "Flash", Vector2.zero, new Vector2(CardWidth, CardHeight), Color.clear);
            card.damage = Tmp(t, "Damage", headFont, 30f, TextAlignmentOptions.Center, new Vector2(CardWidth - 40f, CardHeight + 6f), new Vector2(100f, 40f));
            card.damage.rectTransform.pivot = new Vector2(0.5f, 0f);
            card.damage.color = danger;
            card.damage.alpha = 0f;
            return card;
        }

        private void BuildWarning(Transform parent)
        {
            var go = new GameObject("DownWarning", typeof(RectTransform), typeof(CanvasGroup));
            warnRect = (RectTransform)go.transform;
            warnRect.SetParent(parent, false);
            warnRect.anchorMin = warnRect.anchorMax = new Vector2(0.5f, WarnY);
            warnRect.sizeDelta = new Vector2(800f, 96f);
            warn = go.GetComponent<CanvasGroup>();
            warn.alpha = 0f;

            // แถบเดียว 800×96: เส้นแดงซ้าย | ชื่อสถานะ + คำอธิบาย | ปุ่ม Q ขวา
            var plate = New<HudShape>(warnRect, "Plate", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400f, -48f), new Vector2(400f, 48f));
            plate.slant = 0.12f;
            plate.color = new Color(0.12f, 0f, 0.02f, 0.78f);
            var edge = New<HudShape>(warnRect, "Edge", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400f, -48f), new Vector2(-392f, 48f));
            edge.slant = 0f;
            edge.color = danger;

            warnTitle = Tmp(warnRect, "Title", headFont, 52f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(560f, 64f));
            Center(warnTitle.rectTransform, new Vector2(-70f, 14f));
            warnTitle.characterSpacing = 12f;
            warnTitle.color = danger;
            warnTitle.fontStyle = FontStyles.Bold;

            warnSub = Tmp(warnRect, "Sub", bodyFont, 20f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(620f, 32f));
            warnSub.characterSpacing = 2f;
            Center(warnSub.rectTransform, new Vector2(-70f, -26f));
            warnSub.color = Color.white;

            // ปุ่ม Q แบบคีย์แคป
            var key = new GameObject("KeyQ", typeof(RectTransform));
            keyRect = (RectTransform)key.transform;
            keyRect.SetParent(warnRect, false);
            Center(keyRect, new Vector2(325f, 0f));
            keyRect.sizeDelta = new Vector2(64f, 64f);
            var keyEdge = Shape(keyRect, "Edge", new Vector2(-3f, -3f), new Vector2(70f, 70f), Color.white);
            keyEdge.slant = 0f;
            var keyBack = Shape(keyRect, "Back", Vector2.zero, new Vector2(64f, 64f), new Color(0.08f, 0.02f, 0.03f, 0.95f));
            keyBack.slant = 0f;
            warnKey = Tmp(keyRect, "Q", headFont, 40f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(64f, 64f));
            Center(warnKey.rectTransform, Vector2.zero);
            warnKey.text = "Q";

            // โหวตลุก: ช่องละคน เติมเต็ม = กด Q แล้ว (ใต้แถบ)
            for (int i = 0; i < votePips.Length; i++)
            {
                votePips[i] = Shape(warnRect, "Vote", Vector2.zero, new Vector2(30f, 14f), Color.clear);
                Center(votePips[i].rectTransform, new Vector2((i - (votePips.Length - 1) * 0.5f) * 40f, -66f));
            }
            warnVotes = Tmp(warnRect, "Votes", bodyFont, 18f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(400f, 28f));
            warnVotes.characterSpacing = 3f;
            Center(warnVotes.rectTransform, new Vector2(0f, -92f));
            warnVotes.color = new Color(1f, 1f, 1f, 0.85f);
        }

        // ================================================================ หลอดเลือดบอส

        private void TickBoss(float dt)
        {
            if (!boss) boss = FindAnyObjectByType<EnemyHealth>();
            bool alive = boss && !boss.IsDead() && boss.isActiveAndEnabled;
            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, alive ? 1f : 0f, dt * 3f);
            if (!boss) return;

            float max = Mathf.Max(1f, boss.GetMaxHp()), hp = Mathf.Max(0f, boss.CurrentHp.Value), pct = hp / max;
            if (bossLastHp >= 0f && hp < bossLastHp - 0.5f)
            {
                bossFlashT = 1f;
                bossLagHold = Time.unscaledTime + 0.5f;
                if (bossShake != null && bossShake.IsActive()) bossShake.Kill(false);
                bossRect.anchoredPosition = bossHome;
                float power = Mathf.Clamp((bossLastHp - hp) / 40f, 0.3f, 1.4f);
                bossShake = bossRect.DOShakeAnchorPos(0.25f, new Vector2(10f, 6f) * power, 40, 90f, false, true)
                    .SetUpdate(true).OnComplete(() => bossRect.anchoredPosition = bossHome);
            }
            bossLastHp = hp;

            bossShown = Mathf.Lerp(bossShown, pct, 1f - Mathf.Exp(-14f * dt));
            if (pct >= bossLagValue) bossLagValue = pct;
            else if (Time.unscaledTime > bossLagHold) bossLagValue = Mathf.MoveTowards(bossLagValue, pct, 0.5f * dt);
            bossFill.Fill = bossShown;
            bossLag.Fill = bossLagValue;

            bool enraged = pct <= 0.5f; // KaijuSpecials.enrageHpRatio — ครึ่งหลังไคจูดุขึ้น
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            bossFill.color = enraged ? Color.Lerp(danger, new Color(1f, 0.55f, 0.5f), blink * 0.5f) : danger; // แดงล้วน (ไม่ใช้เหลือง/ส้ม)
            bossRage.alpha = enraged ? Mathf.Lerp(0.5f, 1f, blink) : 0f;
            bossFlashT = Mathf.MoveTowards(bossFlashT, 0f, dt * 4f);
            bossFlash.color = new Color(1f, 1f, 1f, bossFlashT * 0.45f);

            int hpInt = Mathf.CeilToInt(hp);
            if (hpInt != bossShownHp) { bossShownHp = hpInt; bossHp.text = $"{hpInt} <size=60%><alpha=#88>/ {Mathf.CeilToInt(max)}"; }
        }

        private void BuildBoss(Transform parent)
        {
            var go = new GameObject("BossBar", typeof(RectTransform), typeof(CanvasGroup));
            bossRect = (RectTransform)go.transform;
            bossRect.SetParent(parent, false);
            bossRect.anchorMin = bossRect.anchorMax = new Vector2(0.5f, 1f);
            bossRect.pivot = new Vector2(0.5f, 1f);
            bossRect.sizeDelta = new Vector2(BossBarWidth + 40f, 78f);
            bossRect.anchoredPosition = bossHome = new Vector2(0f, -28f);
            bossGroup = go.GetComponent<CanvasGroup>();
            bossGroup.alpha = 0f;
            Transform t = bossRect;

            // แถบแดงสีเดียว: ชื่อ + ตัวเลขแถวบน, หลอดบาง 22px แถวล่าง
            const float x = 20f, y = 12f, h = 22f;
            Shape(t, "Back", new Vector2(0f, 0f), new Vector2(BossBarWidth + 40f, 78f), panel);
            Shape(t, "Edge", new Vector2(0f, 75f), new Vector2(BossBarWidth + 40f, 3f), danger);
            var name = Tmp(t, "Name", headFont, 26f, TextAlignmentOptions.BottomLeft, new Vector2(24f, 40f), new Vector2(380f, 34f));
            name.text = "PANDA KAIJU";
            name.characterSpacing = 8f;
            name.color = danger;
            bossRage = Tmp(t, "Rage", bodyFont, 18f, TextAlignmentOptions.BottomLeft, new Vector2(340f, 42f), new Vector2(200f, 26f));
            bossRage.text = "ENRAGED";
            bossRage.characterSpacing = 5f;
            bossRage.color = Color.white;
            bossRage.alpha = 0f;
            bossHp = Tmp(t, "Hp", headFont, 26f, TextAlignmentOptions.BottomRight, new Vector2(BossBarWidth - 240f, 40f), new Vector2(280f, 34f));
            bossHp.richText = true;

            Shape(t, "BarBack", new Vector2(x, y), new Vector2(BossBarWidth, h), new Color(1f, 1f, 1f, 0.07f));
            bossLag = Shape(t, "BarLag", new Vector2(x, y), new Vector2(BossBarWidth, h), new Color(1f, 0.9f, 0.8f, 0.85f));
            bossFill = Shape(t, "BarFill", new Vector2(x, y), new Vector2(BossBarWidth, h), danger);
            const int seg = 20;
            float span = BossBarWidth - h * 0.25f;
            for (int s = 1; s < seg; s++)
                Shape(t, "Gap", new Vector2(x + span * s / seg - 1.5f, y), new Vector2(3f + h * 0.25f, h), new Color(0.03f, 0.06f, 0.09f, 0.9f));
            Shape(t, "Half", new Vector2(x + span * 0.5f - 2f, y - 4f), new Vector2(4f + h * 0.25f, h + 8f), new Color(1f, 1f, 1f, 0.7f)); // ขีดครึ่ง = เริ่มดุ
            bossFlash = Shape(t, "Flash", new Vector2(x, y), new Vector2(BossBarWidth, h), Color.clear);
        }

        // ================================================================ ชนะ / แพ้

        private void TickResult()
        {
            MatchSession session = MatchSession.Current;
            bool ended = session != null && session.Phase == MatchPhase.Ended;
            if (ended && !resultShown) ShowResult(session.Result);
            if (!resultShown) return;
            bool host = NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer;
            hostButtons.SetActive(host);
            clientButtons.SetActive(!host);
            resultWait.gameObject.SetActive(!host);
        }

        private void ShowResult(MatchResult r)
        {
            resultShown = true; // กันเรียกซ้ำ = บวกเงินครั้งเดียวต่อแมตช์
            UiFocus.Push(this); // เมาส์เป็นของปุ่ม หุ่นไม่ขยับตามคลิก

            // เกรด + เงิน: โหมดบอสกับ PVP เท่านั้น คนดู PVP ที่ไม่มีทีมไม่ได้
            bool pvp = r.winningTeam != Team.None;
            Team team = pvp && control && control.Robot != null ? control.Robot.GetTeam() : Team.None;
            bool spectator = pvp && team == Team.None;
            bool won = pvp ? team == r.winningTeam : r.victory;
            clientExitText.text = pvp ? "MAIN MENU" : "LEAVE";
            hostExitText.text = pvp ? "MAIN MENU" : "HANGAR";
            string grade = null;
            int combo = 0, money = 0;
            if (pvp ? team != Team.None : BossModeRules.Current != null)
            {
                combo = team == Team.Red ? r.redBestCombo : team == Team.Blue ? r.blueBestCombo : r.bossBestCombo;
                var g = System.Array.Find(Grades, x => combo >= x.minCombo);
                grade = g.grade;
                money = won ? g.money : g.money / 2;
                PlayerWallet.Add(money);
            }

            if (won && !pvp && endingCutscene != null)
            {
                root.alpha = 0f;
                endingCutscene.Play();
                resultDelay = DOVirtual.DelayedCall(Mathf.Max(0f, victoryPanelDelay), () => PresentResult(r, pvp, spectator, won, grade, combo, money)).SetUpdate(true);
                return;
            }

            PresentResult(r, pvp, spectator, won, grade, combo, money);
        }

        private void PresentResult(MatchResult r, bool pvp, bool spectator, bool won, string grade, int combo, int money)
        {
            Color tone = spectator ? Color.white : won ? accent : danger;
            resultTitle.text = spectator ? "MATCH OVER" : won ? "VICTORY" : "DEFEAT";
            resultTitle.color = tone;
            resultBand.color = new Color(tone.r * 0.25f, tone.g * 0.25f, tone.b * 0.25f, 0.85f);
            resultSub.text = pvp ? $"{r.winningTeam.DisplayName().ToUpperInvariant()} TEAM WINS" : won ? "KAIJU NEUTRALIZED" : Nsc.Match.BossModeRules.Current ? "CORE DEPLETED — ROBOT DESTROYED" : "ALL LIMBS LOST — ROBOT DESTROYED";
            resultSub.color = pvp ? r.winningTeam.DisplayColor() : Color.white;
            int sec = Mathf.Max(0, Mathf.FloorToInt(r.time));
            resultTime.text = $"TIME  {sec / 60:00}:{sec % 60:00}";
            if (audioSource) audioSource.PlayOneShot(won ? winClip : loseClip, alarmVolume * 1.6f);

            result.gameObject.SetActive(true);
            result.alpha = 0f;
            resultTitleRect.localScale = Vector3.one * 1.8f;
            resultTitle.characterSpacing = 60f;
            resultSeq = DOTween.Sequence().SetUpdate(true);
            resultSeq.Append(result.DOFade(1f, 0.35f).SetEase(Ease.OutCubic));
            resultSeq.Join(resultTitleRect.DOScale(Vector3.one, 0.55f).SetEase(Ease.OutBack));
            resultSeq.Join(DOTween.To(() => resultTitle.characterSpacing, v => resultTitle.characterSpacing = v, 24f, 0.6f).SetEase(Ease.OutCubic));

            if (grade == null) return;
            if (won && !pvp) { SlamResult(grade, combo, money, sec); return; }

            TMP_Text line = Tmp(result.transform, "GradeLine", headFont, 56f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1400f, 80f));
            Center(line.rectTransform, new Vector2(0f, -350f));
            line.color = new Color(1f, 0.85f, 0.29f);
            line.text = $"GRADE {grade}      COMBO x{combo}      +{money} G";
        }

        // ชนะบอส: พื้นโปร่งให้เห็นหุ่น+ระเบิดของ cutscene แล้วตัวอักษรกระแทกเข้าทีละชิ้นแบบไตเติลเซนไต
        private void SlamResult(string grade, int combo, int money, int sec)
        {
            foreach (Transform child in result.transform)
            {
                if (child.name == "Dim") child.GetComponent<Image>().color = Color.clear; // ยังกันคลิกทะลุ
                else if (child.name is "Band" or "LineTop" or "LineBottom" or "Title" or "Sub" or "Time") child.gameObject.SetActive(false);
            }

            Center((RectTransform)hostButtons.transform, new Vector2(0f, -430f)); // ลงล่างสุด ไม่บังหุ่น
            Center((RectTransform)clientButtons.transform, new Vector2(0f, -430f));
            Center(resultWait.rectTransform, new Vector2(0f, -500f));

            Color gold = new Color(1f, 0.92f, 0.25f), orange = new Color(1f, 0.45f, 0.05f);
            // ข้อความ, ตำแหน่ง (จอ 1920x1080), ขนาด, เอียง, เวลาที่กระแทก — กลางจอเว้นไว้ให้หุ่น
            Slam("BOSS DOWN!", new Vector2(0f, 390f), 200f, 4f, 0.15f, gold, orange);
            Slam("GRADE", new Vector2(-660f, 215f), 64f, 7f, 0.6f, Color.white, Color.white);
            Slam(grade, new Vector2(-660f, -15f), 400f, 7f, 0.6f, gold, orange);
            Slam($"COMBO x{combo}", new Vector2(640f, 110f), 92f, 4f, 1.05f, Color.white, gold);
            Slam($"TIME {sec / 60:00}:{sec % 60:00}", new Vector2(640f, -5f), 92f, 4f, 1.3f, Color.white, gold);
            Slam($"+{money} G", new Vector2(640f, -135f), 120f, 4f, 1.55f, gold, orange);
        }

        private void Slam(string value, Vector2 position, float size, float tilt, float at, Color top, Color bottom)
        {
            var piece = new GameObject("Slam_" + value, typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)piece.transform;
            rect.SetParent(result.transform, false);
            Center(rect, position);
            rect.localRotation = Quaternion.Euler(0f, 0f, tilt);

            // สองชั้น: เงาดำเยื้องลง แล้วตัวหน้าไล่สีขอบแดงเข้ม
            for (int layer = 0; layer < 2; layer++)
            {
                TMP_Text text = Tmp(rect, layer == 0 ? "Shadow" : "Face", headFont, size, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1800f, size * 1.4f));
                Center(text.rectTransform, layer == 0 ? new Vector2(size * 0.05f, -size * 0.05f) : Vector2.zero);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.fontStyle = FontStyles.Bold;
                text.characterSpacing = 0f;
                text.text = value;
                text.outlineColor = layer == 0 ? new Color32(20, 0, 0, 255) : new Color32(120, 10, 0, 255);
                text.outlineWidth = 0.25f;
                text.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.2f);
                text.UpdateMeshPadding();
                text.color = layer == 0 ? new Color(0.08f, 0f, 0f) : Color.white;
                if (layer == 0) continue;
                text.enableVertexGradient = true;
                text.colorGradient = new VertexGradient(top, top, bottom, bottom);
            }

            CanvasGroup group = piece.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            rect.localScale = Vector3.one * 2.4f;
            resultSeq.Insert(at, group.DOFade(1f, 0.08f));
            resultSeq.Insert(at, rect.DOScale(Vector3.one, 0.18f).SetEase(Ease.InCubic));
            resultSeq.Insert(at + 0.18f, rect.DOPunchScale(Vector3.one * 0.12f, 0.16f));
        }

        private void BuildResult()
        {
            var canvasGo = new GameObject("ArenaResult_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30; // เหนือ HUD ใต้เมนู ESC (40)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            result = canvasGo.GetComponent<CanvasGroup>();
            Transform c = canvasGo.transform;

            Image dim = New<Image>(c, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            dim.raycastTarget = true; // บังคลิกไม่ให้ทะลุลงเกม
            resultBand = New<HudShape>(c, "Band", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -40f), new Vector2(0f, 190f));
            resultBand.slant = 0f;
            var lineTop = New<HudShape>(c, "LineTop", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 188f), new Vector2(0f, 192f));
            lineTop.slant = 0f;
            lineTop.color = new Color(1f, 1f, 1f, 0.25f);
            var lineBottom = New<HudShape>(c, "LineBottom", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -42f), new Vector2(0f, -38f));
            lineBottom.slant = 0f;
            lineBottom.color = new Color(1f, 1f, 1f, 0.25f);

            resultTitle = Tmp(c, "Title", headFont, 150f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1600f, 180f));
            resultTitleRect = resultTitle.rectTransform;
            Center(resultTitleRect, new Vector2(0f, 90f));
            resultTitle.fontStyle = FontStyles.Bold;
            resultSub = Tmp(c, "Sub", headFont, 36f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1400f, 50f));
            resultSub.characterSpacing = 10f;
            Center(resultSub.rectTransform, new Vector2(0f, -5f));
            resultSub.color = Color.white;
            resultTime = Tmp(c, "Time", bodyFont, 22f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(600f, 30f));
            Center(resultTime.rectTransform, new Vector2(0f, -80f));
            resultTime.characterSpacing = 8f;
            resultTime.color = new Color(1f, 1f, 1f, 0.7f);

            hostButtons = new GameObject("HostButtons", typeof(RectTransform));
            hostButtons.transform.SetParent(c, false);
            Center((RectTransform)hostButtons.transform, new Vector2(0f, -190f));
            AddButton(hostButtons.transform, "PLAY AGAIN", new Vector2(-180f, 0f), accent, () =>
            {
                if (MatchSession.Current != null) MatchSession.Current.ServerRestart();
            });
            AddButton(hostButtons.transform, "HANGAR", new Vector2(180f, 0f), new Color(0.75f, 0.82f, 0.88f), () =>
            {
                if (MatchSession.Current == null) return;
                if (MatchSession.Current.Result.winningTeam != Team.None)
                {
                    if (SessionService.Instance != null) _ = SessionService.Instance.LeaveAsync();
                }
                else MatchSession.Current.ServerReturnEveryoneToLobby(); // ลูป: จบเกม → ล็อบบี้ (ร้าน/ลูกโลก) ไม่ใช่เมนู
            });
            hostExitText = hostButtons.transform.GetChild(1).GetComponentInChildren<TMP_Text>();

            clientButtons = new GameObject("ClientButtons", typeof(RectTransform));
            clientButtons.transform.SetParent(c, false);
            Center((RectTransform)clientButtons.transform, new Vector2(0f, -190f));
            AddButton(clientButtons.transform, "LEAVE", Vector2.zero, new Color(0.75f, 0.82f, 0.88f), () =>
            {
                if (SessionService.Instance != null) _ = SessionService.Instance.LeaveAsync();
            });
            clientExitText = clientButtons.GetComponentInChildren<TMP_Text>();
            resultWait = Tmp(c, "Wait", bodyFont, 18f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(800f, 30f));
            resultWait.characterSpacing = 6f;
            Center(resultWait.rectTransform, new Vector2(0f, -260f));
            resultWait.text = "WAITING FOR HOST...";
            resultWait.color = new Color(1f, 1f, 1f, 0.6f);

            canvasGo.SetActive(false);
        }

        // ปุ่มทรงเอียงแบบการ์ด HUD — ชี้แล้วสว่าง กดแล้วเด้ง
        private void AddButton(Transform parent, string label, Vector2 pos, Color tone, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Center(rt, pos);
            rt.sizeDelta = new Vector2(320f, 70f);
            Shape(rt, "Edge", new Vector2(-3f, -3f), new Vector2(326f, 76f), tone);
            HudShape back = Shape(rt, "Back", Vector2.zero, new Vector2(320f, 70f), panel);
            back.raycastTarget = true;
            TMP_Text text = Tmp(rt, "Label", headFont, 30f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(320f, 70f));
            text.text = label;
            text.characterSpacing = 8f;
            text.color = tone;
            var button = go.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.6f, 1.6f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.colorMultiplier = 2f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                rt.DOKill();
                rt.localScale = Vector3.one;
                rt.DOPunchScale(Vector3.one * 0.06f, 0.2f, 8, 0.8f).SetUpdate(true);
                onClick();
            });
        }

        // ================================================================ ตัวช่วย

        private static T New<T>(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            T g = go.GetComponent<T>();
            g.raycastTarget = false;
            return g;
        }

        // วางแบบมุมซ้ายล่างของการ์ด (pivot ซ้ายล่าง) ตำแหน่ง/ขนาดเป็นพิกเซลอ้างอิง
        private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Center(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
        }

        private static HudShape Shape(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            HudShape s = New<HudShape>(parent, name, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(s.rectTransform, pos, size);
            s.color = color;
            return s;
        }

        private static TMP_Text Tmp(Transform parent, string name, TMP_FontAsset font, float size, TextAlignmentOptions align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font) text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.color = Color.white;
            Place(text.rectTransform, pos, box);
            return text;
        }

        private Text Legacy(Transform parent, string name, int size, TextAnchor align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = thaiFont;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            Place(text.rectTransform, pos, box);
            return text;
        }

        // ขอบจอทึบ กลางจอใส (วงรีตามสัดส่วนจอ)
        private static Texture2D VignetteTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HudVignette" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 1f, d)), 1.4f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // เสียงบี๊บสังเคราะห์ (ไม่ต้องมีไฟล์เสียง): โน้ตต่อกัน คลื่นกึ่งสี่เหลี่ยม เสียงเครื่องจักร
        private static AudioClip Tones(string name, float[] notes, float noteLength)
        {
            const int rate = 44100;
            int per = Mathf.RoundToInt(rate * noteLength);
            var data = new float[per * notes.Length];
            for (int n = 0; n < notes.Length; n++)
                for (int s = 0; s < per; s++)
                {
                    float t = (float)s / rate;
                    float env = Mathf.Min(1f, s / (rate * 0.004f)) * Mathf.Pow(1f - (float)s / per, 1.5f);
                    float sine = Mathf.Sin(2f * Mathf.PI * notes[n] * t);
                    data[n * per + s] = (Mathf.Sign(sine) * 0.35f + sine * 0.65f) * env * 0.8f;
                }
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HudArc : MaskableGraphic
    {
        private float fill = 1f;
        private float thickness = 12f;

        public float Fill
        {
            get => fill;
            set { value = Mathf.Clamp01(value); if (Mathf.Approximately(fill, value)) return; fill = value; SetVerticesDirty(); }
        }

        public float Thickness
        {
            get => thickness;
            set { thickness = Mathf.Max(0f, value); SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (fill <= 0f) return;
            Rect rect = GetPixelAdjustedRect();
            float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
            float inner = Mathf.Max(0f, outer - thickness);
            const int segments = 64;
            int count = Mathf.CeilToInt(segments * fill);
            Color32 tint = color;
            for (int i = 0; i < count; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * 2f * i / segments;
                float b = -Mathf.PI * 0.5f + Mathf.PI * 2f * Mathf.Min((i + 1f) / segments, fill);
                Vector2 from = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 to = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                int offset = vh.currentVertCount;
                vh.AddVert(rect.center + from * inner, tint, Vector4.zero);
                vh.AddVert(rect.center + from * outer, tint, Vector4.zero);
                vh.AddVert(rect.center + to * outer, tint, Vector4.zero);
                vh.AddVert(rect.center + to * inner, tint, Vector4.zero);
                vh.AddTriangle(offset, offset + 1, offset + 2);
                vh.AddTriangle(offset, offset + 2, offset + 3);
            }
        }
    }
}
