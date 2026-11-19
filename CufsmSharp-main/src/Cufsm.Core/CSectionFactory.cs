namespace Cufsm.Core;

public static class CSectionFactory
{
    public static CSectionModel Create(CSectionInput input)
    {
        Validate(input);

        var r = input.InsideRadiusMm + input.ThicknessMm / 2.0;
        var aa = input.WebMm - input.ThicknessMm;
        var bb = input.FlangeMm - input.ThicknessMm;
        var cc = input.LipMm - input.ThicknessMm / 2.0;
        var a = aa - 2.0 * r;
        var b = bb - 2.0 * r;

        var points = new List<Point2D>(47);
        var origin1 = new Point2D(bb - r, r);
        var origin2 = new Point2D(r, r);
        var origin3 = new Point2D(r, aa - r);
        var origin4 = new Point2D(bb - r, aa - r);

        points.Add(new Point2D(bb, cc));
        points.Add(new Point2D(bb, r));
        AddArc(points, origin1, r, 100, 170);
        points.Add(new Point2D(bb - r, 0));
        points.Add(new Point2D(r + b / 2.0, 0));
        points.Add(new Point2D(r, 0));
        AddArc(points, origin2, r, 190, 260);
        points.Add(new Point2D(0, r));
        points.Add(new Point2D(0, r + a / 4.0));
        points.Add(new Point2D(0, r + 2.0 * a / 4.0));
        points.Add(new Point2D(0, r + 3.0 * a / 4.0));
        points.Add(new Point2D(0, r + a));
        AddArc(points, origin3, r, 280, 350);
        points.Add(new Point2D(r, aa));
        points.Add(new Point2D(r + b / 2.0, aa));
        points.Add(new Point2D(bb - r, aa));
        AddArc(points, origin4, r, 10, 80);
        points.Add(new Point2D(bb, aa - r));
        points.Add(new Point2D(bb, aa - cc));

        if (points.Count != 47)
        {
            throw new InvalidOperationException($"Expected 47 centreline nodes, generated {points.Count}.");
        }

        var rotated = points.Select(point => RotateAndShift(point, input)).ToArray();
        var properties = CalculateGross(rotated, input.ThicknessMm, r);
        return new CSectionModel(input, rotated, properties);
    }

    private static void Validate(CSectionInput input)
    {
        if (input.WebMm <= 0 || input.FlangeMm <= 0 || input.LipMm <= 0 ||
            input.ThicknessMm <= 0 || input.InsideRadiusMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(input), "Section dimensions must be positive and radius non-negative.");
        }

        if (input.RotationDegrees is not (0 or 90 or 180 or 270))
        {
            throw new ArgumentOutOfRangeException(nameof(input), "Rotation must be 0, 90, 180, or 270 degrees.");
        }

