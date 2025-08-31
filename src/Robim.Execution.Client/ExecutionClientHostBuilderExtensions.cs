using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Robim.Execution.Service.ProfileFabrication;
using System;

namespace Robim.Execution.Client.ProfileFabrication;
public static class ExecutionClientHostBuilderExtensions
{
    public static IHostBuilder UseExecutionClient(this IHostBuilder builder, string url)
    {
        if (builder == null)
        {
            throw new ArgumentNullException("builder");
        }

        builder.ConfigureServices(delegate (HostBuilderContext _, IServiceCollection collection)
        {
            collection.AddSingleton<IProfileFabrication>(new ExecutionClient(url));
        });
        return builder;
    }
}
