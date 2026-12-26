using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Distance-based difficulty shared by traffic, speed and events.
    /// 0 before 200 m and 1 at 1000 m (the original ramp), then it keeps climbing toward Max.
    /// An easy stretch of 150 m comes before every step: the closing event of a map is over, the next gear is not in yet.
    public static class DifficultyCurve
    {
        public const float Max = 2f;
        public const float BreatherStart = 1390f, BreatherEvery = 750f, BreatherLength = 110f;

        /// One new danger at a time, half a map apart. The police comes first, at 500 m.
        public const float OncomingFrom = 750f, LaneChangesFrom = 1500f, HelicopterFrom = 2250f;
        private const float Fade = 30f, LateScale = 2500f;

        /// Pressure without easy stretches.
        public static float Raw(float metres)
        {
            if (metres <= 1000f) return Mathf.InverseLerp(200f, 1000f, metres);
            return 1f + (Max - 1f) * (1f - Mathf.Exp(-(metres - 1000f) / LateScale));
        }

        /// 0 outside an easy stretch, 1 inside it, with 30 m fades at both ends.
        public static float Breather(float metres)
        {
            if (metres < BreatherStart) return 0f;
            float t = Mathf.Repeat(metres - BreatherStart, BreatherEvery);
            if (t > BreatherLength) return 0f;
            return Mathf.Min(Mathf.InverseLerp(0f, Fade, t), Mathf.InverseLerp(BreatherLength, BreatherLength - Fade, t));
        }

        public static int BreatherIndex(float metres) =>
            metres < BreatherStart ? -1 : (int)((metres - BreatherStart) / BreatherEvery);

        /// Pressure with easy stretches applied. Inside a stretch it drops to roughly the 640 m level.
        public static float Level(float metres)
        {
            float raw = Raw(metres);
            return Mathf.Lerp(raw, Mathf.Min(raw, 1f) * .55f, Breather(metres));
        }

        /// 0..1 progress past 1000 m, suppressed inside easy stretches.
        public static float Late(float metres) =>
            Mathf.InverseLerp(1f, Max, Raw(metres)) * (1f - Breather(metres));
    }
}
