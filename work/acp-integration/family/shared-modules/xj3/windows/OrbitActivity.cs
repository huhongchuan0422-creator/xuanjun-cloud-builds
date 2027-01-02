using System;

internal static class OrbitActivity
{
    internal struct Point
    {
        internal readonly double X, Y, Z;
        internal Point(double x, double y, double z) { X = x; Y = y; Z = z; }
    }

    internal static bool TryPoint(string id, out Point point)
    {
        point = default(Point);
        if (id == null || id.Length != 16) return false;
        uint a = 2166136261u, b = 5381u;
        unchecked
        {
            foreach (char c in id)
            {
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
                a = (a ^ c) * 16777619u;
                b = (b * 33u) ^ c;
            }
            a = (a ^ (a >> 16)) * 0x7feb352du;
            b = (b ^ (b >> 16)) * 0x846ca68bu;
        }
        double lon = (a * 360.0 / 4294967296.0 - 180.0) * (Math.PI / 180.0);
        double lat = Math.Asin(b / 2147483648.0 - 1.0);
        double cos = Math.Cos(lat);
        point = new Point(Math.Sin(lon) * cos, Math.Sin(lat), Math.Cos(lon) * cos);
        return true;
    }

    internal static bool TryTrail(bool actualTransfer, string from, string to, out Point[] trail)
    {
        trail = null;
        Point a, b;
        if (!actualTransfer || String.Equals(from, to, StringComparison.Ordinal) ||
            !TryPoint(from, out a) || !TryPoint(to, out b)) return false;

        var points = new Point[25];
        for (int i = 0; i <= 24; i++)
        {
            double x = a.X * (24 - i) + b.X * i;
            double y = a.Y * (24 - i) + b.Y * i;
            double z = a.Z * (24 - i) + b.Z * i;
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length <= 1e-8) return false;
            points[i] = new Point(x / length, y / length, z / length);
        }
        trail = points;
        return true;
    }
}
