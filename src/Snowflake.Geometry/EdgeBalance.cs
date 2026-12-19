namespace Snowflake.Geometry;

/// <summary>
/// Pairs directed edges with their reverses. In a closed, consistently wound surface every
/// edge a→b is cancelled by a neighbor's b→a, so whatever is left over is an open boundary.
/// </summary>
internal sealed class EdgeBalance
{
    private readonly Dictionary<(int A, int B), int> _open = [];

    /// <summary>Number of unmatched directed edges, counting repeats.</summary>
    public int Count { get; private set; }

    public void Add(int a, int b)
    {
        var reverse = (b, a);
        if (_open.TryGetValue(reverse, out int reverseCount))
        {
            if (reverseCount == 1)
                _open.Remove(reverse);
            else
                _open[reverse] = reverseCount - 1;
            Count--;
            return;
        }

        _open.TryGetValue((a, b), out int forward);
        _open[(a, b)] = forward + 1;
        Count++;
    }

    /// <summary>Every unmatched edge, repeated as many times as it is unmatched.</summary>
    public IEnumerable<(int A, int B)> Unmatched()
    {
        foreach (var (edge, copies) in _open)
        {
            for (int i = 0; i < copies; i++)
                yield return edge;
        }
    }
}
