using UnityEngine;
using Raveldis.P1.Character;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Jembatan animasi locomotion P1.2-005 (read-only terhadap CharacterMotor P1.1).
    /// Root motion selalu nonaktif; pergerakan tetap 100% dikendalikan CharacterMotor asli.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HumanoidLocomotionBridge : MonoBehaviour
    {
        public Animator animator;
        public CharacterMotor motor;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandedHash = Animator.StringToHash("Landed");

        void Awake()
        {
            if (animator != null) animator.applyRootMotion = false;
        }

        void LateUpdate()
        {
            if (animator == null || motor == null) return;
            animator.SetFloat(SpeedHash, motor.HorizontalSpeed, 0.08f, Time.deltaTime);
            animator.SetFloat(VerticalSpeedHash, motor.VerticalVelocity);
            animator.SetBool(GroundedHash, motor.IsGrounded);
            if (motor.JumpedThisFrame) animator.SetTrigger(JumpHash);
            if (motor.JustLanded) animator.SetTrigger(LandedHash);
        }

        public void ResetAnimatorState()
        {
            if (animator == null) return;
            animator.SetFloat(SpeedHash, 0f);
            animator.SetFloat(VerticalSpeedHash, 0f);
            animator.SetBool(GroundedHash, true);
            animator.ResetTrigger(JumpHash);
            animator.ResetTrigger(LandedHash);
            animator.Rebind();
            animator.Update(0f);
        }
    }
}
