using System.Net.Http.Headers;
using System.Text.Json;

namespace AdherentSyncApp.Services.Wafa
{
    public interface IWafaTokenProvider
    {
        /// <summary>Retourne un jeton JWT valide (mis en cache jusqu'à son expiration).</summary>
        Task<string> GetTokenAsync(bool forcerRenouvellement = false, CancellationToken ct = default);
    }

    /// <summary>
    /// Fournit le jeton Bearer pour l'API WAFA.
    /// Les modalités d'authentification ne sont pas encore communiquées par WAFA (section 21 de la spécification),
    /// d'où deux modes configurables dans la section "Wafa:Auth" :
    ///  - "StaticToken" : jeton fourni tel quel dans la configuration ;
    ///  - TokenUrl + ClientId/ClientSecret (grant client_credentials) ou Username/Password (grant password) : jeton OAuth2.
    /// </summary>
    public class WafaTokenProvider : IWafaTokenProvider
    {
        public const string HttpClientName = "WafaAuth";

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WafaTokenProvider> _logger;
        private readonly SemaphoreSlim _verrou = new(1, 1);

        private string? _jeton;
        private DateTime _expiration = DateTime.MinValue;

        public WafaTokenProvider(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<WafaTokenProvider> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<string> GetTokenAsync(bool forcerRenouvellement = false, CancellationToken ct = default)
        {
            var jetonStatique = _configuration["Wafa:Auth:StaticToken"];
            if (!string.IsNullOrWhiteSpace(jetonStatique))
                return jetonStatique;

            if (!forcerRenouvellement && _jeton != null && DateTime.UtcNow < _expiration)
                return _jeton;

            await _verrou.WaitAsync(ct);
            try
            {
                if (!forcerRenouvellement && _jeton != null && DateTime.UtcNow < _expiration)
                    return _jeton;

                var tokenUrl = _configuration["Wafa:Auth:TokenUrl"];
                if (string.IsNullOrWhiteSpace(tokenUrl))
                    throw new InvalidOperationException("Authentification WAFA non configurée : renseigner Wafa:Auth:StaticToken ou Wafa:Auth:TokenUrl.");

                var champs = new Dictionary<string, string>();
                var username = _configuration["Wafa:Auth:Username"];
                if (!string.IsNullOrWhiteSpace(username))
                {
                    champs["grant_type"] = "password";
                    champs["username"] = username;
                    champs["password"] = _configuration["Wafa:Auth:Password"] ?? "";
                }
                else
                {
                    champs["grant_type"] = "client_credentials";
                }
                AjouterSiPresent(champs, "client_id", _configuration["Wafa:Auth:ClientId"]);
                AjouterSiPresent(champs, "client_secret", _configuration["Wafa:Auth:ClientSecret"]);
                AjouterSiPresent(champs, "scope", _configuration["Wafa:Auth:Scope"]);

                var client = _httpClientFactory.CreateClient(HttpClientName);
                using var requete = new HttpRequestMessage(HttpMethod.Post, tokenUrl) { Content = new FormUrlEncodedContent(champs) };
                requete.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var reponse = await client.SendAsync(requete, ct);
                var corps = await reponse.Content.ReadAsStringAsync(ct);
                if (!reponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Échec d'obtention du jeton WAFA : {StatusCode} {Corps}", (int)reponse.StatusCode, corps);
                    throw new HttpRequestException($"Échec d'obtention du jeton WAFA ({(int)reponse.StatusCode}).");
                }

                using var doc = JsonDocument.Parse(corps);
                var racine = doc.RootElement;
                var jeton = LireTexte(racine, "access_token") ?? LireTexte(racine, "token") ?? LireTexte(racine, "jwt")
                    ?? throw new InvalidOperationException("Réponse du service de jeton WAFA sans access_token.");

                var dureeSecondes = racine.TryGetProperty("expires_in", out var exp) && exp.TryGetInt32(out var s) ? s : 300;
                _jeton = jeton;
                // Marge de 30 s pour ne pas envoyer un jeton qui expire pendant l'appel.
                _expiration = DateTime.UtcNow.AddSeconds(Math.Max(30, dureeSecondes - 30));
                _logger.LogInformation("Jeton WAFA obtenu, valable {Duree} s.", dureeSecondes);
                return _jeton;
            }
            finally
            {
                _verrou.Release();
            }
        }

        private static void AjouterSiPresent(Dictionary<string, string> champs, string cle, string? valeur)
        {
            if (!string.IsNullOrWhiteSpace(valeur)) champs[cle] = valeur;
        }

        private static string? LireTexte(JsonElement racine, string nom) =>
            racine.TryGetProperty(nom, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    }
}
