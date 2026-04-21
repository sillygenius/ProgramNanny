using NPOI.SS.Formula.Functions;
using Org.BouncyCastle.Ocsp;
using Robim.Data.Device;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.ProfileCutting.ZhongYuan_b;
using Robim.Execution.Workflow;
using RP.Log;
using Serilog;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// Nest加工流程
/// </summary>
public class NestWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow
{
    #region Properties
    readonly string NodeID_ROOT = "ns=3;s=\"DB720_OPC_UA_IF\"";
    readonly string NodeID_除底漆上位机状态字节 = "\"PLC-PC\".\"除底漆上位机状态字节\"";
    readonly string NodeID_除底漆参数字节 = "\"PLC-PC\".\"除底漆参数字节\"";
    readonly string NodeID_除底漆控制字节 = "\"PLC-PC\".\"除底漆控制字节\"";
    readonly string NodeID_型材规格字符串 = "\"PLC-PC\".\"型材规格字符串\"";
    readonly string NodeID_偏移量X = "\"PLC-PC\".\"偏移量\".\"X\"";
    readonly string NodeID_偏移量Z = "\"PLC-PC\".\"偏移量\".\"Z\"";
    readonly string NodeID_偏移量R = "\"PLC-PC\".\"偏移量\".\"R\"";

    //    "PLC-PC"."流程上报控制字节"
    //"PLC-PC"."流程上报上位机状态字节"
    //"PLC-PC"."流程上报参数字节"
    //"PLC-PC"."出库型材ID"
    //    "PLC-PC"."矫直PLC状态字节"
    //"PLC-PC"."矫直型材ID"
    //"PLC-PC"."去底漆PLC状态字节"
    //"PLC-PC"."去底漆型材ID"
    readonly string NodeID_流程上报控制字节 = "\"PLC-PC\".\"流程上报控制字节\"";
    readonly string NodeID_流程上报上位机状态字节 = "\"PLC-PC\".\"流程上报上位机状态字节\"";
    readonly string NodeID_流程上报参数字节 = "\"PLC-PC\".\"流程上报参数字节\"";
    readonly string NodeID_出库型材ID = "\"PLC-PC\".\"出库型材ID\"";
    readonly string NodeID_矫直PLC状态字节 = "\"PLC-PC\".\"矫直PLC状态字节\"";
    readonly string NodeID_矫直型材ID = "\"PLC-PC\".\"矫直型材ID\"";
    readonly string NodeID_去底漆PLC状态字节 = "\"PLC-PC\".\"去底漆PLC状态字节\"";
    readonly string NodeID_去底漆型材ID = "\"PLC-PC\".\"去底漆型材ID\"";

    // 出库型材ID
    // 矫直PLC状态字节
    // 矫直型材ID
    // 去底漆PLC状态字节
    // 去底漆型材ID

    public enum 除底漆控制字节_Value
    {
        无请求 = 0,
        请求执行 = 1,
    };
    public enum 除底漆参数字节_Value
    {
        查询偏移 = 1,
        型材出库通知 = 2,
    };
    public enum 除底漆上位机状态字_Value
    {
        // 复用通用状态
        状态正常 = 通用状态字节_Value.状态正常,
        执行完成 = 通用状态字节_Value.执行完成,
        正在执行后处理 = 通用状态字节_Value.正在执行后处理,
        正在执行服务 = 通用状态字节_Value.正在执行服务,
        收到控制字节 = 通用状态字节_Value.收到控制字节,
        执行错误 = 通用状态字节_Value.执行错误,
        参数不支持 = 通用状态字节_Value.参数不支持,
        // 专用状态
        开始查询失败 = 200 + 除底漆参数字节_Value.查询偏移,
    };


    protected Robim.Device.PLC.PlcHostService PrimerRemovalService = new Robim.Device.PLC.PlcHostService();
    protected Robim.Device.PLC.PlcHostService StatusNotificationService = new Robim.Device.PLC.PlcHostService();


    /// <summary>
    /// 去底漆偏移数据，来自工艺计算
    /// </summary>
    public struct PrimerRemovalOffset
    {
        public string Name;
        public string FullName;
        public float Angle;
        public float X;
        public float Z;
    }

