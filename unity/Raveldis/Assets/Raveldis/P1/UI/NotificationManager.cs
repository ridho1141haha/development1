using System.Collections.Generic;
using UnityEngine;

namespace Raveldis.P1.UI
{
    public enum NotificationCategory
    {
        Failure = 1,      // Prioritas tertinggi: kegagalan & pemulihan penting
        Discovery = 2,    // Penemuan & verifikasi lintasan
        Environment = 3,  // Informasi lingkungan
        Location = 4      // Nama lokasi (prioritas terendah)
    }

    public struct NotificationItem
    {
        public string Message;
        public NotificationCategory Category;
        public FeedbackAccent Accent;
        public float Duration;
        public float Remaining;

        public int Priority => (int)Category;
    }

    /// <summary>
    /// Manajer notifikasi modular berbasis prioritas:
    /// - Maksimal 2 notifikasi teks simultan.
    /// - Antrean maksimal 6 notifikasi.
    /// - Deduplikasi pesan identik selama 3 detik.
    /// - Notifikasi penemuan tidak hilang karena notifikasi lokasi.
    /// </summary>
    public sealed class NotificationManager
    {
        private readonly HUDSettings settings;
        private readonly List<NotificationItem> visible = new List<NotificationItem>(4);
        private readonly List<NotificationItem> queue = new List<NotificationItem>(8);
        private readonly Dictionary<string, float> lastShownTime = new Dictionary<string, float>(16);

        private float clock;

        public int VisibleCount => visible.Count;
        public int QueuedCount => queue.Count;
        public IReadOnlyList<NotificationItem> Visible => visible;

        public NotificationManager(HUDSettings settings)
        {
            this.settings = settings ?? new HUDSettings();
        }

        public bool Enqueue(string message, NotificationCategory category, FeedbackAccent accent, float duration = -1f)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;

            // Deduplikasi pesan identik selama jendela waktu tertentu (3 detik default)
            if (lastShownTime.TryGetValue(message, out float prevTime) &&
                (clock - prevTime) < settings.DuplicateSuppressionSeconds)
            {
                return false;
            }

            float finalDuration = duration > 0f ? duration : settings.DefaultNotificationDuration;
            var item = new NotificationItem
            {
                Message = message,
                Category = category,
                Accent = accent,
                Duration = finalDuration,
                Remaining = finalDuration
            };

            lastShownTime[message] = clock;

            if (visible.Count < settings.MaxVisibleNotifications)
            {
                InsertVisibleSorted(item);
                return true;
            }

            // Jika prioritas lebih tinggi dari elemen terendah yang tampil, geser ke antrean
            int lowestIdx = FindLowestPriorityIndex(visible);
            if (lowestIdx >= 0 && item.Priority < visible[lowestIdx].Priority)
            {
                var demoted = visible[lowestIdx];
                visible.RemoveAt(lowestIdx);
                InsertVisibleSorted(item);
                // Jangan hilangkan Discovery hanya karena Location
                if (demoted.Category != NotificationCategory.Location || item.Category != NotificationCategory.Location)
                    AddToQueue(demoted);
                return true;
            }

            return AddToQueue(item);
        }

        private bool AddToQueue(NotificationItem item)
        {
            if (queue.Count < settings.MaxQueuedNotifications)
            {
                InsertQueueSorted(item);
                return true;
            }

            int lowestQueueIdx = FindLowestPriorityIndex(queue);
            if (lowestQueueIdx >= 0 && item.Priority < queue[lowestQueueIdx].Priority)
            {
                queue.RemoveAt(lowestQueueIdx);
                InsertQueueSorted(item);
                return true;
            }

            return false;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            clock += dt;

            for (int i = visible.Count - 1; i >= 0; i--)
            {
                var item = visible[i];
                item.Remaining -= dt;
                if (item.Remaining <= 0f)
                    visible.RemoveAt(i);
                else
                    visible[i] = item;
            }

            while (visible.Count < settings.MaxVisibleNotifications && queue.Count > 0)
            {
                var next = queue[0];
                queue.RemoveAt(0);
                InsertVisibleSorted(next);
            }
        }

        public void ClearExpiredForRespawn()
        {
            // Hapus notifikasi lingkungan/lokasi lama saat respawn; pertahankan kegagalan penting
            for (int i = visible.Count - 1; i >= 0; i--)
            {
                if (visible[i].Category == NotificationCategory.Environment ||
                    visible[i].Category == NotificationCategory.Location)
                {
                    visible.RemoveAt(i);
                }
            }
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                if (queue[i].Category == NotificationCategory.Environment ||
                    queue[i].Category == NotificationCategory.Location)
                {
                    queue.RemoveAt(i);
                }
            }
        }

        public void ClearAll()
        {
            visible.Clear();
            queue.Clear();
            lastShownTime.Clear();
        }

        public bool ContainsVisible(string messageSubstring)
        {
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].Message.Contains(messageSubstring))
                    return true;
            }
            return false;
        }

        private void InsertVisibleSorted(NotificationItem item)
        {
            int idx = visible.Count;
            for (int i = 0; i < visible.Count; i++)
            {
                if (item.Priority < visible[i].Priority)
                {
                    idx = i;
                    break;
                }
            }
            visible.Insert(idx, item);
        }

        private void InsertQueueSorted(NotificationItem item)
        {
            int idx = queue.Count;
            for (int i = 0; i < queue.Count; i++)
            {
                if (item.Priority < queue[i].Priority)
                {
                    idx = i;
                    break;
                }
            }
            queue.Insert(idx, item);
        }

        private static int FindLowestPriorityIndex(List<NotificationItem> list)
        {
            int bestIdx = -1;
            int worstPrio = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Priority >= worstPrio)
                {
                    worstPrio = list[i].Priority;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }
    }
}
