using System.Collections.Generic;

// Pending writes where only the newest value per key matters: dragging a slider queues dozens of values,
// but DDC/CI needs ~50 ms per write, so older values for the same key are replaced instead of queued.
// Keys are served in the order they were first queued. Not thread-safe; the caller locks.
class LatestValueQueue<TKey>
{
    readonly Dictionary<TKey, int> values = new Dictionary<TKey, int>();
    readonly Queue<TKey> order = new Queue<TKey>();

    public int Count { get { return values.Count; } }

    public void Put(TKey key, int value)
    {
        if (!values.ContainsKey(key)) order.Enqueue(key);
        values[key] = value;
    }

    public bool TryTake(out TKey key, out int value)
    {
        if (order.Count == 0)
        {
            key = default(TKey);
            value = 0;
            return false;
        }
        key = order.Dequeue();
        value = values[key];
        values.Remove(key);
        return true;
    }
}
