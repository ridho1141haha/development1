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
        public string LastSupportSurface { get; private set; } = string.Empty;
        public string ResultMessage { get; private set; } = "Gerbang Gandum";

        public void SetSide(bool north) => IsNorth = north;

        public void ClearTrace(string message)
        {
            Stone = false;
            Island = false;
            Bridge = false;
            ResultMessage = message;
        }

        public void EvaluateGround(bool isGrounded, float verticalVelocity, Vector3 playerPosition, float minSupportNormalY = 0.70f)
        {
            // Hanya catat pijakan sah jika benar-benar menapak (bukan sedang naik atau sekadar menyentuh sisi vertikal)
            if (!isGrounded || verticalVelocity > 0.05f)
            {
                LastSupportSurface = string.Empty;
                return;
            }

            if (!Physics.Raycast(playerPosition + Vector3.up * 0.25f, Vector3.down, out var hit, 0.5f))
            {
                LastSupportSurface = string.Empty;
                return;
            }

            if (hit.normal.y < minSupportNormalY)
            {
                LastSupportSurface = string.Empty;
                return;
            }

            string surface = hit.collider.name;
            LastSupportSurface = surface;
            Stone |= surface == "Stone";
            Island |= surface == "Island";
            Bridge |= surface == "Bridge";

            if (surface == "South" || surface == "North")
            {
                bool next = surface == "North";
                if (next != IsNorth)
                {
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
