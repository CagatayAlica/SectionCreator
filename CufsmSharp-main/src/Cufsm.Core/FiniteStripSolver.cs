using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Double;
using System.Threading;

namespace Cufsm.Core;

public sealed class FiniteStripSolver
{
    // The Python Main path uses these CUFSM material constants, independent of Material.E.
    public const double ElasticModulusKsi = 29_500.0;
    public const double PoissonRatio = 0.3;
    public const int EigenvaluesToKeep = 10;
    public const string BoundaryCondition = "S-S";
    public const int LongitudinalTerm = 1;

    public (IReadOnlyList<double> Signature, IReadOnlyList<IReadOnlyList<double>> AllModes) Solve(
        IReadOnlyList<FiniteStripNode> nodes,
        IReadOnlyList<StripElement> elements,
        IReadOnlyList<double> lengthsIn,
        double elasticModulusKsi = ElasticModulusKsi,
        double poissonRatio = PoissonRatio,
        CancellationToken cancellationToken = default(CancellationToken))
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (nodes.Count < 2 || elements.Count == 0 || lengthsIn.Count == 0)
        {
            throw new ArgumentException("Nodes, elements, and lengths are required.");
        }

        var elementGeometry = elements.Select(element =>
        {
            var nodeI = nodes[element.NodeI];
            var nodeJ = nodes[element.NodeJ];
            var dx = nodeJ.XIn - nodeI.XIn;
            var dy = nodeJ.YIn - nodeI.YIn;
            return (Width: Math.Sqrt(dx * dx + dy * dy), Alpha: Math.Atan2(dy, dx));
        }).ToArray();

        var signature = new double[lengthsIn.Count];
        var allModes = new IReadOnlyList<double>[lengthsIn.Count];
        for (var lengthIndex = 0; lengthIndex < lengthsIn.Count; lengthIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (elastic, geometric) = AssembleGlobalMatrices(
                nodes,
                elements,
                elementGeometry,
                lengthsIn[lengthIndex],
                elasticModulusKsi,
                poissonRatio);
            var factors = SolvePositiveGeneralizedEigenvalues(elastic, geometric, EigenvaluesToKeep);
            if (factors.Count == 0)
            {
                throw new InvalidOperationException($"No positive eigenvalue found at length {lengthsIn[lengthIndex]} in.");
            }

            signature[lengthIndex] = factors[0];
            allModes[lengthIndex] = factors;
        }

