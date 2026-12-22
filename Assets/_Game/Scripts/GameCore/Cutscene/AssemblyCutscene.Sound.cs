using Nsc.BoneLimb;
using Nsc.Robots;
using UnityEngine;

namespace Nsc.Cinematics
{
    /// <summary>
    /// เสียงของคัตซีนประกอบร่าง (ซ้อนบนเสียงของเกมเดิมจาก HitEffect)
    /// ลมดิ่ง + พื้นสะเทือน = ไฟล์จริงใน AssemblyCutsceneData | เสียงกลไก (มอเตอร์ดึงชิ้น ล็อก ลมไฮดรอลิก เครื่องติด ตูมเบสลึก) = สังเคราะห์ตอนเริ่ม
    /// โปรเจกต์ไม่มี AudioMixer: กันเสียงแตกด้วยการลดหูรวมระหว่างคัตซีน และอู้เพลงด้วย low-pass
    /// (ลดความดังเพลงตรงๆ ไม่ได้ — RobotArenaHud เขียน volume ของเพลงทุกเฟรม)
    /// </summary>
    public partial class AssemblyCutscene
    {
        private const float Headroom = 0.5f;   // ตอนลงพื้น เสียงหลายชั้นรวมกันสูงสุด ~1.8 เท่า (วัด 2026-11-17) — ลดหูรวมไว้ไม่ให้แตก
        private const float Hush = 0.15f;      // เงียบสนิทก่อนกระแทก (วิคลิป) — ลมตัด เพลงอู้ แล้วตูม
        private float master = -1f;            // ความดังรวมของผู้เล่น — คืนตอนจบ
        private AudioSource rumble;            // พื้นสะเทือน/เศษหินร่วง หลังกระแทก ยาวเท่าจอสั่น
        private AudioLowPassFilter muffle;     // อู้เพลงตอนดิ่งเข้าหาพื้น
        private AudioClip whine, clunk, hiss, sub, engine;
        private int swings;

        private float Impact => LandStart + LandAt;

        private void BuildSound()
        {
            master = AudioListener.volume;
            AudioListener.volume = master * Headroom;
            AssemblyCutsceneData config = AssemblyCutsceneData.Instance;
            roar = Source(config ? config.wind : null);
            roar.loop = true;
            roar.volume = 0f;
            if (roar.clip) roar.Play();

            const float Tau = Mathf.PI * 2f, Rate = 44100f;
            float phase = 0f, previous = 0f;
            // มอเตอร์ดึงชิ้นเข้า: เสียงหวีดไล่สูง ดังขึ้นเรื่อยๆ จบตรงจังหวะเสียบ
            whine = Synth("Whine", 1f, t =>
            {
                phase += Tau * Mathf.Lerp(160f, 760f, t * t) / Rate;
                return (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.25f + Random.Range(-0.05f, 0.05f)) * t * t * 0.6f;
            });
            // ล็อกเข้าที่: ทุ้มกึก + คลิกโลหะ + เหล็กกังวาน
            clunk = Synth("Clunk", 0.4f, t =>
                Mathf.Sin(Tau * 70f * t) * Mathf.Exp(-14f * t) * 0.9f
                + Random.Range(-1f, 1f) * Mathf.Exp(-120f * t) * 0.6f
                + Mathf.Sin(Tau * 1350f * t) * Mathf.Exp(-22f * t) * 0.16f
                + Mathf.Sin(Tau * 2210f * t) * Mathf.Exp(-30f * t) * 0.1f);
            // ลมไฮดรอลิกพ่น: noise เสียงแหลม (ผลต่างของ noise = ตัดเสียงทุ้มออก)
            hiss = Synth("Hiss", 0.7f, t =>
            {
                float white = Random.Range(-1f, 1f), high = white - previous;
                previous = white;
                return high * 0.3f * Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-5f * t);
            });
            // ตูมเบสลึกตอนกระแทกพื้น: ไซน์ความถี่ต่ำที่ตกลงเรื่อยๆ
            sub = Synth("Sub", 1.3f, t =>
            {
                phase += Tau * Mathf.Lerp(52f, 26f, t / 1.3f) / Rate;
                return Mathf.Sin(phase) * Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-2.6f * t);
            });
            // เครื่องติดตอนครบร่าง: เสียงเครื่องยนต์ (ฟันเลื่อย) เร่งขึ้นแล้วคราง
            engine = Synth("Engine", 1.5f, t =>
            {
                phase += Tau * Mathf.Lerp(36f, 96f, Mathf.Min(1f, t / 0.9f)) / Rate;
                float saw = (phase / Tau) % 1f * 2f - 1f;
                return (saw * 0.45f + Mathf.Sin(phase * 2f) * 0.35f) * Mathf.Min(1f, t / 0.9f) * Mathf.Exp(-2.5f * Mathf.Max(0f, t - 0.9f)) * 0.6f;
            });

