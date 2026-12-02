using System;
using System.Collections;
using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace H2V.AudioManager
{
    public interface IIndexSelector
    {
        int GetNextIndex(IList list, int currentIndex);
    }

    [Serializable]
    /// <summary>
    ///  Randomly select index infinitely
    /// </summary>
    public class RandomSelector : IIndexSelector
    {
        public int GetNextIndex(IList list, int _)
        {
            if (list.Count == 0) return -1;
            return Random.Range(0, list.Count);
        }
    }

    [Serializable]
    /// <summary>
    ///  Select next index and stop when reach end
    /// </summary>
    public class SequentialSelector : IIndexSelector
    {
        public int GetNextIndex(IList list, int currentIndex)
        {
            if (list.Count == 0) return -1;
            if (currentIndex >= list.Count - 1) return -1;
            return (currentIndex + 1) % list.Count;
        }
    }

    [Serializable]
    /// <summary>
    ///  Select next index and repeat when reach end
    /// </summary>
    public class SequentialRepeatSelector : IIndexSelector
    {
        public int GetNextIndex(IList list, int currentIndex)
        {
            if (list.Count == 0) return -1;
            return (currentIndex + 1) % list.Count;
        }
    }

    [Serializable]
    /// <summary>
    ///  Randomly select index once
    /// </summary>
    public class RandomOnceSelector : IIndexSelector
    {
        public int GetNextIndex(IList list, int currentIndex)
        {
            if (list.Count == 0) return -1;
            if (currentIndex != -1) return -1;
            return Random.Range(0, list.Count);
        }
    }

    [Serializable]
    /// <summary>
    ///  Randomly select index without same as current index
    /// </summary>
    public class RandomNoRepeatSelector : IIndexSelector
    {
        public int GetNextIndex(IList list, int currentIndex)
        {
            if (list.Count == 0 || list.Count == 1) return -1;
            var indexes = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                if (i != currentIndex) indexes.Add(i);
            }
            return indexes[Random.Range(0, indexes.Count)];
        }
    }

    [Serializable]
    /// <summary>
    ///  Randomly select index once per play, never the index the previous play picked
    /// </summary>
    /// <remarks>
    /// The selector only sees the index of the current play (-1 at its start), so the last pick is
    /// kept on this instance, which the cue asset owns and every play shares.
    /// </remarks>
    public class RandomOnceNoRepeatSelector : IIndexSelector
    {
        [NonSerialized] private int _lastPicked = -1;

        public int GetNextIndex(IList list, int currentIndex)
        {
            if (list.Count == 0) return -1;
            if (currentIndex != -1) return -1;

            _lastPicked = PickExcluding(list.Count, _lastPicked);
            return _lastPicked;
        }

        private static int PickExcluding(int count, int excluded)
        {
            if (count == 1 || excluded < 0 || excluded >= count) return Random.Range(0, count);

            int picked = Random.Range(0, count - 1);
            return picked >= excluded ? picked + 1 : picked;
        }
    }
}
