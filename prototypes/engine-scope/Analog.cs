namespace ChipContract.Engine;
// One group: chip output (volts behind ohms) -- net 0 -- resistor -- net 1 -- LED (threshold+ohms) -- ground. General nodal matrix, LU, regimes by iteration.
public sealed class Analog(int nodes, bool transient, double farads = 15e-12)
{
    readonly int n = nodes; readonly double[] g = new double[nodes * nodes], b = new double[nodes], v = new double[nodes], x = new double[nodes], old = new double[nodes], t1 = new double[nodes];
    readonly List<(int a, int b, double g)> res = []; readonly List<(int a, int k, double volts, double g)> leds = []; bool[] on = [];
    int src; double srcG, srcV; public long Solves, Steps, Edges;
    (int a, int b, double g)[] R = []; (int a, int k, double volts, double g)[] L = [];
    public Analog Build(double outOhms, int node, (int, int, double)[] r, (int, int, double, double)[] l) { src = node; srcG = 1 / outOhms; R = [.. r.Select(q => (q.Item1, q.Item2, 1 / q.Item3))]; L = [.. l.Select(q => (q.Item1, q.Item2, q.Item3, 1 / q.Item4))]; on = new bool[l.Length]; return this; }
    public double V(int i) => v[i];
    public double LedAmps(int i) => on[i] ? (v[L[i].a] - (L[i].k < 0 ? 0 : v[L[i].k]) - L[i].volts) * L[i].g : 0;
    void Solve(double capG, double[] from, double[] to)
    {
        for (var pass = 0; pass < 20; pass++)
        {
            Solves++; Array.Clear(g); Array.Clear(b);
            for (var i = 0; i < n; i++) { g[i * n + i] = 1e-12 + capG; b[i] = capG * from[i]; }
            g[src * n + src] += srcG; b[src] += srcG * srcV;
            foreach (var (a, c, y) in R) Stamp(a, c, y, 0);
            for (var i = 0; i < L.Length; i++) if (on[i]) Stamp(L[i].a, L[i].k, L[i].g, L[i].volts);
            for (var k = 0; k < n; k++) for (var i = k + 1; i < n; i++) { var f = g[i * n + k] / g[k * n + k]; if (f == 0) continue; for (var j = k; j < n; j++) g[i * n + j] -= f * g[k * n + j]; b[i] -= f * b[k]; }
            for (var i = n - 1; i >= 0; i--) { var s = b[i]; for (var j = i + 1; j < n; j++) s -= g[i * n + j] * to[j]; to[i] = s / g[i * n + i]; }
            var same = true;
            for (var i = 0; i < L.Length; i++) { var d = to[L[i].a] - (L[i].k < 0 ? 0 : to[L[i].k]); var now = d > L[i].volts; if (now != on[i]) { on[i] = now; same = false; } }
            if (same) return;
        }
    }
    void Stamp(int a, int c, double y, double volts) { if (a >= 0) { g[a * n + a] += y; b[a] += y * volts; if (c >= 0) { g[a * n + c] -= y; g[c * n + a] -= y; } } if (c >= 0) { g[c * n + c] += y; b[c] -= y * volts; } }
    public void Drive(double volts)
    {
        Edges++; srcV = volts;
        if (!transient) { Solve(0, v, v0); Array.Copy(v0, v, n); return; }
        // backward Euler with step doubling, 10 mV, until settled (under 1 mV of the final value)
        Solve(0, v, final); double h = 0.05e-9;
        for (var s = 0; s < 10000; s++)
        {
            Steps++;
            Solve(farads / h, v, x); Solve(2 * farads / h, v, t1); Solve(2 * farads / h, t1, old);
            double err = 0, far = 0; for (var i = 0; i < n; i++) { err = Math.Max(err, Math.Abs(x[i] - old[i])); }
            if (err > 0.010) { h *= 0.5; continue; }
            for (var i = 0; i < n; i++) { v[i] = 2 * old[i] - x[i]; far = Math.Max(far, Math.Abs(v[i] - final[i])); }
            if (far < 0.001) break; if (err < 0.004) h *= 1.6;
        }
    }
    readonly double[] v0 = new double[nodes], final = new double[nodes];
}
