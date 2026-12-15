using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using AdherentSyncApp.Models.Wafa;
using AdherentSyncApp.Services.Wafa;
using Hangfire;
using WcfBeneficiaryService.Data;

namespace AdherentSyncApp.Jobs
{
    /// <summary>
    /// Connecteur WAFA ASSURANCE : même principe que OncfConnectorJob.
    /// Reçoit un message { action, payload } de l'EmitterJob, appelle l'API WAFA,
    /// met à jour les snapshots WAFA (comme ONCF) puis le statut du JobAdherent via AdherentSqlApi (update-sync-status).
    /// </summary>
    public class WafaConnectorJob
    {
        private const string NomServeur = "WafaConnector";

        private readonly IWafaApiClient _wafaClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WafaConnectorJob> _logger;
        private readonly AdherentDbContext _context;

        public WafaConnectorJob(IWafaApiClient wafaClient, IConfiguration configuration, ILogger<WafaConnectorJob> logger, AdherentDbContext context)
        {
            _wafaClient = wafaClient;
            _configuration = configuration;
            _logger = logger;
            _context = context;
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
                await MettreAJourSnapshotAsync(requete, jobId);
                PublierStatut(action, numeroAdherent, jobId, null, null, requete, resultat.StatutHttp);
                return;
            }

            _logger.LogError("WAFA {Operation} rejeté pour {NumeroAdherent} (JobId {JobId}) : {Code} {Message}",
                requete.Operation, numeroAdherent, jobId, resultat.CodeErreur, resultat.MessageErreur);
            PublierStatut(action, numeroAdherent, jobId, resultat.CodeErreur, resultat.MessageErreur, requete, resultat.StatutHttp, resultat.ErreurTechnique);
        }

        /// <summary>
        /// Reflète le résultat d'une opération réussie dans les snapshots WAFA (base API_Partenaires), comme ONCF :
        ///  - ajout : ligne créée, Situation 'A' ; si elle existe déjà, elle est mise à jour ;
        ///  - modification : champs renseignés mis à jour, Situation 'A' ;
        ///  - radiation : Situation 'D' ;
        ///  - reconduction : Situation 'A'.
        /// Un échec ici est journalisé et ne bloque pas la mise à jour du statut du job.
        /// </summary>
        private async Task MettreAJourSnapshotAsync(WafaRequete requete, int jobId)
        {
            try
            {
                switch (requete.Operation)
                {
                    // ---- Adhérent
                    case "CreationAdherent" when requete.Corps is WafaCreationAdherent a:
                        await EnregistrerAsync(WafaSnapshotConverter.AdherentAjout(a), a.referenceExterneAdherent, creation: true);
                        break;
                    case "ModificationAdherent" when requete.Corps is WafaModificationAdherent m:
                        await EnregistrerAsync(WafaSnapshotConverter.AdherentModification(m), m.referenceExterneAdherent, creation: false);
                        break;
                    case "RadiationAdherent" when requete.Corps is WafaRadiationAdherent r:
                        await EnregistrerAsync(WafaSnapshotConverter.AdherentRadiation(r), r.referenceExterneAdherent, creation: false);
                        break;
                    case "ReconductionAdherent" when requete.Corps is WafaReconductionAdherent rc:
                        await EnregistrerAsync(WafaSnapshotConverter.AdherentReconduction(rc), rc.referenceExterneAdherent, creation: false);
                        break;

                    // ---- Conjoint
                    case "CreationBeneficiaireConjoint" when requete.Corps is WafaCreationBeneficiaire cc:
                        await EnregistrerAsync(WafaSnapshotConverter.ConjointAjout(cc), cc.referenceExterneBeneficiaire, creation: true);
                        break;
                    case "ModificationBeneficiaireConjoint" when requete.Corps is WafaModificationBeneficiaire mc:
                        await EnregistrerAsync(WafaSnapshotConverter.ConjointModification(mc), mc.referenceExterneBeneficiaire, creation: false);
                        break;
                    case "RadiationBeneficiaireConjoint" when requete.Corps is WafaRadiationBeneficiaire rbc:
                        await EnregistrerAsync(WafaSnapshotConverter.ConjointRadiation(rbc), rbc.referenceExterneBeneficiaire, creation: false);
                        break;
                    case "ReconductionBeneficiaireConjoint" when requete.Corps is WafaReconductionBeneficiaire rrc:
                        await EnregistrerAsync(WafaSnapshotConverter.ConjointReconduction(rrc), rrc.referenceExterneBeneficiaire, creation: false);
                        break;

                    // ---- Enfant
                    case "CreationBeneficiaireEnfant" when requete.Corps is WafaCreationBeneficiaire ce:
                        await EnregistrerAsync(WafaSnapshotConverter.EnfantAjout(ce), ce.referenceExterneBeneficiaire, creation: true);
                        break;
                    case "ModificationBeneficiaireEnfant" when requete.Corps is WafaModificationBeneficiaire me:
                        await EnregistrerAsync(WafaSnapshotConverter.EnfantModification(me), me.referenceExterneBeneficiaire, creation: false);
                        break;
                    case "RadiationBeneficiaireEnfant" when requete.Corps is WafaRadiationBeneficiaire rbe:
                        await EnregistrerAsync(WafaSnapshotConverter.EnfantRadiation(rbe), rbe.referenceExterneBeneficiaire, creation: false);
                        break;
                    case "ReconductionBeneficiaireEnfant" when requete.Corps is WafaReconductionBeneficiaire rre:
                        await EnregistrerAsync(WafaSnapshotConverter.EnfantReconduction(rre), rre.referenceExterneBeneficiaire, creation: false);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec de la mise à jour du snapshot WAFA (Operation {Operation}, JobId {JobId})", requete.Operation, jobId);
            }
        }

        /// <summary>
        /// Enregistre l'entité de snapshot : ajout si absente (creation = true), sinon mise à jour des seuls champs renseignés.
        /// Une radiation / reconduction / modification sur une ligne absente n'est pas créée (journalisée), comme ONCF.
        /// </summary>
        private async Task EnregistrerAsync<T>(T source, string cle, bool creation) where T : class, ISnapshotWafa
        {
            var existant = await _context.FindAsync<T>(cle);
            if (existant == null)
            {
                if (!creation)
                {
                    _logger.LogWarning("Snapshot {Type} : ligne absente pour {Cle}, mise à jour ignorée", typeof(T).Name, cle);
                    return;
                }
                _context.Add(source);
            }
            else
            {
                CopierChampsRenseignes(source, existant);
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("Snapshot {Type} : {Cle} → Situation {Situation}", typeof(T).Name, cle, source.Situation);
        }

        /// <summary>Copie les propriétés non nulles et non vides de la source vers la cible (la clé n'est pas modifiée).</summary>
        private static void CopierChampsRenseignes<T>(T source, T cible)
        {
            foreach (var prop in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanRead || !prop.CanWrite || prop.GetCustomAttribute<KeyAttribute>() != null) continue;
                var valeur = prop.GetValue(source);
                if (valeur is null || (valeur is string s && s.Length == 0)) continue;
                prop.SetValue(cible, valeur);
            }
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
