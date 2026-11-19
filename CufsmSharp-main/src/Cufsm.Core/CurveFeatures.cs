namespace Cufsm.Core;

public static class CurveFeatures
{
    public static CurveExtrema Find(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count || x.Count < 3)
        {
            throw new ArgumentException("Curve arrays must have equal lengths and contain at least three points.");
        }

        var points = x.Zip(y, (xValue, yValue) => new Point2D(xValue, yValue)).ToArray();
        var slopes = new double[x.Count - 1];
        for (var i = 0; i < slopes.Length; i++)
        {
            slopes[i] = (y[i + 1] - y[i]) / (x[i + 1] - x[i]);
        }

        var minima = new List<Point2D>();
        var maxima = new List<Point2D>();
        for (var i = 0; i < slopes.Length - 1; i++)
        {
            if (slopes[i] < 0 && slopes[i + 1] > 0)
            {
                minima.Add(points[i + 1]);
            }

            if (slopes[i] > 0 && slopes[i + 1] < 0)
            {
                maxima.Add(points[i + 1]);
            }
        }

        // Preserve the original project's additional midpoint heuristic.
        for (var i = 0; i < slopes.Length - 2; i++)
        {
            if (slopes[i] < 0 && slopes[i + 2] < 0 && slopes[i + 1] < slopes[i + 2])
            {
                if (slopes[i] > slopes[i + 1] && slopes[i + 1] < slopes[i + 2])
                {
                    minima.Add(Midpoint(points[i + 1], points[i]));
                }
            }
            else if (slopes[i] > 0 && slopes[i + 2] > 0 && slopes[i + 2] > slopes[i + 1])
            {
                if (slopes[i] > slopes[i + 1] && slopes[i + 1] < slopes[i + 2])
                {
                    minima.Add(Midpoint(points[i + 2], points[i + 1]));
                }
            }
        }

        return new CurveExtrema(minima, maxima);
    }

    private static Point2D Midpoint(Point2D first, Point2D second) =>
        new((first.X + second.X) / 2.0, (first.Y + second.Y) / 2.0);
}