    public class PrimerRemovalCompensation
    {
        public string Pattern { get; set; }
        public float Angle { get; set; }
        public float X { get; set; }
        public float Z { get; set; }
        public string Comment { get; set; }
    }

    /// <summary>
    /// 去底漆偏移数据
    /// </summary>
    Dictionary<string, PrimerRemovalOffset> PrimerRemovalDict = new Dictionary<string, PrimerRemovalOffset>();

    /// <summary>
    /// 去底漆补偿表
    /// </summary>
    public List<PrimerRemovalCompensation> PrimerRemovalCompensationTable = new List<PrimerRemovalCompensation>();

    #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestWorkflow 构造函数
    /// </summary>
    public NestWorkflow(WorkflowConfig? config = null)
        : base(config)
    {

    }

    public override bool Init(ProductionLineInfo productionLineInfo = null)
    {
        // 去底漆支持
        if (Config?.LineCapability?.PrimerRemoval == true)
        {
            LoadPrimerRemovalTable();
            LoadPrimerRemovalCompensationTable();
            // 初始化plc服务
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>("PrimerRemovalPLC");
            PrimerRemovalService.Init(NodeID_除底漆控制字节, NodeID_除底漆上位机状态字节, plc, OnPrimerRemovalCmd, OnBeforePrimerRemovalAck);

            // 消息服务
            //StatusNotificationService.Init(NodeID_流程上报控制字节, NodeID_流程上报上位机状态字节, plc, OnStatusNotificationCmd);
        }
        return base.Init(productionLineInfo);
    }

    public bool LoadPrimerRemovalTable()
    {
        //string fileName = "PrimerRemovalTable.json";
        string fileName = "qudiqi_Datas.json";
        var cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");
        string configFilePath = Path.Combine(cfg.ConfigDir, fileName);
        if (System.IO.File.Exists(configFilePath))
        {
            //ToolTcp = Pose.Create();
            //bool bRet = RP.Common.Json.JsonExtension.FromJsonFile(this, configFilePath);
            List< PrimerRemovalOffset>? list = RP.Common.Json.JsonExtension.FromJsonFile<List<PrimerRemovalOffset>>(configFilePath);
            if (null != list)
            {
                PrimerRemovalDict.Clear();
                list.ForEach(x => {
                    if (PrimerRemovalDict.TryGetValue(x.Name, out var oldValue))
                    {
                        log.Warn($"去底漆配置重复，名称:[{x.Name}]，X={oldValue.X:F2}, Z={oldValue.Z:F2}, Angle={oldValue.Angle:F2}, 新值为： X={x.X:F2}, Z={x.Z:F2}, Angle={x.Angle:F2}。");
                    }
                    else
                    {
                        PrimerRemovalDict[x.Name] = x;
                    }
                });
                log.Info($"去底漆取配置:[{configFilePath}]成功。");
                return true;
            }
            else
            {
                log.Error($"去底漆读取配置:[{configFilePath}]失败！请检查是否格式不对？");
            }
        }
        return false;
    }

    string PrimerRemovalCompensationTableFile
    {
        get
        {
            string fileName = "PrimerRemovalCompensationTable.json";
            var cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");
            string configFilePath = Path.Combine(cfg.ConfigDir, fileName);
            return configFilePath;
        }
    }

    public bool LoadPrimerRemovalCompensationTable()
    {
        string configFilePath = PrimerRemovalCompensationTableFile;
        if (System.IO.File.Exists(configFilePath))
        {
            List<PrimerRemovalCompensation>? list = RP.Common.Json.JsonExtension.FromJsonFile<List<PrimerRemovalCompensation>>(configFilePath);
            if (null != list)
            {
                PrimerRemovalCompensationTable.Clear();
                PrimerRemovalCompensationTable.AddRange(list);
                log.Info($"去底漆补偿数据读取配置:[{configFilePath}]成功。");
                return true;
            }
            else
            {
                log.Error($"去底漆补偿数据读取配置:[{configFilePath}]失败！请检查是否格式不对？");
            }
        }
        else
        {
            log.Warn($"去底漆补偿数据配置:[{configFilePath}]不存在！生成默认数据,并保存");
            PrimerRemovalCompensationTable.Clear();
            PrimerRemovalCompensationTable.Add(new PrimerRemovalCompensation() { Pattern = "", Angle = 0.0f, X = 0.0f, Z = 0.0f, Comment = "全局补偿" });
            PrimerRemovalCompensationTable.Add(new PrimerRemovalCompensation() { Pattern = "HP*", Angle = 0.0f, X = 0.0f, Z = 0.0f, Comment = "球扁钢" });
            PrimerRemovalCompensationTable.Add(new PrimerRemovalCompensation() { Pattern = "L*", Angle = 0.0f, X = 0.0f, Z = 0.0f, Comment = "角钢" });
            PrimerRemovalCompensationTable.Add(new PrimerRemovalCompensation() { Pattern = "FB*", Angle = 0.0f, X = 0.0f, Z = 0.0f, Comment = "扁钢" });
            SavePrimerRemovalCompensationTable();
            return true;
        }
        return false;
    }

