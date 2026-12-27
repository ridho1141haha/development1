using Raveldis.P1.Character;
using UnityEngine;

namespace Raveldis.P1.Traversal
{
    /// <summary>
    /// Mendeteksi jatuh di bawah ambang sungai, memulihkan posisi ke sisi terakhir, dan mereset bukti lintasan.
    /// </summary>
    public sealed class RespawnController
    {
        private readonly MovementSettings settings;

        public int Falls { get; private set; }

        public RespawnController(MovementSettings settings)
        {
            this.settings = settings;
        }

        public bool CheckAndHandleFall(CharacterMotor motor, CrossingTracker tracker, System.Action resetInput)
        {
            if (motor.Position.y >= settings.FallThresholdY)
                return false;

            Falls++;
            Vector3 respawnPos = tracker.IsNorth ? settings.NorthSpawn : settings.SouthSpawn;
            motor.TeleportAndResetVelocity(respawnPos);
            resetInput?.Invoke();
            tracker.ClearTrace("Terjatuh. Bukti perjalanan ini terputus.");
            return true;
        }
    }
}
