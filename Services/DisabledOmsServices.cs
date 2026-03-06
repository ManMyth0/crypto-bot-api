using crypto_bot_api.Data;
using crypto_bot_api.Models;

namespace crypto_bot_api.Services;

public sealed class DisabledProductInfoService : IProductInfoService
{
    private readonly ILogger<DisabledProductInfoService> _logger;

    public DisabledProductInfoService(ILogger<DisabledProductInfoService> logger)
    {
        _logger = logger;
    }

    public Task InitializeAsync()
    {
        _logger.LogInformation("OMS product metadata initialization skipped: database-backed OMS services are disabled");
        return Task.CompletedTask;
    }

    public Task<ProductInfo?> GetProductInfoAsync(string productId)
    {
        return Task.FromResult<ProductInfo?>(null);
    }

    public Task<DateTime> GetLastUpdateTimeAsync(string productId)
    {
        return Task.FromResult(DateTime.MinValue);
    }

    public Task RefreshProductInfoAsync()
    {
        throw new InvalidOperationException("Product metadata refresh is unavailable while OMS database services are disabled.");
    }
}

public sealed class DisabledPositionManagementService : IPositionManagementService
{
    private static InvalidOperationException DisabledException() =>
        new("Position management is unavailable while OMS database services are disabled.");

    public Task<TradeRecords> CreatePositionFromOrderAsync(FinalizedOrderDetails orderDetails, string? originalPositionType = null)
    {
        throw DisabledException();
    }

    public Task<TradeRecords> UpdatePositionFromClosingOrderAsync(FinalizedOrderDetails orderDetails, Guid positionId)
    {
        throw DisabledException();
    }

    public Task<TradeRecords> UpdatePositionFromClosingOrderAsync(FinalizedOrderDetails orderDetails, string positionTypeToClose)
    {
        throw DisabledException();
    }

    public Task<IEnumerable<TradeRecords>> GetOpenPositionsAsync(string? assetPair = null)
    {
        return Task.FromResult<IEnumerable<TradeRecords>>([]);
    }

    public Task<TradeRecords?> GetPositionByIdAsync(Guid positionId)
    {
        return Task.FromResult<TradeRecords?>(null);
    }
}
