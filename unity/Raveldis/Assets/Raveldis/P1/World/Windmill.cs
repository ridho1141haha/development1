using UnityEngine;

namespace Raveldis.P1.World
{
    /// <summary>
    /// Menggerakkan rotasi baling-baling kincir angin Hulu Laren.
    /// </summary>
    public sealed class Windmill
    {
        private readonly Transform wheel;
        private readonly float degreesPerSecond;

        public Windmill(Transform wheel, float degreesPerSecond = 30f)
        {
            this.wheel = wheel;
            this.degreesPerSecond = degreesPerSecond;
        }

        public void Tick(float dt)
        {
            if (wheel != null)
                wheel.Rotate(0f, 0f, degreesPerSecond * dt);
        }
    }
}
