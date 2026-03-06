using crypto_bot_api.Data;
using crypto_bot_api.Services;
using crypto_bot_api.Middleware;
using Microsoft.EntityFrameworkCore;
using crypto_bot_api.Services.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Enhanced logging for debugging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Logging.SetMinimumLevel(LogLevel.Debug);
builder.Logging.AddFilter("Microsoft", LogLevel.Information);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);

// Load user secrets before adding services
builder.Configuration.AddUserSecrets<Program>();

// Configure OMS feature gate settings
builder.Services.Configure<OmsFeatureOptions>(
    builder.Configuration.GetSection(OmsFeatureOptions.ConfigurationSection));

// Configure sandbox mode
builder.Services.Configure<SandboxConfiguration>(
    builder.Configuration.GetSection(SandboxConfiguration.ConfigurationSection));
builder.Services.AddSandboxServices();

// Get configuration values for proper display
var baseUrl = builder.Configuration["CoinbaseApi:baseUrl"];
var apiKeyId = builder.Configuration["CoinbaseApi:ApiKeyId"];
var apiSecret = builder.Configuration["CoinbaseApi:ApiSecret"];

// Add services to the container
builder.Services.AddAuthorization();

// Register HttpClient with rate limiting
builder.Services.AddCoinbaseRateLimiting(builder.Configuration);

// Retrieve the connection string from user secrets
var connectionString = builder.Configuration["PostgresLocalDatabaseConnection"];
var hasConnectionString = !string.IsNullOrWhiteSpace(connectionString);
var omsPersistenceProvider = builder.Configuration[$"{OmsFeatureOptions.ConfigurationSection}:PersistenceProvider"];
var normalizedOmsPersistenceProvider = (omsPersistenceProvider ?? "auto").Trim().ToLowerInvariant();
var useDatabaseOmsStore = normalizedOmsPersistenceProvider switch
{
    "database" => hasConnectionString,
    "memory" => false,
    "auto" => hasConnectionString,
    _ => hasConnectionString
};

if (hasConnectionString)
{
    // Register DbContext only when a DB connection string is available.
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(connectionString));
}

// Register services for Coinbase API clients with rate limiting
builder.Services.AddCoinbaseHttpClient<ICoinbaseAccountApiClient, CoinbaseAccountApiClient>();
builder.Services.AddCoinbaseHttpClient<ICoinbaseOrderApiClient, CoinbaseOrderApiClient>();

// Register AssembleOrderDetailsService
builder.Services.AddScoped<IAssembleOrderDetailsService, AssembleOrderDetailsService>();

// Register OMS state store + feature gate
builder.Services.AddSingleton<InMemoryOmsStateStore>();
if (useDatabaseOmsStore)
{
    builder.Services.AddScoped<DatabaseOmsStateStore>();
    builder.Services.AddScoped<IOmsStateStore>(provider =>
    {
        var primaryStore = provider.GetRequiredService<DatabaseOmsStateStore>();
        var fallbackStore = provider.GetRequiredService<InMemoryOmsStateStore>();
        var logger = provider.GetRequiredService<ILogger<ResilientOmsStateStore>>();
        return new ResilientOmsStateStore(primaryStore, fallbackStore, logger);
    });
}
else
{
    builder.Services.AddScoped<IOmsStateStore>(provider => provider.GetRequiredService<InMemoryOmsStateStore>());
}
builder.Services.AddScoped<IOmsFeatureGateService, OmsFeatureGateService>();

// Register OMS-related services with DB/no-DB behavior
if (hasConnectionString)
{
    builder.Services.AddSingleton<TradeMetricsCalculator>();
    builder.Services.AddScoped<IPositionManagementService, PositionManagementService>();
    builder.Services.AddScoped<ITradeExecutionService, TradeExecutionService>();
    builder.Services.AddScoped<IProductInfoService, ProductInfoService>();
}
else
{
    builder.Services.AddScoped<IPositionManagementService, DisabledPositionManagementService>();
    builder.Services.AddScoped<ITradeExecutionService, DisabledTradeExecutionService>();
    builder.Services.AddScoped<IProductInfoService, DisabledProductInfoService>();
}

// Register OrderMonitoringService with its dependencies
builder.Services.AddScoped<IOrderMonitoringService>(provider =>
{
    var orderApiClient = provider.GetRequiredService<ICoinbaseOrderApiClient>();
    var assembleOrderDetailsService = provider.GetRequiredService<IAssembleOrderDetailsService>();
    var pollingInterval = TimeSpan.FromSeconds(5); // Poll every 5 seconds
    var defaultTimeout = TimeSpan.FromMinutes(30); // Default timeout of 30 minutes
    
    return new OrderMonitoringService(
        orderApiClient,
        assembleOrderDetailsService,
        pollingInterval,
        defaultTimeout);
});

// Register services
builder.Services.AddScoped<IOrderValidationService, OrderValidationService>();

// Add controllers to the container
builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Initialize product info
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Startup");
    var omsGate = scope.ServiceProvider.GetRequiredService<IOmsFeatureGateService>();
    var omsState = await omsGate.GetStateAsync();
    var productInfoService = scope.ServiceProvider.GetRequiredService<IProductInfoService>();

    logger.LogInformation(
        "OMS startup state resolved: mode={TrackingMode}, store={Store}, providerSetting={ProviderSetting}, hasConnectionString={HasConnectionString}",
        omsState.TrackingMode,
        omsState.Store,
        string.IsNullOrWhiteSpace(omsPersistenceProvider) ? "auto(default)" : omsPersistenceProvider,
        hasConnectionString);

    if (omsState.TrackingMode != TrackingModes.None)
    {
        await productInfoService.InitializeAsync();
    }
    else
    {
        logger.LogInformation("Tracking mode is NONE at startup; skipping product metadata initialization");
    }
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Add sandbox middleware before authorization
app.UseSandboxHeaders();

app.UseAuthorization();
app.MapControllers();

app.Run();