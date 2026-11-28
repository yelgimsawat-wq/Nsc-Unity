using UnityEngine;

namespace Nsc.Pilot
{
    /// <summary>กล้องทดสอบ: มองลงจากด้านบนเกือบตรง เอียงจากด้านหลัง (~60°) ตามสะโพกนักบินแบบนุ่มๆ (ใช้ในฉาก PilotTest)</summary>
    public class PilotFollowCamera : MonoBehaviour
    {
        [SerializeField] private PilotRagdoll target;
        [SerializeField] private Vector3 offset = new Vector3(0f, 6.7f, -3.6f);
        [SerializeField] private float smooth = 4f;

        private void LateUpdate()
        {
            if (!target || !target.Hips) return;
            Vector3 focus = target.Hips.position;
            transform.position = Vector3.Lerp(transform.position, focus + offset, 1f - Mathf.Exp(-smooth * Time.deltaTime));
            transform.LookAt(focus + Vector3.up * 0.5f);
        }
    }
}
