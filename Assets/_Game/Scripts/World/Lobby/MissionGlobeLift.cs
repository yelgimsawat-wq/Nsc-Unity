using UnityEngine;

namespace Nsc.Lobby
{
    /// <summary>
    /// ลูกโลกโฮโลแกรมที่ซ่อนอยู่ในโต๊ะกลมกลางห้อง — มีคนเปิดหน้าเลือกภารกิจ (LobbyRanger.ViewingMissions)
    /// = ลอยขึ้นจากโต๊ะพร้อมลำแสง หมุนเร็วแล้วค่อยๆ ช้าลง / ไม่มีใครดู = จมกลับลงไป
    /// ทุกเครื่องเห็นเหมือนกันเพราะอ่านจาก NetworkVariable ของเรนเจอร์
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
        private float globeRadius;   // รัศมีลูกโลกตอนขนาดเต็ม (วัดจากโมเดล) — ลำแสงหยุดที่ก้นลูก
        private float spin;

        private void Awake()
        {
            if (globe != null)
            {
                globeScale = globe.localScale;
                foreach (Renderer r in globe.GetComponentsInChildren<Renderer>())
                    globeRadius = Mathf.Max(globeRadius, r.bounds.extents.y);
            }
            if (beam != null)
            {
                beamScale = beam.localScale;
                // ลำแสง = กรวยโปร่งแสงบานขึ้นหาลูกโลก จางลงด้านบน (สีจาก vertex color × วัสดุ additive)
                if (beam.TryGetComponent(out MeshFilter mf)) mf.sharedMesh = BuildBeamCone();
            }
            Apply();
        }

        [Tooltip("ความเข้มลำแสงที่โคนเลนส์ (0..1) — ต่ำ = จางโปร่ง")]
        [SerializeField] private float beamAlpha = 0.5f;
        [Tooltip("ความเร็วการจางขึ้นด้านบน — มาก = จางเร็ว (ช่วงบนหายไวขึ้น)")]
        [SerializeField] private float beamFade = 2f;

        /// <summary>
        /// กรวยปลายเปิด สูง −1..1 (สเกลแบบเดียวกับ cylinder) รัศมีล่าง 0.5 → บน 1
        /// alpha ไล่จางแบบโค้ง (1−t)^beamFade หลายชั้น — โคนเข้มนิดๆ แล้วหายนุ่มๆ ก่อนถึงก้นลูกโลก
        /// </summary>
        private Mesh BuildBeamCone()
        {
            const int sides = 40, rings = 10;
            int cols = sides + 1;
            var verts = new Vector3[cols * (rings + 1)];
            var colors = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[sides * rings * 12];   // สองหน้า (เห็นจากในและนอกกรวย)
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float alpha = beamAlpha * Mathf.Pow(1f - t, beamFade);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    int v = r * cols + i;
                    verts[v] = dir * Mathf.Lerp(0.5f, 1f, t) + Vector3.up * Mathf.Lerp(-1f, 1f, t);
                    colors[v] = new Color(1f, 1f, 1f, alpha);
                    uvs[v] = new Vector2(i / (float)sides, t);
                }
            }
            for (int r = 0, k = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int b0 = r * cols + i, b1 = b0 + 1, t0 = b0 + cols, t1 = t0 + 1;
                    tris[k++] = b0; tris[k++] = t0; tris[k++] = b1;
                    tris[k++] = b1; tris[k++] = t0; tris[k++] = t1;
                    tris[k++] = b0; tris[k++] = b1; tris[k++] = t0;
                    tris[k++] = b1; tris[k++] = t1; tris[k++] = t0;
                }
            var mesh = new Mesh { name = "BeamCone", vertices = verts, colors = colors, uv = uvs, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Update()
        {
            bool up = false;
            foreach (LobbyRanger p in LobbyRanger.All)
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
                // แสงขึ้นไปถึงก้นลูกโลกแล้วหยุด ไม่ทะลุเข้าไปในลูก
                float bottom = globe != null ? globe.localPosition.y - globeRadius * Mathf.Lerp(0.35f, 1f, p) : raisedY;
                float top = Mathf.Max(tableTopY, bottom);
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
