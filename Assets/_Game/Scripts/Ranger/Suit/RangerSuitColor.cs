using UnityEngine;

namespace Nsc.Ranger
{
    /// <summary>
    /// สีชุดของเรนเจอร์ — เปลี่ยนใน Inspector ได้ทันที (ทั้งตอน Edit และ Play)
    /// เปลี่ยนเฉพาะช่องวัสดุที่ชื่อมี "Suit_Main" (หมวก + ลำตัว) ส่วนขาว/ดำ/เงิน/ทองคงที่เหมือนภาพต้นแบบ
    /// ใช้ MaterialPropertyBlock: ไม่สร้างวัสดุใหม่ ไม่แก้ไฟล์วัสดุที่ใช้ร่วมกัน → เรนเจอร์หลายตัวคนละสีได้
    /// </summary>
    [ExecuteAlways]
    public class RangerSuitColor : MonoBehaviour
    {
        [Tooltip("สีประจำผู้เล่น (หมวก + ชุด)")]
        public Color suitColor = new Color(0.80f, 0.05f, 0.04f);
        [Tooltip("สีรอง (ส่วนสีขาว: หน้ากาก ถุงมือ ถุงเท้า ตัว V ที่อก ครอบหู)")]
        public Color accentColor = new Color(0.964f, 0.964f, 0.969f);

        private const string SuitMaterial = "Suit_Main";
        private const string AccentMaterial = "Suit_Accent";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock block;

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        /// <summary>เรียกเองได้หลังเปลี่ยน suitColor ด้วยโค้ด (เช่นปุ่มเลือกสีในล็อบบี้)</summary>
        public void Apply()
        {
            block ??= new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool main = mats[i].name.Contains(SuitMaterial);
                    if (!main && !mats[i].name.Contains(AccentMaterial)) continue;
                    Color c = main ? suitColor : accentColor;
                    r.GetPropertyBlock(block, i);
                    block.SetColor(BaseColor, c);
                    block.SetColor(LegacyColor, c);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}

