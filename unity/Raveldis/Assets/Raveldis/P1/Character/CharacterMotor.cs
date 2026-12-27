using Raveldis.P1.Core;
using UnityEngine;

namespace Raveldis.P1.Character
{
    /// <summary>
    /// Menjalankan simulasi gerak, gravitasi, coyote time, dan jump buffer pada CharacterController.
    /// Urutan operasi dijaga identik dengan baseline P1.
    /// </summary>
    public sealed class CharacterMotor
    {
        private readonly CharacterController controller;
        private readonly MovementSettings settings;

        private float vertical;
        private float grace;
        private float buffered;

        public CharacterController Controller => controller;
        public bool IsGrounded => controller.isGrounded;
        public Vector3 Position => controller.transform.position;

        public CharacterMotor(CharacterController controller, MovementSettings settings)
        {
            this.controller = controller;
            this.settings = settings;
        }

        public void Step(in PlayerInputFrame input, float yaw, float dt)
        {
            buffered = input.JumpPressed ? settings.JumpBuffer : buffered - dt;
            grace = controller.isGrounded ? settings.CoyoteTime : grace - dt;

            if (controller.isGrounded && vertical < 0f)
                vertical = settings.GroundVerticalVelocity;

            if (buffered > 0f && grace > 0f)
            {
                vertical = settings.JumpVelocity;
                grace = buffered = 0f;
            }

            vertical -= settings.Gravity * dt;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
            controller.Move((forward * settings.MoveSpeed + Vector3.up * vertical) * dt);
        }

        public void ClearJumpBuffer() => buffered = 0f;

        public void TeleportAndResetVelocity(Vector3 position)
        {
            controller.enabled = false;
            controller.transform.position = position;
            controller.enabled = true;
            vertical = 0f;
            grace = 0f;
            buffered = 0f;
        }
    }
}
