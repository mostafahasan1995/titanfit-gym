using Gym.Api;
using Gym.Api.Auth;
using Gym.Api.Backups;
using Gym.Api.Discovery;
using Gym.Api.Endpoints;
using Gym.Api.Live;
using Gym.Api.Messages;
using Gym.Api.Updates;
using Gym.Infrastructure.Backups;
using Gym.Infrastructure.Storage;
using Gym.Updates;
using Microsoft.Extensions.Hosting.WindowsServices;

// Configuration (appsettings.json, then environment variables such as ConnectionStrings__Gym):
//   ConnectionStrings:Gym        PostgreSQL connection string (never commit one with a password)
//   Database:MigrateOnStartup    apply migrations at start (default true)
//   Storage:DataPath             photos and the token key (default %ProgramData%\TitanFit)
//   Jwt:Key                      optional signing key (32+ bytes); by default one is generated in Storage:DataPath/keys
//   Jwt:LifetimeHours            login lifetime (default 12)
//   Backup:ScheduleEnabled       the daily database backup (default true); the admin's backup settings are in
//                                Storage:DataPath/backup-settings.json. Backup:PgDumpPath overrides where pg_dump is.
//   Updates:ScheduleEnabled      the daily look for a new release (default true); the gym's choices are in
//                                Storage:DataPath/update-settings.json
//   Messages:WorkerEnabled       the messages to the members' phones in the background (default true; off and in test mode
//                                until the manager changes the message settings)
// The server installer writes the machine values (connection string, data path) to %ProgramData%\TitanFit\server.json.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});

builder.Configuration.AddServerSettingsFile(args);
builder.Services.AddWindowsService(options => options.ServiceName = "TitanFitServer");
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
builder.Services.AddGymInfrastructure(services => services.GetRequiredService<IConfiguration>().GetConnectionString("Gym"));
builder.Services.Configure<BackupOptions>(builder.Configuration.GetSection(BackupOptions.SectionName));
builder.Services.AddGymBackups(services => services.GetRequiredService<IConfiguration>().GetConnectionString("Gym"));
builder.Services.AddHostedService<BackupScheduler>();
builder.Services.ConfigureHttpJsonOptions(options => GymJson.Configure(options.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GymExceptionHandler>();
builder.Services.AddGymAuth();
builder.Services.AddSignalR().AddJsonProtocol(options => GymJson.Configure(options.PayloadSerializerOptions));
builder.Services.AddSingleton<LiveUpdates>();
builder.Services.AddSingleton<WriteGate>();
builder.Services.AddOpenApi();

// The one-press update: looks for signed releases, starts the updater, gives the stations their setup.
builder.Services.Configure<UpdateOptions>(builder.Configuration.GetSection(UpdateOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IUpdateTask, WindowsUpdateTask>();
builder.Services.AddSingleton<UpdateHold>();
builder.Services.AddSingleton<UpdateCenter>();
builder.Services.AddHostedService<UpdateScheduler>();

// The messages: only this PC talks to Syriatel.
builder.Services.Configure<SmsOptions>(builder.Configuration.GetSection(SmsOptions.SectionName));
builder.Services.AddHostedService<SmsWorker>();

// H2: the server's stable id and the LAN discovery answer on UDP 5081.
builder.Services.AddSingleton<ServerIdentity>();
builder.Services.AddSingleton<DiscoveryResponder>();
builder.Services.AddHostedService(services => services.GetRequiredService<DiscoveryResponder>());

var app = builder.Build();

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "TitanFit API"));
}

// First of all: while a new version is tried, only /health answers.
var hold = app.Services.GetRequiredService<UpdateHold>();
app.Use((context, next) => hold.InvokeAsync(context, () => next(context)));

app.UseAuthentication();
app.UseAuthorization();

// Writes one at a time (the stations' change feed relies on it), then "SyncChanged" to the stations.
var writeGate = app.Services.GetRequiredService<WriteGate>();
var liveUpdates = app.Services.GetRequiredService<LiveUpdates>();
app.Use((context, next) => writeGate.InvokeAsync(context, () => next(context), liveUpdates));

app.MapGet("/health", (ServerIdentity identity) => Results.Ok(new { status = "ok", version = AppVersion.Current, serverId = identity.ServerId }))
    .AllowAnonymous();
app.MapGymApi();
app.MapHub<GymHub>(GymHubRoute.Path).RequireAuthorization(Policies.AnyStaff);

await app.InitializeDatabaseAsync();
await app.RunAsync();

/// <summary>Entry point. Public so the tests can host the API with WebApplicationFactory.</summary>
public partial class Program { }
