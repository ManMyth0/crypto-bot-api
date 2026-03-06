using crypto_bot_api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace crypto_bot_api.Services;

public sealed class OmsFeatureOptions
{
    public const string ConfigurationSection = "OmsFeature";
    public string DefaultTrackingMode { get; set; } = TrackingModes.None;
    public string PersistenceProvider { get; set; } = "Auto";
}

public static class TrackingModes
{
    public const string None = "none";
    public const string TradesOnly = "trades_only";
    public const string Positions = "positions";

    public static bool IsValid(string? trackingMode)
    {
        return trackingMode is None or TradesOnly or Positions;
    }

    public static string Normalize(string? trackingMode)
    {
        if (string.IsNullOrWhiteSpace(trackingMode))
        {
            return None;
        }

        var normalized = trackingMode.Trim().ToLowerInvariant();
        return normalized switch
        {
            None => None,
            TradesOnly => TradesOnly,
            Positions => Positions,
            _ => throw new ArgumentException($"Invalid tracking mode '{trackingMode}'. Allowed values: {None}, {TradesOnly}, {Positions}.")
        };
    }
}

public sealed class OmsFeatureState
{
    public required string TrackingMode { get; init; }
    public required string Store { get; init; }
}

public interface IOmsStateStore
{
    string StoreName { get; }
    Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default);
    Task SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default);
}

public sealed class InMemoryOmsStateStore : IOmsStateStore
{
    private string _trackingMode;
    public string StoreName => "memory";

    public InMemoryOmsStateStore(IOptions<OmsFeatureOptions> options)
    {
        _trackingMode = TrackingModes.Normalize(options.Value.DefaultTrackingMode);
    }

    public Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default)
    {
        lock (this)
        {
            return Task.FromResult(_trackingMode);
        }
    }

    public Task SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default)
    {
        var normalized = TrackingModes.Normalize(trackingMode);
        lock (this)
        {
            _trackingMode = normalized;
        }
        return Task.CompletedTask;
    }
}

public sealed class DatabaseOmsStateStore : IOmsStateStore
{
    private const string SelectSql = """
        SELECT tracking_mode AS "Value"
        FROM public.oms_runtime_state
        WHERE id = 1
        LIMIT 1
        """;

    private const string UpsertSql = """
        INSERT INTO public.oms_runtime_state (id, tracking_mode, updated_at)
        VALUES (1, @p0, NOW())
        ON CONFLICT (id)
        DO UPDATE SET tracking_mode = EXCLUDED.tracking_mode, updated_at = NOW()
        """;

    private readonly AppDbContext _dbContext;
    private readonly OmsFeatureOptions _options;
    public string StoreName => "database";

    public DatabaseOmsStateStore(AppDbContext dbContext, IOptions<OmsFeatureOptions> options)
    {
        _dbContext = dbContext;
        _options = options.Value;
    }

    public async Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default)
    {
        var result = await _dbContext.Database.SqlQueryRaw<string>(SelectSql).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(result))
        {
            return TrackingModes.Normalize(_options.DefaultTrackingMode);
        }

        return TrackingModes.Normalize(result);
    }

    public async Task SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default)
    {
        var normalized = TrackingModes.Normalize(trackingMode);
        await _dbContext.Database.ExecuteSqlRawAsync(UpsertSql, [normalized], cancellationToken);
    }
}

public sealed class ResilientOmsStateStore : IOmsStateStore
{
    private readonly IOmsStateStore _primaryStore;
    private readonly IOmsStateStore _fallbackStore;
    private readonly ILogger<ResilientOmsStateStore> _logger;
    public string StoreName => $"{_primaryStore.StoreName}->fallback:{_fallbackStore.StoreName}";

    public ResilientOmsStateStore(
        IOmsStateStore primaryStore,
        IOmsStateStore fallbackStore,
        ILogger<ResilientOmsStateStore> logger)
    {
        _primaryStore = primaryStore;
        _fallbackStore = fallbackStore;
        _logger = logger;
    }

    public async Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _primaryStore.GetTrackingModeAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Primary OMS state store '{Store}' unavailable (migration/table may be missing); using fallback '{FallbackStore}'", _primaryStore.StoreName, _fallbackStore.StoreName);
            return await _fallbackStore.GetTrackingModeAsync(cancellationToken);
        }
    }

    public async Task SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default)
    {
        try
        {
            await _primaryStore.SetTrackingModeAsync(trackingMode, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Primary OMS state store '{Store}' unavailable while updating state (migration/table may be missing); writing to fallback '{FallbackStore}'", _primaryStore.StoreName, _fallbackStore.StoreName);
            await _fallbackStore.SetTrackingModeAsync(trackingMode, cancellationToken);
            throw new InvalidOperationException(
                $"Unable to persist OMS tracking mode to primary store '{_primaryStore.StoreName}'. " +
                $"Value was only written to fallback store '{_fallbackStore.StoreName}' and will not survive restart.",
                ex);
        }
    }
}

public interface IOmsFeatureGateService
{
    Task<OmsFeatureState> GetStateAsync(CancellationToken cancellationToken = default);
    Task<OmsFeatureState> SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default);
    Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default);
    Task<string> ResolveTrackingModeAsync(string? requestTrackingMode, CancellationToken cancellationToken = default);
}

public sealed class OmsFeatureGateService : IOmsFeatureGateService
{
    private readonly IOmsStateStore _store;
    private readonly ILogger<OmsFeatureGateService> _logger;

    public OmsFeatureGateService(IOmsStateStore store, ILogger<OmsFeatureGateService> logger)
    {
        _store = store;
        _logger = logger;
    }

    public async Task<OmsFeatureState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var trackingMode = await _store.GetTrackingModeAsync(cancellationToken);
        return new OmsFeatureState
        {
            TrackingMode = trackingMode,
            Store = _store.StoreName
        };
    }

    public async Task<OmsFeatureState> SetTrackingModeAsync(string trackingMode, CancellationToken cancellationToken = default)
    {
        var normalized = TrackingModes.Normalize(trackingMode);
        await _store.SetTrackingModeAsync(normalized, cancellationToken);
        _logger.LogInformation("Tracking mode set to {TrackingMode} via store '{Store}'", normalized, _store.StoreName);
        return new OmsFeatureState
        {
            TrackingMode = normalized,
            Store = _store.StoreName
        };
    }

    public async Task<string> GetTrackingModeAsync(CancellationToken cancellationToken = default)
    {
        return await _store.GetTrackingModeAsync(cancellationToken);
    }

    public async Task<string> ResolveTrackingModeAsync(string? requestTrackingMode, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(requestTrackingMode))
        {
            return TrackingModes.Normalize(requestTrackingMode);
        }

        var trackingMode = await _store.GetTrackingModeAsync(cancellationToken);
        return TrackingModes.Normalize(trackingMode);
    }
}
