using UnityEngine;

namespace Nsc.Robots
{
    /// <summary>เสียงวืดตอนฟาดอาวุธเร็ว — ปรับค่าที่ Resources/SwingEffect</summary>
    [CreateAssetMenu(menuName = "NSC/SwingEffect", fileName = "SwingEffect")]
    public class SwingEffect : SharedSettings<SwingEffect>
    {
        [Header("ฟาดอาวุธ (เสียงวืดตอนเริ่มฟาดเร็ว)")]
        public AudioClip[] swingClips;
        [Range(0f, 1f)] public float swingVolume = 0.8f;
        [Tooltip("pitch ต่ำ = ของใหญ่ผ่าลม (วืดเสียงสูงฟังเป็นไม้เล็ก)")]
        public Vector2 swingPitch = new Vector2(0.5f, 0.65f);

        /// <summary>อาวุธเริ่มฟาดเร็ว — strength 0..1 ตามความเร็วปลาย</summary>
        public static void Play(Vector3 position, float strength)
        {
            SwingEffect config = Instance;
            if (config == null || Application.isBatchMode) return;
            WorldSound.Play(config.swingClips, position, config.swingVolume * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(strength)), config.swingPitch);
        }
    }
}
