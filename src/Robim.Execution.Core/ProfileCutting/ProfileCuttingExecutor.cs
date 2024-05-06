using Robim.Data.Process;
using Robim.Device.Robot;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{
    public class ProfileCuttingExecutor: Robim.Execution.Executor
    {
        /// <summary>
        /// 是否启用等离子，false为走空路径
        /// </summary>
        public bool IsPlasmaEnabled { get; set; } = true;

        /// <summary>
        /// 切割机器人
        /// </summary>
        Robim.Device.Robot.Robot CutRobot { get; set; }

        /// <summary>
        /// 从macro的process中提取出推料步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetPushToCuttingPositionProcess(Robim.Data.Process.Process process)
        {
            // 第1段
            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
                process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            // 推料,第1段的第一个ptp
            ArmExecutionData pushArmExecutionData = armExecutionData[0];
            if (pushArmExecutionData.Type == ArmExecutionData.Types.Type.Ptp)
            {
                //推料的规划数据
                Robim.Data.Process.Process pushDataProcess = new Robim.Data.Process.Process();
                pushDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                pushDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
                return pushDataProcess;
            }

            return null;
        }


        /// <summary>
        /// 从macro的process中提取出靠近步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetApproachArmProcess(Robim.Data.Process.Process process)
        {
            // 第1段
            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
                process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            //靠近，第1段的第2个line
            ArmExecutionData approchArmExecutionData = armExecutionData[1];
            if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
            {
                //靠近的规划数据
                Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
                approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
                return approchDataProcess;

            }

            return null;
        }

        /// <summary>
        /// 从macro的process中提取出切割步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetCuttingProcess(Robim.Data.Process.Process process)
        {
            // 从第二段开始
            Robim.Data.Process.Process cuttingProcess = new Data.Process.Process
            {
                ProcessSequence = new ProcessSequence()
            };

            for (int cutStartIdx = 1; cutStartIdx < process.ProcessSequence.ProcessList.Count; cutStartIdx++)
            {
                Robim.Data.Process.Process atomincProcess = process.ProcessSequence.ProcessList[cutStartIdx];
                if (atomincProcess.ArmExecutePlan != null && atomincProcess.ArmExecutePlan.ArmPlanData != null)
                {
                    atomincProcess.ArmExecutePlan.ArmPlanData.Clear();
                }
                cuttingProcess.ProcessSequence.ProcessList.Add(atomincProcess);
            }

            return cuttingProcess;
        }


        /// <summary>
        /// 把macro相关的后处理生成并上传
        /// </summary>
        /// <param name="macro"></param>
        /// <returns></returns>
        public ActionResult UploadScript(Robim.Data.Process.Cutting.Macro macro)
        {

            return ResultOk;
        }

        /// <summary>
        /// 执行后处理
        /// </summary>
        /// <param name="scriptName"></param>
        /// <returns></returns>
        public ActionResult RunScript(string scriptName)
        {

            return ResultOk;
        }



        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        public Robim.Data.Process.ErrorCode PushToCuttingPosition(Robim.Data.Process.Process process)
        {
            var pushProcess = GetPushToCuttingPositionProcess(process);
            if (null == pushProcess)
            {
                return ErrorCode.Error;
            }

            CutRobot.RpRobotInterface.Move(pushProcess);

            return Data.Process.ErrorCode.Ok;
        }


        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public Robim.Data.Process.ErrorCode ApproachArm(Robim.Data.Process.Process process)
        {
            var ApproachProcess = GetPushToCuttingPositionProcess(process);
            if (null == ApproachProcess)
            {
                return ErrorCode.Error;
            }

            CutRobot.RpRobotInterface.Move(ApproachProcess);

            return Data.Process.ErrorCode.Ok;
        }

        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public Robim.Data.Process.ErrorCode StartCutting(Robim.Data.Process.Process process)
        {
            var cuttingProcess = GetCuttingProcess(process);
            if (null == cuttingProcess)
            {
                return ErrorCode.Error;
            }

            CutRobot.RpRobotInterface.Move(cuttingProcess);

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
                if (!plc.WriteNestInfo(nest))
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
