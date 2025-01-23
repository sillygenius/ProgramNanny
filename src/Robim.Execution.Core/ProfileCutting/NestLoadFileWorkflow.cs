using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using System.IO;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Robim.Logging;
using Newtonsoft.Json;
using System.Text.Json;
using System.Text;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// Nest文件加载发送数据给下料plc或下料视觉
    /// </summary>
    public class NestLoadFileWorkflow : Robim.Execution.Workflow.Sequence<NestContext, Actions, PartContext>
    {
        #region Properties
        protected Robim.Data.DumpHelper DumpHelper => new Data.DumpHelper(@"Dump/NestSprayWorkflow");

        /// <summary>
        /// 设备管理器
        /// </summary>
        public DeviceManager DeviceManager { get; protected set; }
        /// <summary>
        /// 执行器
        /// </summary>
        public ProfileCuttingExecutor Executor { get; protected set; }

        /// <summary>
        /// 工艺客户端
        /// </summary>
        public CuttingProcessClient CuttingProcessClient { get; protected set; }

        public NestWorkflow NestWorkflow { get; protected set; }
        /// <summary>
        /// Nest改变事件
        /// </summary>
        public event EventHandler NestChanged;

        /// <summary>
        /// 零件改变事件
        /// </summary>
        public event EventHandler CurPartChanged;

        /// <summary>
        /// 请求Nest数据
        /// </summary>
        public Func<string, Task<Nest>> FeedNestRequest { get; set; }

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public Nest Nest
        {
            get
            {
                return ((NestContext)Context).Data;
            }
            set
            {
                var newNest = value;
                try
                {
                    if (newNest != null)
                    {
                        DumpHelper.DumpMsg(newNest, $"Nest_{newNest.SerialNumber}.json", true);
                        newNest = CuttingProcessClient.GetNestGeomery(value);
                        this.LogDebug("New nest GetNestGeomery done.");
                    }
                }
                catch (Exception ex)
                {
                    this.LogError($"CuttingProcessClient.GetNestGeomery Error.{ex.Message + ex.InnerException?.Message}");
                }

                ((NestContext)Context).Data = newNest;

                NestChanged?.Invoke(this, EventArgs.Empty);
                State = ActivityState.NotStarted;
                this.LogDebug($"调试窗口加载New Nest: {Nest?.SerialNumber} (id={Nest?.Id}) data has been set.");

            }
        }

        /// <summary>
        /// 零件数量
        /// </summary>
        public int PartCount
        {
            get
            {
                if (Nest == null)
                    return 0;
                return Nest.Parts.Count;
            }
        }

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestLoadFileWorkflow(NestWorkflow nw)
            : base()
        {
            this.NestWorkflow = nw;

            DeviceManager = nw.DeviceManager;
            Executor = nw.Executor;
            this.CuttingProcessClient = nw.CuttingProcessClient;

            //var nestContext = nw.Context;
            var nestContext = new NestContext(null) { };
            Context = nestContext;
        }


        #region  加载文件的Nest
        

        
            
         /// <summary>
        /// 当前是否为最后一个零件
        /// </summary>
        public bool IsLastPart
        {
            get
            {
                return CurPartIndex + 1 >= PartCount;
            }
        }

        int curPartIndex_ = 0;
        /// <summary>
        /// 加载文件的Nest当前零件索引
        /// </summary>
        public int CurPartIndex
        {
            get
            {
                return curPartIndex_;
            }
            set
            {
                if (value >= 0 && value < PartCount)
                {
                    curPartIndex_ = value;
                    CurPartChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }
		#endregion

        public void Init()
        {
            var plc0 = DeviceManager.GetDevice<Robim.Device.PLC.PLC>();
            Robim.Device.PLC.ProfilePLC plc = plc0 as Robim.Device.PLC.ProfilePLC;
            if (null != plc)
            {
               
            }
            else
            {
                this.LogError("未正确配置PLC设备");
            }

        }

        /// <summary>
        /// 写零件下料信息到plc
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<bool> WriteUnloadPartToPlc()
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };
            //当前Nest是否是工单最后一个Nest
            var isLastNestAndPart = Nest.IsLastNest;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            bool retTemp = false;
            if (plc != null)
            {

                this.LogInfo($"调试窗口，准备把零件信息手动写入PLC");
                retTemp = plc.WriteBlankPartDataToPlc(Nest, CurPartIndex, isLastNestAndPart);
                if (retTemp == true)
                {
                    this.LogInfo($"调试窗口，零件信息手动写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"调试窗口，零件信息手动写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"调试窗口，零件下料，plc设备为null" };
            }
            return retTemp;
        }

        /// <summary>
        /// 这里给PLC写余料(废料)下料信息
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<bool> WriteUnloadProfileToPlc()
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };

            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            bool retTemp = false;
            if (plc != null)
            {
                this.LogInfo($"调试窗口，准备把型材下料信息手动写入PLC");
                retTemp = plc.WriteBlankProfileDataToPlc(NestWorkflow.Nest);
                if (retTemp == true)
                {
                    this.LogInfo($"调试窗口，型材下料信息手动写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"调试窗口，型材下料信息手动写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"调试窗口，型材下料，plc设备为null" };
            }

            return retTemp;
        }

        #endregion  Constructor













    }
}
