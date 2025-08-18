using MathNet.Numerics.LinearAlgebra.Factorization;
using MathNet.Numerics.LinearAlgebra;
using PointLaser;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Double;
using MathNet.Numerics.LinearAlgebra.Factorization;
using MathNet.Numerics.Distributions;

namespace Robim.Execution.Core.ZhongYuan
{
    public class Compensate
    {
        public class PlaneData
        {
            public List<Vector<double>> PlanePoints { get; set; }

            public Vector<double> UpperEdge { get; set; }

            public Vector<double> LowerEdge { get; set; }

            public double laserExt { get; set; }

            public double cutExt { get; set; }

            public PlaneData()
            {
            }

            public PlaneData(PlaneData data)
            {
                PlanePoints = data.PlanePoints;
                UpperEdge = data.UpperEdge;
                LowerEdge = data.LowerEdge;
                laserExt = data.laserExt;
                cutExt = data.cutExt;
            }
        }

        public struct Quaternion
        {
            public double W { get; }

            public double X { get; }

            public double Y { get; }

            public double Z { get; }

            public Quaternion(double w, double x, double y, double z)
            {
                W = w;
                X = x;
                Y = y;
                Z = z;
            }

            public override string ToString()
            {
                return $"Quaternion(W: {W}, X: {X}, Y: {Y}, Z: {Z})";
            }
        }

        public Vector<double> RealAxis { get; private set; }

        public Vector<double> CurrentAxis { get; private set; }

        public Compensate(Vector<double> axis, double theta)
        {
            RealAxis = axis;
            CurrentAxis = CalculateActualY(theta);
        }

        public static Matrix<double> TransformFromXyzrpy(double[] xyz, double[] rpy, string seq = "ZYX")
        {
            Matrix<double> matrix = Matrix<double>.Build.DenseIdentity(4);
            Matrix<double> subMatrix = EulerToRotationMatrix(rpy, seq);
            matrix.SetSubMatrix(0, 3, 0, 3, subMatrix);
            matrix.SetColumn(3, Vector<double>.Build.DenseOfArray(new double[4]
            {
            xyz[0],
            xyz[1],
            xyz[2],
            1.0
            }));
            return matrix;
        }

        private static Matrix<double> EulerToRotationMatrix(double[] rpy, string seq)
        {
            double num = DegreeToRadian(rpy[0]);
            double num2 = DegreeToRadian(rpy[1]);
            double num3 = DegreeToRadian(rpy[2]);
            Matrix<double> matrix = Matrix<double>.Build.DenseOfArray(new double[3, 3]
            {
            {
                Math.Cos(num),
                0.0 - Math.Sin(num),
                0.0
            },
            {
                Math.Sin(num),
                Math.Cos(num),
                0.0
            },
            { 0.0, 0.0, 1.0 }
            });
            Matrix<double> matrix2 = Matrix<double>.Build.DenseOfArray(new double[3, 3]
            {
            {
                Math.Cos(num2),
                0.0,
                Math.Sin(num2)
            },
            { 0.0, 1.0, 0.0 },
            {
                0.0 - Math.Sin(num2),
                0.0,
                Math.Cos(num2)
            }
            });
            Matrix<double> matrix3 = Matrix<double>.Build.DenseOfArray(new double[3, 3]
            {
            { 1.0, 0.0, 0.0 },
            {
                0.0,
                Math.Cos(num3),
                0.0 - Math.Sin(num3)
            },
            {
                0.0,
                Math.Sin(num3),
                Math.Cos(num3)
            }
            });
            if (seq == "ZYX")
            {
                return matrix * matrix2 * matrix3;
            }

            throw new ArgumentException("Unsupported rotation sequence.");
        }

