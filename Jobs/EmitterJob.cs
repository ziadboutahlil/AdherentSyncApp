using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Hangfire;


namespace AdherentSyncApp.Jobs
{
    public class EmitterJob
    {
        private readonly ILogger _logger; private readonly IHttpClientFactory _httpClientFactory; private readonly IConfiguration _configuration;
        private readonly OncfConnectorJob _oncf;
        private readonly WafaConnectorJob _wafa;

        public EmitterJob(
            ILogger<EmitterJob> logger,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            OncfConnectorJob oncf,
            WafaConnectorJob wafa)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _oncf = oncf;
            _wafa = wafa;
        }

        // Deux jobs Hangfire seulement : un pour l'ONCF, un pour WAFA. Chaque job traite ses lots
        // en interne (pas de job par adhérent), donc le tableau de bord n'affiche que ces deux connecteurs.
        public async Task RunOncf()
        {
            try
            {
                if (!bool.TryParse(_configuration["Oncf:Enabled"], out var actif) || actif)
                {
                    var (client, apiUrlBase, batchSize) = PreparerEnvoi();
                    await EmettreOncfAsync(client, apiUrlBase, batchSize);
                }
                else
                    _logger.LogInformation("Connecteur ONCF désactivé (Oncf:Enabled=false).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec du connecteur ONCF : {Message}", ex.Message);
            }
        }

        public async Task RunWafa()
        {
            try
            {
                if (bool.TryParse(_configuration["Wafa:Enabled"], out var actif) && actif)
                {
                    var (client, apiUrlBase, batchSize) = PreparerEnvoi();
                    await EmettreWafaAsync(client, apiUrlBase, batchSize);
                }
                else
                    _logger.LogInformation("Connecteur WAFA désactivé (Wafa:Enabled=false).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec du connecteur WAFA : {Message}", ex.Message);
            }
        }

        private (HttpClient client, string? apiUrlBase, int batchSize) PreparerEnvoi()
        {
            var client = _httpClientFactory.CreateClient();
            var apiUrlBase = _configuration["AdherentEmitter:ApiUrl"];
            if (!int.TryParse(_configuration["AdherentEmitter:BatchSize"], out int batchSize) || batchSize <= 0)
            {
                batchSize = 150;
                _logger.LogWarning("Taille du lot invalide ou non définie. Valeur par défaut : {DefaultBatchSize}", batchSize);
            }
            return (client, apiUrlBase, batchSize);
        }

        private async Task EmettreOncfAsync(HttpClient client, string? apiUrlBase, int batchSize)
        {
            // Garde-fou : si l'API n'est pas à jour et renvoie encore des jobs WAFA, ils ne partent pas vers l'ONCF.
            int? wafaIdPartenaire = int.TryParse(_configuration["Wafa:IdPartenaire"], out var idWafa) ? idWafa : null;

            int page = 1;
            while (true)
            {
                var apiUrl = $"{apiUrlBase}/api/Beneficiaries/adherents-a-synchroniser?page={page}&pageSize={batchSize}";
                var adherents = await LireLotAsync(client, apiUrl, page);
                if (adherents == null || adherents.Count == 0)
                    break;

                _logger.LogInformation("ONCF page {Page} : {Count} adhérents récupérés", page, adherents.Count);

                foreach (var adherent in adherents)
                {
                    if (wafaIdPartenaire.HasValue && adherent.Payload?.IdPartenaire == wafaIdPartenaire)
                    {
                        _logger.LogWarning("Job WAFA {JobId} reçu par la méthode ONCF : ignoré (mettre à jour AdherentSqlApi).", adherent.Payload?.JobId);
                        continue;
                    }
                    var msg = Serialiser(adherent);
                    await _oncf.Run(msg);
                }
                _logger.LogInformation("ONCF : {Count} connecteur traité", adherents.Count);
                page++;
            }
        }

        private async Task EmettreWafaAsync(HttpClient client, string? apiUrlBase, int batchSize)
        {
            // Même pagination que l'ONCF : page++ jusqu'à une page vide.
            // WAFA : l'adhérent doit exister avant ses bénéficiaires, et le conjoint avant l'enfant ;
            // l'API trie déjà dans cet ordre et Hangfire (1 worker) respecte l'ordre d'enqueue.
            int page = 1;
            while (true)
            {
                var apiUrl = $"{apiUrlBase}/api/Beneficiaries/adherents-a-synchroniser-wafa?page={page}&pageSize={batchSize}";
                var adherents = await LireLotAsync(client, apiUrl, page);
                if (adherents == null || adherents.Count == 0)
                    break;

                _logger.LogInformation("WAFA page {Page} : {Count} adhérents récupérés", page, adherents.Count);

                foreach (var adherent in adherents)
                {
                    var msg = Serialiser(adherent);
                    await _wafa.Run(msg);
                }
                _logger.LogInformation("WAFA : {Count} connecteur traité", adherents.Count);
                page++;
            }
        }

