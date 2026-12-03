using FBus.Api.Features.Vehicles.Services;

namespace FBus.Tests.Features.Vehicles;

public sealed class AssignmentSolverTests
{
    [Fact]
    public void Solve_SquareMatrix_ReturnsMinimumTotalCost()
    {
        double[,] cost =
        {
            { 4, 1, 3 },
            { 2, 0, 5 },
            { 3, 2, 2 },
        };

        var assignment = AssignmentSolver.Solve(cost);

        Assert.Equal(5, Total(cost, assignment));
        Assert.Equal(3, assignment.Distinct().Count());
    }

    [Fact]
    public void Solve_MoreColumnsThanRows_PicksCheapestDistinctColumns()
    {
        double[,] cost =
        {
            { 9, 2, 7, 8 },
            { 6, 4, 3, 7 },
        };

        var assignment = AssignmentSolver.Solve(cost);

        Assert.Equal(5, Total(cost, assignment)); // hàng 0 -> cột 1 (2), hàng 1 -> cột 2 (3)
        Assert.Equal([1, 2], assignment);
    }

    [Fact]
    public void Solve_TwoRowsWantSameColumn_OnlyOneGetsItAndOtherKeepsFallback()
    {
        const double forbidden = 1e12;
        // Cột 0 là một xe rẻ cả hai hàng đều muốn; cột 1, 2 là "giữ xe hiện tại" riêng từng hàng.
        double[,] cost =
        {
            { 10, 100, forbidden },
            { 20, forbidden, 100 },
        };

        var assignment = AssignmentSolver.Solve(cost);

        // Hàng 0 tiết kiệm 90 (100 -> 10), hàng 1 chỉ tiết kiệm 80 (100 -> 20): xe thuộc về hàng 0.
        Assert.Equal([0, 2], assignment);
    }

    [Fact]
    public void Solve_MoreRowsThanColumns_Throws() =>
        Assert.Throws<ArgumentException>(() => AssignmentSolver.Solve(new double[3, 2]));

    private static double Total(double[,] cost, int[] assignment) =>
        assignment.Select((col, row) => cost[row, col]).Sum();
}
