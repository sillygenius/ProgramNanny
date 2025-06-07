using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Data.Device;
using RP.Log;
using DeviceStatus = Robim.Data.Device.DeviceStatus;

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
            //var bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_喷码机连接状态, isConnected, true);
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
                case DeviceName.CuttingRobot:
                    return GetDeviceState("robot");
                case DeviceName.SprayingRobot:
                    return GetDeviceState("spray_robot");
                case DeviceName.InkjetPrinter:
                    return GetDeviceState("printer");
                case DeviceName.Barometer:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_STATUS_气压状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.PlasmaPower:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_STATUS_等离子电源状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.DustRemovalEquipment:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_STATUS_除尘设备状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                default:
                    return DeviceStatus.Unknown;
            }
        }
    }
}