        private static double DegreeToRadian(double degree)
        {
            return degree * Math.PI / 180.0;
        }
        /// <summary>
        /// 用于在两个坐标系之间转换一组点的坐标。它的核心功能是：将传入的一组点（curPose）根据一个偏移量（ext）和方向向量（vector 和 vector2）进行线性变换。
        /// 该方法实现了对一组点的线性坐标变换，其本质是：将每个点沿着从当前坐标系到真实世界坐标系（或相反）的方向移动一定距离 ext。
        /// </summary>
        /// <param name="curPose"></param>
        /// <param name="ext"></param>
        /// <param name="toReal"></param>toReal：布尔值，控制转换方向：true：从当前坐标系转换到“真实世界”坐标系。false：从“真实世界”坐标系转换回当前坐标系。
        /// <returns></returns>
        public List<Vector<double>> ConvertPoints(List<Vector<double>> curPose, double ext, bool toReal)
        {
            List<Vector<double>> list = new List<Vector<double>>();
            Vector<double> vector = (toReal ? RealAxis : CurrentAxis);
            Vector<double> vector2 = (toReal ? CurrentAxis : RealAxis);
            foreach (Vector<double> item in curPose)
            {
                list.Add(item + ext * (vector - vector2));
            }

            return list;
        }

        public static Vector<double> GetColumnSubVector(Matrix<double> matrix, int columnIndex, int rowCount)
        {
            if (columnIndex < 0 || columnIndex >= matrix.ColumnCount)
            {
                throw new ArgumentOutOfRangeException("columnIndex", "列索引超出范围");
            }

            if (rowCount < 0 || rowCount > matrix.RowCount)
            {
                throw new ArgumentOutOfRangeException("rowCount", "行数超出范围");
            }

            Vector<double> vector = Vector<double>.Build.Dense(rowCount);
            for (int i = 0; i < rowCount; i++)
            {
                vector[i] = matrix[i, columnIndex];
            }

            return vector;
        }

        public Matrix<double> RotateTcpAroundZ(Matrix<double> tcp)
        {
            Matrix<double> matrix = Matrix<double>.Build.DenseOfArray(new double[4, 4]
            {
            { -1.0, 0.0, 0.0, 0.0 },
            { 0.0, -1.0, 0.0, 0.0 },
            { 0.0, 0.0, 1.0, 0.0 },
            { 0.0, 0.0, 0.0, 1.0 }
            });
            return matrix * tcp;
        }

        public Quaternion ToQuaternion(Matrix<double> rotationMatrix)
        {
            double num = rotationMatrix[0, 0] + rotationMatrix[1, 1] + rotationMatrix[2, 2];
            if (num > 0.0)
            {
                double num2 = 0.5 / Math.Sqrt(num + 1.0);
                return new Quaternion(0.25 / num2, (rotationMatrix[2, 1] - rotationMatrix[1, 2]) * num2, (rotationMatrix[0, 2] - rotationMatrix[2, 0]) * num2, (rotationMatrix[1, 0] - rotationMatrix[0, 1]) * num2);
            }

            if (rotationMatrix[0, 0] > rotationMatrix[1, 1] && rotationMatrix[0, 0] > rotationMatrix[2, 2])
            {
                double num3 = 2.0 * Math.Sqrt(1.0 + rotationMatrix[0, 0] - rotationMatrix[1, 1] - rotationMatrix[2, 2]);
                return new Quaternion((rotationMatrix[2, 1] - rotationMatrix[1, 2]) / num3, 0.25 * num3, (rotationMatrix[0, 1] + rotationMatrix[1, 0]) / num3, (rotationMatrix[0, 2] + rotationMatrix[2, 0]) / num3);
            }

            if (rotationMatrix[1, 1] > rotationMatrix[2, 2])
            {
                double num4 = 2.0 * Math.Sqrt(1.0 + rotationMatrix[1, 1] - rotationMatrix[0, 0] - rotationMatrix[2, 2]);
                return new Quaternion((rotationMatrix[0, 2] - rotationMatrix[2, 0]) / num4, (rotationMatrix[0, 1] + rotationMatrix[1, 0]) / num4, 0.25 * num4, (rotationMatrix[1, 2] + rotationMatrix[2, 1]) / num4);
            }

            double num5 = 2.0 * Math.Sqrt(1.0 + rotationMatrix[2, 2] - rotationMatrix[0, 0] - rotationMatrix[1, 1]);
            return new Quaternion((rotationMatrix[1, 0] - rotationMatrix[0, 1]) / num5, (rotationMatrix[0, 2] + rotationMatrix[2, 0]) / num5, (rotationMatrix[1, 2] + rotationMatrix[2, 1]) / num5, 0.25 * num5);
        }

