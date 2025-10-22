using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ILogger = RP.Log.ILogger;
using WebResponse = Robim.Execution.Test.DTO.WebResponse;


namespace Robim.Execution.Test.Monitor
{
    public static class FuncPublicStaticClass
    {
        // 默认的日志实现
        private static FunAuxiliaryPublicClass funAuxiliaryPublicClass =  new FunAuxiliaryPublicClass();
        private static ILogger _logger = funAuxiliaryPublicClass.Logger;

        // 可以在程序启动时更换实现
        public static void SetLogger(ILogger logger) => _logger = logger;

        #region http
        /// <summary>
        /// HTTPPOST请求
        /// </summary>
        /// <param name="url"></param>
        /// <param name="requestRobotDto"></param>
        /// <returns></returns>
        public static async Task<WebResponse?> HTTPPOST<T>(string url, T requestDto)
        {
            // 创建 HttpClient 实例
            using (HttpClient client = new HttpClient())
            {
                WebResponse webResponse = new WebResponse();
                try
                {
                    // 将 DTO 对象序列化为 JSON
                    string jsonContent = JsonSerializer.Serialize(requestDto);
                    HttpContent httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                    // 发送 POST 请求
                    HttpResponseMessage response = await client.PostAsync(url, httpContent);

                    // 检查响应状态码
                    if (response.IsSuccessStatusCode)
                    {
                        // 读取并反序列化响应内容
                        string responseBody = await response.Content.ReadAsStringAsync();
                        var options = new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true,
                        };
                        webResponse = JsonSerializer.Deserialize<WebResponse>(responseBody, options);
                        if (webResponse.Code == 0)
                        {
                            _logger.LogInformation($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                        else
                        {
                            _logger.LogError($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                    }
                    else
                    {
                        _logger.LogError($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
                    }
                }
                catch (Exception ex)
                {
                    // 处理异常
                    _logger.LogError($"An error occurred: {ex.Message}");
                }
                return webResponse;
            }
        }

        public static async Task<WebResponse?> HTTPGET(string url)
        {
            // 创建 HttpClient 实例
            using (HttpClient client = new HttpClient())
            {
                WebResponse webResponse = new WebResponse();
                try
                {
                    // 发送 GET 请求
                    HttpResponseMessage response = await client.GetAsync(url);

                    if (response.IsSuccessStatusCode)
                    {
                        // 确保请求成功
                        response.EnsureSuccessStatusCode();

                        // 读取响应内容
                        string responseBody = await response.Content.ReadAsStringAsync();

                        var options = new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true,
                        };
                        webResponse = JsonSerializer.Deserialize<WebResponse>(responseBody, options);

                        if (webResponse.Code == 0)
                        {
                            _logger.LogInformation($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                        else
                        {
                            _logger.LogError($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                    }
                    else
                    {
                        _logger.LogError($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
                    }

                }
                catch (HttpRequestException e)
                {
                    _logger.LogError($"Exception Caught! Message :{e.Message}");
                }
                return webResponse;
            }
        }
        #endregion
    }
}
