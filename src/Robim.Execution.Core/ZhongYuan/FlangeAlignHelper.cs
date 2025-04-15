using System.Numerics;

namespace Robim.Execution.ProfileCutting.ZhongYuan;

public static class FlangeAlignHelper
{
    /// <summary>
    /// X是型钢方向，Z是朝上，Y是型钢宽度
    /// </summary>
    /// <param name="originalPosition">原始位置（工艺给的Target位置）</param>
    /// <param name="flangeTransform">翼板的变换，如果是左翼板的点就给左翼板的变换，如果是右翼板，那就给右翼板的变换</param>
    /// <param name="webTransform">腹板的变换</param>
    /// <param name="flangeOrigin">翼板所在的起始原点，没记错的话，左翼板是原点点，右翼板是（0， 型钢宽度， 0）。根据实际情况来。</param>
    /// <param name="webBottom">腹板下底面的高度，如果想要分两端计算而不是三段，那么将这个值设为和<paramref name="webTop"/>一样的值。</param>
    /// <param name="webTop">腹板顶面的高度</param>
    /// <param name="flangeTop">翼板的最高位置，一般就是型钢的高度。</param>
    /// <param name="sampleDistance">采样距离，大概近似于Macro的长度即可。</param>
    /// <returns>修正后的点</returns>
    public static Vector3 Transform(Vector3 originalPosition, Matrix4x4 flangeTransform, Matrix4x4 webTransform,
        Vector3 flangeOrigin, float webBottom, float webTop, float flangeTop, float sampleDistance = 100)
    {
        var movedOrigin = flangeOrigin + Vector3.UnitX * sampleDistance;
        Vector3[] sources, destinations;
        if (originalPosition.Z > webTop) // 高
        {
            var sample1 = flangeOrigin + Vector3.UnitZ * webTop;
            var sample2 = movedOrigin + Vector3.UnitZ * webTop;
            var sample3 = movedOrigin + Vector3.UnitZ * flangeTop;
            var sample4 = flangeOrigin + Vector3.UnitZ * flangeTop;

            var transform1 = Vector3.Transform(sample1, webTransform);
            var transform2 = Vector3.Transform(sample2, webTransform);
            var transform3 = Vector3.Transform(sample3, flangeTransform);
            var transform4 = Vector3.Transform(sample4, flangeTransform);

            sources = [sample1, sample2, sample3, sample4];
            destinations = [transform1, transform2, transform3, transform4];
        }
        else if (originalPosition.Z > webBottom) // 中
        {
            var sample1 = flangeOrigin + Vector3.UnitZ * webBottom;
            var sample2 = movedOrigin + Vector3.UnitZ * webBottom;
            var sample3 = movedOrigin + Vector3.UnitZ * webTop;
            var sample4 = flangeOrigin + Vector3.UnitZ * webTop;

            var transform1 = Vector3.Transform(sample1, webTransform);
            var transform2 = Vector3.Transform(sample2, webTransform);
            var transform3 = Vector3.Transform(sample3, webTransform);
            var transform4 = Vector3.Transform(sample4, webTransform);

            sources = [sample1, sample2, sample3, sample4];
            destinations = [transform1, transform2, transform3, transform4];
        }
        else //低
        {
            var sample1 = flangeOrigin + Vector3.UnitZ * 0;
            var sample2 = movedOrigin + Vector3.UnitZ * 0;
            var sample3 = movedOrigin + Vector3.UnitZ * webBottom;
            var sample4 = flangeOrigin + Vector3.UnitZ * webBottom;

            var transform1 = Vector3.Transform(sample1, flangeTransform);
            var transform2 = Vector3.Transform(sample2, flangeTransform);
            var transform3 = Vector3.Transform(sample3, webTransform);
            var transform4 = Vector3.Transform(sample4, webTransform);

            sources = [sample1, sample2, sample3, sample4];
            destinations = [transform1, transform2, transform3, transform4];
        }

        var transform = ComputeHomography(sources, destinations);
        return Vector3.Transform(originalPosition, transform);
    }

    private static Matrix4x4 ComputeHomography(Vector3[] src, Vector3[] dst)
    {
        if (src.Length != 4 || dst.Length != 4)
            throw new ArgumentException("Need exactly 4 points for source and destination");

        var A = new double[12, 12];
        var B = new double[12];

        for (var i = 0; i < 4; i++)
        {
            double x = src[i].X;
            double y = src[i].Y;
            double z = src[i].Z;
            double X = dst[i].X;
            double Y = dst[i].Y;
            double Z = dst[i].Z;

            // row i*3
            A[i * 3 + 0, 0] = x;
            A[i * 3 + 0, 1] = y;
            A[i * 3 + 0, 2] = z;
            A[i * 3 + 0, 3] = 1;
            A[i * 3 + 0, 4] = 0;
            A[i * 3 + 0, 5] = 0;
            A[i * 3 + 0, 6] = 0;
            A[i * 3 + 0, 7] = 0;
            A[i * 3 + 0, 8] = -x * X;
            A[i * 3 + 0, 9] = -y * X;
            A[i * 3 + 0, 10] = -z * X;
            A[i * 3 + 0, 11] = -X;

            // row i*3 + 1
            A[i * 3 + 1, 0] = 0;
            A[i * 3 + 1, 1] = 0;
            A[i * 3 + 1, 2] = 0;
            A[i * 3 + 1, 3] = 0;
            A[i * 3 + 1, 4] = x;
            A[i * 3 + 1, 5] = y;
            A[i * 3 + 1, 6] = z;
            A[i * 3 + 1, 7] = 1;
            A[i * 3 + 1, 8] = -x * Y;
            A[i * 3 + 1, 9] = -y * Y;
            A[i * 3 + 1, 10] = -z * Y;
            A[i * 3 + 1, 11] = -Y;

            // row i*3 + 2
            A[i * 3 + 2, 0] = 0;
            A[i * 3 + 2, 1] = 0;
            A[i * 3 + 2, 2] = 0;
            A[i * 3 + 2, 3] = 0;
            A[i * 3 + 2, 4] = 0;
            A[i * 3 + 2, 5] = 0;
            A[i * 3 + 2, 6] = 0;
            A[i * 3 + 2, 7] = 0;
            A[i * 3 + 2, 8] = x;
            A[i * 3 + 2, 9] = y;
            A[i * 3 + 2, 10] = z;
            A[i * 3 + 2, 11] = 1;

            B[i * 3 + 0] = X;
            B[i * 3 + 1] = Y;
            B[i * 3 + 2] = Z;
        }

        var h = SolveLinearSystem(A, B);

        return new Matrix4x4(
            (float)h[0], (float)h[1], (float)h[2], (float)h[3],
            (float)h[4], (float)h[5], (float)h[6], (float)h[7],
            (float)h[8], (float)h[9], (float)h[10], (float)h[11],
            0, 0, 0, 1
        );
    }

    private static double[] SolveLinearSystem(double[,] A, double[] B)
    {
        var matA = MathNet.Numerics.LinearAlgebra.Double.Matrix.Build.DenseOfArray(A);
        var vecB = MathNet.Numerics.LinearAlgebra.Double.Vector.Build.DenseOfArray(B);

        var sol = matA.Solve(vecB);
        return sol.ToArray();
    }
}