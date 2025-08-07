using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Threading.Tasks;
using Hangfire;
using AdherentSyncApp.Models;

using OncfConnector.Models;
using System.Net.Http;
using System.Text;
using WcfBeneficiaryService.Data;
using WcfBeneficiaryService.Models;
using Azure.Core;
using Microsoft.EntityFrameworkCore;
using System.Text.Encodings.Web;

namespace AdherentSyncApp.Jobs
{
    public class OncfConnectorJob
    {
        private readonly IWcfRestClient _wcfRestClient;
       // private readonly IWcfRestClientSnapshot _wcfRestClientSnapshot;
        private readonly ILogger _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly AdherentDbContext _context;
        public OncfConnectorJob(
    IWcfRestClient wcfRestClient,
   //   IWcfRestClientSnapshot wcfRestClientSnapshot,
    ILogger<OncfConnectorJob> logger,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory   ,
    AdherentDbContext context)
        {
          _wcfRestClient = wcfRestClient;
       //    _wcfRestClientSnapshot = wcfRestClientSnapshot;
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task Run(string data)
        {
            var jsonOptions = new JsonSerializerOptions
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Ne pas échapper les caractères non-ASCII
                PropertyNameCaseInsensitive = true
            };
            var message = JsonSerializer.Deserialize<SyncMessage>(data, jsonOptions);
            if (message == null || string.IsNullOrEmpty(message.action))
            {
                _logger.LogError("Message mal formé ou action absente.");
                await EnqueueFailedJob(null, "InvalidMessage", "Message mal formé ou action manquante");
                return;
            }

            _logger.LogInformation("Traitement du message : Action={Action}, NumeroAdherent={NumeroAdherent}",
                message.action, message.payload.TryGetProperty("NumeroAdherent", out var num) ? num.GetString() : "unknown");

            string action = message.action.ToLower();
            string wcfAction = action switch
            {
                "ajout" => "AddBeneficiary",
                "modification" => "UpdateBeneficiary",
                "desactivation" => "DeactivateBeneficiary",
                "reactivation" => "ActivateBeneficiary",
                _ => null
            };

            if (wcfAction == null)
            {
                _logger.LogError("Action non supportée : {Action}", action);
                await EnqueueFailedJob(message, "UnsupportedAction", $"Action {action} non supportée");
                return;
            }

            if (!message.payload.TryGetProperty("NumeroAdherent", out var numeroAdherentProp) || string.IsNullOrEmpty(numeroAdherentProp.GetString()))
            {
                _logger.LogError("NumeroAdherent manquant dans le payload : {Payload}", message.payload.ToString());
                await EnqueueFailedJob(message, "MissingNumeroAdherent", "NumeroAdherent manquant");
                return;
            }



            if (!message.payload.TryGetProperty("JobId", out var jobIdProp) || !jobIdProp.TryGetInt32(out var jobId))
            {
                _logger.LogError("JobId manquant ou invalide dans le payload : {Payload}", message.payload.ToString());
                await EnqueueFailedJob(message, "InvalidJobId", "JobId manquant ou invalide");
                return;
            }

            var wcfEndpoint = _configuration["WcfServiceEndpoint"];
            if (string.IsNullOrEmpty(wcfEndpoint))
            {
                _logger.LogError("Endpoint WCF non configuré.");
                await EnqueueFailedJob(message, "ConfigurationError", "Endpoint WCF non configuré");
                return;
            }

            try
            {
                var requestHeader = new RequestHeader
                {
                    Namespace = "ONCF.FMVIPOSEF",
                    Version = "1.0"
                };

                object response = null;
                object responsesnapshot = null;

                switch (wcfAction)
                {
                    case "AddBeneficiary":
                        var beneficiary = PayloadConverter.ConvertToOncfBeneficiary(message.payload, action, _logger);
                        if (beneficiary == null)
                        {
                            _logger.LogError("Échec de la conversion du payload pour l'action {Action}", action);
                            await EnqueueFailedJob(message, "PayloadConversionError", "Échec de la conversion du payload");
                            return;
                        }
                        var requestPayload = new Dictionary<string, object>
                    {
                        {
                            "addBeneficiaryRequest",
                            new
                            {
                                head = new
                                {
                                    @namespace = requestHeader.Namespace,
                                    version = requestHeader.Version
                                },
                                body = beneficiary
                            }
                        }
                    };
                        response = await _wcfRestClient.PostAsync<Dictionary<string, object>, AddBeneficiaryResponseWrapper>(
    "rest/AddBeneficiary", requestPayload, jsonOptions);
                        // Accès aux données
                        var responseTyped = (AddBeneficiaryResponseWrapper)response;
                        var head = responseTyped?.AddBeneficiaryResponse?.head;
                        _logger.LogInformation("Code erreur : {code} - Message : {msg}", head?.errorCode, head?.errorMessage);


                        //                    responsesnapshot = await _wcfRestClientSnapshot.PostAsync<Dictionary<string, object>, AddBeneficiaryResponseWrapper>(
                        //"rest/AddBeneficiary", requestPayload);

                        //                //    Accès aux données
                        //                   var responseTyped = (AddBeneficiaryResponseWrapper)responsesnapshot;
                        //                    var head = responseTyped?.AddBeneficiaryResponse?.head;
                        //                    _logger.LogInformation("Code erreur : {code} - Message : {msg}", head?.errorCode, head?.errorMessage);


                        break;

                    case "UpdateBeneficiary":
                        var beneficiaryUpdate = PayloadConverter.ConvertToOncfBeneficiaryup(message.payload, action, _logger);
                        if (beneficiaryUpdate == null)
                        {
                            _logger.LogError("Échec de la conversion du payload pour l'action {Action}", action);
                            await EnqueueFailedJob(message, "PayloadConversionError", "Échec de la conversion du payload");
                            return;
                        }
                        var requestPayloadUpdate = new Dictionary<string, object>
                    {
                        {
                            "updateBeneficiaryRequest",
                            new
                            {
                                head = new
                                {
                                    @namespace = requestHeader.Namespace,
                                    version = requestHeader.Version
                                },
                                body = beneficiaryUpdate
                            }
                        }
                    };
                        response = await _wcfRestClient.PostAsync<Dictionary<string, object>, UpdateBeneficiaryResponseWrapper>(
                            "rest/UpdateBeneficiary", requestPayloadUpdate, jsonOptions);
               
                        //responsesnapshot = await _wcfRestClientSnapshot.PostAsync<Dictionary<string, object>, UpdateBeneficiaryResponseWrapper>(
                        //  "rest/UpdateBeneficiary", requestPayloadUpdate);


                        break;

                    case "DeactivateBeneficiary":
                        var beneficiaryDeactivate = PayloadConverter.ConvertToOncfBeneficiarydesactivate(message.payload, action, _logger);
                        if (beneficiaryDeactivate == null)
                        {
                            _logger.LogError("Échec de la conversion du payload pour l'action {Action}", action);
                            await EnqueueFailedJob(message, "PayloadConversionError", "Échec de la conversion du payload");
                            return;
                        }
                        var requestPayloadDeactivate = new Dictionary<string, object>
                    {
                        {
                            "deactivateBeneficiaryRequest",
                            new
                            {
                                head = new
                                {
                                    @namespace = requestHeader.Namespace,
                                    version = requestHeader.Version
                                },
                                body = beneficiaryDeactivate
                            }
                        }
                    };
                        response = await _wcfRestClient.PostAsync<Dictionary<string, object>, DeactivateBeneficiaryResponseWrapper>(
                           "rest/DeactivateBeneficiary", requestPayloadDeactivate, jsonOptions);
                        //responsesnapshot = await _wcfRestClientSnapshot.PostAsync<Dictionary<string, object>, DeactivateBeneficiaryResponseWrapper>(
                        //"rest/DeactivateBeneficiary", requestPayloadDeactivate);
                        break;

                    case "ActivateBeneficiary":
                        var beneficiaryActivate = PayloadConverter.ConvertToOncfBeneficiaryactivate(message.payload, action, _logger);
                        if (beneficiaryActivate == null)
                        {
                            _logger.LogError("Échec de la conversion du payload pour l'action {Action}", action);
                            await EnqueueFailedJob(message, "PayloadConversionError", "Échec de la conversion du payload");
                            return;
                        }
                        var requestPayloadActivate = new Dictionary<string, object>
                    {
                        {
                            "activateBeneficiaryRequest",
                            new
                            {
                                head = new
                                {
                                    @namespace = requestHeader.Namespace,
                                    version = requestHeader.Version
                                },
                                body = beneficiaryActivate
                            }
                        }
                    };
                        response = await _wcfRestClient.PostAsync<Dictionary<string, object>, ActivateBeneficiaryResponseWrapper>(
                            "rest/ActivateBeneficiary", requestPayloadActivate, jsonOptions);
                        //responsesnapshot = await _wcfRestClientSnapshot.PostAsync<Dictionary<string, object>, ActivateBeneficiaryResponseWrapper>(
                        //   "rest/ActivateBeneficiary", requestPayloadActivate);
                        break;
                }

                var responseHeader = GetResponseHeader(response);
                if (responseHeader.errorCode == 0)
                {
                    switch (wcfAction)
                    {
                        case "AddBeneficiary":
                            var beneficiary = PayloadConverter.ConvertToOncfBeneficiary(message.payload, action, _logger);
                            var dbBeneficiary = new Beneficiaires_ONCF_ALL
                            {
                                NumeroBeneficiaire = beneficiary.numerobeneficiaire,
                                NumeroIdentite = beneficiary.numeroidentite,
                                Civilite = beneficiary.civilite,
                                NomFr = beneficiary.nomfr,
                                PrenomFr = beneficiary.prenomfr,
                                NomAr = beneficiary.nomar,
                                PrenomAr = beneficiary.prenomar,
                                DateNaissance = beneficiary.dateNaissance,
                                Adresse = beneficiary.adresse,
                                DateDebutValidite = beneficiary.dateDebutValidite,
                                DateFinValidite = beneficiary.dateFinValidite,
                                Email = beneficiary.email,
                                NumeroBeneficiaireParent = beneficiary.numeroBeneficiareParent,
                                Tel = beneficiary.tel,
                                TypeAdherent = beneficiary.typeadherent,
                                TypeIdentite = beneficiary.typeidentite,
                                Ville = beneficiary.ville,
                                Situation = "A"

                            };
                            _context.Beneficiaires_ONCF_ALL.Add(dbBeneficiary);
                            _context.SaveChanges();
                            break;
                        case "UpdateBeneficiary":
                         var beneficiaryUpdate = PayloadConverter.ConvertToOncfBeneficiaryup(message.payload, action, _logger);
                            //var beneficiaryup = _context.Beneficiaires_ONCF_ALL
                            //  .FirstOrDefault(b => b.NumeroBeneficiaire == beneficiaryUpdate.numeroBeneficiaire);
                            var beneficiaryup = _context.Beneficiaires_ONCF_ALL
    .Where(b => b.NumeroBeneficiaire == beneficiaryUpdate.numeroBeneficiaire)
    .Select(b => new Beneficiaires_ONCF_ALL
    {
        Id = b.Id,
        NumeroBeneficiaire = b.NumeroBeneficiaire,
        NumeroIdentite = b.NumeroIdentite,
        Civilite = b.Civilite,
        NomFr = b.NomFr,
        PrenomFr = b.PrenomFr,
        NomAr = b.NomAr,
        PrenomAr = b.PrenomAr,
        Situation = b.Situation,
        TypeIdentite = b.TypeIdentite,
        TypeAdherent = b.TypeAdherent,
        Adresse = b.Adresse,
        Ville = b.Ville,
        Email = b.Email,
        Tel = b.Tel,
        NumeroBeneficiaireParent = b.NumeroBeneficiaireParent,

        DateNaissance = b.DateNaissance != null ? b.DateNaissance.ToString() : null,
        DateDebutValidite = b.DateDebutValidite != null ? b.DateDebutValidite.ToString() : null,
        DateFinValidite = b.DateFinValidite != null ? b.DateFinValidite.ToString() : null
    })
    .FirstOrDefault();

                            if (beneficiaryup != null)
                            {

                            beneficiaryup.NumeroIdentite = beneficiaryUpdate.numeroidentite;
                            beneficiaryup.Civilite = beneficiaryUpdate.civilite;
                            beneficiaryup.NomFr = beneficiaryUpdate.nomfr;
                            beneficiaryup.PrenomFr = beneficiaryUpdate.prenomfr;
                            beneficiaryup.NomAr = beneficiaryUpdate.nomfr;
                            beneficiaryup.PrenomAr = beneficiaryUpdate.prenomfr;
                            beneficiaryup.DateNaissance = beneficiaryUpdate.dateNaissance;
                            beneficiaryup.Adresse = beneficiaryUpdate.adresse;
                            beneficiaryup.DateDebutValidite = beneficiaryUpdate.dateDebutValidite;
                            beneficiaryup.DateFinValidite = beneficiaryUpdate.dateFinValidite;
                            beneficiaryup.Email = beneficiaryUpdate.email;
                            beneficiaryup.NumeroBeneficiaireParent = beneficiaryUpdate.numeroBeneficiareParent;
                            beneficiaryup.Tel = beneficiaryUpdate.tel;
                            beneficiaryup.TypeAdherent = beneficiaryUpdate.typeadherent;
                            beneficiaryup.TypeIdentite = beneficiaryUpdate.typeidentite;
                            beneficiaryup.Ville = beneficiaryUpdate.ville;
                            beneficiaryup.Situation = "A";
                            _context.SaveChanges();

                            }
                            break;
                        case "DeactivateBeneficiary":
                            var beneficiaryDeactivate = PayloadConverter.ConvertToOncfBeneficiarydesactivate(message.payload, action, _logger);
                            var beneficiarydes = _context.Beneficiaires_ONCF_ALL
                              .FirstOrDefault(b => b.NumeroBeneficiaire == beneficiaryDeactivate.numeroBeneficiaire);
                            if(beneficiarydes != null)
                            {
                                beneficiarydes.Situation = "D"; // Désactivation
                                _context.SaveChanges();
                            }

                                break;
                        case "ActivateBeneficiary":
                            var beneficiaryActivate = PayloadConverter.ConvertToOncfBeneficiaryactivate(message.payload, action, _logger);
                            var beneficiaryact = _context.Beneficiaires_ONCF_ALL
                          .FirstOrDefault(b => b.NumeroBeneficiaire == beneficiaryActivate.numeroBeneficiaire);
                            if (beneficiaryact != null)
                            {
                                beneficiaryact.Situation = "A"; // Désactivation
                                _context.SaveChanges();
                            }
                            break;

                    }
                    _logger.LogInformation("Requête WCF réussie pour {Action} : {NumeroAdherent}", action, numeroAdherentProp.GetString());
                    var responseMessage = new ResponseMessage
                    {
                        Action = action,
                        NumeroAdherent = numeroAdherentProp.GetString(),
                        Status = "Success",
                        ErrorCode = null,
                        TechnicalErrorDetails = null,
                        OncfErrorDetails = null,
                        BusinessHeaders = new Dictionary<string, string>
                    {
                        { "Date", DateTime.UtcNow.ToString("R") },
                        { "Server", "OncfConnector" }
                    },
                        JobId = jobId
                    };
                    BackgroundJob.Enqueue<SyncStatusUpdaterJob>(job => job.Run(responseMessage));
                    // ici ajout traitement si erreur code est bon ajout ou mettre a jour le snapshot
                }
                else
                {
                    string errorMessage = $"Erreur WCF: Code={responseHeader.errorCode}, Message={responseHeader.errorMessage}";
                    _logger.LogError(errorMessage);
                    await EnqueueFailedJob(message, $"WcfONCFError_{responseHeader.errorCode}", errorMessage);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur inattendue lors de l'appel WCF pour {Action}", action);
                await EnqueueFailedJob(message, "WcfUnexpectedError", ex.Message);
            }
        }

        //private ResponseHeader GetResponseHeader(object response)
        //{
        //    return response switch
        //    {
        //        AddBeneficiaryResponse r => r.head,
        //        UpdateBeneficiaryResponse r => r.head,
        //        DeactivateBeneficiaryResponse r => r.head,
        //        ActivateBeneficiaryResponse r => r.head,
        //        _ => throw new InvalidOperationException("Type de réponse inconnu")
        //    };
        //}
        private ResponseHeader GetResponseHeader(object response)
        {
            return response switch
            {
                AddBeneficiaryResponseWrapper r => r.AddBeneficiaryResponse?.head,
                UpdateBeneficiaryResponseWrapper r => r.UpdateBeneficiaryResponse?.head,
                DeactivateBeneficiaryResponseWrapper r => r.DeactivateBeneficiaryResponse?.head,
                ActivateBeneficiaryResponseWrapper r => r.ActivateBeneficiaryResponse?.head,
                _ => throw new InvalidOperationException("Type de réponse inconnu")
            };
        }

        private async Task EnqueueFailedJob(SyncMessage message, string errorCode, string errorDescription)
        {
            var responseMessage = new ResponseMessage
            {
                Action = message?.action ?? "unknown",
                NumeroAdherent = "",
                Status = "Failed",
                ErrorCode = errorCode,
                TechnicalErrorDetails = errorDescription,
                OncfErrorDetails = errorCode,
                BusinessHeaders = new Dictionary<string, string>
        {
            { "Date", DateTime.UtcNow.ToString("R") },
            { "Server", "OncfConnector" }
        },
                JobId = 0 // Valeur par défaut
            };
            string NumeroAdherent = "unknown";

            if (message?.payload != null && message.payload.TryGetProperty("NumeroAdherent", out var num))
            {
                responseMessage.NumeroAdherent = num.GetString() ?? "unknown";
            }
            // Extraction sécurisée de JobId
            if (message != null && message.payload.TryGetProperty("JobId", out var jobId) && jobId.TryGetInt32(out var id))
            {
                responseMessage.JobId = id;
            }

           // BackgroundJob.Enqueue<DeadLetterJob>(job => job.ProcessFailedJob(responseMessage, errorCode, errorDescription));
            await ProcessFailedJob(responseMessage, errorCode, errorDescription);
        }


        public async Task ProcessFailedJob(ResponseMessage response, string errorCode, string errorDescription)
        {
            try
            {
                _logger.LogInformation("Traitement du job en erreur : Action={Action}, NumeroAdherent={NumeroAdherent}, ErrorCode={ErrorCode}",
                    response?.Action ?? "unknown", response?.NumeroAdherent ?? "unknown", errorCode);

                // Créer un ResponseMessage si aucun n'est fourni
                var responseMessage = response ?? new ResponseMessage
                {
                    Action = "unknown",
                    NumeroAdherent = "unknown",
                    Status = "Failed",
                    ErrorCode = errorCode,
                    TechnicalErrorDetails = errorDescription,
                    OncfErrorDetails = errorCode,
                    BusinessHeaders = new Dictionary<string, string>
                {
                    { "Date", DateTime.UtcNow.ToString("R") },
                    { "Server", "OncfDeadLetterProcessor" }
                },
                    JobId = 0
                };

                // Vérifier l'URL de l'API
                var apiBaseUrl = _configuration["AdherentEmitter:ApiUrl"];
                if (string.IsNullOrEmpty(apiBaseUrl))
                {
                    _logger.LogError("URL de base de AdherentSqlApi non configurée pour NumeroAdherent : {NumeroAdherent}.",
                        responseMessage.NumeroAdherent);
                    // TODO: Implémenter une alerte (par exemple, e-mail via SendGrid)
                    return; // Conserver dans la file deadletter
                }

                var endpoint = $"{apiBaseUrl}/api/Beneficiaries/update-sync-status";
                var requestContent = new StringContent(
                    JsonSerializer.Serialize(responseMessage),
                    Encoding.UTF8,
                    "application/json"
                );

                // Gestion des erreurs
                if (errorCode == "MockApiNotFound")
                {
                    _logger.LogError("Erreur critique : Projet MockAPI introuvable pour NumeroAdherent : {NumeroAdherent}. Vérifiez l’URL {ApiUrl}.",
                        responseMessage.NumeroAdherent, apiBaseUrl);
                    // TODO: Implémenter une alerte (par exemple, e-mail via SendGrid)
                    try
                    {
                        var client = _httpClientFactory.CreateClient();
                        var apiResponse = await client.PostAsync(endpoint, requestContent);
                        if (apiResponse.IsSuccessStatusCode)
                        {
                            _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
                                responseMessage.NumeroAdherent, errorCode);
                        }
                        else
                        {
                            var errorContent = await apiResponse.Content.ReadAsStringAsync();
                            _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
                                apiResponse.StatusCode, errorContent);
                        }
                    }
                    catch (HttpRequestException ex)
                    {
                        _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
                    }
                    return; // Conserver dans la file deadletter
                }

                if (errorCode == "WcfUnexpectedError" || errorDescription.Contains("timeout", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogInformation("Erreur potentiellement récupérable, tentative de mise à jour du statut pour NumeroAdherent : {NumeroAdherent}",
                        responseMessage.NumeroAdherent);
                    try
                    {
                        var client = _httpClientFactory.CreateClient();
                        var apiResponse = await client.PostAsync(endpoint, requestContent);
                        if (apiResponse.IsSuccessStatusCode)
                        {
                            _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
                                responseMessage.NumeroAdherent, errorCode);
                            // Job terminé, pas de conservation dans la file
                            return;
                        }
                        else
                        {
                            var errorContent = await apiResponse.Content.ReadAsStringAsync();
                            _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
                                apiResponse.StatusCode, errorContent);
                            // Conserver dans la file deadletter
                            return;
                        }
                    }
                    catch (HttpRequestException ex)
                    {
                        _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
                        // Conserver dans la file deadletter
                        return;
                    }
                }

