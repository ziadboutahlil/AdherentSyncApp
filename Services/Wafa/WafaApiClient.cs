using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AdherentSyncApp.Models.Wafa;

namespace AdherentSyncApp.Services.Wafa
{
    public interface IWafaApiClient
    {
        Task<WafaResultat> EnvoyerAsync(WafaRequete requete, CancellationToken ct = default);
    }

    /// <summary>
    /// Client HTTP de l'API WAFA : ajoute le jeton Bearer, sérialise en JSON (champs null omis)
    /// et traduit les réponses (201/204 = succès, 400 = erreur métier DIM_PTN_xxx, autres = erreur technique).
    /// </summary>
    public class WafaApiClient : IWafaApiClient
    {
        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private static readonly Regex MasqueRib = new("(\"rib\"\\s*:\\s*\")([^\"]{4})[^\"]*(\")", RegexOptions.Compiled);

        private readonly HttpClient _httpClient;
        private readonly IWafaTokenProvider _tokenProvider;
        private readonly ILogger<WafaApiClient> _logger;

        public WafaApiClient(HttpClient httpClient, IWafaTokenProvider tokenProvider, ILogger<WafaApiClient> logger)
        {
            _httpClient = httpClient;
            _tokenProvider = tokenProvider;
            _logger = logger;
        }

        public async Task<WafaResultat> EnvoyerAsync(WafaRequete requete, CancellationToken ct = default)
        {
            if (_httpClient.BaseAddress == null)
            {
                return new WafaResultat { CodeErreur = "WafaConfigurationError", MessageErreur = "Wafa:BaseUrl non configurée.", ErreurTechnique = true };
            }

            var json = JsonSerializer.Serialize(requete.Corps, requete.Corps.GetType(), JsonOptions);
            _logger.LogInformation("WAFA {Operation} : {Methode} {Chemin} corps={Corps}",
                requete.Operation, requete.Methode, requete.Chemin, MasqueRib.Replace(json, "$1$2****$3"));

            try
            {
                var token = await _tokenProvider.GetTokenAsync(false, ct);
                using var reponse = await EnvoyerHttpAsync(requete, json, token, ct);

                // Jeton expiré ou révoqué : une seule nouvelle tentative avec un jeton neuf.
                if (reponse.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.LogWarning("WAFA a répondu 401, renouvellement du jeton et nouvelle tentative.");
                    token = await _tokenProvider.GetTokenAsync(true, ct);
                    using var reponse2 = await EnvoyerHttpAsync(requete, json, token, ct);
                    return await LireResultatAsync(requete, reponse2, ct);
                }

                return await LireResultatAsync(requete, reponse, ct);
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Délai dépassé lors de l'appel WAFA {Operation}", requete.Operation);
                return new WafaResultat { CodeErreur = "WafaTimeout", MessageErreur = "Délai d'attente dépassé (timeout).", ErreurTechnique = true };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Erreur réseau lors de l'appel WAFA {Operation}", requete.Operation);
                return new WafaResultat { CodeErreur = "WafaNetworkError", MessageErreur = ex.Message, ErreurTechnique = true };
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "Configuration WAFA invalide pour {Operation}", requete.Operation);
                return new WafaResultat { CodeErreur = "WafaConfigurationError", MessageErreur = ex.Message, ErreurTechnique = true };
            }
        }

        private async Task<HttpResponseMessage> EnvoyerHttpAsync(WafaRequete requete, string json, string token, CancellationToken ct)
        {
            using var message = new HttpRequestMessage(requete.Methode, requete.Chemin.TrimStart('/'))
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return await _httpClient.SendAsync(message, ct);
        }

        private async Task<WafaResultat> LireResultatAsync(WafaRequete requete, HttpResponseMessage reponse, CancellationToken ct)
        {
            var corps = await reponse.Content.ReadAsStringAsync(ct);
            var statut = (int)reponse.StatusCode;
            _logger.LogInformation("WAFA {Operation} : réponse {Statut} {Corps}", requete.Operation, statut, corps);

            if (reponse.IsSuccessStatusCode)
            {
                return new WafaResultat { Succes = true, StatutHttp = statut, CorpsReponse = corps };
            }

            var resultat = new WafaResultat
            {
                StatutHttp = statut,
                CorpsReponse = corps,
                // 400 = rejet métier (données à corriger) ; le reste (401, 403, 404, 5xx...) = problème technique.
                ErreurTechnique = statut != 400
            };

            try
            {
                if (!string.IsNullOrWhiteSpace(corps))
                {
                    var erreur = JsonSerializer.Deserialize<WafaErreur>(corps, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    resultat.CodeErreur = erreur?.code;
                    resultat.MessageErreur = erreur?.message;
                }
            }
            catch (JsonException)
            {
                // Corps non JSON (page d'erreur d'un proxy, etc.) : on garde le texte brut.
            }

            resultat.CodeErreur ??= $"WafaHttp{statut}";
            resultat.MessageErreur ??= string.IsNullOrWhiteSpace(corps) ? reponse.ReasonPhrase : corps;
            return resultat;
        }
    }
}
