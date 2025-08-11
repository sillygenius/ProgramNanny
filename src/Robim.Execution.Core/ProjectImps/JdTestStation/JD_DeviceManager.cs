using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DeviceStatus = Robim.Data.Device.DeviceStatus;
using DeviceName = Robim.Data.Device.DeviceName;
using RP.Log;

namespace Robim.Device.JdTestStation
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
            //StartBackgroundWorker();
            return true;
        }

        /// <summary>
        /// 后台处理函数
        /// </summary>
        protected override void BackroundWorker()
        {
            //this.LogDebug($"DeviceManager BackroundWorker: interval = {BackgroundWorkerInterval}ms");
            base.BackroundWorker();
        }

        /// <summary>
        /// 根据名称的枚举获取设备的状态
        /// </summary>
        /// <param name="deviceName"></param>
        /// <returns></returns>
        public override async Task<DeviceStatus> GetDeviceStateAsync(DeviceName deviceName)
        {
            var plc = GetDevice<Robim.Device.PLC.ProfilePLC>();
            switch (deviceName)
            {
                default:
                    return DeviceStatus.Unknown;
            }
        }
    }
}
