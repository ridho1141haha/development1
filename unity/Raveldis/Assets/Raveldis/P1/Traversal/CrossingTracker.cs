using UnityEngine;

namespace Raveldis.P1.Traversal
{
    /// <summary>
    /// Melacak pijakan permukaan sah (normal atas >= minSupportNormalY, tidak sedang naik)
    /// dan bukti penyeberangan antar sisi selatan/utara.
    /// </summary>
    public sealed class CrossingTracker
    {
        public bool Stone { get; private set; }
        public bool Island { get; private set; }
        public bool Bridge { get; private set; }
        public bool IsNorth { get; private set; }
        public bool VerifiedNorth { get; private set; }
        public bool VerifiedSouth { get; private set; }
        public bool BothDirectionsVerified => VerifiedNorth && VerifiedSouth;
        public string LastSupportSurface { get; private set; } = string.Empty;
        public float LastSupportNormalY { get; private set; }
        public Vector3 LastSupportPoint { get; private set; }
        public string ResultMessage { get; private set; } = "Gerbang Gandum";

        // Event baca-saja per frame untuk HUD & Feedback (UI tidak memutuskan keberhasilan lintasan)
        public bool JustCrossed { get; private set; }
        public bool CrossedWithProof { get; private set; }
        public bool CrossedViaBridge { get; private set; }
        public bool CrossedToNorth { get; private set; }
        public bool JustEnteredStone { get; private set; }
        public bool JustEnteredIsland { get; private set; }
        public bool JustLostProof { get; private set; }

        public void SetSide(bool north) => IsNorth = north;

        public void ResetFrameEvents()
        {
            JustCrossed = false;
            CrossedWithProof = false;
            CrossedViaBridge = false;
            JustEnteredStone = false;
            JustEnteredIsland = false;
            JustLostProof = false;
        }

        public void ClearTrace(string message)
        {
            if (Stone || Island)
                JustLostProof = true;
            Stone = false;
            Island = false;
            Bridge = false;
            ResultMessage = message;
        }

        public void EvaluateGround(bool isGrounded, float verticalVelocity, Vector3 playerPosition, float minSupportNormalY = 0.70f)
        {
            ResetFrameEvents();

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

            if (hit.normal.y < minSupportNormalY)
            {
                LastSupportSurface = string.Empty;
                LastSupportNormalY = hit.normal.y;
                return;
            }

            string surface = hit.collider.name;
            bool wasStone = Stone;
            bool wasIsland = Island;
            LastSupportSurface = surface;
            LastSupportNormalY = hit.normal.y;
            LastSupportPoint = hit.point;
            Stone |= surface == "Stone";
            Island |= surface == "Island";
            Bridge |= surface == "Bridge";

            if (!wasStone && Stone) JustEnteredStone = true;
            if (!wasIsland && Island) JustEnteredIsland = true;

            if (surface == "South" || surface == "North")
            {
                bool next = surface == "North";
                if (next != IsNorth)
                {
                    bool proved = !Bridge && Stone && Island;
                    JustCrossed = true;
                    CrossedWithProof = proved;
                    CrossedViaBridge = Bridge;
                    CrossedToNorth = next;

                    if (proved)
                    {
                        if (next) VerifiedNorth = true;
                        else VerifiedSouth = true;
                    }

                    ClearTrace(Bridge
                        ? "Jembatan aman. Tanpa bukti batu."
                        : Stone && Island
                            ? "Lintasan terbukti ke " + (next ? "utara" : "selatan")
                            : !Island
                                ? "Belum menginjak pulau."
                                : "Belum menginjak batu.");
                }
                else
                {
                    Stone = false;
                    Island = false;
                    Bridge = false;
                }
                IsNorth = next;
            }
        }
    }
}
