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

        public EmitterJob(
            ILogger<EmitterJob> logger,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        public async Task Run()
        {
            try
            {
                _logger.LogInformation($"EmitterJob exécuté à : {DateTime.Now}");

                var client = _httpClientFactory.CreateClient();
                var apiUrlBase = _configuration["AdherentEmitter:ApiUrl"];
                var batchSizeString = _configuration["AdherentEmitter:BatchSize"];
                if (!int.TryParse(batchSizeString, out int batchSize) || batchSize <= 0)
                {
                    batchSize = 150;
                    _logger.LogWarning("Taille du lot invalide ou non définie dans la configuration. Utilisation de la valeur par défaut : {DefaultBatchSize}", batchSize);
                }

                int page = 1;
                bool hasMoreData = true;

                while (hasMoreData)
                {
                    var endpoint = $"{apiUrlBase}/api/Beneficiaries/adherents-a-synchroniser";
                    var apiUrl = $"{endpoint}?page={page}&pageSize={batchSize}";
                    _logger.LogInformation("Envoi de la requête GET : {ApiUrl}", apiUrl);

                    HttpResponseMessage response;
                    try
                    {
                        response = await client.GetAsync(apiUrl);
                    }
                    catch (HttpRequestException ex)
                    {
                        _logger.LogError(ex, "Erreur réseau lors de la requête GET à {ApiUrl}", apiUrl);
                        break;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        var errorContent = await response.Content.ReadAsStringAsync();
                        _logger.LogError("Erreur lors de la récupération des adhérents pour la page {Page} : StatusCode={StatusCode}, Content={ErrorContent}",
                            page, response.StatusCode, errorContent);
                        break;
                    }

                    var adherents = await response.Content.ReadFromJsonAsync<List<AdherentToSync>>();
                    if (adherents == null || adherents.Count == 0)
                    {
                        _logger.LogInformation("Aucune donnée à synchroniser pour la page {Page}. Fin de la synchronisation.", page);
                        hasMoreData = false;
                        break;
                    }

                    _logger.LogInformation("Page {Page} : {Count} adhérents récupérés", page, adherents.Count);

                    var messages = new List<string>();
                    foreach (var adherent in adherents)
                    {
                     

                        var messageObj = new 
                        {
                            action = adherent.Action,
                            payload = adherent.Payload
                        };
                        var messageJson = JsonSerializer.Serialize(messageObj);
                        messages.Add(messageJson);

                        if (messages.Count >= batchSize)
                        {
                            foreach (var msg in messages)
                            {
                                BackgroundJob.Enqueue<OncfConnectorJob>(job => job.Run(msg));
                            }
                            _logger.LogInformation("Lot de {Count} jobs enqueued dans la file 'default'", messages.Count);
                            messages.Clear();
                        }
                    }

                    if (messages.Count > 0)
                    {
                        foreach (var msg in messages)
                        {
                            BackgroundJob.Enqueue<OncfConnectorJob>(job => job.Run(msg));
                        }
                        _logger.LogInformation("Dernier lot de {Count} jobs enqueued dans la file 'default'", messages.Count);
                    }

                    page++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec général de l'exécution : {Message}", ex.Message);
            }
        }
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

    // Champs JobAdherent utilisés
    public int JobId { get; set; }
    public long? Job_IdHistorisationAdherent { get; set; }
    public int? IdPartenaire { get; set; }
    public int? IdOperation { get; set; }
    public int? IdTraitement { get; set; }
    public string? CodeErreur { get; set; }


}
