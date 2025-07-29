using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace OncfConnector.Models
{

    public class WcfRestClientSnapshot : IWcfRestClientSnapshot
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ILogger<WcfRestClientSnapshot> _logger;

        public WcfRestClientSnapshot(HttpClient httpClient, IConfiguration config, ILogger<WcfRestClientSnapshot> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _logger = logger;
        }

        public async Task<TResponse> PostAsync<TRequest, TResponse>(string endpoint, TRequest request)
        {
            var baseUrl = _config["WcfServiceSnapshotEndpoint"]; // ex: "https://localhost:5001/"
            var fullUrl = $"{baseUrl.TrimEnd('/')}/{endpoint.TrimStart('/')}";

            _logger.LogInformation("Calling {Url} with payload: {@Payload}", fullUrl, request);

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var httpResponse = await _httpClient.PostAsync(fullUrl, content);

            httpResponse.EnsureSuccessStatusCode();

            var responseBody = await httpResponse.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<TResponse>(responseBody, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            })!;
        }
    }


}
