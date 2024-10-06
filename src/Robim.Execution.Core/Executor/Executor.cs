using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Data.Process;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Microsoft.Extensions.Logging;
using Robim.Logging;

namespace Robim.Execution
{
    public class Executor :ILoggerHost
    {
        public static readonly ActionResult ResultOk = new ActionResult { Ret = ErrorCode.Ok };
        public static readonly ActionResult ResultError = new ActionResult { Ret = ErrorCode.Error };

        protected static readonly Robim.Data.DumpHelper DumpHelper = new Data.DumpHelper(@"Dump/Executor");
        protected Robim.Device.DeviceManager deviceManager_;
        public Robim.Device.DeviceManager DeviceManager
        {
            get
            {
                return deviceManager_;
            }
            set
            { 
                deviceManager_ = value;
                OnDeviceManagerChanged();
            }
        }

        public ILogger Logger { get; set; }

        protected string DefaultRobotName = "robot";
        protected string DefaultPlcName = "plc";
        protected Robim.Data.Process.Process Process;
        protected Robim.Device.Robot.Robot Robot;
        protected Robim.Device.PLC.PLC PLC;


        public Executor()
        {
            //DeviceManager = new Device.DeviceManager();
            //DeviceManager.LoadConfigFile()
        }

        protected virtual void OnDeviceManagerChanged()
        {
            Robot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(DefaultRobotName);
            PLC = DeviceManager.GetDevice<Robim.Device.PLC.PLC>(DefaultPlcName);
        }


        /// <summary>
        /// 执行一个Process
        /// </summary>
        /// <param name="process"></param>
        /// <param name="armName"></param>
        /// <returns></returns>
        public virtual ActionResult DoProcess(Robim.Data.Process.Process process, string armName = "", CancellationToken token=default)
        //public virtual ActionResult DoProcess(Robim.Data.Process.Process process, string armName, CancellationToken token)
        {
            if (armName == "")
                armName = DefaultRobotName;
            Robim.Device.Robot.Robot robot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(armName);
            if(robot.DeviceData.ControlMode == Data.Device.Robot.Types.ControlMode.OfflineProgramming)
            {
                var srcFile = robot.GenerateRobotProgram(process);
                if(null ==  srcFile)
                {
                    return new ActionResult { Ret = ErrorCode.Error, Info = $"GenerateRobotProgram" };
                }
                if(!robot.UploadScript(srcFile))
                {
                    return new ActionResult { Ret = ErrorCode.Error, Info = $"UploadScript({srcFile.Name}" };
                }
                if (!robot.RunScript(srcFile.Name, token))
                {
                    return new ActionResult { Ret = ErrorCode.Error, Info = $"RunScript({srcFile.Name}" };
                }
                return ResultOk;
            }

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
                        if (subRet != ResultOk)
                            return subRet;
                    }
                    break;
                default:
                    break;
            }

            return ResultOk;
        }


        public virtual ActionResult DoArmExecutePlan(Robim.Data.Process.Process process, string armName="")
        {
            if(armName == "")
                armName = DefaultRobotName;
            Robim.Device.Robot.Robot robot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(armName);
            if (0 != robot.RpRobotInterface.Move(process))
                return ResultError;

            return ResultOk;
        }

        public virtual ActionResult DoToolOperation(Robim.Data.Process.Process process)
        {
            // 开关弧
            if(process.ToolOperation.Name.CompareTo("Open_Cutting") == 0)
            {

            }
            else if (process.ToolOperation.Name.CompareTo("Close_Cutting") == 0)
            {

            }

            return ResultOk;
        }

        public virtual ActionResult DoExecuteSrc(Robim.Data.Process.Process process, string armName = "")
        {
            if(process.ProcessCase != Data.Process.Process.ProcessOneofCase.ExecuteSrc)
                return ResultError;



            return ResultOk;
        }
    }
}