        public Matrix<double> MakeTcp(double[] translation, double[] rot)
        {
            Vector<double> vector = Vector<double>.Build.DenseOfArray(translation);
            Vector<double> vector2 = Vector<double>.Build.DenseOfArray(rot);
            Vector<double> vector3 = Vector<double>.Build.DenseOfArray(new double[3] { 1.0, 0.0, 0.0 });
            Vector<double> vector4 = CrossProduct(vector2, vector3);
            vector3 = CrossProduct(vector4, vector2);
            Matrix<double> matrix = Matrix<double>.Build.DenseIdentity(4);
            for (int i = 0; i < 3; i++)
            {
                matrix[i, 0] = vector3[i];
                matrix[i, 1] = vector4[i];
                matrix[i, 2] = vector2[i];
                matrix[i, 3] = vector[i];
            }

            return matrix;
        }

        public List<Vector<double>> ReadData(double[] distances, double[][] poses, Matrix<double> tcp)
        {
            List<Vector<double>> list = new List<Vector<double>>();
            for (int i = 0; i < distances.Length; i++)
            {
                DenseMatrix denseMatrix = DenseMatrix.OfRowArrays(poses[i].Take(4).ToArray(), poses[i].Skip(4).Take(4).ToArray(), poses[i].Skip(8).Take(4).ToArray(), poses[i].Skip(12).Take(4).ToArray());
                Matrix<double> matrix = TransformFromXyzrpy(new double[3]
                {
                0.0,
                0.0,
                distances[i]
                }, new double[3]);
                Vector<double> columnSubVector = GetColumnSubVector(denseMatrix * tcp * matrix, 3, 3);
                list.Add(columnSubVector);
            }

            return list;
        }

