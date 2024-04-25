using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution
{
    public class Executor
    {
        Robim.Device.DeviceManager DeviceManager { get; set; }
        string DefaultRobotName = "robot";


        /// <summary>
        /// 执行一个Process
        /// </summary>
        /// <param name="process"></param>
        /// <param name="armName"></param>
        /// <returns></returns>
        Robim.Data.Process.ErrorCode DoProcess(Robim.Data.Process.Process process, string armName = "")
        {
            if (armName == "")
                armName = DefaultRobotName;
            Robim.Device.Robot.Robot robot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(armName);
            

            switch (process.ProcessCase)
            {
                case Data.Process.Process.ProcessOneofCase.ArmExecutePlan:
                    return DoArmExecutePlan(process, armName);
                case Data.Process.Process.ProcessOneofCase.ToolOperation:
                    return DoToolOperation(process);
                case Data.Process.Process.ProcessOneofCase.ExecuteSrc:
                    return DoExecuteSrc(process, armName);
                case Data.Process.Process.ProcessOneofCase.ProcessSequence:
                    foreach(var subProcess in process.ProcessSequence.ProcessList)
                    {
                        var subRet = DoProcess(subProcess, process.ProcessSequence.ArmName);
                        if (subRet != Data.Process.ErrorCode.Ok)
                            return subRet;
                    }
                    break;
                default:
                    break;
            }

            return Robim.Data.Process.ErrorCode.NotSupported;
        }


        Robim.Data.Process.ErrorCode DoArmExecutePlan(Robim.Data.Process.Process process, string armName="")
        {
            if(armName == "")
                armName = DefaultRobotName;
            Robim.Device.Robot.Robot robot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(armName);
            if (0 != robot.RpRobotInterface.Move(process))
                return Robim.Data.Process.ErrorCode.Error;

            return Data.Process.ErrorCode.Ok;
        }

        Robim.Data.Process.ErrorCode DoToolOperation(Robim.Data.Process.Process process)
        {
            // 开关弧
            if(process.ToolOperation.Name.CompareTo("Open_Cutting") == 0)
            {

            }
            else if (process.ToolOperation.Name.CompareTo("Close_Cutting") == 0)
            {

            }

            return Data.Process.ErrorCode.Ok;
        }

        Robim.Data.Process.ErrorCode DoExecuteSrc(Robim.Data.Process.Process process, string armName = "")
        {
            if(process.ProcessCase != Data.Process.Process.ProcessOneofCase.ExecuteSrc)
                return Data.Process.ErrorCode.Error;



            return Data.Process.ErrorCode.Ok;
        }






        /// <summary>
        /// 开弧
        /// </summary>
        /// <returns>Data.Process.ErrorCode.Ok或其他错误信息</returns>
        public Robim.Data.Process.ErrorCode OpenCutting()
        {

            return Data.Process.ErrorCode.Ok;
        }

        /// <summary>
        /// 关弧
        /// </summary>
        /// <returns>Data.Process.ErrorCode.Ok或其他错误信息</returns>
        public Robim.Data.Process.ErrorCode CloseCutting()
        {

            return Data.Process.ErrorCode.Ok;
        }

        /// <summary>
        /// 读取点激光测量值
        /// </summary>
        /// <param name="value"></param>
        /// <returns>Data.Process.ErrorCode.Ok或其他错误信息</returns>
        public Robim.Data.Process.ErrorCode ReadPointLaser(out float value)
        {
            value = 0;
            return Data.Process.ErrorCode.Ok;
        }


        /// <summary>
        /// 写型材&套料信息至plc
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public Robim.Data.Process.ErrorCode WritePlcNestInfo(Robim.Data.Process.Cutting.Nest nest)
        {
            Robim.Device.PLC.ProfilePLC plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            try
            {
                if(!plc.WriteNestInfo(nest))
                    return Data.Process.ErrorCode.Error;
            }
            catch (Exception e)
            {
                return Data.Process.ErrorCode.Error;
            }

            return Data.Process.ErrorCode.Ok;
        }


        public Robim.Data.Process.ErrorCode CanFeed(out bool canFeed)
        {
            canFeed = false;
            return Data.Process.ErrorCode.Ok;
        }





        // --------- 单步模式 ----------
        // 1上料至辊道
        // DoProcess
        // 2夹持进料
        // DoProcess
        // 3推料
        // DoProcess
        // 4压辊测量
        // ....
        // 5激光测量
        // ..
        // 6机械臂靠近
        // 7起弧切割
        // 8出料
        // 移位切割
        // 重新切割
        // 取消
        // 重新执行宏
        // 回Home点
        // --------- 手动控制 ----------
        // --------- 进料 ---------
        // 夹持器向前
        // 夹持器向后
        // 开启/关闭夹持器
        // 夹持器回零
        // 夹持器啮合/夹持器取消啮合
        // --------- 切割 ---------
        // 切割室进料
        // 切割室出料
        // 开启/关闭垂直压辊
        // 开启/关闭水平压辊
        // 机械臂回原位
        // 机械臂回检修位
        // 关闭/打开等离子电源
        // 开启除尘
        // --------- 切割 ---------
        // 出料板链前进
        // 出料板链后退
        // 板链啮合/取消啮合
    }
}
