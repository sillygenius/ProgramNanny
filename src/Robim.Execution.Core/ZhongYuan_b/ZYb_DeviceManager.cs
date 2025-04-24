using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RP.Log;

namespace Robim.Device.ZhongYuan_b
{
    public class DeviceManager : Robim.Device.DeviceManager
    {
        public DeviceManager() : base()
        {
        }

        /// <summary>
        /// 在LoadConfig执行之后调用
        /// 如果返回值为false,LoadConfig也会返回false
        /// </summary>
        /// <returns></returns>
        protected override bool OnPostLoadConfig()
        {
            StartBackgroundWorker();
            return true;
        }

        /// <summary>
        /// 后台处理函数
        /// </summary>
        protected override void BackroundWorker()
        {
            //this.LogDebug($"DeviceManager BackroundWorker: interval = {BackgroundWorkerInterval}ms");
            base.BackroundWorker();


            // 把喷码的连接状态写给plc
            var printer = GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            var plc = GetDevice<Robim.Device.PLC.ProfilePLC>();
            bool isConnected = printer.IsConnected;
            var bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_喷码机连接状态, isConnected, true);
        }
    }
}
