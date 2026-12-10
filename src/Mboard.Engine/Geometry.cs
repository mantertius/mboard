namespace Mboard.Engine;

/// <summary>Ponto em unidades de tecla: x em larguras de tecla, y em alturas de linha.</summary>
public readonly record struct PointD(double X, double Y)
{
    public static PointD operator +(PointD a, PointD b) => new(a.X + b.X, a.Y + b.Y);
    public static PointD operator -(PointD a, PointD b) => new(a.X - b.X, a.Y - b.Y);
    public static PointD operator *(PointD a, double k) => new(a.X * k, a.Y * k);

    public double DistanceTo(PointD o)
    {
        double dx = X - o.X, dy = Y - o.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

public static class Geometry
{
    public static double PathLength(IReadOnlyList<PointD> pts)
    {
        double len = 0;
        for (int i = 1; i < pts.Count; i++) len += pts[i - 1].DistanceTo(pts[i]);
        return len;
    }

    /// <summary>Reamostra a polilinha em <paramref name="n"/> pontos equidistantes.</summary>
    public static PointD[] Resample(IReadOnlyList<PointD> pts, int n)
    {
        var result = new PointD[n];
        if (pts.Count == 0) return result;
        double total = PathLength(pts);
        if (pts.Count == 1 || total < 1e-9)
        {
            Array.Fill(result, pts[0]);
            return result;
        }

        double step = total / (n - 1);
        result[0] = pts[0];
        int k = 1;
        double acc = 0;
        for (int i = 1; i < pts.Count && k < n; i++)
        {
            PointD a = pts[i - 1], b = pts[i];
            double seg = a.DistanceTo(b);
            if (seg < 1e-12) continue;
            while (k < n && acc + seg >= step * k - 1e-9)
            {
                double t = (step * k - acc) / seg;
                t = Math.Clamp(t, 0, 1);
                result[k++] = new PointD(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            }
            acc += seg;
        }
        while (k < n) result[k++] = pts[^1];
        return result;
    }

    /// <summary>Centraliza no centróide e escala pelo maior lado da caixa envolvente.</summary>
    public static PointD[] NormalizeShape(PointD[] pts)
    {
        double cx = 0, cy = 0, minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in pts)
        {
            cx += p.X; cy += p.Y;
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
        }
        cx /= pts.Length; cy /= pts.Length;
        double scale = Math.Max(maxX - minX, maxY - minY);
        if (scale < 1e-6) scale = 1;
        var outp = new PointD[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            outp[i] = new PointD((pts[i].X - cx) / scale, (pts[i].Y - cy) / scale);
        return outp;
    }

    public static double MeanDistance(PointD[] a, PointD[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++) s += a[i].DistanceTo(b[i]);
        return s / a.Length;
    }
}
