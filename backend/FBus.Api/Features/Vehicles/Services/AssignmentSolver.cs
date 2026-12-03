namespace FBus.Api.Features.Vehicles.Services;

/// <summary>Bài toán gán chi phí nhỏ nhất (thuật toán Hungarian, O(n²·m)); số hàng không vượt số cột.</summary>
public static class AssignmentSolver
{
    /// <returns>Chỉ số cột được gán cho từng hàng; tổng chi phí nhỏ nhất.</returns>
    public static int[] Solve(double[,] cost)
    {
        var n = cost.GetLength(0);
        var m = cost.GetLength(1);
        if (n > m)
        {
            throw new ArgumentException("Số hàng phải nhỏ hơn hoặc bằng số cột.", nameof(cost));
        }

        // Chỉ số từ 1; cột 0 là cột giả của thuật toán.
        var u = new double[n + 1];
        var v = new double[m + 1];
        var matchedRow = new int[m + 1];
        var way = new int[m + 1];

        for (var i = 1; i <= n; i++)
        {
            matchedRow[0] = i;
            var j0 = 0;
            var minv = new double[m + 1];
            Array.Fill(minv, double.PositiveInfinity);
            var used = new bool[m + 1];

            do
            {
                used[j0] = true;
                var i0 = matchedRow[j0];
                var delta = double.PositiveInfinity;
                var j1 = 0;
                for (var j = 1; j <= m; j++)
                {
                    if (used[j])
                    {
                        continue;
                    }

                    var cur = cost[i0 - 1, j - 1] - u[i0] - v[j];
                    if (cur < minv[j])
                    {
                        minv[j] = cur;
                        way[j] = j0;
                    }

                    if (minv[j] < delta)
                    {
                        delta = minv[j];
                        j1 = j;
                    }
                }

                for (var j = 0; j <= m; j++)
                {
                    if (used[j])
                    {
                        u[matchedRow[j]] += delta;
                        v[j] -= delta;
                    }
                    else
                    {
                        minv[j] -= delta;
                    }
                }

                j0 = j1;
            }
            while (matchedRow[j0] != 0);

            do
            {
                var j1 = way[j0];
                matchedRow[j0] = matchedRow[j1];
                j0 = j1;
            }
            while (j0 != 0);
        }

        var result = new int[n];
        for (var j = 1; j <= m; j++)
        {
            if (matchedRow[j] != 0)
            {
                result[matchedRow[j] - 1] = j - 1;
            }
        }

        return result;
    }
}
