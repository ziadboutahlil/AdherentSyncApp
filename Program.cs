using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Hangfire;
using Hangfire.SqlServer;

using AdherentSyncApp.Jobs;
using Microsoft.EntityFrameworkCore;

using OncfConnector.Models;
using Serilog;
using AdherentSyncApp.Helpers;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using WcfBeneficiaryService.Data;

var builder = WebApplication.CreateBuilder(args);
// Force TLS 1.2
System.Net.ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.Console()
    .WriteTo.File("Logs/app-log-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();
builder.Host.UseSerilog();
// Add services
//builder.Services.AddHttpClient<IWcfRestClient, WcfRestClient>()
//    .ConfigurePrimaryHttpMessageHandler(sp =>
//    {
//        var config = sp.GetRequiredService<IConfiguration>();
//        return HttpClientCertificateHelper.CreateHttpHandlerWithCertificate(config);
//    });
// Ici, la config est accessible via builder.Configuration
var configuration = builder.Configuration;
// Détection de l'environnement
var isDevelopment = builder.Environment.IsDevelopment();
builder.Services.AddHttpClient<IWcfRestClientSnapshot, WcfRestClientSnapshot>();

// Certificat client ONCF chargé UNE SEULE FOIS pour toute la vie de l'application.
// Auparavant le .pfx était réimporté à chaque rotation du handler HttpClient (toutes les 2 min)
// et à chaque appel WCF : écritures répétées dans MachineKeys => "Accès refusé" intermittent.
// Pas de Lazy<T> : il garderait l'exception en cache ; ici un échec est retenté au prochain handler.
X509Certificate2? certificatOncf = null;
var verrouCertificat = new object();
X509Certificate2 CertificatOncf()
{
    lock (verrouCertificat)
        return certificatOncf ??= OncfCertificat.Charger(configuration, isDevelopment);
}

builder.Services.AddHttpClient<IWcfRestClient, WcfRestClient>(client =>
{
    client.BaseAddress = new Uri(configuration["WcfServiceEndpoint"]);
})
// Le certificat ne change pas : inutile de recréer la connexion TLS toutes les 2 minutes.
.SetHandlerLifetime(TimeSpan.FromMinutes(30))
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();

    handler.ClientCertificates.Add(CertificatOncf());

    // Facultatif : accepter tous les certificats serveur (à désactiver en prod)
    handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

    return handler;
});
builder.Services.AddControllers();

builder.Services.AddHttpClient();
builder.Services.AddScoped<EmitterJob>();
builder.Services.AddScoped<OncfConnectorJob>();

// ---- Connecteur WAFA ASSURANCE ----
HttpMessageHandler CreerHandlerWafa()
{
    var handler = new HttpClientHandler();
    // À n'activer qu'en recette si WAFA utilise un certificat auto-signé.
    if (bool.TryParse(configuration["Wafa:AcceptAnyServerCertificate"], out var accepterTout) && accepterTout)
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    return handler;
}
builder.Services.AddSingleton<AdherentSyncApp.Services.Wafa.IWafaTokenProvider, AdherentSyncApp.Services.Wafa.WafaTokenProvider>();
builder.Services.AddHttpClient(AdherentSyncApp.Services.Wafa.WafaTokenProvider.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(CreerHandlerWafa);
builder.Services.AddHttpClient<AdherentSyncApp.Services.Wafa.IWafaApiClient, AdherentSyncApp.Services.Wafa.WafaApiClient>(client =>
{
    var baseUrl = configuration["Wafa:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl))
        client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"); // "/" final requis pour les chemins relatifs
    client.Timeout = TimeSpan.FromSeconds(int.TryParse(configuration["Wafa:TimeoutSeconds"], out var t) && t > 0 ? t : 60);
})
.ConfigurePrimaryHttpMessageHandler(CreerHandlerWafa);
builder.Services.AddScoped<WafaConnectorJob>();

//builder.Services.AddScoped<SyncStatusUpdaterJob>();
//builder.Services.AddScoped<DeadLetterJob>();

// Configure Hangfire
builder.Services.AddDbContext<AdherentDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("AdherentDB"),
        sqlOptions => sqlOptions.CommandTimeout(600) // No timeout
    ));
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("HangfireConnection")));
builder.Services.AddHangfireServer(options =>
{
    options.Queues = new[] { "default", "deadletter" };
    options.WorkerCount = 1;
});

var app = builder.Build();
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    DashboardTitle = "Tableau de bord Hangfire",
    Authorization = new[] { new Hangfire.Dashboard.LocalRequestsOnlyAuthorizationFilter() } // 👈 uniquement accessible en local
});
// Deux connecteurs seulement dans Hangfire (Recurring jobs) : ONCF et WAFA.
// Les anciennes entrées "EmitterJob" et "EmitterJob-4h00" sont retirées du stockage.
RecurringJob.RemoveIfExists("EmitterJob");
RecurringJob.RemoveIfExists("EmitterJob-4h00");

RecurringJob.AddOrUpdate<EmitterJob>(
    "ONCF",
    job => job.RunOncf(),
    "0 4 * * *",                                   // chaque jour à 4h
    TimeZoneInfo.FindSystemTimeZoneById("Morocco Standard Time"));

RecurringJob.AddOrUpdate<EmitterJob>(
    "WAFA",
    job => job.RunWafa(),
    "0 4 * * *",                                   // chaque jour à 4h
    TimeZoneInfo.FindSystemTimeZoneById("Morocco Standard Time"));

// Configure middleware
app.UseRouting();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/", context =>
{
    context.Response.Redirect("/hangfire");
    return Task.CompletedTask;
});
//app.UseHangfireDashboard("/hangfire");
// Execute EmitterJob once at startup for debugging

app.Run();