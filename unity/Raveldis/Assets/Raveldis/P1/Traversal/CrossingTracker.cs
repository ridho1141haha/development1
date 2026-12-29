using UnityEngine;

namespace Raveldis.P1.Traversal
{
    /// <summary>
    /// Melacak pijakan permukaan sah (normal atas >= minSupportNormalY, tidak sedang naik)
    /// dan bukti penyeberangan antar sisi selatan/utara.
    /// P2A.3 hardening: proteksi koridor jembatan (termasuk airborne &amp; slow-frame swept segment),
    /// penolakan RopeRoute, anti-jitter berbasis latch/sequence tanpa Time.frameCount,
    /// serta pemulihan bukti pribadi secara senyap (RestorePersonalProof).
    /// </summary>
    public sealed class CrossingTracker
    {
        public const float DefaultBridgeCharacterRadius = 0.32f;
        public const float DefaultBridgePhysicsTolerance = 0.18f;
        public const float DefaultRiverHalfLengthZ = 5.0f;
        private const float BankMouthExclusionMarginZ = 0.15f;

        private Bounds bridgeCorridorBounds;
        private Vector3 previousPosition;
        private bool hasPreviousSample;
        private bool hasOriginBank = true;
        private bool clearedProofOnTeleport;

        public bool Stone { get; private set; }
        public bool Island { get; private set; }
        public bool Bridge { get; private set; }
        public bool RopeRoute { get; private set; }
        public bool AttemptInvalidated { get; private set; }
        public bool HasOriginBank => hasOriginBank;
        public bool HasActiveAttempt => Stone || Island || Bridge || RopeRoute || AttemptInvalidated;
        public bool IsNorth { get; private set; }
        public bool VerifiedNorth { get; private set; }
        public bool VerifiedSouth { get; private set; }
        public bool BothDirectionsVerified => VerifiedNorth && VerifiedSouth;
        public int CrossingSequence { get; private set; }
        public Bounds BridgeCorridorBounds => bridgeCorridorBounds;

        public string LastSupportSurface { get; private set; } = string.Empty;
        public float LastSupportNormalY { get; private set; }
        public Vector3 LastSupportPoint { get; private set; }
        public string ResultMessage { get; private set; } = "Gerbang Gandum";

        // Event baca-saja per frame untuk HUD & Feedback (UI tidak memutuskan keberhasilan lintasan)
        public bool JustCrossed { get; private set; }
        public bool CrossedWithProof { get; private set; }
        public bool CrossedViaBridge { get; private set; }
        public bool CrossedViaRopeRoute { get; private set; }
        public bool CrossedToNorth { get; private set; }
        public bool JustEnteredStone { get; private set; }
        public bool JustEnteredIsland { get; private set; }
        public bool JustLostProof { get; private set; }

        public CrossingTracker()
        {
            // Default corridor dari geometri GrayboxWorld Bridge: center (-7, 0, 0), size (2.6, 0.12, 10.4)
            ConfigureBridgeCorridor(
                new Bounds(new Vector3(-7f, 0f, 0f), new Vector3(2.6f, 0.12f, 10.4f)),
                DefaultBridgeCharacterRadius,
                DefaultBridgePhysicsTolerance,
                DefaultRiverHalfLengthZ);
        }

        public void ConfigureBridgeCorridor(
            Bounds bridgeBounds,
            float characterRadius = DefaultBridgeCharacterRadius,
            float physicsTolerance = DefaultBridgePhysicsTolerance,
            float riverHalfLengthZ = DefaultRiverHalfLengthZ)
        {
            float marginX = Mathf.Max(0f, characterRadius) + Mathf.Max(0f, physicsTolerance);
            float safeRiverHalfZ = Mathf.Max(0.25f, riverHalfLengthZ - BankMouthExclusionMarginZ);
            float minX = bridgeBounds.min.x - marginX;
            float maxX = bridgeBounds.max.x + marginX;
            float minZ = Mathf.Max(bridgeBounds.min.z, -safeRiverHalfZ);
            float maxZ = Mathf.Min(bridgeBounds.max.z, safeRiverHalfZ);
            if (minZ > maxZ)
            {
                minZ = -safeRiverHalfZ;
                maxZ = safeRiverHalfZ;
            }

            float minY = bridgeBounds.min.y - 0.50f;
            float maxY = bridgeBounds.max.y + 6.0f;

            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(minX, minY, minZ), new Vector3(maxX, maxY, maxZ));
            bridgeCorridorBounds = bounds;
        }

        public void SetSide(bool north)
        {
            IsNorth = north;
            hasOriginBank = true;
        }

        /// <summary>
        /// Memberi tahu tracker bahwa posisi pemain berpindah melalui teleport/respawn
        /// sehingga perpindahan diskontinu tidak dihitung sebagai lintasan, swept corridor,
        /// maupun mempertahankan percobaan aktif yang tidak valid.
        /// </summary>
        public void NotifyTeleportOrRespawn(Vector3 newPosition, bool clearActiveAttempt = true)
        {
            previousPosition = newPosition;
            hasPreviousSample = false;
            if (clearActiveAttempt)
            {
                clearedProofOnTeleport = Stone || Island;
                ResetAttemptFlagsOnly();
            }
        }

