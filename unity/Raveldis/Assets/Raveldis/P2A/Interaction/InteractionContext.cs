using UnityEngine;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Predikat Line-of-Sight terinjeksi (zero-GC) untuk memisahkan resolver dari Unity Physics.
    /// </summary>
    public delegate bool LineOfSightPredicate(in InteractionContext context, IInteractableTarget target);

    /// <summary>
    /// Konteks evaluasi interaksi satu frame (value type, zero heap allocation).
    /// </summary>
    public readonly struct InteractionContext
    {
        public readonly Vector3 PlayerPosition;
        public readonly Vector3 PlayerForward;
        public readonly Vector3 CameraForward;
        public readonly Transform PlayerRoot;
        public readonly bool IsGrounded;
        public readonly bool IsFalling;
        public readonly bool IsRespawning;
        public readonly double TimeSeconds;

        public bool CanPerformInteraction => IsGrounded && !IsFalling && !IsRespawning;

        public InteractionContext(
            Vector3 playerPosition,
            Vector3 playerForward,
            Vector3 cameraForward,
            bool isGrounded,
            double timeSeconds,
            Transform playerRoot = null,
            bool isFalling = false,
            bool isRespawning = false)
        {
            PlayerPosition = playerPosition;
            PlayerForward = playerForward;
            CameraForward = cameraForward;
            PlayerRoot = playerRoot;
            IsGrounded = isGrounded;
            IsFalling = isFalling;
            IsRespawning = isRespawning;
            TimeSeconds = timeSeconds;
        }
    }

    /// <summary>
    /// Hasil resolusi target interaksi kontekstual satu frame (value type, zero heap allocation).
    /// </summary>
    public readonly struct InteractionResolution
    {
        public static readonly InteractionResolution None = default;

        public readonly IInteractableTarget Target;
        public readonly bool HasTarget;
        public readonly float Distance;
        public readonly float Score;
        public readonly string VerbLabel;
        public readonly string TargetLabel;

        public InteractionResolution(
            IInteractableTarget target,
            float distance,
            float score,
            string verbLabel,
            string targetLabel)
        {
            Target = target;
            HasTarget = target != null;
            Distance = distance;
            Score = score;
            VerbLabel = verbLabel ?? string.Empty;
            TargetLabel = targetLabel ?? string.Empty;
        }
    }
}