        public (List<Vector<double>>, List<double>) ReadData2(string distancePath, string originPath, Matrix<double> tcp)
        {
            List<double> list = JsonSerializer.Deserialize<List<double>>(File.ReadAllText(distancePath));
            string text = File.ReadAllText(originPath);
            List<OriginData> list2 = JsonSerializer.Deserialize<List<OriginData>>(File.ReadAllText(originPath), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            List<Vector<double>> list3 = new List<Vector<double>>();
            List<double> list4 = new List<double>();
            for (int i = 0; i < list.Count; i++)
            {
                Matrix<double> matrix = tcp * TransformFromXyzrpy(new double[3]
                {
                0.0,
                0.0,
                list[i]
                }, new double[3]);
                OriginData originData = list2[i];
                Matrix<double> matrix2 = TransformFromXyzrpy(new double[3]
                {
                originData.cart.cart.x,
                originData.cart.cart.y,
                originData.cart.cart.z
                }, new double[3]
                {
                originData.cart.cart.rz,
                originData.cart.cart.ry,
                originData.cart.cart.rx
                });
                list3.Add(GetColumnSubVector(matrix2 * matrix, 3, 3));
                list4.Add(originData.ext.j1);
            }

            return (list3, list4);
        }
        /// <summary>
        /// 输入	一组三维点（List<Vector<double>>）
        /// 处理 构造设计矩阵 → 做 SVD → 提取最小奇异值对应的向量
        /// 输出  平面的法向量（单位向量）+ 平均点（平面上的一点）
        /// </summary>
        /// <param name="points"></param>
        /// <returns></returns>
        public (Vector<double> normal, Vector<double> meanPoint) FitPlane(List<Vector<double>> points)
        {
            int count = points.Count;
            Matrix<double> matrix = Matrix<double>.Build.Dense(count, 4);
            for (int i = 0; i < count; i++)
            {
                matrix[i, 0] = points[i][0];
                matrix[i, 1] = points[i][1];
                matrix[i, 2] = points[i][2];
                matrix[i, 3] = 1.0;
            }

            Svd<double> svd = matrix.Svd();
            double[] array = svd.VT.Row(svd.VT.RowCount - 1).ToArray();
            Vector<double> item = Vector<double>.Build.DenseOfArray(new double[3]
            {
            array[0],
            array[1],
            array[2]
            }).Normalize(2.0);
            Vector<double> item2 = Vector<double>.Build.Dense(3);
            foreach (Vector<double> point in points)
            {
                item2 += point;
            }

            item2 /= (double)count;
            return (item, item2);
        }

        /// <summary>
        /// 功能：这段代码本质上是在构建一个 单位向量，该向量在 x-y 平面上与 x 轴夹角为 theta，z 分量为 0。也就是说，它生成的是一个位于 x-y 平面 上的 单位方向向量，其方向与 x 轴成角度 theta。
        /// 输入：角度 theta（单位为度）
        ///输出：一个三维单位向量，表示在 x-y 平面上与 x 轴夹角为 theta 的方向向量形式：{ cos(theta), sin(theta), 0 }示例（theta=90.6°）：𝑣=[−0.0105,0.999945,0]
        /// </summary>
        /// <param name="theta"></param>
        /// <returns></returns>
        public static Vector<double> CalculateActualY(double theta)
        {
            double num = Math.Cos(theta * Math.PI / 180.0);
            double num2 = 0.0;
            double num3 = Math.Sqrt(1.0 - Math.Pow(num, 2.0));
            return Vector<double>.Build.DenseOfArray(new double[3] { num, num3, num2 });
        }

        public static Vector<double> CrossProduct(Vector<double> vector1, Vector<double> vector2)
        {
            if (vector1.Count != 3 || vector2.Count != 3)
            {
                throw new ArgumentException("Cross product is only defined for 3D vectors.");
            }

            return Vector<double>.Build.DenseOfArray(new double[3]
            {
            vector1[1] * vector2[2] - vector1[2] * vector2[1],
            vector1[2] * vector2[0] - vector1[0] * vector2[2],
            vector1[0] * vector2[1] - vector1[1] * vector2[0]
            });
        }
        /// <summary>
        /// 根据两个平面的法向量和平面边界信息，在三维空间中构建一个局部坐标系，并返回该坐标系的变换矩阵以及相关的几何度量值。
        /// </summary>
        /// <param name="userX">用户指定的一个 X 坐标（可能是局部坐标系中的横坐标）</param>
        /// <param name="plane">包含平面数据的对象，如上下边界的向量 UpperEdge 和 LowerEdge//左侧点激光规划数据</param>
        /// <param name="plane2">左 平均点（平面上的一点）</param>平面上的一个点或方向                                      //
        /// <param name="plane3">右 平均点（平面上的一点）</param>另一个点或方向                                            //
        /// <param name="normal1">中 平面的法向量（单位向量）</param>第一个平面的法向量                                       //
        /// <param name="normal2">左 平面的法向量（单位向量）</param>第二个平面的法向量                                       //
        /// <param name="right">控制某些符号的选择，影响最终结果的方向</param>
        /// <returns></returns>
        public (Matrix<double>, double, double) Calculate(double userX, PlaneData plane, Vector<double> plane2, Vector<double> plane3, Vector<double> normal1, Vector<double> normal2, bool right)
        {
            Vector<double> vector = CrossProduct(normal2, normal1).Normalize(2.0);//新的 x 轴方向
            Vector<double> vector2 = CrossProduct(vector, normal2).Normalize(2.0);//新的 z 轴方向
            //这样就形成了一个旋转矩阵，表示局部坐标系相对于世界坐标系的方向
            DenseMatrix denseMatrix = DenseMatrix.CreateIdentity(4);
            denseMatrix.SetSubMatrix(0, 3, 0, 1, vector.ToColumnMatrix());
            denseMatrix.SetSubMatrix(0, 3, 1, 1, normal2.ToColumnMatrix());
            denseMatrix.SetSubMatrix(0, 3, 2, 1, vector2.ToColumnMatrix());
            Matrix<double> matrix = denseMatrix.SubMatrix(0, 3, 0, 3).Inverse();//提取前 3x3 部分并求其逆矩阵，用于后续坐标转换
            Matrix<double> matrix2 = matrix.SubMatrix(1, 2, 1, 2);//再提取一个 2x2 子矩阵，用于二维投影计算
            double num = double.Abs((plane2 - plane3).DotProduct(GetColumnSubVector(denseMatrix, 1, 3)));//点 左 - 右 在当前局部坐标系 y 轴上的投影长度（绝对值）
            double item = double.Abs((plane.UpperEdge - plane.LowerEdge).DotProduct(GetColumnSubVector(denseMatrix, 2, 3)));//左平面边界 UpperEdge - LowerEdge 在当前局部坐标系 z 轴上的投影长度（绝对值）
            double num2 = (right ? 0.0 : num);//如果是 right == false，则使用 num 值进行偏移；否则为 0
            num2 *= (double)(-Math.Sign(denseMatrix[1, 1]));//再根据矩阵中某一元素的符号进行方向修正（防止镜像反转）
            Console.WriteLine("Lower edge: ");

            DenseVector denseVector = DenseVector.OfArray(new double[2]//将 plane2（左 平均点（平面上的一点）） 和 plane.LowerEdge 投影到局部坐标系中//减去 num2 和 userX 的影响，得到一个二维偏移量
            {
            matrix.Row(1).DotProduct(plane2) - num2 - matrix[1, 0] * userX,
            matrix.Row(2).DotProduct(plane.LowerEdge) - 0.0 - matrix[2, 0] * userX
            });
            Matrix<double> matrix3 = matrix2.PseudoInverse();//使用伪逆来解线性系统：matrix2 * x = denseVector
            Vector<double> vector3 = matrix3 * denseVector;//得到 vector3 是二维偏移对应的局部坐标系下的 y 和 z 坐标
            denseMatrix.SetColumn(3, new double[4]//设置第 4 列为 [userX, y, z, 1]，即局部坐标系的原点在世界坐标系中的位置//最终的 denseMatrix 成为了一个完整的 4x4 齐次变换矩阵
            {
            userX,
            vector3[0],
            vector3[1],
            1.0
            });//这个矩阵可以用于将其他点/向量从局部坐标系变换到世界坐标系。
            return (denseMatrix, num, item);//4x4 的齐次变换矩阵，表示从局部坐标系到世界坐标系的映射//点 左 - 右 在当前局部坐标系 z 轴上的投影长度（绝对值）//左平面边界 UpperEdge - LowerEdge 在当前局部坐标系 y 轴上的投影长度（绝对值）
        }

        public Matrix<double> CalculateF(double userX, double baseHeight, Vector<double> plane2, Vector<double> plane3, Vector<double> normal1, Vector<double> normal2)
        {
            Vector<double> vector = CrossProduct(normal2, normal1).Normalize(2.0);
            Vector<double> vector2 = CrossProduct(vector, normal2).Normalize(2.0);
            DenseMatrix denseMatrix = DenseMatrix.CreateIdentity(4);
            denseMatrix.SetSubMatrix(0, 3, 0, 1, vector.ToColumnMatrix());
            denseMatrix.SetSubMatrix(0, 3, 1, 1, vector2.ToColumnMatrix());
            denseMatrix.SetSubMatrix(0, 3, 2, 1, normal2.ToColumnMatrix());
            Matrix<double> matrix = denseMatrix.SubMatrix(0, 3, 0, 3).Inverse();
            Matrix<double> matrix2 = matrix.SubMatrix(1, 2, 1, 2);
            double num = baseHeight;
            num *= (double)(-Math.Sign(denseMatrix[2, 2]));
            DenseVector denseVector = DenseVector.OfArray(new double[2]
            {
            matrix.Row(1).DotProduct(plane2) - 0.0 - matrix[1, 0] * userX,
            matrix.Row(2).DotProduct(plane3) - num - matrix[2, 0] * userX
            });
            Matrix<double> matrix3 = matrix2.PseudoInverse();
            Vector<double> vector3 = matrix3 * denseVector;
            denseMatrix.SetColumn(3, new double[4]
            {
            userX,
            vector3[0],
            vector3[1],
            1.0
            });
            return denseMatrix;
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="realFrame">这个矩阵可以用于将其他点/向量从局部坐标系变换到世界坐标系。</param>
        /// <param name="planFrame">理想用户坐标系</param>
        /// <param name="laserExt">点激光测量小车外部轴值</param>
        /// <param name="cutExt">切割小车外部轴值</param>
        /// <returns></returns>
        public Matrix<double> GetUserFrame(Matrix<double> realFrame, Matrix<double> planFrame, double laserExt, double cutExt)
        {
            Matrix<double> matrix = Matrix<double>.Build.Dense(4, 4);//创建一个新的 4x4 矩阵 matrix，并复制 realFrame 的内容。
            for (int i = 0; i < 4; i++)//这是为了不修改原始输入矩阵。
            {
                for (int j = 0; j < 4; j++)
                {
                    matrix[i, j] = realFrame[i, j];
                }
            }

            Vector<double> columnSubVector = GetColumnSubVector(matrix, 3, 3);//使用自定义方法 GetColumnSubVector(matrix, 3, 3) 获取第 4 列（即平移向量）。//即：提取当前坐标系的原点位置（[x, y, z]）。
            Matrix<double> matrix2 = matrix.SubMatrix(0, 3, 0, 3);//提取前 3x3 的旋转矩阵部分（方向）
            Matrix<double> matrix3 = NormalizeRotationMatrix(matrix2);//对其进行归一化处理，可能是为了消除数值误差导致的非正交性
            matrix2 *= matrix3.Inverse() * planFrame.SubMatrix(0, 3, 0, 3);//将当前旋转矩阵与目标旋转矩阵对齐：先用 matrix3.Inverse() 消除当前旋转误差，再乘以目标旋转矩阵 planFrame 的旋转部分，结果是让当前坐标系的方向与目标一致
            columnSubVector += cutExt * (CurrentAxis - RealAxis); //对原点位置进行偏移：cutExt 是切割延伸量（如工具长度补偿），CurrentAxis - RealAxis 可能是某个方向向量的差值，表示偏移方向
            for (int k = 0; k < 3; k++)//把新的平移向量写入到变换矩阵的最后一列前三行（即 [x, y, z]）
            {
                matrix[k, 3] = columnSubVector[k];
            }

            for (int l = 0; l < 3; l++)//把对齐后的旋转矩阵 matrix2 写回结果矩阵的前 3x3 部分
            {
                for (int m = 0; m < 3; m++)
                {
                    matrix[l, m] = matrix2[l, m];
                }
            }

            return matrix;
        }

        private static double[][] ConvertToJaggedArray(double[,,] poses)
        {
            int length = poses.GetLength(0);
            double[][] array = new double[length][];
            for (int i = 0; i < length; i++)
            {
                array[i] = new double[16];
                int num = 0;
                for (int j = 0; j < 4; j++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        array[i][num++] = poses[i, j, k];
                    }
                }
            }

            return array;
        }

        public static (double[][] poses, double[] distances) ProcessJson(string posesFile, string distancesFile)
        {
            string json = File.ReadAllText(posesFile);
            string json2 = File.ReadAllText(distancesFile);
            List<List<List<double>>> list = JsonSerializer.Deserialize<List<List<List<double>>>>(json);
            int count = list.Count;
            double[,,] array = new double[count, 4, 4];
            for (int i = 0; i < count; i++)
            {
                List<List<double>> list2 = list[i];
                for (int j = 0; j < 4; j++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        array[i, j, k] = list2[j][k];
                    }
                }
            }

            double[] item = JsonSerializer.Deserialize<double[]>(json2);
            double[][] item2 = ConvertToJaggedArray(array);
            return (item2, item);
        }

