using UnityEngine;

namespace Raveldis.P1.Cam
{
    /// <summary>
    /// Kamera eksplorasi third-person P1.1-006 (CAM-1..CAM-6):
    /// - Smoothing horizontal & vertikal terpisah dan konsisten antar-FPS (damping eksponensial).
    /// - Free orbit 360 derajat tanpa memaksa rotasi karakter saat idle.
    /// - Kolisi SphereCast + OverlapSphere dengan pull-in instan dan pemulihan halus.
    /// - Redaman vertikal saat melompat & mendarat, plus reset instan saat respawn.
    /// - Zoom (mouse wheel & pinch mobile) tanpa mengganggu kontrol gerak/lompat.
    /// </summary>
    public sealed class ThirdPersonCamera
    {
        private readonly Camera view;
        private readonly CameraSettings settings;
        private readonly CameraCollisionSolver collisionSolver = new CameraCollisionSolver();
        private readonly Transform ignoredRoot;

        private Vector3 smoothedPivot;
        private float groundedAnchorY;
        private float currentDistance;
        private float targetDistance;
        private float shoulderOffset;
        private bool initialized;
        private float landingBlendTimer;

        public Camera ViewCamera => view;
        public CameraSettings Settings => settings;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float TargetDistance => targetDistance;
        public float CurrentDistance => currentDistance;
        public float ShoulderOffset => shoulderOffset;
        public Vector3 SmoothedPivot => smoothedPivot;
        public bool IsObstructed { get; private set; }

        public ThirdPersonCamera(Camera view, CameraSettings settings = null, Transform ignoredRoot = null)
        {
            this.view = view;
            this.settings = settings ?? new CameraSettings();
            this.ignoredRoot = ignoredRoot;

            Yaw = 0f;
            Pitch = Mathf.Clamp(this.settings.DefaultPitch, this.settings.MinPitch, this.settings.MaxPitch);
            targetDistance = Mathf.Clamp(this.settings.DefaultDistance, this.settings.MinZoom, this.settings.MaxZoom);
            currentDistance = targetDistance;

            ApplyCameraLens();
        }

        public void ApplyProfile(CameraProfileType profile)
        {
            settings.ApplyProfile(profile);
            Pitch = Mathf.Clamp(Pitch, settings.MinPitch, settings.MaxPitch);
            targetDistance = Mathf.Clamp(targetDistance, settings.MinZoom, settings.MaxZoom);
            ApplyCameraLens();
        }

        public void ApplyCameraLens()
        {
            if (view == null) return;
            view.fieldOfView = settings.FieldOfView;
            view.nearClipPlane = settings.NearClipPlane;
        }

        public void ApplyLook(Vector2 look)
        {
            if (look.sqrMagnitude <= 0f) return;
            Yaw += look.x;
            Pitch = Mathf.Clamp(Pitch - look.y, settings.MinPitch, settings.MaxPitch);
        }

        public void ApplyZoom(float zoomDelta)
        {
            if (Mathf.Abs(zoomDelta) <= 0.00001f) return;
            // zoomDelta > 0 = zoom in (memperpendek jarak), zoomDelta < 0 = zoom out
            targetDistance = Mathf.Clamp(targetDistance - zoomDelta, settings.MinZoom, settings.MaxZoom);
        }

        public void SetOrientation(float yaw, float pitch, float distance = -1f)
        {
            Yaw = yaw;
            Pitch = Mathf.Clamp(pitch, settings.MinPitch, settings.MaxPitch);
            if (distance > 0f)
            {
                targetDistance = Mathf.Clamp(distance, settings.MinZoom, settings.MaxZoom);
                currentDistance = targetDistance;
            }
        }

        public void SetOrientationForTest(float yaw, float pitch, float distance = -1f)
        {
            SetOrientation(yaw, pitch, distance);
        }

        public void SetShoulderOffset(float offset)
        {
            shoulderOffset = offset;
        }

        public void SnapToTarget(Vector3 playerPosition)
        {
            Vector3 desiredPivot = GetTargetPivot(playerPosition);
            smoothedPivot = desiredPivot;
            groundedAnchorY = desiredPivot.y;
            currentDistance = targetDistance;
            landingBlendTimer = 0f;
            initialized = true;
            ApplyTransformImmediate(smoothedPivot, currentDistance);
        }

        private Vector3 GetTargetPivot(Vector3 playerPosition)
        {
            Vector3 pivot = playerPosition + Vector3.up * settings.PivotHeight;
            if (Mathf.Abs(shoulderOffset) > 0.0001f)
                pivot += Quaternion.Euler(0f, Yaw, 0f) * Vector3.right * shoulderOffset;
            return pivot;
        }

