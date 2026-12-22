using UnityEngine;

namespace Nsc.Match
{
    /// <summary>นับการโจมตีที่เข้าเป้าติดต่อกันของทั้งทีมบนเซิร์ฟเวอร์</summary>
    public sealed class TeamComboCounter
    {
        public const double WindowSeconds = 2.0;

        private double lastHit = double.NegativeInfinity;

        public int Current { get; private set; }
        public int Best { get; private set; }

        public float Register(double serverTime)
        {
            Current = serverTime - lastHit <= WindowSeconds ? Current + 1 : 1;
            Best = Mathf.Max(Best, Current);
            lastHit = serverTime;
            return 0.06f + Mathf.Min(Current - 1, 5) * 0.015f;
        }

        public bool Expire(double serverTime)
        {
            if (Current == 0 || serverTime - lastHit <= WindowSeconds) return false;
            ClearCurrent();
            return true;
        }

        public void ClearCurrent()
        {
            Current = 0;
            lastHit = double.NegativeInfinity;
        }

        public void Reset()
        {
            Current = Best = 0;
            lastHit = double.NegativeInfinity;
        }
    }
}
