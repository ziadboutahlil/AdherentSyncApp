using System.Text.Json;
using AdherentSyncApp.Models.Wafa;
using AdherentSyncApp.Services.Wafa;
using Hangfire;

namespace AdherentSyncApp.Jobs
{
    /// <summary>
    /// Connecteur WAFA ASSURANCE : même principe que OncfConnectorJob.
    /// Reçoit un message { action, payload } de l'EmitterJob, appelle l'API WAFA,
    /// puis met à jour le statut du JobAdherent via AdherentSqlApi (update-sync-status).
    /// </summary>
    public class WafaConnectorJob
    {
        private const string NomServeur = "WafaConnector";

        private readonly IWafaApiClient _wafaClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WafaConnectorJob> _logger;

        public WafaConnectorJob(IWafaApiClient wafaClient, IConfiguration configuration, ILogger<WafaConnectorJob> logger)
        {
            _wafaClient = wafaClient;
            _configuration = configuration;
            _logger = logger;
        }

        [AutomaticRetry(Attempts = 0)] // Les échecs sont repris au prochain passage de l'EmitterJob (IdTraitement != 5).
        public async Task Run(string data)
        {
            SyncMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<SyncMessage>(data, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Message WAFA illisible : {Data}", data);
                return;
            }

            if (message == null || string.IsNullOrWhiteSpace(message.action) || message.payload.ValueKind != JsonValueKind.Object)
            {
                _logger.LogError("Message WAFA mal formé ou action absente : {Data}", data);
                return;
            }

            var action = message.action.Trim().ToLowerInvariant();
            var numeroAdherent = message.payload.TryGetProperty("NumeroAdherent", out var num) && num.ValueKind == JsonValueKind.String ? num.GetString() ?? "" : "";
            var jobId = message.payload.TryGetProperty("JobId", out var jid) && jid.TryGetInt32(out var id) ? id : 0;

            if (jobId == 0 || string.IsNullOrEmpty(numeroAdherent))
            {
                // Sans JobId ni NumeroAdherent, impossible de mettre à jour le statut côté AdherentSqlApi.
                _logger.LogError("Message WAFA sans JobId ou NumeroAdherent, non traité : {Data}", data);
                return;
            }

            WafaRequete requete;
            try
            {
                requete = WafaPayloadConverter.Convertir(action, message.payload);
            }
            catch (WafaConversionException ex)
            {
                _logger.LogError("Conversion WAFA impossible pour {Action} {NumeroAdherent} (JobId {JobId}) : {Erreur}", action, numeroAdherent, jobId, ex.Message);
                PublierStatut(action, numeroAdherent, jobId, "WafaPayloadConversionError", ex.Message, null);
                return;
            }

            var resultat = await _wafaClient.EnvoyerAsync(requete);

            if (resultat.Succes)
            {
                _logger.LogInformation("WAFA {Operation} réussi pour {NumeroAdherent} (JobId {JobId})", requete.Operation, numeroAdherent, jobId);
                PublierStatut(action, numeroAdherent, jobId, null, null, requete, resultat.StatutHttp);
                return;
            }

            _logger.LogError("WAFA {Operation} rejeté pour {NumeroAdherent} (JobId {JobId}) : {Code} {Message}",
                requete.Operation, numeroAdherent, jobId, resultat.CodeErreur, resultat.MessageErreur);
            PublierStatut(action, numeroAdherent, jobId, resultat.CodeErreur, resultat.MessageErreur, requete, resultat.StatutHttp, resultat.ErreurTechnique);
        }

        /// <summary>
        /// Met à jour le JobAdherent (succès : IdTraitement 5 ; échec : IdTraitement 3, repris au prochain passage).
        /// Le code d'erreur WAFA (DIM_PTN_xxx) est stocké dans Code_Erreur, le message dans TechnicalErrorDetails.
        /// </summary>
        private void PublierStatut(string action, string numeroAdherent, int jobId, string? codeErreur, string? message,
            WafaRequete? requete, int? statutHttp = null, bool erreurTechnique = false)
        {
            var entetes = new Dictionary<string, string>
            {
                { "Date", DateTime.UtcNow.ToString("R") },
                { "Server", NomServeur },
                { "Partenaire", "WAFA" }
            };
            if (requete != null)
            {
                entetes["Operation"] = requete.Operation;
                entetes["Endpoint"] = $"{requete.Methode} {requete.Chemin}";
            }
            if (statutHttp.HasValue) entetes["HttpStatus"] = statutHttp.Value.ToString();
            if (codeErreur != null) entetes["TypeErreur"] = erreurTechnique ? "Technique" : "Metier";

            var reponse = new ResponseMessage
            {
                Action = action,
                NumeroAdherent = numeroAdherent,
                Status = codeErreur == null ? "Success" : "Failed",
                ErrorCode = codeErreur!,
                TechnicalErrorDetails = Tronquer(message, 2000)!,
                OncfErrorDetails = Tronquer(codeErreur, 550)!, // champ historique, alimente Code_Erreur
                BusinessHeaders = entetes,
                JobId = jobId
            };
            BackgroundJob.Enqueue<SyncStatusUpdaterJob>(job => job.Run(reponse));
        }

        private static string? Tronquer(string? s, int max) => s == null || s.Length <= max ? s : s[..max];
    }
}