        public static void TransformEdge(List<Matrix<double>> edges, Matrix<double> transform)
        {
            foreach (Matrix<double> edge in edges)
            {
                Matrix<double> matrix = transform.Inverse() * edge;
            }
        }

        public static Matrix<double> NormalizeRotationMatrix(Matrix<double> matrix)
        {
            if (matrix.RowCount != 3 || matrix.ColumnCount != 3)
            {
                throw new ArgumentException("矩阵必须是 3x3 的旋转矩阵。");
            }

            Matrix<double> matrix2 = Matrix<double>.Build.Dense(3, 3);
            for (int i = 0; i < 3; i++)
            {
                Vector<double> vector = matrix.Column(i);
                int index = 0;
                double num = Math.Abs(vector[0]);
                for (int j = 1; j < 3; j++)
                {
                    double num2 = Math.Abs(vector[j]);
                    if (num2 > num)
                    {
                        num = num2;
                        index = j;
                    }
                }

                Vector<double> vector2 = Vector<double>.Build.Dense(3);
                vector2[index] = vector[index] / num;
                matrix2.SetColumn(i, vector2);
            }

            return matrix2;
        }

        public static List<Vector<double>> ReadEdge(string edgeFilePath)
        {
            string json = File.ReadAllText(edgeFilePath);
            List<List<List<double>>> source = JsonSerializer.Deserialize<List<List<List<double>>>>(json);
            return source.Select(delegate (List<List<double>> pose)
            {
                double[][] rows = pose.Select((List<double> row) => row.ToArray()).ToArray();
                Matrix<double> matrix = Matrix<double>.Build.DenseOfRowArrays(rows);
                Vector<double> vector = matrix.SubMatrix(0, 3, 3, 1).Column(0);
                return Vector<double>.Build.DenseOfArray(vector.ToArray());
            }).ToList();
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="originLeft"></param>
        /// <param name="originRight"></param>
        /// <param name="originMiddle"></param>
        /// <param name="refFrame">理想用户坐标系</param>
        /// <param name="idealHeight">型材高</param>
        /// <param name="idealWidth">型材宽</param>
        /// <param name="baseHeight"></param>
        /// <returns></returns>
        public (bool valid, Matrix<double> LeftTransform, Matrix<double> RightTransform, Matrix<double> MiddleTransform, double Height, double Width) CalculateAll(PlaneData originLeft, PlaneData originRight, PlaneData originMiddle, Matrix<double> refFrame, double idealHeight, double idealWidth, double baseHeight)
        {
            var (flag, data, data2, data3) = ValidatePlanes(originLeft, originRight, originMiddle, idealHeight, idealWidth);//检查数据是否有效
            if (!flag)
            {
                Console.WriteLine("Input data is invalid");
                return (false, Matrix<double>.Build.DenseIdentity(4), Matrix<double>.Build.DenseIdentity(4), Matrix<double>.Build.DenseIdentity(4), 0.0, 0.0);
            }

            PlaneData planeData = new PlaneData(data);//左
            PlaneData planeData2 = new PlaneData(data2);//右
            PlaneData planeData3 = new PlaneData(data3);//中
            Convert(planeData, toReal: true);//将每个点沿着从当前坐标系到真实世界坐标系（或相反）的方向移动一定距离 ext。
            Convert(planeData2, toReal: true);
            Convert(planeData3, toReal: true);
            double userX = refFrame[0, 3];//用户指定的一个 X 坐标（可能是局部坐标系中的横坐标）
            (Vector<double> normal, Vector<double> meanPoint) tuple2 = FitPlane(planeData.PlanePoints);// 输入	一组三维点（List<Vector<double>>） 输出  平面的法向量（单位向量）+ 平均点（平面上的一点）
            Vector<double> item = tuple2.normal;
            Vector<double> item2 = tuple2.meanPoint;
            (Vector<double> normal, Vector<double> meanPoint) tuple3 = FitPlane(planeData2.PlanePoints);
            Vector<double> item3 = tuple3.normal;
            Vector<double> item4 = tuple3.meanPoint;
            (Vector<double> normal, Vector<double> meanPoint) tuple4 = FitPlane(planeData3.PlanePoints);
            Vector<double> item5 = tuple4.normal;
            Vector<double> item6 = tuple4.meanPoint;
            (Matrix<double>, double, double) tuple5 = Calculate(userX, planeData, item2, item4, item5, item, right: false);//左面
            Matrix<double> item7 = tuple5.Item1;//这个矩阵可以用于将其他点/向量从局部坐标系变换到世界坐标系。
            double item8 = tuple5.Item2;//点 左 - 右 在当前局部坐标系 z 轴上的投影长度（绝对值）
            double item9 = tuple5.Item3;//左平面边界 UpperEdge - LowerEdge 在当前局部坐标系 y 轴上的投影长度（绝对值）
            (Matrix<double>, double, double) tuple6 = Calculate(userX, planeData2, item4, item2, item5, item3, right: true);//右面
            Matrix<double> item10 = tuple6.Item1;
            double item11 = tuple6.Item2;
            double item12 = tuple6.Item3;
            Matrix<double> realFrame = CalculateF(userX, baseHeight, item4, item6, item3, item5);
            Matrix<double> userFrame = GetUserFrame(item7, refFrame, planeData.laserExt, planeData.cutExt);
            Matrix<double> userFrame2 = GetUserFrame(item10, refFrame, planeData2.laserExt, planeData2.cutExt);
            Matrix<double> userFrame3 = GetUserFrame(realFrame, refFrame, planeData3.laserExt, planeData3.cutExt);
            return (true, userFrame, userFrame2, userFrame3, (item9 + item12) / 2.0, (item8 + item11) / 2.0);
        }

        private void Convert(PlaneData data, bool toReal)
        {
            data.PlanePoints = ConvertPoints(data.PlanePoints, data.laserExt, toReal);
            if (data.UpperEdge != null)
            {
                List<Vector<double>> curPose = new List<Vector<double>> { data.UpperEdge };
                data.UpperEdge = ConvertPoints(curPose, data.laserExt, toReal)[0];
            }

            if (data.LowerEdge != null)
            {
                List<Vector<double>> curPose2 = new List<Vector<double>> { data.LowerEdge };
                data.LowerEdge = ConvertPoints(curPose2, data.laserExt, toReal)[0];
            }
        }

        private (bool, PlaneData, PlaneData, PlaneData) ValidatePlanes(PlaneData left, PlaneData right, PlaneData middle, double height, double width)
        {
            (bool, PlaneData) tuple = ValidateData(left, 1, height);
            bool item = tuple.Item1;
            PlaneData item2 = tuple.Item2;
            (bool, PlaneData) tuple2 = ValidateData(right, 1, height);
            bool item3 = tuple2.Item1;
            PlaneData item4 = tuple2.Item2;
            bool flag = item3 && item;
            if (!flag)
            {
                Console.WriteLine("Left or Right data is invalid");
                return (false, left, right, middle);
            }

            double num = Math.Abs(item2.PlanePoints[0].At(1) - item4.PlanePoints[0].At(1));
            if (Math.Abs(num - width) > 10.0)
            {
                Console.WriteLine("width is invalid");
                return (false, left, right, middle);
            }

            (bool, PlaneData) tuple3 = ValidateData(middle, 2, 0.0);
            bool item5 = tuple3.Item1;
            PlaneData item6 = tuple3.Item2;
            flag = flag && item5;
            return (flag, item2, item4, item6);
        }

        private (bool, PlaneData) ValidateData(PlaneData input, int plane, double height)
        {
            if (height != 0.0 && (input.UpperEdge == null || input.LowerEdge == null))
            {
                return (false, input);
            }

            if (input.UpperEdge != null && input.LowerEdge != null && Math.Abs(Math.Abs(input.UpperEdge[2] - input.LowerEdge[2]) - height) > 10.0)
            {
                Console.WriteLine("Height in invalid");
                return (false, input);
            }

            List<Vector<double>> planePoints = input.PlanePoints;
            List<double> data = planePoints.Select((Vector<double> p) => p[plane]).ToList();
            double num = CalculatePercentile(data, 0.25);
            double num2 = CalculatePercentile(data, 0.75);
            double num3 = num2 - num;
            double lowerBound = num - 2.0 * num3;
            double upperBound = num2 + 2.0 * num3;
            List<Vector<double>> planePoints2 = planePoints.Where((Vector<double> p) => p[plane] >= lowerBound && p[plane] <= upperBound).ToList();
            input.PlanePoints = planePoints2;
            return (input.PlanePoints.Count >= 3, input);
        }

        private static double CalculatePercentile(List<double> data, double percentile)
        {
            data.Sort();
            int count = data.Count;
            double num = (double)(count - 1) * percentile + 1.0;
            if (num == 1.0)
            {
                return data[0];
            }

            if (num == (double)count)
            {
                return data[count - 1];
            }

            int num2 = (int)num;
            double num3 = num - (double)num2;
            return data[num2 - 1] + num3 * (data[num2] - data[num2 - 1]);
        }
    }
}
