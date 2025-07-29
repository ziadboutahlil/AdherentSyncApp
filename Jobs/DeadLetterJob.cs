//using Microsoft.Extensions.Configuration;
//using Microsoft.Extensions.Logging;
//using System;
//using System.Net.Http;
//using System.Text;
//using System.Text.Json;
//using System.Threading.Tasks;
//using Hangfire;
//using AdherentSyncApp.Models;

//namespace AdherentSyncApp.Jobs
//{
//    public class DeadLetterJob
//    {
//        private readonly ILogger _logger; private readonly IConfiguration _configuration; private readonly IHttpClientFactory _httpClientFactory;
//        public DeadLetterJob(
//    ILogger<DeadLetterJob> logger,
//    IConfiguration configuration,
//    IHttpClientFactory httpClientFactory)
//        {
//            _logger = logger;
//            _configuration = configuration;
//            _httpClientFactory = httpClientFactory;
//        }

//        public async Task ProcessFailedJob(ResponseMessage response, string errorCode, string errorDescription)
//        {
//            try
//            {
//                _logger.LogInformation("Traitement du job en erreur : Action={Action}, NumeroAdherent={NumeroAdherent}, ErrorCode={ErrorCode}",
//                    response?.Action ?? "unknown", response?.NumeroAdherent ?? "unknown", errorCode);

//                // Créer un ResponseMessage si aucun n'est fourni
//                var responseMessage = response ?? new ResponseMessage
//                {
//                    Action = "unknown",
//                    NumeroAdherent = "unknown",
//                    Status = "Failed",
//                    ErrorCode = errorCode,
//                    TechnicalErrorDetails = errorDescription,
//                    OncfErrorDetails = errorCode,
//                    BusinessHeaders = new Dictionary<string, string>
//                {
//                    { "Date", DateTime.UtcNow.ToString("R") },
//                    { "Server", "OncfDeadLetterProcessor" }
//                },
//                    JobId = 0
//                };

//                // Vérifier l'URL de l'API
//                var apiBaseUrl = _configuration["AdherentEmitter:ApiUrl"];
//                if (string.IsNullOrEmpty(apiBaseUrl))
//                {
//                    _logger.LogError("URL de base de AdherentSqlApi non configurée pour NumeroAdherent : {NumeroAdherent}.",
//                        responseMessage.NumeroAdherent);
//                    // TODO: Implémenter une alerte (par exemple, e-mail via SendGrid)
//                    return; // Conserver dans la file deadletter
//                }

//                var endpoint = $"{apiBaseUrl}/api/Beneficiaries/update-sync-status";
//                var requestContent = new StringContent(
//                    JsonSerializer.Serialize(responseMessage),
//                    Encoding.UTF8,
//                    "application/json"
//                );

//                // Gestion des erreurs
//                if (errorCode == "MockApiNotFound")
//                {
//                    _logger.LogError("Erreur critique : Projet MockAPI introuvable pour NumeroAdherent : {NumeroAdherent}. Vérifiez l’URL {ApiUrl}.",
//                        responseMessage.NumeroAdherent, apiBaseUrl);
//                    // TODO: Implémenter une alerte (par exemple, e-mail via SendGrid)
//                    try
//                    {
//                        var client = _httpClientFactory.CreateClient();
//                        var apiResponse = await client.PostAsync(endpoint, requestContent);
//                        if (apiResponse.IsSuccessStatusCode)
//                        {
//                            _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
//                                responseMessage.NumeroAdherent, errorCode);
//                        }
//                        else
//                        {
//                            var errorContent = await apiResponse.Content.ReadAsStringAsync();
//                            _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
//                                apiResponse.StatusCode, errorContent);
//                        }
//                    }
//                    catch (HttpRequestException ex)
//                    {
//                        _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
//                    }
//                    return; // Conserver dans la file deadletter
//                }

//                if (errorCode == "WcfUnexpectedError" || errorDescription.Contains("timeout", StringComparison.OrdinalIgnoreCase))
//                {
//                    _logger.LogInformation("Erreur potentiellement récupérable, tentative de mise à jour du statut pour NumeroAdherent : {NumeroAdherent}",
//                        responseMessage.NumeroAdherent);
//                    try
//                    {
//                        var client = _httpClientFactory.CreateClient();
//                        var apiResponse = await client.PostAsync(endpoint, requestContent);
//                        if (apiResponse.IsSuccessStatusCode)
//                        {
//                            _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
//                                responseMessage.NumeroAdherent, errorCode);
//                            // Job terminé, pas de conservation dans la file
//                            return;
//                        }
//                        else
//                        {
//                            var errorContent = await apiResponse.Content.ReadAsStringAsync();
//                            _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
//                                apiResponse.StatusCode, errorContent);
//                            // Conserver dans la file deadletter
//                            return;
//                        }
//                    }
//                    catch (HttpRequestException ex)
//                    {
//                        _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
//                        // Conserver dans la file deadletter
//                        return;
//                    }
//                }

//                // Autres erreurs : tenter une mise à jour du statut
//                _logger.LogWarning("Aucune action corrective pour ErrorCode: {ErrorCode}, tentative de mise à jour du statut.", errorCode);
//                try
//                {
//                    var client = _httpClientFactory.CreateClient();
//                    var apiResponse = await client.PostAsync(endpoint, requestContent);
//                    if (apiResponse.IsSuccessStatusCode)
//                    {
//                        _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
//                            responseMessage.NumeroAdherent, errorCode);
//                        // Job terminé
//                        return;
//                    }
//                    else
//                    {
//                        var errorContent = await apiResponse.Content.ReadAsStringAsync();
//                        _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
//                            apiResponse.StatusCode, errorContent);
//                        // Conserver dans la file deadletter
//                        return;
//                    }
//                }
//                catch (HttpRequestException ex)
//                {
//                    _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
//                    // Conserver dans la file deadletter
//                    return;
//                }
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Erreur lors du traitement du job en erreur : {ErrorCode}, {ErrorDescription}", errorCode, errorDescription);
//                throw; // Relancer pour permettre à Hangfire de gérer les réessais
//            }
//        }
//    }
//}