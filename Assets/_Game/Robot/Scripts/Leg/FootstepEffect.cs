using Nsc.GameCore;
using UnityEngine;

namespace Nsc.Robots
{
    /// <summary>เท้ายักษ์ปักพื้น: จอสั่น เสียง ฝุ่น — ปรับค่าที่ Resources/FootstepEffect | ภาพและเสียงล้วน ไม่แตะเกมเพลย์</summary>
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
        public GameObject dustPrefab;
        public float dustScale = 6f;

        /// <summary>เท้ายักษ์ปักพื้น — strength 0..1 ตามความเร็วตอนลง | dust = คูณขนาดฝุ่น (มือยันพื้นใช้ฝุ่นเล็กกว่าเท้า)</summary>
        public static void Play(Vector3 position, float strength, float dust = 1f)
        {
            FootstepEffect config = Instance;
            if (config == null || Application.isBatchMode) return;

            strength = Mathf.Clamp01(strength);
            CameraShake.Add(position, config.footstepShake * strength, config.footstepShakeDuration);
            WorldSound.Play(config.footstepClips, position, config.footstepVolume * Mathf.Lerp(0.65f, 1f, strength), config.footstepPitch);
            SpawnDust(config, position, strength, dust);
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
