using MathNet.Numerics.LinearAlgebra;

namespace Cufsm.Core;

internal static class GeneralizedEigenSolver
{
    public const string BackendName = "MathNet managed equilibrated inverse-product EVD";

    public static IReadOnlyList<double> SolvePositive(
        Matrix<double> elastic,
        Matrix<double> geometric,
        int maximumCount)
    {
        (elastic, geometric) = Equilibrate(elastic, geometric);
        return SolveManaged(elastic, geometric, maximumCount);
    }

    private static (Matrix<double> Elastic, Matrix<double> Geometric) Equilibrate(
        Matrix<double> elastic,
        Matrix<double> geometric)
    {
        var dimension = elastic.RowCount;
        var scale = new double[dimension];
        for (var index = 0; index < dimension; index++)
        {
            scale[index] = 1.0 / Math.Sqrt(Math.Max(Math.Abs(elastic[index, index]), 1e-300));
        }

        var scaledElastic = elastic.Clone();
        var scaledGeometric = geometric.Clone();
        for (var row = 0; row < dimension; row++)
        {
            for (var column = 0; column < dimension; column++)
            {
                var multiplier = scale[row] * scale[column];
                scaledElastic[row, column] *= multiplier;
                scaledGeometric[row, column] *= multiplier;
            }
        }

        return (scaledElastic, scaledGeometric);
    }

    private static IReadOnlyList<double> SolveManaged(
        Matrix<double> elastic,
        Matrix<double> geometric,
        int maximumCount)
    {
        // K v = lambda Kg v. K is nonsingular for this S-S, m=1 formulation, so
        // eigenvalues of K^-1 Kg are mu=1/lambda. Diagonal equilibration above
        // limits the precision loss caused by the mixed displacement/rotation units.
        var inverseProduct = elastic.LU().Solve(geometric);
        var decomposition = inverseProduct.Evd(Symmetricity.Asymmetric);
        const double imaginaryTolerance = 1e-7;
        return decomposition.EigenValues
            .Where(value =>
                IsFinite(value.Real) &&
                value.Real > 0 &&
                Math.Abs(value.Imaginary) <= imaginaryTolerance * Math.Max(1.0, Math.Abs(value.Real)))
            .Select(value => 1.0 / value.Real)
            .Where(value => IsFinite(value) && value > 0)
            .OrderBy(value => value)
            .Take(maximumCount)
            .ToArray();
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

}