        /// <summary>
        /// Membersihkan percobaan aktif dan event frame secara senyap (tanpa memicu JustLostProof),
        /// digunakan saat pergantian profil QA atau inisialisasi sesi.
        /// </summary>
        public void ResetActiveAttemptSilent()
        {
            clearedProofOnTeleport = false;
            ResetAttemptFlagsOnly();
            ResetFrameEvents();
            hasPreviousSample = false;
            LastSupportSurface = string.Empty;
            LastSupportNormalY = 0f;
        }

        /// <summary>
        /// Memulihkan status bukti pribadi dari session store secara senyap tanpa memicu
        /// notifikasi atau event penyeberangan baru.
        /// </summary>
        public void RestorePersonalProof(bool hasNorthProof, bool hasSouthProof)
        {
            VerifiedNorth = hasNorthProof;
            VerifiedSouth = hasSouthProof;
        }

        public void ResetFrameEvents()
        {
            JustCrossed = false;
            CrossedWithProof = false;
            CrossedViaBridge = false;
            CrossedViaRopeRoute = false;
            JustEnteredStone = false;
            JustEnteredIsland = false;
            JustLostProof = false;
            clearedProofOnTeleport = false;
        }

        public void ClearTrace(string message)
        {
            if (Stone || Island || clearedProofOnTeleport)
                JustLostProof = true;
            clearedProofOnTeleport = false;
            Stone = false;
            Island = false;
            Bridge = false;
            RopeRoute = false;
            AttemptInvalidated = false;
            hasPreviousSample = false;
            ResultMessage = message;
        }

        public void EvaluateGround(bool isGrounded, float verticalVelocity, Vector3 playerPosition, float minSupportNormalY = 0.70f)
        {
            EvaluateGround(isGrounded, verticalVelocity, playerPosition, minSupportNormalY, deltaTime: -1f, maxMoveSpeed: 0f);
        }

