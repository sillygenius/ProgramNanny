using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RDPC = Robim.Data.Process.Cutting;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// 设备通知，主要用于PLC的消息
    /// </summary>
    public enum MachineNotifications
    {
        Unkown = 0,
        SprayStart = 1,     // 喷码开始
        SprayFinish = 2,    // 喷码结束
        Error = 0x80,
    };

    /// <summary>
    /// 设备事件处理接口
    /// </summary>
    public interface IMachineEventHandler
    {
        /// <summary>
        /// 型材来了，请求型材信息
        /// </summary>
        /// <returns>返回型材nest信息</returns>
        RDPC.Nest OnNewNestInfoRequest();

        /// <summary>
        /// 设备消息通知
        /// </summary>
        /// <param name="notification">通知类型</param>
        /// <param name="nestID"></param>
        /// <param name="partIndex"></param>
        /// <param name="macroIndex"></param>
        /// <param name="msg"></param>
        void OnMachineNotifications(MachineNotifications notification, string nestID, int partIndex, int macroIndex, string msg);
    }
}
