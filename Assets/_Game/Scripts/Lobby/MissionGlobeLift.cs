using UnityEngine;

namespace Nsc.Lobby
{
    /// <summary>
    /// ลูกโลกโฮโลแกรมที่ซ่อนอยู่ในโต๊ะกลมกลางห้อง — มีคนเปิดหน้าเลือกภารกิจ (LobbyPilot.ViewingMissions)
    /// = ลอยขึ้นจากโต๊ะพร้อมลำแสง หมุนเร็วแล้วค่อยๆ ช้าลง / ไม่มีใครดู = จมกลับลงไป
    /// ทุกเครื่องเห็นเหมือนกันเพราะอ่านจาก NetworkVariable ของนักบิน
    /// </summary>
    public class MissionGlobeLift : MonoBehaviour
    {
        [SerializeField] private Transform globe;
        [SerializeField] private Transform beam;
        [Tooltip("ความสูงลูกโลกตอนซ่อน (ใต้ผิวโต๊ะ) / ตอนลอยเต็มที่ — เทียบรากของจุดนี้")]
        [SerializeField] private float hiddenY = -1.6f, raisedY = 4.6f;
        [SerializeField] private float riseSeconds = 1.1f;
        [Tooltip("ความสูงผิวโต๊ะ — ลำแสงเริ่มจากตรงนี้")]
        [SerializeField] private float tableTopY = 0.62f;

        /// <summary>0 = ซ่อน, 1 = ลอยเต็มที่</summary>
        public float Progress { get; private set; }

        private Vector3 globeScale, beamScale;
        private float spin;

        private void Awake()
        {
            if (globe != null) globeScale = globe.localScale;
            if (beam != null) beamScale = beam.localScale;
            Apply();
        }

        private void Update()
        {
            bool up = false;
            foreach (LobbyPilot p in LobbyPilot.All)
                if (p.ViewingMissions) { up = true; break; }

            float before = Progress;
            Progress = Mathf.MoveTowards(Progress, up ? 1f : 0f, Time.deltaTime / riseSeconds);
            spin += Mathf.Lerp(30f, 420f, up ? 1f - Progress : Progress) * Time.deltaTime;   // ขึ้นมาแบบหมุนติ้วแล้วช้าลง
            if (before != Progress || Progress > 0f) Apply();
        }

        private void Apply()
        {
            float p = Progress;
            bool visible = p > 0.001f;
            // ขึ้น = พุ่งเกินแล้วเด้งกลับ (OutBack), ลง = ค่อยๆ จม
            float e = p >= 1f ? 1f : OutBack(p);
            if (globe != null)
            {
                globe.gameObject.SetActive(visible);
                globe.localPosition = new Vector3(0f, Mathf.LerpUnclamped(hiddenY, raisedY, e), 0f);
                globe.localScale = globeScale * Mathf.Lerp(0.35f, 1f, p);
                globe.localRotation = Quaternion.Euler(0f, spin, 0f);
            }
            if (beam != null)
            {
                beam.gameObject.SetActive(visible);
                float top = Mathf.Max(tableTopY, globe != null ? globe.localPosition.y : raisedY);
                float h = top - tableTopY;
                beam.localPosition = new Vector3(0f, tableTopY + h * 0.5f, 0f);
                beam.localScale = new Vector3(beamScale.x * p, h * 0.5f, beamScale.z * p);   // cylinder สูง 2 หน่วย
            }
        }

        private static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
