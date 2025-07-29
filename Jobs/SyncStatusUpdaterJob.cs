using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Hangfire;
using AdherentSyncApp.Models;

namespace AdherentSyncApp.Jobs
{
    public class SyncStatusUpdaterJob
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger _logger;
        private readonly IConfiguration _configuration;
        public SyncStatusUpdaterJob(
    IHttpClientFactory httpClientFactory,
    ILogger<SyncStatusUpdaterJob> logger,
    IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _configuration = configuration;
        }

        public async Task Run(ResponseMessage response)
        {
            if (response == null || string.IsNullOrEmpty(response.NumeroAdherent))
            {
                _logger.LogError("Message mal formé ou NumeroAdherent manquant.");
                return;
            }

            var apiBaseUrl = _configuration["AdherentEmitter:ApiUrl"];
            if (string.IsNullOrEmpty(apiBaseUrl))
            {
                _logger.LogError("URL de base de AdherentSqlApi non configurée.");
              //  BackgroundJob.Enqueue<DeadLetterJob>(job => job.ProcessFailedJob(response, "ConfigurationError", "URL de base de AdherentSqlApi non configurée"));
                return;
            }

            var endpoint = $"{apiBaseUrl}/api/Beneficiaries/update-sync-status";
            var requestContent = new StringContent(
                JsonSerializer.Serialize(response),
                Encoding.UTF8,
                "application/json"
            );

            try
            {
                var client = _httpClientFactory.CreateClient();
                var apiResponse = await client.PostAsync(endpoint, requestContent);

                if (apiResponse.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Mise à jour réussie pour NumeroAdherent : {NumeroAdherent}, Statut : {Status}", response.NumeroAdherent, response.Status);
                }
                else
                {
                    var errorContent = await apiResponse.Content.ReadAsStringAsync();
                    _logger.LogWarning("Échec de la mise à jour : {StatusCode}, Détails : {ErrorContent}", apiResponse.StatusCode, errorContent);
              //      BackgroundJob.Enqueue<DeadLetterJob>(job => job.ProcessFailedJob(response, "ApiError", errorContent));
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
              //  BackgroundJob.Enqueue<DeadLetterJob>(job => job.ProcessFailedJob(response, "ApiError", ex.Message));
            }
        }
    }
}