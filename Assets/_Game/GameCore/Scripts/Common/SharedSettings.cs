using UnityEngine;

/// <summary>
/// ไฟล์ค่าจูนที่มีตัวเดียวทั้งเกม วางใน Resources ชื่อเดียวกับคลาส ใช้ได้ทุกฉากโดยไม่ต้องผูกกับ prefab
/// ปรับใน Inspector ระหว่างกด Play ได้เลย (ค่าที่แก้ตอน Play จะค้างอยู่)
/// </summary>
public abstract class SharedSettings<T> : ScriptableObject where T : SharedSettings<T>
{
    private static T instance;
    private static bool searched;

    /// <summary>null = ไม่มีไฟล์ใน Resources</summary>
    public static T Instance
    {
        get
        {
            if (!searched)
            {
                searched = true;
                instance = Resources.Load<T>(typeof(T).Name);
            }
            return instance;
        }
    }
}