        private async Task<List<AdherentToSync>?> LireLotAsync(HttpClient client, string apiUrl, int page)
        {
            _logger.LogInformation("Envoi de la requête GET : {ApiUrl}", apiUrl);
            HttpResponseMessage response;
            try
            {
                response = await client.GetAsync(apiUrl);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Erreur réseau lors de la requête GET à {ApiUrl}", apiUrl);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Erreur lors de la récupération des adhérents pour la page {Page} : StatusCode={StatusCode}, Content={ErrorContent}",
                    page, response.StatusCode, errorContent);
                return null;
            }

            var adherents = await response.Content.ReadFromJsonAsync<List<AdherentToSync>>();
            if (adherents == null || adherents.Count == 0)
                _logger.LogInformation("Aucune donnée à synchroniser ({ApiUrl}).", apiUrl);
            return adherents;
        }

        private static string Serialiser(AdherentToSync adherent) =>
            JsonSerializer.Serialize(new { action = adherent.Action, payload = adherent.Payload });
    }

}


public class AdherentToSync
{
    public string Action { get; set; }
    public AdherentViewModel Payload { get; set; }
}
public class AdherentViewModel
{
    // Champs HistorisationAdherent utilisés
    public string? NumeroAdherent { get; set; }

    public string? NumeroAdherentParent { get; set; }
    public string? Nom { get; set; }
    public string? Prenom { get; set; }
    public string? NomArabe { get; set; }
    public string? PrenomArabe { get; set; }
    public string? CiviliteID { get; set; }
    public string? Civilite { get; set; }
    public string? DateNaissance { get; set; }
    public string? IdNationnalite { get; set; }
    public string? CIN { get; set; }
    public int? TypeIdentiteId { get; set; }
    public int? TypeAdherentId { get; set; }
    public string? TypeAdherent { get; set; }
    public string? Adresse { get; set; }
    public int? IdVille { get; set; }
    public string? Ville { get; set; }
    public int? PaysId { get; set; }
    public string? Email { get; set; }
    public string? GSM { get; set; }
    public DateOnly? DateEnvoie { get; set; }
    public DateOnly? DateFinValiditeTitre { get; set; }
    public string? OperationType { get; set; }

    // Champs utilisés par le connecteur WAFA (colonnes existantes de HistorisationAdherents)
    public string? Genre { get; set; }
    public string? DateAdhesion { get; set; }
    public string? DateFinAdhesion { get; set; }
    public string? Statut { get; set; }
    public string? TypeEtabConvent { get; set; }
    public string? TypeEnfant { get; set; }
    public bool? Handicape { get; set; }
    public string? NumAdherentConjoint { get; set; }
    public string? SituationBeneficiaireConjoint { get; set; }

    // Champs WAFA fournis par AdherentSqlApi (méthode adherents-a-synchroniser-wafa)
    public string? SituationAdherent { get; set; }       // A / R / D
    public string? Secteur { get; set; }                 // PUBLIC / PRIVE (en modification : seulement s'il a changé)
    public string? DateModificationSecteur { get; set; }
    public string? RIB { get; set; }
    public string? Veuf { get; set; }                    // conjoint : 1 / 0
    public string? NumConjointRattachement { get; set; } // enfant : conjoint de rattachement
    public string? DateMariage { get; set; }
    public string? DateOuvertureDroit { get; set; }
    public string? DateDebutScolarite { get; set; }
    public string? DateFinScolarite { get; set; }
    public string? DateRadiation { get; set; }
    public string? DateReconduction { get; set; }
    public string? MotifRadiation { get; set; }
    public string? MotifReconduction { get; set; }

    // Champs JobAdherent utilisés
    public int JobId { get; set; }
    public long? Job_IdHistorisationAdherent { get; set; }
    public int? IdPartenaire { get; set; }
    public int? IdOperation { get; set; }
    public int? IdTraitement { get; set; }
    public string? CodeErreur { get; set; }


}
