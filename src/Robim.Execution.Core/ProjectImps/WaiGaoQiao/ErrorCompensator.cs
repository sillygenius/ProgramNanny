using System;
using System.Collections.Generic;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

public class ErrorCompensator
{
    static ErrorCompensator? _instance = null;
    public static ErrorCompensator Instance => _instance ??= new ErrorCompensator(new Dictionary<double, double>
    {
        //{1718+10-300, -3},
        //{1718+10-800, -1},
        //{1718+10-1300, -1},
        //{1718+10-1418, +1},
        //{3763-300, -4},
        //{3763-800, -4},
        //{3763-1300, -3},
        //{3763-1418, 0},
    });

    // 存放误差表：X位置 -> Y误差
    private readonly SortedDictionary<double, double> errorTable;

    public ErrorCompensator(Dictionary<double, double> errorPoints)
    {
        // 用 SortedDictionary 方便查找邻近点
        errorTable = new SortedDictionary<double, double>(errorPoints);
    }

    /// <summary>
    /// 输入 X，返回对应的 Y误差（线性插值）
    /// </summary>
    public double GetError(double x)
    {
        if (errorTable.Count == 0)
            return 0.0;

        // 如果正好有表点
        if (errorTable.ContainsKey(x))
            return errorTable[x];

        // 找到比x小的最大点，比x大的最小点
        double? x1 = null, y1 = null;
        double? x2 = null, y2 = null;

        foreach (var kv in errorTable)
        {
            if (kv.Key < x)
            {
                x1 = kv.Key;
                y1 = kv.Value;
            }
            else if (kv.Key > x)
            {
                x2 = kv.Key;
                y2 = kv.Value;
                break;
            }
        }

        // 如果超出范围，直接取最近的点
        if (x1 == null) return errorTable[x2.Value]; // 比最小点还小
        if (x2 == null) return errorTable[x1.Value]; // 比最大点还大

        // 线性插值
        double t = (x - x1.Value) / (x2.Value - x1.Value);
        return y1.Value + t * (y2.Value - y1.Value);
    }
}

// 使用示例
class Program2
{
    static void Main2()
    {
        var errorPoints = new Dictionary<double, double>
        {
            {0.0, 0.0},
            {10.0, 0.05},
            {20.0, -0.02},
            {30.0, 0.03}
        };

        var compensator = new ErrorCompensator(errorPoints);

        double x = 15.0;
        double errorY = compensator.GetError(x);

        Console.WriteLine($"X={x}, 补偿误差={errorY}");
    }
}
