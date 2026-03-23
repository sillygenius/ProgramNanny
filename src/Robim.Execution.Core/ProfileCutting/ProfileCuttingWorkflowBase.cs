using Robim.Execution.Workflow;
using RP.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// 型钢切割工作流基类
    /// </summary>
    /// <typeparam name="TContext"></typeparam>
    /// <typeparam name="TChildAction"></typeparam>
    /// <typeparam name="TChildContext"></typeparam>
    public class ProfileCuttingWorkflowBase<TContext, TChildAction, TChildContext> 
        : Sequence<TContext, TChildAction, TChildContext> 
        where TContext : ActivityContext
        where TChildContext : ActivityContext
    {

        /// <summary>
        /// RP.Log
        /// </summary>
        protected static RP.Log.ILogger log = RP.Log.LogManager.GetLogger(typeof(ProfileCuttingWorkflowBase<TContext, TChildAction, TChildContext>));

        private static readonly object _recordLocker = new();
        private static readonly Dictionary<string, Dictionary<string, DateTime>> _cacheByFilePath = new(StringComparer.OrdinalIgnoreCase);


        public ProfileCuttingWorkflowBase()
            : base()
        {
        }


        #region ExecuteMethod

        /// <summary>
        /// 添加设置机器人寄存器指令到Process
        /// </summary>
        /// <param name="prc">需要添加的Process</param>
        /// <param name="regIndex">寄存器地址</param>
        /// <param name="value">寄存器值</param>
        /// <param name="comment">输出日志的名称</param>
        protected void AddSetVar(RDP.Process prc, int regIndex, float value, string comment = "")
        {
            prc.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(regIndex, value));
            log.Info($"R[{regIndex}]{comment}={value:F2}。");
        }

        protected void AddSetVar(RDP.Process prc, int regIndex, int value, string comment = "")
        {
            prc.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(regIndex, value));
            log.Info($"R[{regIndex}]{comment}={value}。");
        }


        protected void AddCustomCommand(RDP.Process prc, string cmd, string comment = "")
        {
            if (prc.ProcessSequence == null)
            {
                prc.ProcessSequence = new RDP.ProcessSequence();
            }
            AddCustomCommand(prc.ProcessSequence, cmd, comment);
        }

        protected void AddCustomCommand(RDP.ProcessSequence prcSeq, string cmd, string comment = "")
        {
            prcSeq.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = cmd } });
            log.Info($"CustomCommand={cmd}。{comment}");

        }

        /// <summary>
        /// 生成后处理脚本
        /// </summary>
        /// <param name="processName">生成的后处理名称</param>
        /// <param name="postScriptName">调用的内置后处理名称</param>
        /// <param name="procAction"></param>
        /// <returns></returns>
        public RDP.Process GenPostScript(
            string processName, string postScriptName, Action<RDP.Process>? procAction = null
        )
        {
            log.Info($"生成后处理[{processName}]");

            RDP.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = processName;

            if (procAction is not null)
            {
                procAction(scriptProcess);
            }

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" CALL {postScriptName}" } });

            return scriptProcess;
        }

        /// <summary>
        /// 生成并上传后处理脚本
        /// </summary>
        /// <param name="robot"></param>
        /// <param name="processName"></param>
        /// <param name="postScriptName"></param>
        /// <param name="procAction"></param>
        /// <returns></returns>
        public async Task<ActivityResult> UploadPostScript(Robim.Device.Robot.Robot robot,
                        string processName, string postScriptName, Action<RDP.Process>? procAction = null
            )
        {
            RDP.Process scriptProcess = GenPostScript(processName, postScriptName, procAction);

            ActivityResult aRet = ActivityResult.Completed;
            var procSrc = robot.GenerateRobotProgram(scriptProcess);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            log.Info($"生成后处理{procSrc.Name},开始上传...");
            var bret = robot.UploadScript(procSrc);
            if (!bret)
            {
                log.Error($"后处理{procSrc.Name}上传失败！");
                aRet = new ActivityResult(ActivityState.Failed, $"切割后处理{procSrc.Name}上传失败！");
            }
            else
            {
                log.Info($"后处理{procSrc.Name},上传成功。耗时：{sw.Elapsed.ToString("g")}");
                aRet = ActivityResult.Completed;
            }
            return await Task.FromResult(aRet);
        }

        /// <summary>
        /// 执行后处理脚本
        /// </summary>
        /// <param name="robot"></param>
        /// <param name="processName"></param>
        /// <param name="waitForComplete"></param>
        /// <param name="taskName"></param>
        /// <param name="memberName"></param>
        /// <returns></returns>
        public async Task<ActivityResult> RunPostScript(Robim.Device.Robot.Robot robot, string processName, bool waitForComplete = true,
            string taskName = "", [CallerMemberName] string memberName = "")
        {
            log.Info($"开始[{taskName}].{memberName}后处理[{processName}]。");

            var ret = robot.RunScript(processName, CancellationToken);

            if (!ret)
            {
                log.Error($"后处理[{processName}]运行失败！");
                return await Task.FromResult(new ActivityResult(ActivityState.Failed, $"后处理[{processName}]运行失败！"));
            }

            if(waitForComplete)
            {
                var aret = await WaitForPostScriptFinish(robot);
                if(!aret.IsCompleted)
                {
                    log.Error($"等待后处理[{processName}]执行完成失败！");
                    return await Task.FromResult(new ActivityResult(ActivityState.Failed, $"等待后处理[{processName}]执行完成失败！"));
                }
            }

            log.Info($"[{taskName}].{memberName},后处理[{processName}]运行成功。");

            return await Task.FromResult(ActivityResult.Completed);
        }

        /// <summary>
        /// 等待后处理脚本执行完成 
        /// </summary>
        /// <param name="robot"></param>
        /// <returns></returns>
        public async Task<ActivityResult> WaitForPostScriptFinish(Robim.Device.Robot.Robot robot)
        {
            var wr = await robot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                log.Error($"等待机械臂[{robot.Name}]执行失败：{wr}");
                return ActivityResult.Failed;
            }
            log.Info($"等待机械臂[{robot.Name}]执行成功。");
            return ActivityResult.Completed;
        }

        #endregion ExecuteMethod



        /// <summary>
        /// 检查指定 key 是否已经记录过。
        /// 如果未记录过，则可按参数决定是否记录当前时间；
        /// 如果已经记录过，则返回历史记录时间。
        /// </summary>
        /// <param name="key">唯一标识字符串</param>
        /// <param name="filePath">记录文件路径，默认 processed_records.txt</param>
        /// <param name="shouldRecord">是否在未命中时写入记录。默认false（仅检查不记录）</param>
        /// <returns>
        /// 已记录过：返回历史记录时间；
        /// 未记录过：返回 null（若shouldRecord=true则会自动记录当前时间）。
        /// </returns>
        /// <remarks>
        /// 特性：
        /// 1. 使用内存 Dictionary 进行 O(1) 查询。
        /// 2. 数据持久化到本地文件。
        /// 3. 文件格式：key|yyyy-MM-dd HH:mm:ss
        /// 4. 自动清理超过 keepDays 的历史记录。
        /// 5. 线程安全。
        /// </remarks>
        public static DateTime? CheckAndRecordIfFirstSeen(string key, string filePath = "processed_records.txt", bool shouldRecord = false)
        {
            const int keepDays = 30;

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("key不能为空", nameof(key));
            }

            if (string.IsNullOrWhiteSpace(filePath))
            {
                filePath = "processed_records.txt";
            }

            var normalizedFilePath = Path.GetFullPath(filePath);

            lock (_recordLocker)
            {
                if (!_cacheByFilePath.TryGetValue(normalizedFilePath, out var cache))
                {
                    cache = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

                    bool needRewrite = false;
                    DateTime expireTime = DateTime.Now.AddDays(-keepDays);

                    if (File.Exists(normalizedFilePath))
                    {
                        foreach (var line in File.ReadLines(normalizedFilePath))
                        {
                            if (string.IsNullOrWhiteSpace(line))
                                continue;

                            var parts = line.Split('|');
                            if (parts.Length != 2)
                                continue;

                            if (!DateTime.TryParse(parts[1], out var time))
                                continue;

                            if (time < expireTime)
                            {
                                needRewrite = true;
                                continue;
                            }

                            cache[parts[0]] = time;
                        }
                    }

                    _cacheByFilePath[normalizedFilePath] = cache;

                    if (needRewrite)
                    {
                        var dir = Path.GetDirectoryName(normalizedFilePath);
                        if (!string.IsNullOrWhiteSpace(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }

                        File.WriteAllLines(
                            normalizedFilePath,
                            cache.Select(x => $"{x.Key}|{x.Value:yyyy-MM-dd HH:mm:ss}")
                        );
                    }
                }

                if (cache.TryGetValue(key, out var recordedTime))
                {
                    log.Warn($"找到[{key}]在{recordedTime}加工过， 如果需要清除记录，可以手工删除文件[{filePath}]");
                    return recordedTime;
                }

                if (!shouldRecord)
                {
                    return null;
                }

                var now = DateTime.Now;
                cache[key] = now;

                var folder = Path.GetDirectoryName(normalizedFilePath);
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.AppendAllText(
                    normalizedFilePath,
                    $"{key}|{now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}"
                );

                return null;
            }
        }
    }
}
