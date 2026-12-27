using UnityEngine;

namespace Raveldis.P1.Feedback
{
    /// <summary>
    /// Efek pendaratan tanah & batu berbasis pool dengan intensitas mengikuti kecepatan jatuh vertikal.
    /// Tidak pernah memicu efek berulang saat karakter diam di atas tanah.
    /// </summary>
    public sealed class LandingFeedback
    {
        private readonly FeedbackPool pool;

        public int GroundLandCount { get; private set; }
        public int StoneLandCount { get; private set; }
        public float LastIntensity { get; private set; }

        public LandingFeedback(FeedbackPool pool)
        {
            this.pool = pool;
        }

        public void OnLand(Vector3 position, float impactVerticalSpeed, bool isStoneSurface)
        {
            float absVel = Mathf.Abs(impactVerticalSpeed);
            float intensity = Mathf.Clamp(Mathf.InverseLerp(0.5f, 10f, absVel), 0.25f, 1.0f);
            LastIntensity = intensity;

            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Vector3 p = new Vector3(position.x, position.y + 0.04f, position.z);

            if (isStoneSurface)
            {
                StoneLandCount++;
                Color stoneCol = new Color(0.92f, 0.90f, 0.82f, 0.65f * intensity);
                pool?.Spawn(FeedbackKind.StoneContact, p, Vector3.up * 0.12f, flat, 0.34f, 0.35f * intensity, 1.15f * intensity, stoneCol);
            }
            else
            {
                GroundLandCount++;
                Color dustCol = new Color(0.76f, 0.72f, 0.60f, 0.50f * intensity);
                pool?.Spawn(FeedbackKind.GroundDust, p, Vector3.up * 0.08f, flat, 0.40f, 0.30f * intensity, 0.95f * intensity, dustCol);
            }
        }

        public void ResetCounters()
        {
            GroundLandCount = 0;
            StoneLandCount = 0;
            LastIntensity = 0f;
        }
    }
}
