using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DeviceStatus = Robim.Data.Device.DeviceStatus;
using DeviceName = Robim.Data.Device.DeviceName;
using RP.Log;

namespace Robim.Device.JingHang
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
                case DeviceName.CuttingRobot:
                    return GetDeviceState("robot");
                case DeviceName.SprayingRobot:
                    //return GetDeviceState("spray_robot");
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_STATUS_喷码机器人连接状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.InkjetPrinter:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_STATUS_喷码机连接状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.Barometer:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_STATUS_气压状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.PlasmaPower:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_STATUS_等离子电源状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                case DeviceName.DustRemovalEquipment:
                    return await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_STATUS_除尘设备状态, true) == (Byte)1 ? DeviceStatus.Normal : DeviceStatus.Error;
                default:
                    return DeviceStatus.Unknown;
            }
        }
    }
}