    public bool SavePrimerRemovalCompensationTable()
    {
        try
        {
            string configFilePath = PrimerRemovalCompensationTableFile;
            bool bRet = RP.Common.Json.JsonExtension.ToJsonFile(PrimerRemovalCompensationTable, configFilePath);
            if (bRet)
            {
                log.Info($"去底漆补偿数据保存配置:[{configFilePath}]成功，共 {PrimerRemovalCompensationTable.Count} 条记录。");
                return true;
            }
            else
            {
                log.Error($"去底漆补偿数据保存配置:[{configFilePath}]失败！");
                return false;
            }
        }
        catch (Exception ex)
        {
            log.Error($"保存去底漆补偿数据时出错: {ex.Message}");
            return false;
        }
    }


    #endregion  Constructor

    /// <summary>
    /// 查询是否零件已经加工过
    /// </summary>
    /// <param name="orderPartIdStr">orderPart的id</param>
    /// <returns>返回是否零件已经加工过</returns>
    public override async Task<bool> GetIsPartProcessed(string orderPartIdStr)
    {
        log.Debug($"Start WGQ_GetIsPartProcessed({orderPartIdStr})");

        var recordedTime = CheckAndRecordIfFirstSeen(orderPartIdStr, "Dump/Execution/processed_part_records.txt");
        if (recordedTime.HasValue)
        {
            this.LogError($"加工零件ID重复加载，Id={orderPartIdStr}, 首次记录时间={recordedTime:yyyy-MM-dd HH:mm:ss}。");
            return true;
        }

        return false;

    }

    #region EventHandler

    //int unloadPartIdx = -1;
    byte _primerRemovalParam = 0;
    //string unloadNestId = "";
    protected async Task<int> OnBeforePrimerRemovalAck(int cmd)
    {
        _primerRemovalParam = await PrimerRemovalService.ReadValueAsync<Byte>(NodeID_除底漆参数字节);
        return 0;
    }