                // Autres erreurs : tenter une mise à jour du statut
                _logger.LogWarning("Aucune action corrective pour ErrorCode: {ErrorCode}, tentative de mise à jour du statut.", errorCode);
                try
                {
                    var client = _httpClientFactory.CreateClient();
                    var apiResponse = await client.PostAsync(endpoint, requestContent);
                    if (apiResponse.IsSuccessStatusCode)
                    {
                        _logger.LogInformation("Mise à jour du statut réussie pour NumeroAdherent : {NumeroAdherent}, ErrorCode: {ErrorCode}",
                            responseMessage.NumeroAdherent, errorCode);
                        // Job terminé
                        return;
                    }
                    else
                    {
                        var errorContent = await apiResponse.Content.ReadAsStringAsync();
                        _logger.LogError("Échec de la mise à jour du statut : {StatusCode}, Détails : {ErrorContent}",
                            apiResponse.StatusCode, errorContent);
                        // Conserver dans la file deadletter
                        return;
                    }
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogError(ex, "Erreur lors de l’appel à AdherentSqlApi : {Endpoint}", endpoint);
                    // Conserver dans la file deadletter
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du traitement du job en erreur : {ErrorCode}, {ErrorDescription}", errorCode, errorDescription);
                throw; // Relancer pour permettre à Hangfire de gérer les réessais
            }
        }

    }
}
public class SyncMessage
{
    public string action { get; set; }
    public JsonElement payload { get; set; }
}

public class ResponseMessage
{
    public string Action { get; set; }
    public string NumeroAdherent { get; set; }
    public string Status { get; set; }
    public string ErrorCode { get; set; }
    public string TechnicalErrorDetails { get; set; }
    public string OncfErrorDetails { get; set; }
    public Dictionary<string, string> BusinessHeaders { get; set; }
    public int JobId { get; set; }
}