using UnityEngine;

/// <summary>เสียง 3D ที่จุดหนึ่งในฉาก — สุ่มไฟล์และ pitch, ตั้งระยะให้ของยักษ์ได้ยินจากไกล</summary>
public static class WorldSound
{
    // ระยะที่ยังดังเต็ม / ระยะไกลสุด (เมตร) / สัดส่วนเสียง 3D
    private const float MinDistance = 30f, MaxDistance = 450f, SpatialBlend = 0.65f;

    public static void Play(AudioClip[] clips, Vector3 position, float volume, Vector2 pitch)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        var go = new GameObject("WorldSound");
        go.transform.position = position;
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume * GameAudio.GetBusVolume(AudioBus.Sfx);
        source.pitch = Random.Range(pitch.x, pitch.y);
        source.spatialBlend = SpatialBlend;
        source.minDistance = MinDistance;
        source.maxDistance = MaxDistance;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.dopplerLevel = 0f;
        source.Play();
        Object.Destroy(go, clip.length / Mathf.Max(0.1f, source.pitch) + 0.1f);
    }
}