    /// <summary>
    /// 喷墨命令处理
    /// </summary>
    /// <param name="cmd"></param>
    /// <returns></returns>
    protected async Task<int> OnPrimerRemovalCmd(int cmd)
    {
        this.LogInfo($"OnPrimerRemovalCmd除底漆控制服务:开始");
        byte param = _primerRemovalParam;

        除底漆上位机状态字_Value status = 除底漆上位机状态字_Value.状态正常;
        ActivityResult ret = ActivityResult.Completed;

        除底漆参数字节_Value primerRemovalParam = (除底漆参数字节_Value)param;
        if (除底漆参数字节_Value.查询偏移 == primerRemovalParam)
        {
            this.LogInfo($"执行查询偏移");
            string profileSpec = await PrimerRemovalService.ReadValueAsync<string>(NodeID_型材规格字符串);
            this.LogInfo($"型材规格字符串={profileSpec}");
            // 写入后处理正在执行状态
            var bret = await PrimerRemovalService.WriteStatusByteAsync((byte)除底漆上位机状态字_Value.正在执行后处理);
            if (!bret)
            {
                status = 除底漆上位机状态字_Value.执行错误;
                return (int)status;
            }

            //if(PrimerRemovalDict.TryGetValue(profileSpec, out var offset))
            PrimerRemovalOffset offset = new PrimerRemovalOffset();
            bool bFindSpec = false;
            foreach (var item in PrimerRemovalDict)
            {
                if (profileSpec.StartsWith(item.Value.Name, StringComparison.OrdinalIgnoreCase))
                {
                    offset = item.Value;
                    bFindSpec = true;
                    break;
                }
                if (profileSpec.StartsWith(item.Value.FullName, StringComparison.OrdinalIgnoreCase))
                {
                    offset = item.Value;
                    bFindSpec = true;
                    break;
                }
            }
            if (bFindSpec)
            {
                this.LogInfo($"找到型材[{profileSpec}]的除底漆偏移：X={offset.X:F2}, Z={offset.Z:F2}, Angle={offset.Angle:F2}。");
                log.Info($"补偿表长度{PrimerRemovalCompensationTable.Count}。开始查找补偿...");
                bool bFindCompensation = false;
                // 匹配补偿
                foreach(var item in PrimerRemovalCompensationTable)
                {
                    if(string.IsNullOrEmpty(item.Pattern) && ( item.X != 0 || item.Z != 0 || item.Angle != 0 ))
                    {
                        log.Info($"应用全局补偿: X={item.X:F2}, Z={item.Z:F2}, R={item.Angle:F2}");
                        offset.X += item.X;
                        offset.Z += item.Z;
                        offset.Angle += item.Angle;
                        bFindCompensation = true;
                    }
                    else if(profileSpec.StartsWith(item.Pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        log.Info($"应用补偿[{item.Pattern}]{item.Comment}: X={item.X:F2}, Z={item.Z:F2}, R={item.Angle:F2}");
                        offset.X += item.X;
                        offset.Z += item.Z;
                        offset.Angle += item.Angle;
                        bFindCompensation = true;
                    }
                }
                if(!bFindCompensation)
                {
                    string tableContent = string.Join(", ", PrimerRemovalCompensationTable.Select(p => p.Pattern));
                    log.Warn($"型材[{profileSpec}]没匹配到除底漆偏移补偿。补偿表长度{PrimerRemovalCompensationTable.Count}: {tableContent}");
                                    }

                // 写入偏移量
                bool writeXRet = await PrimerRemovalService.WriteValueAsync<float>(NodeID_偏移量X, offset.X);
                bool writeZRet = await PrimerRemovalService.WriteValueAsync<float>(NodeID_偏移量Z, offset.Z);
                bool writeRRet = await PrimerRemovalService.WriteValueAsync<float>(NodeID_偏移量R, offset.Angle);
                if (!writeXRet || !writeRRet || !writeZRet)
                {
                    this.LogWarn($"写入除底漆偏移量失败，X写入结果={writeXRet}，Z写入结果={writeZRet}，R写入结果={writeRRet}。");
                    status = 除底漆上位机状态字_Value.执行错误;
                    return (int)status;
                }
                this.LogInfo($"写入除底漆偏移量成功，X={offset.X:F2},Z={offset.Z:F2}，R={offset.Angle:F2}。");
                status = 除底漆上位机状态字_Value.执行完成;
            }
            else
            {
                this.LogWarn($"未找到型材[{profileSpec}]的除底漆偏移配置，无法执行除底漆偏移查询。");
                status = 除底漆上位机状态字_Value.开始查询失败;
                return (int)status;
            }
            status = 除底漆上位机状态字_Value.执行完成;
        }
        else
        {
            this.LogWarn($"不支持的除底漆参数={param}, 无法执行。");
            status = 除底漆上位机状态字_Value.参数不支持;
            return (int)status;
        }

        return (int)status;
    }



    /// <summary>
    /// 流程通知命令处理
    /// </summary>
    /// <param name="cmd"></param>
    /// <returns></returns>
    protected async Task<int> OnStatusNotificationCmd(int cmd)
    {
        log.Info($"OnStatusNotificationCmd 流程通知:开始");
        byte param = _primerRemovalParam;

        通用状态字节_Value status = 通用状态字节_Value.状态正常;
        ActivityResult ret = ActivityResult.Completed;






        status = 通用状态字节_Value.执行完成;
        log.Info($"OnStatusNotificationCmd 流程通知:结束");

        return (int)status;
    }

    #endregion EventHandler

}