            rumble = Source(config ? config.rumble : null);
            RobotArenaHud hud = FindFirstObjectByType<RobotArenaHud>();
            if (hud)
                foreach (AudioSource s in hud.GetComponents<AudioSource>())
                    if (s.loop) { muffle = s.gameObject.AddComponent<AudioLowPassFilter>(); break; }
        }

        private AudioSource Source(AudioClip clip)
        {
            AudioSource s = cam.gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            return s;
        }

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (!clip) return;
            AudioSource s = Source(clip);
            s.volume = volume * GameAudio.GetBusVolume(AudioBus.Sfx);
            s.pitch = pitch;
            s.Play();
            Destroy(s, clip.length / pitch + 0.1f);
        }

        // เสียงวืดวนไฟล์ไปเรื่อยๆ ไม่สุ่ม — สุ่มแล้วได้ไฟล์เดิมซ้ำติดกันจนหูจับได้
        private void Swing(float volume)
        {
            SwingEffect config = SwingEffect.Instance;
            if (!config || config.swingClips == null || config.swingClips.Length == 0) return;
            Play(config.swingClips[swings++ % config.swingClips.Length], config.swingVolume * volume, Random.Range(config.swingPitch.x, config.swingPitch.y));
        }

        private static AudioClip Synth(string name, float seconds, System.Func<float, float> wave)
        {
            int n = (int)(seconds * 44100f);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = wave(i / 44100f);
            AudioClip clip = AudioClip.Create(name, n, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ทุกเฟรม: ลมดังขึ้นตามความเร็วดิ่งจนถึงก่อนกระแทก Hush วิแล้วตัดเงียบ | เพลงอู้ลงช่วงดิ่ง เงียบเกือบสนิทตอน Hush แล้วกลับมาพร้อมตูม | พื้นสะเทือนค่อยจางยาวเท่าจอสั่น
        private void UpdateSound()
        {
            float bus = GameAudio.GetBusVolume(AudioBus.Sfx);
            float dive = S(Complete, Impact - Hush, time);
            roar.volume = time < Impact - Hush ? S(0f, 0.5f, time) * Mathf.Lerp(0.35f, 1f, dive) * bus : 0f;
            roar.pitch = Mathf.Lerp(0.85f, 1.35f, dive);
            if (muffle)
                muffle.cutoffFrequency = time >= Impact || time < LandStart ? 22000f
                                       : time >= Impact - Hush ? 300f
                                       : 22000f * Mathf.Pow(1500f / 22000f, S(LandStart, Impact - Hush, time));
            if (rumble.isPlaying) rumble.volume = (1f - S(Impact, Impact + 1.5f, time)) * 0.4f * bus;
        }

        // จังหวะเสียงที่เพิ่มจากของเกม — เรียกจาก PlayCues (หลังจัดท่าแล้ว)
        private void SoundCues()
        {
            for (int i = 0; i < limbs.Length; i++)
            {
                // หวีดมอเตอร์ยาว PullTime วิคลิป: pitch = Speed ให้จบตรงเสียบพอดี ต่างกันนิดๆ ทีละชิ้น
                if (Crossed(Mathf.Max(0.01f, Snap[i] - PullTime))) Play(whine, 0.5f, Speed * (0.96f + 0.03f * i));
                if (Crossed(Snap[i]))
                {
                    Play(clunk, 0.5f, 1.1f - 0.08f * i);
                    Play(hiss, 0.45f, 0.95f + 0.1f * i);
                }
            }
            if (Crossed(Complete)) Play(engine, 0.7f);
            if (Crossed(Impact)) // ตัวที่ใหญ่สุดของเรื่อง: ตูมเบสลึกซ้อนเสียงกระแทกของเกม + พื้นสะเทือน/หินร่วงจางใน ~1.8 วิ (ยาวเท่าจอสั่น)
            {
                Play(sub, 0.9f);
                if (rumble.clip)
                {
                    rumble.pitch = 0.85f;
                    rumble.Play();
                }
            }
            if (Crossed(LandStart + RiseAt)) // ยันตัวลุก: ลมไฮดรอลิก + มอเตอร์สั้นๆ
            {
                Play(hiss, 0.55f, 0.7f);
                Play(whine, 0.3f, 1.7f);
            }
        }

        private void RestoreSound()
        {
            // ผู้เล่นเลื่อน Master ในเมนูระหว่างคัตซีน = ค่าใหม่ของเขา อย่าทับคืน
            if (master >= 0f && Mathf.Approximately(AudioListener.volume, master * Headroom)) AudioListener.volume = master;
            if (muffle) Destroy(muffle);
        }
    }
}
