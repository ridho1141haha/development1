using Raveldis.P1.Feedback;
using Raveldis.P1.Traversal;
using UnityEngine;

namespace Raveldis.P1.UI
{
    /// <summary>
    /// Penghubung baca-saja dari CrossingTracker ke NotificationManager & FX.
    /// UI tidak pernah menentukan apakah lintasan berhasil atau gagal.
    /// </summary>
    public sealed class TraversalFeedbackUI
    {
        private readonly NotificationManager notifications;
        private readonly LandingFeedback landingFx;
        private readonly DiscoveryFeedback discoveryFx;

        public int DiscoveryEvents { get; private set; }
        public int IncompleteEvents { get; private set; }
        public int BridgeEvents { get; private set; }
        public int ProofLostEvents { get; private set; }

        public TraversalFeedbackUI(
            NotificationManager notifications,
            LandingFeedback landingFx,
            DiscoveryFeedback discoveryFx)
        {
            this.notifications = notifications;
            this.landingFx = landingFx;
            this.discoveryFx = discoveryFx;
        }

        public void EvaluateCrossing(CrossingTracker tracker, Vector3 playerPosition, bool justLanded, float preLandVerticalVelocity)
        {
            if (tracker == null) return;

            // Efek pendaratan fisik hanya pada transisi JustLanded (tidak spam saat idle)
            if (justLanded)
            {
                bool onStone = tracker.LastSupportSurface == "Stone";
                landingFx?.OnLand(playerPosition, preLandVerticalVelocity, onStone);
            }

            if (tracker.JustCrossed)
            {
                if (tracker.CrossedWithProof)
                {
                    DiscoveryEvents++;
                    string msg = tracker.BothDirectionsVerified
                        ? "Lintasan dua arah terverifikasi."
                        : "Lintasan baru berhasil dibuktikan.";
                    notifications?.Enqueue(msg, NotificationCategory.Discovery, FeedbackAccent.Discovery, 3.2f);
                    discoveryFx?.OnDiscovery(playerPosition);
                }
                else if (tracker.CrossedViaBridge)
                {
                    BridgeEvents++;
                    notifications?.Enqueue("Menyeberang melalui jembatan.", NotificationCategory.Environment, FeedbackAccent.Neutral, 2.4f);
                }
                else
                {
                    IncompleteEvents++;
                    notifications?.Enqueue("Jejak lintasan belum lengkap.", NotificationCategory.Failure, FeedbackAccent.Warning, 2.8f);
                }
            }
            else if (tracker.JustEnteredStone)
            {
                notifications?.Enqueue("Pijakan batu tercatat.", NotificationCategory.Environment, FeedbackAccent.Success, 1.4f);
            }
        }

        public void OnWaterFallAndRespawn(bool hadPartialProof, string customMessage = null)
        {
            ProofLostEvents++;
            notifications?.ClearExpiredForRespawn();
            string msg = !string.IsNullOrEmpty(customMessage)
                ? customMessage
                : hadPartialProof
                    ? "Jejak lintasan terputus."
                    : "Terjatuh ke sungai.";
            notifications?.Enqueue(msg, NotificationCategory.Failure, FeedbackAccent.Warning, 2.6f);
        }

        public void OnOutOfBoundsRespawn(bool hadPartialProof)
        {
            if (hadPartialProof) ProofLostEvents++;
            notifications?.ClearExpiredForRespawn();
            string msg = hadPartialProof
                ? "Keluar batas wilayah. Jejak lintasan terputus."
                : "Keluar batas wilayah. Kembali ke posisi aman.";
            notifications?.Enqueue(msg, NotificationCategory.Failure, FeedbackAccent.Warning, 2.6f);
        }
    }
}