        public void StepTransform(Vector3 playerPosition, bool isGrounded, bool justLanded, float dt)
        {
            if (view == null) return;
            ApplyCameraLens();

            Vector3 targetPivot = GetTargetPivot(playerPosition);
            if (!initialized || dt <= 0f)
            {
                SnapToTarget(playerPosition);
                return;
            }

            if (justLanded)
            {
                landingBlendTimer = Mathf.Max(0.12f, settings.VerticalSmoothing * 1.5f);
            }
            else if (landingBlendTimer > 0f)
            {
                landingBlendTimer = Mathf.Max(0f, landingBlendTimer - dt);
            }

            // CAM-1: Smoothing horizontal independen terhadap FPS
            float horizAlpha = ComputeExpAlpha(settings.FollowSmoothing, dt);
            float nextX = Mathf.Lerp(smoothedPivot.x, targetPivot.x, horizAlpha);
            float nextZ = Mathf.Lerp(smoothedPivot.z, targetPivot.z, horizAlpha);

            // Hindari micro-jitter saat berhenti di tempat
            if (Mathf.Abs(targetPivot.x - nextX) < 0.0004f) nextX = targetPivot.x;
            if (Mathf.Abs(targetPivot.z - nextZ) < 0.0004f) nextZ = targetPivot.z;

            // CAM-4: Redaman vertikal saat melompat & mendarat
            float desiredY;
            float vertTau = settings.VerticalSmoothing;
            if (isGrounded)
            {
                groundedAnchorY = targetPivot.y;
                desiredY = targetPivot.y;
                if (landingBlendTimer > 0f)
                    vertTau *= settings.LandingVerticalSmoothingMultiplier;
            }
            else
            {
                float deltaFromGround = targetPivot.y - groundedAnchorY;
                if (deltaFromGround > 0f)
                {
                    // Kurangi gerakan vertikal kamera ke atas saat lompat, tetap jaga karakter & batu terlihat
                    float excess = Mathf.Max(0f, deltaFromGround - settings.JumpVerticalDeadband);
                    desiredY = groundedAnchorY + excess * 0.45f;
                }
                else
                {
                    // Saat jatuh di bawah elevasi awal, ikuti lebih responsif agar pendaratan selalu terlihat
                    desiredY = targetPivot.y;
                }
                vertTau *= settings.JumpAirVerticalSmoothingMultiplier;
            }

            float vertAlpha = ComputeExpAlpha(vertTau, dt);
            float nextY = Mathf.Lerp(smoothedPivot.y, desiredY, vertAlpha);
            if (Mathf.Abs(desiredY - nextY) < 0.0004f) nextY = desiredY;

            smoothedPivot = new Vector3(nextX, nextY, nextZ);

            // CAM-3: Kolisi SphereCast + OverlapSphere
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 back = rot * Vector3.back;
            CameraCollisionResult col = collisionSolver.Resolve(smoothedPivot, back, targetDistance, settings, ignoredRoot);
            IsObstructed = col.IsObstructed;

            if (col.SafeDistance < currentDistance)
            {
                // Pull-in instan agar kamera tidak pernah menembus dinding
                currentDistance = col.SafeDistance;
            }
            else
            {
                // Pemulihan halus saat penghalang hilang (CAM-3)
                float recAlpha = ComputeExpAlpha(settings.CollisionRecovery, dt);
                currentDistance = Mathf.Lerp(currentDistance, col.SafeDistance, recAlpha);
                if (Mathf.Abs(col.SafeDistance - currentDistance) < 0.0008f)
                    currentDistance = col.SafeDistance;
            }

            view.transform.SetPositionAndRotation(smoothedPivot + back * currentDistance, rot);
        }

        private void ApplyTransformImmediate(Vector3 pivot, float distance)
        {
            if (view == null) return;
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 back = rot * Vector3.back;
            CameraCollisionResult col = collisionSolver.Resolve(pivot, back, distance, settings, ignoredRoot);
            IsObstructed = col.IsObstructed;
            currentDistance = col.SafeDistance;
            view.transform.SetPositionAndRotation(pivot + back * currentDistance, rot);
        }

        private static float ComputeExpAlpha(float smoothingSeconds, float dt)
        {
            if (smoothingSeconds <= 0.0001f) return 1f;
            return 1f - Mathf.Exp(-dt / smoothingSeconds);
        }
    }
}