        var centrelineRadius = input.InsideRadiusMm + input.ThicknessMm / 2.0;
        if (input.WebMm - input.ThicknessMm <= 2.0 * centrelineRadius ||
            input.FlangeMm - input.ThicknessMm <= 2.0 * centrelineRadius ||
            input.LipMm - input.ThicknessMm / 2.0 <= centrelineRadius)
        {
            throw new ArgumentException("Dimensions do not leave positive flat portions between corners.", nameof(input));
        }
    }

    private static void AddArc(List<Point2D> points, Point2D origin, double radius, int firstDegrees, int lastDegrees)
    {
        for (var degrees = firstDegrees; degrees <= lastDegrees; degrees += 10)
        {
            var radians = degrees * Math.PI / 180.0;
            // This is the same clockwise transform used by CreateSections.py for [0, radius].
            points.Add(new Point2D(
                origin.X + radius * Math.Sin(radians),
                origin.Y + radius * Math.Cos(radians)));
        }
    }

    private static Point2D RotateAndShift(Point2D point, CSectionInput input)
    {
        var radians = input.RotationDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var x = cosine * point.X + sine * point.Y;
        var y = -sine * point.X + cosine * point.Y;

        if (input.RotationDegrees == 90)
        {
            y += input.FlangeMm;
        }
        else if (input.RotationDegrees == 270)
        {
            x += input.WebMm;
        }

        return new Point2D(x, y);
    }

    private static SectionProperties CalculateGross(IReadOnlyList<Point2D> nodes, double thickness, double radius)
    {
        var count = nodes.Count;
        var differentialArea = new double[count];
        var segmentLength = new double[count];
        for (var i = 1; i < count; i++)
        {
            var dx = nodes[i - 1].X - nodes[i].X;
            var dy = nodes[i - 1].Y - nodes[i].Y;
            segmentLength[i] = Math.Sqrt(dx * dx + dy * dy);
            differentialArea[i] = segmentLength[i] * thickness;
        }

        var area = differentialArea.Sum();
        var totalLength = segmentLength.Sum();
        _ = 0.43 * (4.0 * 4.0 * radius * 0.25) / totalLength; // Retained parity calculation from the Python source.

        var sx0 = new double[count];
        var sy0 = new double[count];
        for (var i = 1; i < count; i++)
        {
            sx0[i] = (nodes[i].Y + nodes[i - 1].Y) * differentialArea[i] / 2.0;
            sy0[i] = (nodes[i].X + nodes[i - 1].X) * differentialArea[i] / 2.0;
        }

        var centroidY = sx0.Sum() / area;
        var centroidX = sy0.Sum() / area;

        var ix0 = new double[count];
        var iy0 = new double[count];
        var ixy0 = new double[count];
        for (var i = 1; i < count; i++)
        {
            var x0 = nodes[i - 1].X;
            var x1 = nodes[i].X;
            var y0 = nodes[i - 1].Y;
            var y1 = nodes[i].Y;
            ix0[i] = (y1 * y1 + y0 * y0 + y1 * y0) * differentialArea[i] / 3.0;
            iy0[i] = (x1 * x1 + x0 * x0 + x1 * x0) * differentialArea[i] / 3.0;
            ixy0[i] = (2.0 * x0 * y0 + 2.0 * x1 * y1 + x0 * y1 + x1 * y0) * differentialArea[i] / 6.0;
        }

        var ix = ix0.Sum() - area * centroidY * centroidY;
        var iy = iy0.Sum() - area * centroidX * centroidX;
        var ixy = ixy0.Sum() - sx0.Sum() * sy0.Sum() / area;

        var sectorial = new double[count];
        var sectorialIncrement = new double[count];
        var sectorialFirstMoment = new double[count];
        for (var i = 1; i < count; i++)
        {
            sectorialIncrement[i] = nodes[i - 1].X * nodes[i].Y - nodes[i].X * nodes[i - 1].Y;
            sectorial[i] = sectorial[i - 1] + sectorialIncrement[i];
            sectorialFirstMoment[i] = (sectorial[i - 1] + sectorial[i]) * differentialArea[i] / 2.0;
        }

        var ixw0 = new double[count];
        var iyw0 = new double[count];
        var iww0 = new double[count];
        for (var i = 1; i < count; i++)
        {
            var x0 = nodes[i - 1].X;
            var x1 = nodes[i].X;
            var y0 = nodes[i - 1].Y;
            var y1 = nodes[i].Y;
            var w0 = sectorial[i - 1];
            var w1 = sectorial[i];
            ixw0[i] = (2.0 * x0 * w0 + 2.0 * x1 * w1 + x0 * w1 + x1 * w0) * differentialArea[i] / 6.0;
            iyw0[i] = (2.0 * y0 * w0 + 2.0 * y1 * w1 + y0 * w1 + y1 * w0) * differentialArea[i] / 6.0;
            iww0[i] = (w1 * w1 + w0 * w0 + w1 * w0) * differentialArea[i] / 3.0;
        }

        var sectorialSum = sectorialFirstMoment.Sum();
        var ixw = ixw0.Sum() - sy0.Sum() * sectorialSum / area;
        var iyw = iyw0.Sum() - sx0.Sum() * sectorialSum / area;
        var iww = iww0.Sum() - sectorialSum * sectorialSum / area;
        var inertiaDeterminant = ix * iy - ixy * ixy;
        var shearCenterX = (iyw * iy - ixw * ixy) / inertiaDeterminant;
        var shearCenterY = (-ixw * ix + iyw * ixy) / inertiaDeterminant;
        var warping = iww + shearCenterY * ixw - shearCenterX * iyw;
        var torsion = differentialArea.Sum(da => da * thickness * thickness / 3.0);

        var maxX = nodes.Max(node => node.X);
        var maxY = nodes.Max(node => node.Y);
        var distanceBottom = centroidY;
        var distanceTop = maxY - centroidY;
        var distanceLeft = centroidX;
        var distanceRight = maxX - centroidX;
        var wx = ix / Math.Max(distanceBottom, distanceTop);
        var wy = iy / Math.Max(distanceLeft, distanceRight);
        var radiusX = Math.Sqrt(ix / area);
        var radiusY = Math.Sqrt(iy / area);
        var xo = Math.Abs(shearCenterX) + centroidX;

        return new SectionProperties(
            area,
            centroidX,
            centroidY,
            ix,
            iy,
            ixy,
            wx,
            wy,
            radiusX,
            radiusY,
            shearCenterX,
            shearCenterY,
            warping,
            torsion,
            xo);
    }
}
