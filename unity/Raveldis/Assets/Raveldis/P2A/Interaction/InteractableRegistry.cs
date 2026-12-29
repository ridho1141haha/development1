using System;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Registry target interaksi pra-alokasi (zero per-frame heap allocation).
    /// Mencegah registrasi duplikat berdasarkan referensi maupun TargetId dan aman terhadap objek Unity yang dihancurkan.
    /// </summary>
    public sealed class InteractableRegistry
    {
        public const int DefaultCapacity = 32;

        private readonly IInteractableTarget[] items;
        private int count;

        public int Count => count;
        public int Capacity => items.Length;

        public InteractableRegistry(int capacity = DefaultCapacity)
        {
            int safeCapacity = capacity > 0 ? capacity : DefaultCapacity;
            items = new IInteractableTarget[safeCapacity];
            count = 0;
        }

        public static bool IsTargetAlive(IInteractableTarget target)
        {
            if (target == null)
                return false;

            if (target is UnityEngine.Object unityObj && unityObj == null)
                return false;

            return true;
        }

        public IInteractableTarget GetAt(int index)
        {
            if ((uint)index >= (uint)count)
                return null;
            return items[index];
        }

        public bool Register(IInteractableTarget target)
        {
            if (!IsTargetAlive(target))
                return false;

            string targetId = target.TargetId;
            if (string.IsNullOrWhiteSpace(targetId))
                return false;

            for (int i = 0; i < count; i++)
            {
                IInteractableTarget existing = items[i];
                if (!IsTargetAlive(existing))
                    continue;

                if (ReferenceEquals(existing, target) ||
                    string.Equals(existing.TargetId, targetId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            if (count >= items.Length)
            {
                PruneDestroyed();
                if (count >= items.Length)
                    return false;
            }

            items[count++] = target;
            return true;
        }

        public bool Unregister(IInteractableTarget target)
        {
            if (target == null)
                return false;

            for (int i = 0; i < count; i++)
            {
                if (ReferenceEquals(items[i], target))
                {
                    RemoveAt(i);
                    return true;
                }
            }

            if (IsTargetAlive(target))
            {
                string targetId = target.TargetId;
                if (!string.IsNullOrWhiteSpace(targetId))
                    return UnregisterById(targetId);
            }

            return false;
        }

        public bool UnregisterById(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
                return false;

            for (int i = 0; i < count; i++)
            {
                IInteractableTarget existing = items[i];
                if (!IsTargetAlive(existing))
                    continue;

                if (string.Equals(existing.TargetId, targetId, StringComparison.Ordinal))
                {
                    RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        public bool Contains(IInteractableTarget target)
        {
            if (!IsTargetAlive(target))
                return false;

            for (int i = 0; i < count; i++)
            {
                if (ReferenceEquals(items[i], target))
                    return true;
            }

            return false;
        }

        public bool ContainsId(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
                return false;

            for (int i = 0; i < count; i++)
            {
                IInteractableTarget existing = items[i];
                if (!IsTargetAlive(existing))
                    continue;

                if (string.Equals(existing.TargetId, targetId, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public int PruneDestroyed()
        {
            int removed = 0;
            int writeIdx = 0;

            for (int readIdx = 0; readIdx < count; readIdx++)
            {
                IInteractableTarget current = items[readIdx];
                if (IsTargetAlive(current))
                {
                    if (writeIdx != readIdx)
                        items[writeIdx] = current;
                    writeIdx++;
                }
                else
                {
                    removed++;
                }
            }

            for (int i = writeIdx; i < count; i++)
                items[i] = null;

            count = writeIdx;
            return removed;
        }

        public void Clear()
        {
            for (int i = 0; i < count; i++)
                items[i] = null;
            count = 0;
        }

        private void RemoveAt(int index)
        {
            int last = count - 1;
            for (int i = index; i < last; i++)
                items[i] = items[i + 1];
            items[last] = null;
            count = last;
        }
    }
}
