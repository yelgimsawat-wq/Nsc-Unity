using UnityEngine;

namespace Nsc.Cinematics
{
    /// <summary>ค่าทั้งหมดของคัตซีนประกอบร่าง — ปรับที่ Resources/AssemblyCutsceneData โดยไม่ต้องแก้โค้ด</summary>
    [CreateAssetMenu(menuName = "NSC/AssemblyCutsceneData", fileName = "AssemblyCutsceneData")]
    public class AssemblyCutsceneData : SharedSettings<AssemblyCutsceneData>
    {
        [Header("เสียง")]
        [Tooltip("ลมตอนดิ่งจากฟ้า — วนลูป")]
        public AudioClip wind;
        [Tooltip("พื้นสะเทือน/หินร่วงหลังกระแทกพื้น — จางลงเองใน ~2 วิ")]
        public AudioClip rumble;
    }
}
