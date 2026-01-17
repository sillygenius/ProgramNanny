using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Data.Device;
using RP.Log;
using DeviceStatus = Robim.Data.Device.DeviceStatus;

namespace Robim.Device.WaiGaoQiao;

public class DeviceManager : Robim.Device.ZhongYuan_b.DeviceManager
{
    protected string DefaultRobotName = "robot";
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
        // 加载规划场景
        //log.Info($"加载切割机器人规划场景...");
        //var cutRobot = GetDevice<Robim.Device.Robot.Robot>(DefaultRobotName);
        //if(cutRobot?.LoadPlanner() != true)
        //{
        //    log.Error($"加载切割机器人规划场景失败！");
        //    return false;
        //}
        //log.Info($"加载切割机器人规划场景成功。");
        return true;
    }
}
