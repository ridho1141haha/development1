using UnityEngine;

namespace Raveldis.P1.Character
{
    /// <summary>
    /// Parameter konfigurasi baseline P1 (nilai identik dengan HuluLarenP1.cs asli).
    /// </summary>
    [System.Serializable]
    public sealed class MovementSettings
    {
        public float MoveSpeed = 4.7f;
        public float JumpVelocity = 6.8f;
        public float Gravity = 20f;
        public float CoyoteTime = 0.09f;
        public float JumpBuffer = 0.12f;
        public float GroundVerticalVelocity = -2f;
        public float MaxDeltaTime = 0.05f;

        public float CharacterHeight = 1.8f;
        public float CharacterRadius = 0.32f;
        public float StepOffset = 0.2f;
        public Vector3 SouthSpawn = new Vector3(0f, 0.08f, -9f);
        public Vector3 NorthSpawn = new Vector3(0f, 0.08f, 7f);
        public float FallThresholdY = -0.85f;
    }
}
