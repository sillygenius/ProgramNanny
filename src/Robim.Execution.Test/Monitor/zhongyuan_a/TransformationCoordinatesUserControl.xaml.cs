using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Robim.Execution.ProfileCutting.ZhongYuan;
using Robim.WebCam.Entities;
using Robim.WebCam.Production.Dtos.LaserPosition;
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using static Robim.Robot.RpCppRobotInterface;
using ILogger = RP.Log.ILogger;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace Robim.Execution.Test.Monitor.zhongyuan_a
{
    /// <summary>
    /// TransformationCoordinatesUserControl.xaml 的交互逻辑
    /// </summary>
    public partial class TransformationCoordinatesUserControl : System.Windows.Controls.UserControl, RP.Log.ILoggerHost
    {
        private static volatile TransformationCoordinatesUserControl _TransformationCoordinatesUserControl;
        public static TransformationCoordinatesUserControl TransformationCoordinatesUserControlInstance
        {
            get
            {
                if (_TransformationCoordinatesUserControl == null)
                {
                    _TransformationCoordinatesUserControl = new TransformationCoordinatesUserControl();
                }
                return _TransformationCoordinatesUserControl;
            }
        }

        public ILogger Logger { get; set; }

        public TransformationCoordinatesUserControl()
        {
            InitializeComponent();
            // 绑定所有 TCP 输入框的文本变化事件
            foreach (var tb in new[] { TxtX, TxtY, TxtZ, TxtRX, TxtRY, TxtRZ })
            {
                tb.TextChanged += (s, e) => UpdateTransformMatrix();
            }
            ComboOrder.SelectionChanged += (s, e) => UpdateTransformMatrix();

            // 初始化矩阵
            UpdateTransformMatrix();
        }

        #region 偏移计算
        private double ParseDouble(string text)
        {
            return double.TryParse(text.Trim(), out double d) ? d : 0;
        }

        private void UpdateTransformMatrix()
        {
            try
            {
                double x = ParseDouble(TxtX.Text);
                double y = ParseDouble(TxtY.Text);
                double z = ParseDouble(TxtZ.Text);
                double rx = ParseDouble(TxtRX.Text) * Math.PI / 180;
                double ry = ParseDouble(TxtRY.Text) * Math.PI / 180;
                double rz = ParseDouble(TxtRZ.Text) * Math.PI / 180;

                string order = (ComboOrder.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "ZYX";

                // ✅ 正确构建内旋（intrinsic）旋转矩阵
                var R = GetIntrinsicRotationMatrix(rx, ry, rz, order);

                // 构建齐次变换矩阵 T = [R | t]
                var matrix = new double[4, 4];
                for (int i = 0; i < 3; i++)
                {
                    for (int j = 0; j < 3; j++)
                        matrix[i, j] = R[i, j];
                    matrix[i, 3] = new[] { x, y, z }[i];
                }
                matrix[3, 3] = 1;

                // 显示矩阵
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < 4; i++)
                {
                    sb.AppendLine($"{matrix[i, 0]:F6}, {matrix[i, 1]:F6}, {matrix[i, 2]:F6}, {matrix[i, 3]:F6}");
                }
                TxtMatrix.Text = sb.ToString().Trim();
            }
            catch { /* 忽略非法输入 */ }
        }

        //✅ 正确的内旋（intrinsic）旋转矩阵：顺序为动轴旋转
        private double[,] GetIntrinsicRotationMatrix(double rx, double ry, double rz, string order)
        {
            var Rx = RotationX(rx);
            var Ry = RotationY(ry);
            var Rz = RotationZ(rz);

            var result = Identity3x3();

            // 按照旋转顺序从最后一个旋转开始（最右边的字母先应用）
            foreach (char axis in order.Trim().ToUpper().Reverse())
            {
                switch (axis)
                {
                    case 'X':
                        result = Multiply3x3(RotationX(rx), result);
                        break;
                    case 'Y':
                        result = Multiply3x3(RotationY(ry), result);
                        break;
                    case 'Z':
                        result = Multiply3x3(RotationZ(rz), result);
                        break;
                }
            }

            return result;
        }

        private double[,] Identity3x3()
        {
            var I = new double[3, 3];
            for (int i = 0; i < 3; i++) I[i, i] = 1;
            return I;
        }

        private double[,] RotationX(double angle)
        {
            var m = Identity3x3();
            m[1, 1] = Math.Cos(angle); m[1, 2] = -Math.Sin(angle);
            m[2, 1] = Math.Sin(angle); m[2, 2] = Math.Cos(angle);
            return m;
        }

        private double[,] RotationY(double angle)
        {
            var m = Identity3x3();
            m[0, 0] = Math.Cos(angle); m[0, 2] = Math.Sin(angle);
            m[2, 0] = -Math.Sin(angle); m[2, 2] = Math.Cos(angle);
            return m;
        }

        private double[,] RotationZ(double angle)
        {
            var m = Identity3x3();
            m[0, 0] = Math.Cos(angle); m[0, 1] = -Math.Sin(angle);
            m[1, 0] = Math.Sin(angle); m[1, 1] = Math.Cos(angle);
            return m;
        }

        private double[,] Multiply3x3(double[,] A, double[,] B)
        {
            var C = new double[3, 3];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    for (int k = 0; k < 3; k++)
                        C[i, j] += A[i, k] * B[k, j];
            return C;
        }
        #endregion

        #region 按钮



        private void BtnTransform_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 从当前矩阵获取旋转部分
                var lines = TxtMatrix.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var R = new double[3, 3];
                for (int i = 0; i < 3; i++)
                {
                    var nums = lines[i].Split(',');
                    for (int j = 0; j < 3; j++)
                        R[i, j] = double.Parse(nums[j].Trim());
                }

                double x = ParseDouble(TxtX.Text);
                double y = ParseDouble(TxtY.Text);
                double z = ParseDouble(TxtZ.Text);

                double dx = ParseDouble(TxtOffsetX.Text);
                double dy = ParseDouble(TxtOffsetY.Text);
                double dz = ParseDouble(TxtOffsetZ.Text);

                // ✅ 正确公式：P_new = P_old + R * [dx, dy, dz]
                double newX = x + R[0, 0] * dx + R[0, 1] * dy + R[0, 2] * dz;
                double newY = y + R[1, 0] * dx + R[1, 1] * dy + R[1, 2] * dz;
                double newZ = z + R[2, 0] * dx + R[2, 1] * dy + R[2, 2] * dz;

                TxtResultX.Text = newX.ToString("F6");
                TxtResultY.Text = newY.ToString("F6");
                TxtResultZ.Text = newZ.ToString("F6");
            }
            catch (Exception ex)
            {
                Logger.LogError($"计算失败：{ex.Message}");
            }
        }

        private void BtnReadRobotTcp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var robot = Robim.Execution.ProfileCutting.NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
                var p = robot.RpRobotInterface.GetTcpCurPose();
                TxtX.Text = p.Position.X.ToString("F3");
                TxtY.Text = p.Position.Y.ToString("F3");
                TxtZ.Text = p.Position.Z.ToString("F3");
                TxtRX.Text = p.Euler.R.ToString("F3");
                TxtRY.Text = p.Euler.P.ToString("F3");
                TxtRZ.Text = p.Euler.W.ToString("F3");
                TxtOffsetZ.Text = robot.RpRobotInterface.ReadVar("R[112]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT);
            }
            catch (Exception ex)
            {
                Logger.LogError($"读取机器人当前tcp坐标失败：{ex.Message}");
            }
        }

        List<Dictionary<string, object>> laserResultList = new List<Dictionary<string, object>>();

        private async void  BtnReadDataBaseTCP_Click(object sender, RoutedEventArgs e)
        {
            string url = "http://localhost:8081/web-cam/api/laserPosition/queryAll";
            var webResponse = await FuncPublicStaticClass.HTTPGET(url);
            var t = webResponse.Data.ToString();
            try
            {
                var data = JsonConvert.DeserializeObject<dynamic>(t);
                laserResultList = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(data.laserResultList.ToString());

                var sb = new System.Text.StringBuilder();
                var faceName = string.Empty;
                foreach (var item in laserResultList)
                {
                    if (item["faceType"].ToString() == "3")
                    {
                        faceName="右翼板";
                    }
                    else if (item["faceType"].ToString() == "4")
                    {
                        faceName = "左翼板";
                    }
                    else if (item["faceType"].ToString() == "5")
                    {
                        faceName = "腹板";
                    }
                    sb.AppendLine($"faceName: {faceName},faceType: {item["faceType"]}, x: {item["x"]}, y: {item["y"]}, z: {item["z"]}, w: {item["w"]}, p: {item["p"]}, r: {item["r"]}");
                }
                LaserTCPTxt.Text = sb.ToString().Trim();
            }
            catch (Exception ex)
            {
                Console.WriteLine("解析失败：" + ex.Message);
            }
        }

        private void BtnWriteLaserTCPToRobotTcp_Click(object sender, RoutedEventArgs e)
        {            
            try
            {
                var robot = Robim.Execution.ProfileCutting.NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
                RpRobCart tool_frame = new RpRobCart();
                var faceName = string.Empty;
                foreach (var item in laserResultList)
                {
                    tool_frame.x = Convert.ToSingle(item["x"]);
                    tool_frame.y = Convert.ToSingle(item["y"]);
                    tool_frame.z = Convert.ToSingle(item["z"]);
                    tool_frame.rx = Convert.ToSingle(item["w"]);
                    tool_frame.ry = Convert.ToSingle(item["p"]);
                    tool_frame.rz = Convert.ToSingle(item["r"]);
                    int p = 1000;
                    if(item["faceType"].ToString()=="3")
                    {
                        p = robot.RpRobotInterface.SetTool(9, tool_frame);
                        faceName = "右翼板";
                    }
                    else if(item["faceType"].ToString() == "4")
                    {
                        p = robot.RpRobotInterface.SetTool(8, tool_frame);
                        faceName = "左翼板";
                    }
                    else if (item["faceType"].ToString() == "5")
                    {
                        p = robot.RpRobotInterface.SetTool(2, tool_frame);
                        faceName = "腹板";
                    }

                    if(p!=0)
                    {
                        Console.WriteLine($"faceName: {faceName},faceType: {item["faceType"]}写入机器人tool坐标系失败");
                    }
                    Task.Delay(1000);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"写机器人tool失败：{ex.Message}");
            }

        }
        #endregion


    }

}
