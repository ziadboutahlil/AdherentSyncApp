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
builder.Services.AddHttpClient<IWcfRestClient, WcfRestClient>(client =>
{
    client.BaseAddress = new Uri(configuration["WcfServiceEndpoint"]);
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();

    // Choix des flags selon l'environnement
    var flags = isDevelopment
        ? X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet
        : X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.Exportable;

    // Charger le certificat
    var cert = new X509Certificate2(
        configuration["CertificateSettings:Path"],
        configuration["CertificateSettings:Password"],
        flags);

    handler.ClientCertificates.Add(cert);

    // Facultatif : accepter tous les certificats serveur (à désactiver en prod)
    handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

    return handler;
});
builder.Services.AddControllers();

builder.Services.AddHttpClient();
builder.Services.AddScoped<EmitterJob>();
builder.Services.AddScoped<OncfConnectorJob>();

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
//RecurringJob.AddOrUpdate<EmitterJob>(
//    "EmitterJob",
//    job => job.Run(),
//    "0 * * * *" // chaque heure
//);
// pour rendre les desactiver en etat de reactivation a 4h du matin
RecurringJob.AddOrUpdate<EmitterJob>(
    "EmitterJob-4h00",
    job => job.Run(),
    "0 4 * * *",
    TimeZoneInfo.FindSystemTimeZoneById("Morocco Standard Time") // fuseau horaire Maroc
);
// pour rendre les reactivé en etat de modification a 4h30 du matin
// Exécution à 04:30 du matin
RecurringJob.AddOrUpdate<EmitterJob>(
    "EmitterJob-4h30",
    job => job.Run(),
    "30 4 * * *",
    TimeZoneInfo.FindSystemTimeZoneById("Morocco Standard Time")
);
RecurringJob.AddOrUpdate<EmitterJob>(
    "EmitterJob", // nom du job (doit être unique)
    job => job.Run(),
    "00 19 * * *", // CRON : tous les jours à 18h heure maroc
    TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time") // Fuseau horaire de Paris
);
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