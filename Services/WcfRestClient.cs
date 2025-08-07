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

    public class WcfRestClient : IWcfRestClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<WcfRestClient> _logger;
        private readonly IConfiguration _config;

        public WcfRestClient(HttpClient httpClient, ILogger<WcfRestClient> logger, IConfiguration config)
        {
            _httpClient = httpClient;
            _logger = logger;
       

            // Optionnel : définir l'URL de base si elle est constante
            if (_httpClient.BaseAddress == null)
            {

                _httpClient.BaseAddress = new Uri("https://41.137.246.219:8445/ONCF_Proxy_Client_Gateway/ProxyService.svc");
            }

            _config = config;
        }

        public async Task<TResponse> PostAsync<TRequest, TResponse>(string relativeUrl, TRequest requestBody, JsonSerializerOptions options)
        {
            try
            {
                var flags = Environment.UserInteractive
    ? X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet
    : X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.Exportable;

           
                var cert = new X509Certificate2(_config["CertificateSettings:Path"], _config["CertificateSettings:Password"],
                    flags);



                Console.WriteLine($"Certificat chargé : {cert.Subject}, clé privée présente: {cert.HasPrivateKey}");
                _logger.LogInformation($"Certificat chargé : {cert.Subject}, clé privée présente: {cert.HasPrivateKey}");
       
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur chargement certificat : {ex.Message}");
                _logger.LogInformation($"Erreur chargement certificat : {ex.Message}");
            }
            try
            {
                //string json = JsonSerializer.Serialize(requestBody);
              //var content = new StringContent(json, Encoding.UTF8, "application/json");

                var json = JsonSerializer.Serialize(requestBody, options);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var baseUrl = _config["WcfServiceEndpoint"]; 
                var fullUrl = $"{baseUrl.TrimEnd('/')}/{relativeUrl.TrimStart('/')}";
                _logger.LogInformation("POST vers {Url} avec corps : {Body}", relativeUrl, content);

                var response = await _httpClient.PostAsync(fullUrl, content);
                var responseJson = await response.Content.ReadAsStringAsync();

                _logger.LogInformation("Réponse de {Url} : {Response}", relativeUrl, responseJson);

                response.EnsureSuccessStatusCode();

                return JsonSerializer.Deserialize<TResponse>(responseJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l’appel HTTP POST vers {Url}", relativeUrl);
                throw;
            }
        }
    }
    //public class WcfRestClient : IWcfRestClient
    //{
    //    private readonly HttpClient _httpClient;
    //    private readonly IConfiguration _config;
    //    private readonly ILogger<WcfRestClient> _logger;

    //    public WcfRestClient(HttpClient httpClient, IConfiguration config, ILogger<WcfRestClient> logger)
    //    {
    //        _httpClient = httpClient;
    //        _config = config;
    //        _logger = logger;
    //    }

    //    public async Task<TResponse> PostAsync<TRequest, TResponse>(string endpoint, TRequest request)
    //    {
    //        var baseUrl = _config["WcfServiceEndpoint"]; // ex: "https://localhost:5001/"
    //        var fullUrl = $"{baseUrl.TrimEnd('/')}/{endpoint.TrimStart('/')}";

    //        _logger.LogInformation("Calling {Url} with payload: {@Payload}", fullUrl, request);

    //        var json = JsonSerializer.Serialize(request);
    //        var content = new StringContent(json, Encoding.UTF8, "application/json");

    //        var httpResponse = await _httpClient.PostAsync(fullUrl, content);

    //        httpResponse.EnsureSuccessStatusCode();

    //        var responseBody = await httpResponse.Content.ReadAsStringAsync();
    //        return JsonSerializer.Deserialize<TResponse>(responseBody, new JsonSerializerOptions
    //        {
    //            PropertyNameCaseInsensitive = true
    //        })!;
    //    }
    //}

}
