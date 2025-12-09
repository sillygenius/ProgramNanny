using NPOI.SS.UserModel;
using Org.BouncyCastle.Asn1;
using Robim.Data.Process.Cutting;

namespace Robim.Execution.ProfileCutting.ZhongYuan
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestWorkflow : Robim.Execution.ProfileCutting.NestWorkflow
    {
        #region Properties

        #endregion  Properties

        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestWorkflow(WorkflowConfig? config = null)
            : base(config)
        {

        }
        #endregion  Constructor

        #region EventHandler


        #endregion EventHandler

        #region Method
        public CancellationToken GetCancellationToken()
        {
            return base.CancellationToken;
        }

        public void  OrderPartStatusChange(NestWorkflowEventType nestWorkflowEventType, Workflow.ActivityEvent activityEvent)
        {
            TriggerNestWorkflowStateChanged(nestWorkflowEventType, activityEvent);
        }

        /// <summary>
        /// Nest数据准备
        /// </summary>
        /// <param name="newNest"></param>
        public override async Task<Nest?> PrepareNestAsync(Nest? newNest, bool onlyWait = false)
        {
            return await Task.FromResult(newNest);
        }
        #endregion


        #region 复选框
        /// <summary>
        /// 跳过小车寻料
        /// </summary>
        public bool SkipCarSearchMaterial { get; set; } = false;

        /// <summary>
        /// 跳过推料至切割房前传感器位
        /// </summary>
        public bool SkipPushProfileToCuttinRoomSensorPosition { get; set; } = false;

        /// <summary>
        /// 跳过推料至点激光测量粗定位
        /// </summary>
        public bool SkipPushProfileToLaserMeasurementRoughPositioning{ get; set; } = false;

        /// <summary>
        /// 跳过型材定位步骤
        /// </summary>
        public bool SkipProfilePositioningStep { get; set; } = false;

        /// <summary>
        /// 跳过点激光测量动作直接读机器人点激光值
        /// </summary>
        public bool SkipPointLaserMeasurementStep { get; set; } = false;

        /// <summary>
        /// 空跑流程
        /// </summary>
        public bool EmptyRunProcess{ get; set; } = false;

        /// <summary>
        /// 跳过机器人在home位手动外部轴禁止运动功能
        /// </summary>
        public bool SkipRobotHomeExternalAxisMovement{ get; set; } = false;
        #endregion


    }
}
