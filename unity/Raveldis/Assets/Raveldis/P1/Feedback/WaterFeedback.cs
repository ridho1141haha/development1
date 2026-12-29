using UnityEngine;

namespace Raveldis.P1.Feedback
{
    /// <summary>
    /// Efek percikan & riak air saat karakter terjatuh ke sungai (berbasis pool, tanpa ubah fisika/respawn).
    /// </summary>
    public sealed class WaterFeedback
    {
        private readonly FeedbackPool pool;
        private readonly float waterSurfaceY;

        public int SplashCount { get; private set; }
        public int RippleCount { get; private set; }
        public Vector3 LastSplashPosition { get; private set; }

        public WaterFeedback(FeedbackPool pool, float waterSurfaceY = -0.60f)
        {
            this.pool = pool;
            this.waterSurfaceY = waterSurfaceY;
        }

        public void OnWaterFall(Vector3 entryPosition)
        {
            OnWaterFallAt(new Vector3(entryPosition.x, waterSurfaceY, entryPosition.z));
        }

        public void OnWaterFallAt(Vector3 contactPosition)
        {
            SplashCount++;
            RippleCount++;
            LastSplashPosition = contactPosition;

            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Color splashCol = new Color(0.84f, 0.93f, 0.96f, 0.78f);
            Color rippleCol = new Color(0.62f, 0.84f, 0.90f, 0.62f);

            pool?.Spawn(FeedbackKind.WaterSplash, contactPosition + Vector3.up * 0.05f, Vector3.up * 1.1f, flat, 0.42f, 0.45f, 0.95f, splashCol);
            pool?.Spawn(FeedbackKind.WaterRipple, contactPosition + Vector3.up * 0.02f, Vector3.zero, flat, 0.75f, 0.55f, 2.20f, rippleCol);
        }

        public void ResetCounters()
        {
            SplashCount = 0;
            RippleCount = 0;
        }
    }
}
