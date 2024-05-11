using log4net;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Test
{
    public class Log4NetLoggerAdapter : ILogger
    {
        private readonly ILog _log;

        public Log4NetLoggerAdapter(ILog log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public IDisposable BeginScope<TState>(TState state)
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            // 这里根据 logLevel 和 log4net 的级别进行对应判断
            switch (logLevel)
            {
                case LogLevel.Trace:
                case LogLevel.Debug:
                    return _log.IsDebugEnabled;
                case LogLevel.Information:
                    return _log.IsInfoEnabled;
                case LogLevel.Warning:
                    return _log.IsWarnEnabled;
                case LogLevel.Error:
                    return _log.IsErrorEnabled;
                case LogLevel.Critical:
                    return _log.IsFatalEnabled;
                default:
                    return false;
            }
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            // 调用相应的 log4net 方法记录日志
            switch (logLevel)
            {
                case LogLevel.Trace:
                case LogLevel.Debug:
                    _log.Debug(formatter(state, exception), exception);
                    break;
                case LogLevel.Information:
                    _log.Info(formatter(state, exception), exception);
                    break;
                case LogLevel.Warning:
                    _log.Warn(formatter(state, exception), exception);
                    break;
                case LogLevel.Error:
                    _log.Error(formatter(state, exception), exception);
                    break;
                case LogLevel.Critical:
                    _log.Fatal(formatter(state, exception), exception);
                    break;
                default:
                    _log.Warn($"Encountered unknown log level {logLevel}, writing as Info.");
                    _log.Info(formatter(state, exception), exception);
                    break;
            }
        }


    }
}
