using Robim.Data.Process.Cutting;
using RP.Log;

namespace Robim.Execution.ProfileCutting.JingHang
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


        /// <summary>
        /// 查询是否零件已经加工过
        /// </summary>
        /// <param name="orderPartIdStr">orderPart的id</param>
        /// <returns>返回是否零件已经加工过</returns>
        public override async Task<bool> GetIsPartProcessed(string orderPartIdStr)
        {
            log.Debug($"Start JH_GetIsPartProcessed({orderPartIdStr})");
            // 构建请求 URL
            string url = $"http://localhost:8081/web-cam/api/xn/notice/isPartProcessed?orderPartIdStr={orderPartIdStr}";
            bool result = await HttpPostRequest<bool>(url, null);
            log.Debug($"End JH_GetIsPartProcessed({orderPartIdStr}) = {result}");
            return result;

        }

        #region EventHandler


        #endregion EventHandler

    }
}
