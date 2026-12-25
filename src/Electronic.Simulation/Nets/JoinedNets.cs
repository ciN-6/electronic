namespace Electronic.Simulation.Nets;

/// <summary>
/// Makes one of what the nets joined by closed contacts keep while they float: the average of their voltages, from the
/// earliest of their releases, as counted from each ground. Everything is made once.
/// </summary>
internal sealed class JoinedNets
{
    /// <summary>One net as one ground sees it: where its voltage comes from, and the view to set, if the net has one.</summary>
    private readonly record struct Seen(Net Net, View Source, View? Target);

    // By ground, the host's last: it stands in for the grounds a net has no view of.
    private readonly Seen[][] _grounds;
    private readonly double[] _sum;
    private readonly long[] _released;
    private readonly int[] _count;

    public JoinedNets(Net[] nets)
    {
        var joinable = nets.Where(net => net.HasContact).ToArray();
        _grounds =
        [
            .. joinable.SelectMany(net => net.Readers).Select(view => view.Ground).Distinct().Select(ground => joinable
                .Select(net =>
                {
                    var view = net.Readers.FirstOrDefault(view => view.Ground == ground);
                    return new Seen(net, view ?? net.Host, view);
                })
                .ToArray()),
            [.. joinable.Select(net => new Seen(net, net.Host, net.Host))],
        ];
        _sum = new double[nets.Length];
        _released = new long[nets.Length];
        _count = new int[nets.Length];
    }

    /// <summary>To be called once every view is worked out, after the contacts have moved.</summary>
    public void Share()
    {
        for (var g = 0; g < _grounds.Length; g++)
            Share(_grounds[g]);
    }

    private void Share(Seen[] seen)
    {
        for (var i = 0; i < seen.Length; i++)
        {
            var vertex = seen[i].Net.Vertex;
            _sum[vertex] = 0;
            _count[vertex] = 0;
            _released[vertex] = long.MaxValue;
        }
        for (var i = 0; i < seen.Length; i++)
        {
            var (net, source, _) = seen[i];
            if (source.IsHeld) continue;
            _sum[net.Vertex] += source.Volts;
            _count[net.Vertex]++;
            // A net with nothing left to keep was released the longest ago: the joined one keeps nothing either.
            _released[net.Vertex] = Math.Min(_released[net.Vertex], source.ReleasedAt);
        }
        for (var i = 0; i < seen.Length; i++)
        {
            var (net, _, target) = seen[i];
            if (target is null || target.IsHeld) continue;
            target.Volts = View.Snap(_sum[net.Vertex] / _count[net.Vertex]);
            target.ReleasedAt = _released[net.Vertex];
        }
    }
}
