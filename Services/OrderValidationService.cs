using crypto_bot_api.Models;
using crypto_bot_api.Models.DTOs.Orders;

namespace crypto_bot_api.Services
{
    public interface IOrderValidationService
    {
        Task<ValidationResult> ValidateOrderAsync(CreateOrderRequestDto orderRequest);
    }

    public class OrderValidationService : IOrderValidationService
    {
        private readonly IProductInfoService _productInfoService;
        private readonly IOmsFeatureGateService _omsFeatureGate;
        private readonly ILogger<OrderValidationService> _logger;

        public OrderValidationService(
            IProductInfoService productInfoService,
            IOmsFeatureGateService omsFeatureGate,
            ILogger<OrderValidationService> logger)
        {
            _productInfoService = productInfoService;
            _omsFeatureGate = omsFeatureGate;
            _logger = logger;
        }

        public async Task<ValidationResult> ValidateOrderAsync(CreateOrderRequestDto orderRequest)
        {
            var result = new ValidationResult
            {
                ValidationTimestamp = DateTime.UtcNow
            };

            if (orderRequest == null)
            {
                result.IsValid = false;
                result.Warnings.Add("Order request is null");
                return result;
            }

            var trackingMode = await _omsFeatureGate.ResolveTrackingModeAsync(orderRequest.TrackingMode);
            _logger.LogInformation("Validating order for {ProductId} under tracking mode {TrackingMode}", orderRequest.ProductId, trackingMode);

            if (string.IsNullOrWhiteSpace(orderRequest.ProductId))
            {
                result.IsValid = false;
                result.Warnings.Add("ProductId is required");
                return result;
            }

            if (string.IsNullOrWhiteSpace(orderRequest.Side))
            {
                result.IsValid = false;
                result.Warnings.Add("Side is required");
                return result;
            }

            var normalizedSide = orderRequest.Side.Trim().ToUpperInvariant();
            if (normalizedSide is not ("BUY" or "SELL"))
            {
                result.IsValid = false;
                result.Warnings.Add("Side must be BUY or SELL");
                return result;
            }

            if (orderRequest.OrderConfiguration == null)
            {
                result.IsValid = false;
                result.Warnings.Add("OrderConfiguration is required");
                return result;
            }

            var orderTypeCount =
                (orderRequest.OrderConfiguration.MarketMarketIoc != null ? 1 : 0) +
                (orderRequest.OrderConfiguration.LimitLimitGtc != null ? 1 : 0) +
                (orderRequest.OrderConfiguration.LimitLimitGtd != null ? 1 : 0);

            if (orderTypeCount != 1)
            {
                result.IsValid = false;
                result.Warnings.Add("Exactly one order configuration must be provided: market_market_ioc, limit_limit_gtc, or limit_limit_gtd");
                return result;
            }

            string? baseSize;
            string? quoteSize;
            bool isMarketOrder;

            if (orderRequest.OrderConfiguration.LimitLimitGtc != null)
            {
                baseSize = orderRequest.OrderConfiguration.LimitLimitGtc.BaseSize;
                quoteSize = orderRequest.OrderConfiguration.LimitLimitGtc.QuoteSize;
                isMarketOrder = false;
            }
            else if (orderRequest.OrderConfiguration.LimitLimitGtd != null)
            {
                baseSize = orderRequest.OrderConfiguration.LimitLimitGtd.BaseSize;
                quoteSize = orderRequest.OrderConfiguration.LimitLimitGtd.QuoteSize;
                isMarketOrder = false;
            }
            else
            {
                baseSize = orderRequest.OrderConfiguration.MarketMarketIoc!.BaseSize;
                quoteSize = orderRequest.OrderConfiguration.MarketMarketIoc.QuoteSize;
                isMarketOrder = true;
            }

            if (isMarketOrder)
            {
                if (normalizedSide == "BUY")
                {
                    if (string.IsNullOrWhiteSpace(quoteSize))
                    {
                        result.Warnings.Add("QuoteSize is required for market BUY orders");
                        result.IsValid = false;
                        return result;
                    }

                    if (!string.IsNullOrWhiteSpace(baseSize))
                    {
                        result.Warnings.Add("BaseSize is not supported for market BUY orders. Use QuoteSize.");
                        result.IsValid = false;
                        return result;
                    }
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(baseSize))
                    {
                        result.Warnings.Add("BaseSize is required for market SELL orders");
                        result.IsValid = false;
                        return result;
                    }

                    if (!string.IsNullOrWhiteSpace(quoteSize))
                    {
                        result.Warnings.Add("QuoteSize is not supported for market SELL orders. Use BaseSize.");
                        result.IsValid = false;
                        return result;
                    }
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(baseSize) && string.IsNullOrWhiteSpace(quoteSize))
                {
                    result.Warnings.Add("Either BaseSize or QuoteSize is required for limit orders");
                    result.IsValid = false;
                    return result;
                }

                if (!string.IsNullOrWhiteSpace(baseSize) && !string.IsNullOrWhiteSpace(quoteSize))
                {
                    result.Warnings.Add("Only one of BaseSize or QuoteSize should be provided for limit orders, not both");
                    result.IsValid = false;
                    return result;
                }
            }

            var productInfo = await _productInfoService.GetProductInfoAsync(orderRequest.ProductId);
            if (productInfo == null)
            {
                result.Warnings.Add($"Product {orderRequest.ProductId} not found or unavailable");
                result.IsValid = false;
                return result;
            }

            result.ProductId = productInfo.ProductId;
            result.Status = productInfo.Status;
            result.TradingDisabled = productInfo.TradingDisabled;

            if (productInfo.TradingDisabled || productInfo.Status?.ToLowerInvariant() == "offline")
            {
                result.Warnings.Add($"Trading may be disabled for {orderRequest.ProductId} (Status: {productInfo.Status}, TradingDisabled: {productInfo.TradingDisabled})");
                result.IsValid = false;
            }

            if (productInfo.Status?.ToLowerInvariant() == "delisted")
            {
                result.Warnings.Add($"Product {orderRequest.ProductId} appears to be delisted");
                result.IsValid = false;
            }

            if (isMarketOrder && productInfo.LimitOnly)
            {
                result.Warnings.Add($"Product {orderRequest.ProductId} accepts limit orders only");
                result.IsValid = false;
            }

            if (!string.IsNullOrWhiteSpace(baseSize))
            {
                if (decimal.TryParse(baseSize, out decimal baseSizeValue))
                {
                    var remainder = baseSizeValue % productInfo.BaseIncrement;
                    if (remainder != 0)
                    {
                        result.Warnings.Add($"Base size {baseSizeValue} is not an increment of {productInfo.BaseIncrement}");
                        result.IsValid = false;
                    }
                }
                else
                {
                    result.Warnings.Add("Invalid base_size format");
                    result.IsValid = false;
                }
            }

            if (!string.IsNullOrWhiteSpace(quoteSize))
            {
                if (decimal.TryParse(quoteSize, out decimal quoteSizeValue))
                {
                    if (quoteSizeValue < productInfo.MinMarketFunds)
                    {
                        result.Warnings.Add($"Order value {quoteSizeValue} is below minimum {productInfo.MinMarketFunds}");
                        result.IsValid = false;
                    }
                }
                else
                {
                    result.Warnings.Add("Invalid quote_size format");
                    result.IsValid = false;
                }
            }

            _logger.LogInformation("Order validation completed for {ProductId} with {WarningCount} warnings",
                orderRequest.ProductId, result.Warnings.Count);

            return result;
        }
    }
} 