using UnityEngine;

namespace Raveldis.P1.Traversal
{
    /// <summary>
    /// Melacak pijakan (batu, pulau, jembatan) dan bukti penyeberangan antar sisi selatan/utara.
    /// </summary>
    public sealed class CrossingTracker
    {
        public bool Stone { get; private set; }
        public bool Island { get; private set; }
        public bool Bridge { get; private set; }
        public bool IsNorth { get; private set; }
        public string ResultMessage { get; private set; } = "Gerbang Gandum";

        public void SetSide(bool north) => IsNorth = north;

        public void ClearTrace(string message)
        {
            Stone = false;
            Island = false;
            Bridge = false;
            ResultMessage = message;
        }

        public void EvaluateGround(bool isGrounded, Vector3 playerPosition)
        {
            if (!isGrounded) return;
            if (!Physics.Raycast(playerPosition + Vector3.up * 0.25f, Vector3.down, out var hit, 0.5f))
                return;

            string surface = hit.collider.name;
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
