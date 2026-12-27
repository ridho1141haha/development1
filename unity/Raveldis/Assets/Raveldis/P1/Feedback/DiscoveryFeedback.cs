using UnityEngine;

namespace Raveldis.P1.Feedback
{
    /// <summary>
    /// Efek penemuan emas tipis tanpa kilatan layar penuh dan tanpa camera shake.
    /// </summary>
    public sealed class DiscoveryFeedback
    {
        private readonly FeedbackPool pool;

        public int PulseCount { get; private set; }
        public float PulseAlpha { get; private set; }
        private float pulseTimer;
        private const float PulseDuration = 0.85f;

        public DiscoveryFeedback(FeedbackPool pool)
        {
            this.pool = pool;
        }

        public void OnDiscovery(Vector3 worldPos)
        {
            PulseCount++;
            pulseTimer = PulseDuration;
            PulseAlpha = 1f;

            Quaternion flat = Quaternion.Euler(90f, 45f, 0f);
            Color gold = new Color(0.847f, 0.722f, 0.459f, 0.80f); // #D8B875
            pool?.Spawn(FeedbackKind.DiscoveryPulse, worldPos + Vector3.up * 0.08f, Vector3.up * 0.35f, flat, PulseDuration, 0.45f, 1.65f, gold);
        }

        public void Tick(float dt)
        {
            if (pulseTimer <= 0f)
            {
                PulseAlpha = 0f;
                return;
            }
            pulseTimer = Mathf.Max(0f, pulseTimer - dt);
            PulseAlpha = pulseTimer / PulseDuration;
        }

        public void Clear()
        {
            pulseTimer = 0f;
            PulseAlpha = 0f;
        }
    }
}
