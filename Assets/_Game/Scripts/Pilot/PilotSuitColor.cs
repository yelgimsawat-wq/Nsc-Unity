using UnityEngine;

namespace Nsc.Pilot
{
    /// <summary>
    /// สีชุดของนักบิน — เปลี่ยนใน Inspector ได้ทันที (ทั้งตอน Edit และ Play)
    /// เปลี่ยนเฉพาะช่องวัสดุที่ชื่อมี "Suit_Main" (หมวก + ลำตัว) ส่วนขาว/ดำ/เงิน/ทองคงที่เหมือนภาพต้นแบบ
    /// ใช้ MaterialPropertyBlock: ไม่สร้างวัสดุใหม่ ไม่แก้ไฟล์วัสดุที่ใช้ร่วมกัน → นักบินหลายตัวคนละสีได้
    /// </summary>
    [ExecuteAlways]
    public class PilotSuitColor : MonoBehaviour
    {
        [Tooltip("สีประจำผู้เล่น (หมวก + ชุด)")]
        public Color suitColor = new Color(0.80f, 0.05f, 0.04f);

        private const string SuitMaterial = "Suit_Main";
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
                    if (mats[i] == null || !mats[i].name.Contains(SuitMaterial)) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor(BaseColor, suitColor);
                    block.SetColor(LegacyColor, suitColor);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}