        return (signature, allModes);
    }

    private static (Matrix<double> Elastic, Matrix<double> Geometric) AssembleGlobalMatrices(
        IReadOnlyList<FiniteStripNode> nodes,
        IReadOnlyList<StripElement> elements,
        IReadOnlyList<(double Width, double Alpha)> elementGeometry,
        double length,
        double elasticModulusKsi,
        double poissonRatio)
    {
        var dimension = 4 * nodes.Count;
        var elastic = DenseMatrix.Create(dimension, dimension, 0.0);
        var geometric = DenseMatrix.Create(dimension, dimension, 0.0);

        for (var elementIndex = 0; elementIndex < elements.Count; elementIndex++)
        {
            var element = elements[elementIndex];
            var geometry = elementGeometry[elementIndex];
            var ty1 = nodes[element.NodeI].StressKsi * element.ThicknessIn;
            var ty2 = nodes[element.NodeJ].StressKsi * element.ThicknessIn;
            var (localElastic, localGeometric) = BuildLocalMatrices(
                element.ThicknessIn,
                length,
                ty1,
                ty2,
                geometry.Width,
                elasticModulusKsi,
                poissonRatio);
            var transform = BuildTransform(geometry.Alpha);
            var transformedElastic = transform * localElastic * transform.Transpose();
            var transformedGeometric = transform * localGeometric * transform.Transpose();
            AssembleElement(elastic, transformedElastic, element.NodeI, element.NodeJ, nodes.Count);
            AssembleElement(geometric, transformedGeometric, element.NodeI, element.NodeJ, nodes.Count);
        }

        return (elastic, geometric);
    }

    private static (Matrix<double> Elastic, Matrix<double> Geometric) BuildLocalMatrices(
        double thickness,
        double length,
        double ty1,
        double ty2,
        double width,
        double elasticModulusKsi,
        double poissonRatio)
    {
        var shearModulus = elasticModulusKsi / (2.0 * (1.0 + poissonRatio));
        var denominator = 1.0 - poissonRatio * poissonRatio;
        var e1 = elasticModulusKsi / denominator;
        var e2 = elasticModulusKsi / denominator;
        var dx = elasticModulusKsi * Math.Pow(thickness, 3) / (12.0 * denominator);
        var dy = dx;
        var d1 = poissonRatio * elasticModulusKsi * Math.Pow(thickness, 3) / (12.0 * denominator);
        var dxy = shearModulus * Math.Pow(thickness, 3) / 12.0;
        var pi2 = Math.PI * Math.PI;
        var i1 = length / 2.0;
        var i2 = -pi2 / (2.0 * length);
        var i3 = i2;
        var i4 = pi2 * pi2 / (2.0 * Math.Pow(length, 3));
        var i5 = pi2 / (2.0 * length);
        var c1 = Math.PI / length;
        var c2 = c1;

        var elastic = DenseMatrix.Create(8, 8, 0.0);
        var geometric = DenseMatrix.Create(8, 8, 0.0);
        var membrane = CalculateMembraneStiffness(
            e1, e2, c1, c2, width, shearModulus, poissonRatio, thickness, i1, i2, i3, i4, i5);
        var flexural = CalculateFlexuralStiffness(dx, dy, d1, dxy, width, i1, i2, i3, i4, i5);
        var membraneGeometric = CalculateMembraneGeometric(Math.PI, Math.PI, width, length, ty1, ty2, i4, i5);
        var flexuralGeometric = CalculateFlexuralGeometric(ty1, ty2, width, i5);
        CopyBlock(membrane, elastic, 0, 0);
        CopyBlock(flexural, elastic, 4, 4);
        CopyBlock(membraneGeometric, geometric, 0, 0);
        CopyBlock(flexuralGeometric, geometric, 4, 4);
        return (elastic, geometric);
    }

    private static Matrix<double> CalculateMembraneStiffness(
        double e1,
        double e2,
        double c1,
        double c2,
        double width,
        double shearModulus,
        double poisson,
        double thickness,
        double i1,
        double i2,
        double i3,
        double i4,
        double i5)
    {
        var matrix = DenseMatrix.Create(4, 4, 0.0);
        matrix[0, 0] = e1 * i1 / width + shearModulus * width * i5 / 3.0;
        matrix[0, 1] = e2 * poisson * (-1.0 / 2.0 / c2) * i3 - shearModulus * i5 / 2.0 / c2;
        matrix[0, 2] = -e1 * i1 / width + shearModulus * width * i5 / 6.0;
        matrix[0, 3] = e2 * poisson * (-1.0 / 2.0 / c2) * i3 + shearModulus * i5 / 2.0 / c2;

        matrix[1, 0] = e2 * poisson * (-1.0 / 2.0 / c1) * i2 - shearModulus * i5 / 2.0 / c1;
        matrix[1, 1] = e2 * width * i4 / 3.0 / c1 / c2 + shearModulus * i5 / width / c1 / c2;
        matrix[1, 2] = e2 * poisson * (1.0 / 2.0 / c1) * i2 - shearModulus * i5 / 2.0 / c1;
        matrix[1, 3] = e2 * width * i4 / 6.0 / c1 / c2 - shearModulus * i5 / width / c1 / c2;

        matrix[2, 0] = -e1 * i1 / width + shearModulus * width * i5 / 6.0;
        matrix[2, 1] = e2 * poisson * (1.0 / 2.0 / c2) * i3 - shearModulus * i5 / 2.0 / c2;
        matrix[2, 2] = e1 * i1 / width + shearModulus * width * i5 / 3.0;
        matrix[2, 3] = e2 * poisson * (1.0 / 2.0 / c2) * i3 + shearModulus * i5 / 2.0 / c2;

        matrix[3, 0] = e2 * poisson * (-1.0 / 2.0 / c1) * i2 + shearModulus * i5 / 2.0 / c1;
        matrix[3, 1] = e2 * width * i4 / 6.0 / c1 / c2 - shearModulus * i5 / width / c1 / c2;
        matrix[3, 2] = e2 * poisson * (1.0 / 2.0 / c1) * i2 + shearModulus * i5 / 2.0 / c1;
        matrix[3, 3] = e2 * width * i4 / 3.0 / c1 / c2 + shearModulus * i5 / width / c1 / c2;
        return matrix * thickness;
    }

    private static Matrix<double> CalculateFlexuralStiffness(
        double dx,
        double dy,
        double d1,
        double dxy,
        double width,
        double i1,
        double i2,
        double i3,
        double i4,
        double i5)
    {
        var b2 = width * width;
        var b3 = b2 * width;
        var b4 = b2 * b2;
        var b5 = b4 * width;
        var b6 = b3 * b3;
        var scale = 420.0 * b3;
        var matrix = DenseMatrix.Create(4, 4, 0.0);

        matrix[0, 0] = (5040 * dx * i1 - 504 * b2 * d1 * i2 - 504 * b2 * d1 * i3 + 156 * b4 * dy * i4 + 2016 * b2 * dxy * i5) / scale;
        matrix[0, 1] = (2520 * width * dx * i1 - 462 * b3 * d1 * i2 - 42 * b3 * d1 * i3 + 22 * b5 * dy * i4 + 168 * b3 * dxy * i5) / scale;
        matrix[0, 2] = (-5040 * dx * i1 + 504 * b2 * d1 * i2 + 504 * b2 * d1 * i3 + 54 * b4 * dy * i4 - 2016 * b2 * dxy * i5) / scale;
        matrix[0, 3] = (2520 * width * dx * i1 - 42 * b3 * d1 * i2 - 42 * b3 * d1 * i3 - 13 * b5 * dy * i4 + 168 * b3 * dxy * i5) / scale;

        matrix[1, 0] = (2520 * width * dx * i1 - 462 * b3 * d1 * i3 - 42 * b3 * d1 * i2 + 22 * b5 * dy * i4 + 168 * b3 * dxy * i5) / scale;
        matrix[1, 1] = (1680 * b2 * dx * i1 - 56 * b4 * d1 * i2 - 56 * b4 * d1 * i3 + 4 * b6 * dy * i4 + 224 * b4 * dxy * i5) / scale;
        matrix[1, 2] = (-2520 * width * dx * i1 + 42 * b3 * d1 * i2 + 42 * b3 * d1 * i3 + 13 * b5 * dy * i4 - 168 * b3 * dxy * i5) / scale;
        matrix[1, 3] = (840 * b2 * dx * i1 + 14 * b4 * d1 * i2 + 14 * b4 * d1 * i3 - 3 * b6 * dy * i4 - 56 * b4 * dxy * i5) / scale;

        matrix[2, 0] = matrix[0, 2];
        matrix[2, 1] = matrix[1, 2];
        matrix[2, 2] = (5040 * dx * i1 - 504 * b2 * d1 * i2 - 504 * b2 * d1 * i3 + 156 * b4 * dy * i4 + 2016 * b2 * dxy * i5) / scale;
        matrix[2, 3] = (-2520 * width * dx * i1 + 462 * b3 * d1 * i2 + 42 * b3 * d1 * i3 - 22 * b5 * dy * i4 - 168 * b3 * dxy * i5) / scale;

        matrix[3, 0] = matrix[0, 3];
        matrix[3, 1] = matrix[1, 3];
        matrix[3, 2] = (-2520 * width * dx * i1 + 462 * b3 * d1 * i3 + 42 * b3 * d1 * i2 - 22 * b5 * dy * i4 - 168 * b3 * dxy * i5) / scale;
        matrix[3, 3] = (1680 * b2 * dx * i1 - 56 * b4 * d1 * i2 - 56 * b4 * d1 * i3 + 4 * b6 * dy * i4 + 224 * b4 * dxy * i5) / scale;
        return matrix;
    }

    private static Matrix<double> CalculateMembraneGeometric(
        double ui,
        double uj,
        double width,
        double length,
        double ty1,
        double ty2,
        double i4,
        double i5)
    {
        var matrix = DenseMatrix.Create(4, 4, 0.0);
        matrix[0, 0] = width * (3 * ty1 + ty2) * i5 / 12.0;
        matrix[0, 2] = width * (ty1 + ty2) * i5 / 12.0;
        matrix[2, 0] = matrix[0, 2];
        matrix[1, 1] = width * length * length * (3 * ty1 + ty2) * i4 / 12.0 / ui / uj;
        matrix[1, 3] = width * length * length * (ty1 + ty2) * i4 / 12.0 / ui / uj;
        matrix[3, 1] = matrix[1, 3];
        matrix[2, 2] = width * (ty1 + 3 * ty2) * i5 / 12.0;
        matrix[3, 3] = width * length * length * (ty1 + 3 * ty2) * i4 / 12.0 / ui / uj;
        return matrix;
    }

    private static Matrix<double> CalculateFlexuralGeometric(
        double ty1,
        double ty2,
        double width,
        double i5)
    {
        var b2 = width * width;
        var b3 = b2 * width;
        var matrix = DenseMatrix.Create(4, 4, 0.0);
        matrix[0, 0] = (10 * ty1 + 3 * ty2) * width * i5 / 35.0;
        matrix[0, 1] = (15 * ty1 + 7 * ty2) * b2 * i5 / 210.0 / 2.0;
        matrix[1, 0] = matrix[0, 1];
        matrix[0, 2] = 9 * (ty1 + ty2) * width * i5 / 140.0;
        matrix[2, 0] = matrix[0, 2];
        matrix[0, 3] = -(7 * ty1 + 6 * ty2) * b2 * i5 / 420.0;
        matrix[3, 0] = matrix[0, 3];
        matrix[1, 1] = (5 * ty1 + 3 * ty2) * b3 * i5 / 2.0 / 420.0;
        matrix[1, 2] = (6 * ty1 + 7 * ty2) * b2 * i5 / 420.0;
        matrix[2, 1] = matrix[1, 2];
        matrix[1, 3] = -(ty1 + ty2) * b3 * i5 / 140.0 / 2.0;
        matrix[3, 1] = matrix[1, 3];
        matrix[2, 2] = (3 * ty1 + 10 * ty2) * width * i5 / 35.0;
        matrix[2, 3] = -(7 * ty1 + 15 * ty2) * b2 * i5 / 420.0;
        matrix[3, 2] = matrix[2, 3];
        matrix[3, 3] = (3 * ty1 + 5 * ty2) * b3 * i5 / 420.0 / 2.0;
        return matrix;
    }

    private static Matrix<double> BuildTransform(double alpha)
    {
        var cosine = Math.Cos(alpha);
        var sine = Math.Sin(alpha);
        var transform = DenseMatrix.Create(8, 8, 0.0);
        transform[0, 0] = cosine;
        transform[0, 4] = -sine;
        transform[1, 1] = 1;
        transform[2, 2] = cosine;
        transform[2, 6] = -sine;
        transform[3, 3] = 1;
        transform[4, 0] = sine;
        transform[4, 4] = cosine;
        transform[5, 5] = 1;
        transform[6, 2] = sine;
        transform[6, 6] = cosine;
        transform[7, 7] = 1;
        return transform;
    }

    private static void AssembleElement(Matrix<double> global, Matrix<double> local, int nodeI, int nodeJ, int nodeCount)
    {
        var skip = 2 * nodeCount;
        var map = new[]
        {
            2 * nodeI,
            2 * nodeI + 1,
            2 * nodeJ,
            2 * nodeJ + 1,
            skip + 2 * nodeI,
            skip + 2 * nodeI + 1,
            skip + 2 * nodeJ,
            skip + 2 * nodeJ + 1,
        };

        for (var row = 0; row < 8; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                global[map[row], map[column]] += local[row, column];
            }
        }
    }

    private static void CopyBlock(Matrix<double> source, Matrix<double> destination, int rowOffset, int columnOffset)
    {
        for (var row = 0; row < source.RowCount; row++)
        {
            for (var column = 0; column < source.ColumnCount; column++)
            {
                destination[rowOffset + row, columnOffset + column] = source[row, column];
            }
        }
    }

    private static IReadOnlyList<double> SolvePositiveGeneralizedEigenvalues(
        Matrix<double> elastic,
        Matrix<double> geometric,
        int maximumCount)
    {
        // K v = lambda Kg v. K is nonsingular for this S-S, m=1 formulation, so
        // eigenvalues of K^-1 Kg are mu=1/lambda. This avoids attempting to invert
        // the singular geometric stiffness matrix and preserves its infinite modes.
        return GeneralizedEigenSolver.SolvePositive(elastic, geometric, maximumCount);
    }
}
