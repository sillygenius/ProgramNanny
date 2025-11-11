using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using WebResponse = Robim.Execution.Test.DTO.WebResponse;


namespace Robim.Execution.Test.Monitor
{
    public static class FuncPublicStaticClass
    {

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
                            Console.WriteLine($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                        else
                        {
                            Console.WriteLine($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                    }
                    else
                    {
                        Console.WriteLine($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
                    }
                }
                catch (Exception ex)
                {
                    // 处理异常
                    Console.WriteLine($"An error occurred: {ex.Message}");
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
                            Console.WriteLine($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                        else
                        {
                            Console.WriteLine($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
                        }
                    }
                    else
                    {
                        Console.WriteLine($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
                    }

                }
                catch (HttpRequestException e)
                {
                    Console.WriteLine($"Exception Caught! Message :{e.Message}");
                }
                return webResponse;
            }
        }
        #endregion
    }
}
