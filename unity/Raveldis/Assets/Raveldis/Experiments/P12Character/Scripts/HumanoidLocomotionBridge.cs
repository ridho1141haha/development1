using UnityEngine;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Jembatan animasi locomotion P1.2-005 (read-only terhadap HuluLarenP1).
    /// Root motion selalu nonaktif; pergerakan tetap 100% dikendalikan CharacterMotor asli.
    /// Memastikan pose Idle terinisialisasi sejak frame pertama dan pulih bersih saat respawn.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HumanoidLocomotionBridge : MonoBehaviour
    {
        public Animator animator;
        public HuluLarenP1 controller;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandedHash = Animator.StringToHash("Landed");
        private static readonly int LocomotionStateHash = Animator.StringToHash("Locomotion");

        private int observedFalls;
        private bool subscribed;
        private bool initialized;

        public void Initialize(Animator targetAnimator, HuluLarenP1 targetController)
        {
            Unsubscribe();
            animator = targetAnimator;
            controller = targetController;
            Subscribe();
            observedFalls = controller != null ? controller.Falls : 0;
            ResetAnimatorState();
            initialized = true;
        }

        void Awake()
        {
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        void Start()
        {
            if (!initialized && animator != null)
            {
                Subscribe();
                observedFalls = controller != null ? controller.Falls : 0;
                ResetAnimatorState();
                initialized = true;
            }
        }

        void OnEnable()
        {
            Subscribe();
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void OnDestroy()
        {
            Unsubscribe();
        }

        void LateUpdate()
        {
            if (animator == null || controller == null) return;
            animator.applyRootMotion = false;

            if (controller.Falls != observedFalls)
            {
                observedFalls = controller.Falls;
                ResetAnimatorState();
                return;
            }

            float targetSpeed = controller.HorizontalSpeed;
            if (targetSpeed < 0.01f && controller.IsGrounded)
            {
                float currentSpeed = animator.GetFloat(SpeedHash);
                if (currentSpeed < 0.02f)
                    animator.SetFloat(SpeedHash, 0f);
                else
                    animator.SetFloat(SpeedHash, 0f, 0.08f, Time.deltaTime);
            }
            else
            {
                animator.SetFloat(SpeedHash, targetSpeed, 0.08f, Time.deltaTime);
            }

            animator.SetFloat(VerticalSpeedHash, controller.VerticalVelocity);
            animator.SetBool(GroundedHash, controller.IsGrounded);
            if (controller.JumpedThisFrame) animator.SetTrigger(JumpHash);
            if (controller.JustLanded) animator.SetTrigger(LandedHash);
        }

        public void ResetAnimatorState()
        {
            if (animator == null) return;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.SetFloat(SpeedHash, 0f);
            animator.SetFloat(VerticalSpeedHash, 0f);
            animator.SetBool(GroundedHash, true);
            animator.ResetTrigger(JumpHash);
            animator.ResetTrigger(LandedHash);
            if (animator.HasState(0, LocomotionStateHash))
                animator.Play(LocomotionStateHash, 0, 0f);
            animator.Update(0f);
        }

        private void HandleRespawned()
        {
            if (controller != null)
                observedFalls = controller.Falls;
            ResetAnimatorState();
        }

        private void Subscribe()
        {
            if (subscribed || controller == null) return;
            controller.OnRespawned += HandleRespawned;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || controller == null) return;
            controller.OnRespawned -= HandleRespawned;
            subscribed = false;
        }
    }
}
