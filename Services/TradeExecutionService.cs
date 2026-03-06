using crypto_bot_api.Data;
using crypto_bot_api.Models;

namespace crypto_bot_api.Services;

public interface ITradeExecutionService
{
    Task RecordFilledExecutionAsync(
        FinalizedOrderDetails finalizedDetails,
        string? clientOrderId = null,
        CancellationToken cancellationToken = default);
}

public sealed class TradeExecutionService : ITradeExecutionService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<TradeExecutionService> _logger;

    public TradeExecutionService(AppDbContext dbContext, ILogger<TradeExecutionService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task RecordFilledExecutionAsync(
        FinalizedOrderDetails finalizedDetails,
        string? clientOrderId = null,
        CancellationToken cancellationToken = default)
    {
        if (finalizedDetails.Status != "FILLED")
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(finalizedDetails.Trade_Id)
            || string.IsNullOrWhiteSpace(finalizedDetails.Order_Id)
            || string.IsNullOrWhiteSpace(finalizedDetails.Asset_Pair)
            || string.IsNullOrWhiteSpace(finalizedDetails.Trade_Type)
            || !finalizedDetails.Acquired_Quantity.HasValue
            || !finalizedDetails.Acquired_Price.HasValue
            || !finalizedDetails.Commissions.HasValue)
        {
            _logger.LogWarning("Skipping filled execution journal write due to incomplete finalized order details for order {OrderId}", finalizedDetails.Order_Id);
            return;
        }

        if (!Guid.TryParse(finalizedDetails.Order_Id, out var executionId))
        {
            _logger.LogWarning("Skipping filled execution journal write because order_id '{OrderId}' is not a valid GUID", finalizedDetails.Order_Id);
            return;
        }

        var execution = new TradeExecution
        {
            trade_execution_id = executionId,
            side = finalizedDetails.Trade_Type?.Trim().ToUpperInvariant() ?? "UNKNOWN",
            asset_pair = finalizedDetails.Asset_Pair,
            acquired_price = finalizedDetails.Acquired_Price.Value,
            acquired_quantity = finalizedDetails.Acquired_Quantity.Value,
            currency_spent = finalizedDetails.Currency_Spent ?? (finalizedDetails.Acquired_Price.Value * finalizedDetails.Acquired_Quantity.Value),
            commission_paid = finalizedDetails.Commissions.Value,
            trade_time = finalizedDetails.Acquired_Time ?? DateTime.UtcNow
        };

        _dbContext.TradeExecutions.Add(execution);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Recorded filled execution journal entry for asset pair {AssetPair}", execution.asset_pair);
    }
}

public sealed class DisabledTradeExecutionService : ITradeExecutionService
{
    private readonly ILogger<DisabledTradeExecutionService> _logger;

    public DisabledTradeExecutionService(ILogger<DisabledTradeExecutionService> logger)
    {
        _logger = logger;
    }

    public Task RecordFilledExecutionAsync(
        FinalizedOrderDetails finalizedDetails,
        string? clientOrderId = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Trade execution journaling is disabled because database-backed services are unavailable.");
        return Task.CompletedTask;
    }
}