        public void EvaluateGround(
            bool isGrounded,
            float verticalVelocity,
            Vector3 playerPosition,
            float minSupportNormalY,
            float deltaTime,
            float maxMoveSpeed)
        {
            ResetFrameEvents();

            // Evaluasi koridor jembatan (termasuk airborne & frame lambat) sebelum early-return grounded
            EvaluateBridgeCorridor(playerPosition, deltaTime, maxMoveSpeed);

            // Hanya catat pijakan sah jika benar-benar menapak (bukan sedang naik atau sekadar menyentuh sisi vertikal)
            if (!isGrounded || verticalVelocity > 0.05f)
            {
                LastSupportSurface = string.Empty;
                LastSupportNormalY = 0f;
                return;
            }

            if (!Physics.Raycast(playerPosition + Vector3.up * 0.25f, Vector3.down, out var hit, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                LastSupportSurface = string.Empty;
                LastSupportNormalY = 0f;
                return;
            }

            EvaluateSupportSurfaceInternal(hit.collider.name, hit.normal.y, hit.point, minSupportNormalY);
        }

        /// <summary>
        /// Overload deterministik untuk pengujian aturan domain tanpa bergantung pada raycast fisika atau Time.frameCount.
        /// </summary>
        public void EvaluateSurfaceSample(
            bool isGrounded,
            float verticalVelocity,
            Vector3 playerPosition,
            string surfaceName,
            float supportNormalY,
            Vector3 supportPoint,
            float minSupportNormalY = 0.70f,
            float deltaTime = -1f,
            float maxMoveSpeed = 0f)
        {
            ResetFrameEvents();
            EvaluateBridgeCorridor(playerPosition, deltaTime, maxMoveSpeed);

            if (!isGrounded || verticalVelocity > 0.05f || string.IsNullOrEmpty(surfaceName))
            {
                LastSupportSurface = string.Empty;
                LastSupportNormalY = 0f;
                return;
            }

            EvaluateSupportSurfaceInternal(surfaceName, supportNormalY, supportPoint, minSupportNormalY);
        }

        private void EvaluateBridgeCorridor(Vector3 playerPosition, float deltaTime, float maxMoveSpeed)
        {
            bool enteredBridgeCorridor = IsPointInBridgeCorridor(playerPosition);
            if (!enteredBridgeCorridor && hasPreviousSample)
            {
                bool allowSwept = true;
                if (deltaTime > 0f && maxMoveSpeed > 0f)
                {
                    // Pemeriksaan displacement berbasis movement settings & dt aktual:
                    // Gerakan normal (termasuk slow frame dengan dt besar) tetap disapu,
                    // sedangkan loncatan teleport diskontinu tidak boleh memicu bridge taint palsu.
                    float dx = playerPosition.x - previousPosition.x;
                    float dz = playerPosition.z - previousPosition.z;
                    float planarDistSq = dx * dx + dz * dz;
                    float maxContinuousDist = Mathf.Max(2.2f, maxMoveSpeed * deltaTime * 2.5f + 1.0f);
                    if (planarDistSq > maxContinuousDist * maxContinuousDist)
                        allowSwept = false;
                }

                if (allowSwept)
                    enteredBridgeCorridor = SegmentIntersectsBridgeCorridorXZ(previousPosition, playerPosition);
            }

            if (enteredBridgeCorridor)
            {
                Bridge = true;
                AttemptInvalidated = true;
            }

            previousPosition = playerPosition;
            hasPreviousSample = true;
        }

        private void EvaluateSupportSurfaceInternal(string surface, float normalY, Vector3 supportPoint, float minSupportNormalY)
        {
            if (normalY < minSupportNormalY)
            {
                LastSupportSurface = string.Empty;
                LastSupportNormalY = normalY;
                return;
            }

            bool wasStone = Stone;
            bool wasIsland = Island;
            LastSupportSurface = surface;
            LastSupportNormalY = normalY;
            LastSupportPoint = supportPoint;

            if (surface == "Stone")
            {
                Stone = true;
            }
            else if (surface == "Island")
            {
                Island = true;
            }
            else if (surface == "Bridge")
            {
                Bridge = true;
                AttemptInvalidated = true;
            }
            else if (surface == "RopeRoute")
            {
                RopeRoute = true;
                AttemptInvalidated = true;
            }

            // Anti-jitter: hanya memicu sekali per percobaan aktif (bukan setiap frame/micro-bounce)
            if (!wasStone && Stone) JustEnteredStone = true;
            if (!wasIsland && Island) JustEnteredIsland = true;

            if (surface == "South" || surface == "North")
            {
                bool next = surface == "North";
                if (!hasOriginBank)
                {
                    IsNorth = next;
                    hasOriginBank = true;
                    ResetAttemptFlagsOnly();
                    return;
                }

                if (next != IsNorth)
                {
                    bool proved = !Bridge && !RopeRoute && !AttemptInvalidated && Stone && Island;
                    bool viaBridge = Bridge;
                    bool viaRope = RopeRoute;

                    CrossingSequence++;
                    JustCrossed = true;
                    CrossedWithProof = proved;
                    CrossedViaBridge = viaBridge;
                    CrossedViaRopeRoute = viaRope;
                    CrossedToNorth = next;

                    if (proved)
                    {
                        if (next) VerifiedNorth = true;
                        else VerifiedSouth = true;
                    }

                    string resultText = viaBridge
                        ? "Jembatan aman. Tanpa bukti batu."
                        : viaRope
                            ? "Jalur tali aman. Tanpa bukti batu."
                            : proved
                                ? "Lintasan terbukti ke " + (next ? "utara" : "selatan")
                                : !Island
                                    ? "Belum menginjak pulau."
                                    : "Belum menginjak batu.";

                    ClearTrace(resultText);
                    // Tetap simpan posisi pendaratan terbaru setelah ClearTrace agar transisi keluar bank berikutnya akurat
                    hasPreviousSample = true;
                    IsNorth = next;
                }
                else
                {
                    // Kembali mendarat di tepi asal: reset percobaan aktif, pertahankan bukti pribadi yang sudah diraih
                    ResetAttemptFlagsOnly();
                    IsNorth = next;
                }
            }
        }

        private void ResetAttemptFlagsOnly()
        {
            Stone = false;
            Island = false;
            Bridge = false;
            RopeRoute = false;
            AttemptInvalidated = false;
        }

        public bool IsPointInBridgeCorridor(Vector3 pos)
        {
            Vector3 min = bridgeCorridorBounds.min;
            Vector3 max = bridgeCorridorBounds.max;
            return pos.x >= min.x && pos.x <= max.x
                && pos.z >= min.z && pos.z <= max.z
                && pos.y >= min.y && pos.y <= max.y;
        }

        /// <summary>
        /// Uji perpotongan segmen XZ (slab method) terhadap AABB koridor jembatan
        /// untuk menangkap frame lambat yang melompati batas koridor dalam satu langkah.
        /// </summary>
        public bool SegmentIntersectsBridgeCorridorXZ(Vector3 a, Vector3 b)
        {
            Vector3 min = bridgeCorridorBounds.min;
            Vector3 max = bridgeCorridorBounds.max;

            // Pastikan rentang Y juga berada di atas/dalam koridor jembatan
            if (Mathf.Max(a.y, b.y) < min.y || Mathf.Min(a.y, b.y) > max.y)
                return false;

            float tMin = 0f;
            float tMax = 1f;

            if (!ClipAxis(a.x, b.x - a.x, min.x, max.x, ref tMin, ref tMax))
                return false;
            if (!ClipAxis(a.z, b.z - a.z, min.z, max.z, ref tMin, ref tMax))
                return false;

            return tMax >= tMin;
        }

        private static bool ClipAxis(float start, float delta, float minVal, float maxVal, ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(delta) < 1e-6f)
                return start >= minVal && start <= maxVal;

            float inv = 1f / delta;
            float t1 = (minVal - start) * inv;
            float t2 = (maxVal - start) * inv;
            if (t1 > t2)
            {
                float tmp = t1;
                t1 = t2;
                t2 = tmp;
            }

            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            return tMin <= tMax;
        }
    }
}
