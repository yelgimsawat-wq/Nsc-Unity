using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nsc.Ranger
{
    /// <summary>
    /// หลุมดำพาไปด่านบอส (สเก็ตช์ 2026-11-13 ภาพ 4): เริ่มเกม → หลุมโผล่ใต้เท้าเรนเจอร์ → ก้มมอง ย่อเข่า โดดลอยค้าง แล้วดิ่งลงหลุม → หลุมปิด จอดับ → โหลดด่านบอส
    /// วางวัตถุนี้ไว้ที่ระดับพื้น (ใช้แค่ความสูง y) — ตำแหน่งหลุมย้ายไปใต้เท้าเรนเจอร์เองตอน Warp
    /// shortcut: ออฟไลน์คนเดียว — โหลดฉากตรงๆ ไม่ผ่าน NetworkManager (ด่านบอสเริ่ม host เองด้วย AutoStartHost)
    /// </summary>
    public class BlackHolePortal : MonoBehaviour
    {
        [SerializeField] private string bossScene = "Assets/_Game/Scenes/RobotArena.unity";
        [SerializeField] private float radius = 1.4f;
        [SerializeField] private float spinSpeed = 90f;
        [Tooltip("หลุมขยายออกใต้เท้า + เรนเจอร์ก้มมอง")]
        [SerializeField] private float openTime = 0.35f;
        [Tooltip("ย่อเข่า เหวี่ยงแขนไปหลัง ก่อนโดด")]
        [SerializeField] private float crouchTime = 0.45f;
        [SerializeField] private float jumpHeight = 0.75f;
        [Tooltip("ลอยค้างหดขาที่จุดสูงสุด")]
        [SerializeField] private float hangTime = 0.14f;
        [SerializeField] private float fallGravity = 40f;
        [SerializeField] private float fadeTime = 0.6f;

        private const float RiseTime = 0.26f;

        private Transform swirl;
        private bool used;

        private void Awake()
        {
            // วงก้นหอยม่วงล้อมแกนดำ วาดเป็นเท็กซ์เจอร์ในโค้ด ไม่ต้องมีไฟล์ภาพ
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float arms = 0.5f + 0.5f * Mathf.Sin(3f * Mathf.Atan2(dy, dx) + 12f * r);
                Color c = r < 0.5f ? Color.black : Color.Lerp(Color.black, new Color(0.55f, 0.1f, 1f), arms * (1f - r) * 2.5f);
                c.a = r < 0.5f ? 1f : Mathf.Clamp01((1f - r) * 3f) * (0.4f + 0.6f * arms);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "Swirl";
            swirl = quad.transform;
            swirl.SetParent(transform, false);
            swirl.localPosition = Vector3.up * 0.02f;
            swirl.localRotation = Quaternion.Euler(90f, 0f, 0f);
            swirl.localScale = Vector3.zero;                         // ซ่อนไว้จนกว่าจะ Warp
            quad.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        }

        private void Update()
        {
            swirl.Rotate(0f, 0f, spinSpeed * Time.deltaTime, Space.Self);
            // shortcut: Enter แทนปุ่ม "Start game" ไปก่อน — พอมีปุ่มพร้อมในล็อบบี้ให้เรียก Warp() จากตรงนั้นแทน
            if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) Warp();
        }

        /// <summary>เปิดหลุมใต้เท้าเรนเจอร์แล้วให้กระโดดลงไปด่านบอส</summary>
        public void Warp()
        {
            if (used) return;
            var ranger = FindFirstObjectByType<RangerRagdoll>();
            if (!ranger || !ranger.Hips) return;
            used = true;
            StartCoroutine(JumpIn(ranger));
        }

        // 0→1 แบบนุ่มหัวท้าย ระหว่างเวลา a ถึง b
        private static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // เสียงสังเคราะห์: ไล่ความถี่ f0→f1 ผสมเสียงซ่า ไม่ต้องมีไฟล์เสียง
        private static void PlaySweep(AudioSource audio, float dur, float f0, float f1, float noise)
        {
            int n = (int)(dur * 44100f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, u) / 44100f;
                data[i] = (Mathf.Sin(phase) * (1f - noise) + Random.Range(-1f, 1f) * noise) * Mathf.Sin(Mathf.PI * u) * 0.4f;
            }
            var clip = AudioClip.Create("sweep", n, 1, 44100, false);
            clip.SetData(data, 0);
            audio.PlayOneShot(clip);
        }

        private IEnumerator JumpIn(RangerRagdoll ranger)
        {
            ranger.enabled = false;                                   // หยุดเดิน/ทรงตัว แล้วขยับตัวด้วยโค้ดข้างล่างแทน
            foreach (var rb in ranger.GetComponentsInChildren<Rigidbody>())
            {
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;      // ไม่งั้นฟิสิกส์เขียนทับท่าที่ตั้งทุกเฟรม แขนขาตามไม่ทัน
            }
            Vector3 feet = ranger.Hips.position;
            feet.y = transform.position.y;
            transform.position = feet;
            var pivot = new GameObject("JumpPivot").transform;
            pivot.position = feet;
            ranger.transform.SetParent(pivot, true);

            // กระดูกที่จัดท่า เรียงพ่อก่อนลูก: หัว, ต้นแขน 2, ต้นขา 2, แข้ง 2, เท้า 2
            var anim = ranger.GetComponentInChildren<Animator>();
            Transform[] bones =
            {
                anim.GetBoneTransform(HumanBodyBones.Head),
                anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), anim.GetBoneTransform(HumanBodyBones.RightUpperArm),
                anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), anim.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg), anim.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                anim.GetBoneTransform(HumanBodyBones.LeftFoot), anim.GetBoneTransform(HumanBodyBones.RightFoot),
            };
            var rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].rotation;
            Vector3 right = bones[4].position - bones[3].position;   // แกนขวาของตัว = แกนพับเข่า/ก้มหัว/เหวี่ยงแขน
            right.y = 0f;
            right.Normalize();
            float footY = bones[7].position.y;
            Transform[] elbows = { anim.GetBoneTransform(HumanBodyBones.LeftLowerArm), anim.GetBoneTransform(HumanBodyBones.RightLowerArm) };
            var armUp = new Quaternion[2];                           // ท่าชูแขนขึ้นเฉียงออกข้าง
            for (int i = 0; i < 2; i++)
            {
                Vector3 side = bones[1 + i].position - ranger.Hips.position;
                side.y = 0f;
                armUp[i] = Quaternion.FromToRotation(elbows[i].position - bones[1 + i].position, Vector3.up + side.normalized * 0.35f) * rest[1 + i];
            }

            // กล้องลดลงมามุมต่ำ (~30°) ให้เห็นท่าไม่โดนหัวบัง และจ้องที่หลุมตลอด
            var cam = Camera.main;
            Vector3 camPos = Vector3.zero, camGoal = Vector3.zero;
            if (cam)
            {
                var follow = cam.GetComponent<RangerFollowCamera>();
                if (follow) follow.enabled = false;
                camPos = cam.transform.position;
                camGoal = feet - Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 6f + Vector3.up * 3.8f;
            }

            // แสงม่วงสาดขึ้นตัว + ฝุ่นประกายถูกดูดเข้าหลุม
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.up * 0.4f;
            glow.type = LightType.Point;
            glow.color = new Color(0.6f, 0.2f, 1f);
            glow.range = 5f;
            glow.intensity = 0f;
            var dust = new GameObject("Dust").AddComponent<ParticleSystem>();
            dust.transform.SetParent(transform, false);
            dust.transform.localPosition = Vector3.up * 0.05f;
            dust.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);    // วงปล่อยอนุภาคนอนราบกับพื้น
            var main = dust.main;
            main.startLifetime = 0.45f;
            main.startSpeed = -3.2f;                                 // ความเร็วติดลบ = วิ่งเข้ากลางหลุม
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new Color(0.75f, 0.45f, 1f);
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 1.25f;
            shape.radiusThickness = 0f;
            var emission = dust.emission;
            emission.rateOverTime = 70f;
            dust.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default"));

            var audio = gameObject.AddComponent<AudioSource>();      // เสียง 2D ดังเท่ากันไม่ว่ากล้องจะเลื่อนไปไหน
            PlaySweep(audio, openTime + crouchTime, 90f, 420f, 0.25f);  // เสียงหลุมเปิด: ฮัมไล่ขึ้น

            float t1 = openTime, t2 = t1 + crouchTime, t3 = t2 + RiseTime, t4 = t3 + hangTime;
            float closeAt = -1f;
            bool jumped = false;
            Image fade = null;
            for (float t = 0f; ; t += Time.deltaTime)
            {
                // --- ตัว: ย่อเข่า → ถีบตัวขึ้น (ช้าลงตอนใกล้ยอด) → ลอยค้างหดขา → ดิ่งลงเร็ว ---
                float crouch = S(t1, t2, t) * (1f - S(t2, t2 + 0.08f, t));
                float tuck = S(t3 - 0.1f, t3 + 0.05f, t) * (1f - S(t4, t4 + 0.15f, t));
                float rise = 1f - Mathf.InverseLerp(t2, t3, t);
                float fallT = Mathf.Max(0f, t - t4);
                float y = jumpHeight * (1f - rise * rise) - 0.5f * fallGravity * fallT * fallT;
                // บีบตอนย่อ ยืดตอนถีบตัวและตอนดิ่ง — ด้านข้างแคบลงตามให้ปริมาตรเท่าเดิม
                float sy = 1f - 0.08f * crouch + 0.18f * S(t2, t2 + 0.08f, t) * (1f - S(t3 - 0.1f, t3, t)) + 0.25f * S(t4, t4 + 0.15f, t);
                float sx = 1f / Mathf.Sqrt(sy);
                pivot.position = feet + Vector3.up * y;
                pivot.localScale = new Vector3(sx, sy, sx);

                float knee = 45f * crouch + 55f * tuck;
                float look = 25f * S(0.05f, 0.3f, t) * (1f - S(t2, t3, t));          // ก้มมองหลุมแวบหนึ่งก่อนโดด
                Quaternion armBack = Quaternion.AngleAxis(40f * S(t1, t2, t), right);    // เหวี่ยงแขนไปหลังตอนย่อ
                bones[0].rotation = Quaternion.AngleAxis(look, right) * rest[0];
                for (int i = 1; i <= 2; i++) bones[i].rotation = Quaternion.Slerp(armBack * rest[i], armUp[i - 1], S(t2, t2 + 0.2f, t));
                for (int i = 3; i <= 4; i++) bones[i].rotation = Quaternion.AngleAxis(-knee, right) * rest[i];
                for (int i = 5; i <= 6; i++) bones[i].rotation = Quaternion.AngleAxis(knee, right) * rest[i];
                for (int i = 7; i <= 8; i++) bones[i].rotation = rest[i];
                if (crouch > 0f) pivot.position += Vector3.up * (footY - bones[7].position.y);   // งอเข่าแล้วเท้าต้องยังแตะพื้น
                if (!jumped && t >= t2)
                {
                    jumped = true;
                    PlaySweep(audio, 0.6f, 700f, 90f, 0.5f);           // เสียงวูบตอนโดดลง
                }

                // --- หลุม: ขยายแบบเด้งเกิน → พอหัวจมครึ่งหนึ่ง หลุมเด้งแล้วหดปิด พร้อมจอเริ่มดับ ---
                float u = Mathf.Clamp01(t / openTime) - 1f;
                float size = 1f + 2.7f * u * u * u + 1.7f * u * u;
                if (closeAt < 0f && y < -1.4f)
                {
                    closeAt = t;
                    dust.Stop();
                    PlaySweep(audio, 0.15f, 400f, 60f, 0f);            // เสียงป๊อบตอนหลุมปิด
                    var canvas = new GameObject("WarpFade").AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 999;
                    fade = new GameObject("Black").AddComponent<Image>();
                    fade.transform.SetParent(canvas.transform, false);
                    fade.rectTransform.anchorMin = Vector2.zero;
                    fade.rectTransform.anchorMax = Vector2.one;
                    fade.rectTransform.sizeDelta = Vector2.zero;
                }
                if (closeAt >= 0f)
                {
                    float c = Mathf.Clamp01((t - closeAt) / 0.3f);
                    size *= 1f - (2.7f * c * c * c - 1.7f * c * c);
                    fade.color = new Color(0f, 0f, 0f, (t - closeAt) / fadeTime);
                    if (t - closeAt >= fadeTime) break;
                }
                swirl.localScale = Vector3.one * radius * 2.4f * size;
                glow.intensity = 6f * size;
                if (y < -3.2f) pivot.gameObject.SetActive(false);

                if (cam)
                {
                    camPos = Vector3.Lerp(camPos, camGoal, 1f - Mathf.Exp(-4f * Time.deltaTime));
                    cam.transform.position = camPos + Random.insideUnitSphere * 0.08f * (1f - S(0f, 0.3f, t));   // จอสั่นเบาๆ ตอนหลุมเปิด
                    cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(feet + Vector3.up * 1.1f - camPos), 1f - Mathf.Exp(-6f * Time.deltaTime));
                }
                yield return null;
            }
            SceneManager.LoadScene(bossScene);
        }
    }
}
