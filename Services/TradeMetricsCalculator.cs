using System.Text.Json.Nodes;

namespace crypto_bot_api.Services
{
    public interface ITradeMetricsCalculator
    {
        decimal CalculateTotalCommission(JsonArray fills);
        decimal CalculateTotalPrice(JsonArray fills);
        decimal CalculateTotalSize(JsonArray fills);
        decimal CalculateTotalQuoteValue(JsonArray fills);
        decimal CalculateProfitLoss(bool isLong, decimal quantity, decimal entryPrice, decimal exitPrice);
        decimal CalculatePercentageReturn(bool isLong, decimal entryPrice, decimal exitPrice);
    }

    public class TradeMetricsCalculator : ITradeMetricsCalculator
    {
        public decimal CalculateTotalCommission(JsonArray fills)
        {
            decimal totalCommission = 0m;
            foreach (var fill in fills)
            {
                var commissionStr = fill?["commission"]?.GetValue<string>();
                if (decimal.TryParse(commissionStr, out decimal commission))
                {
                    totalCommission += commission;
                }
            }
            return totalCommission;
        }

        public decimal CalculateTotalPrice(JsonArray fills)
        {
            var (baseSize, quoteValue) = CalculateBaseAndQuoteTotals(fills);
            return baseSize > 0 ? quoteValue / baseSize : 0m;
        }

        public decimal CalculateTotalSize(JsonArray fills)
        {
            var (baseSize, _) = CalculateBaseAndQuoteTotals(fills);
            return baseSize;
        }

        public decimal CalculateTotalQuoteValue(JsonArray fills)
        {
            var (_, quoteValue) = CalculateBaseAndQuoteTotals(fills);
            return quoteValue;
        }

        public decimal CalculateProfitLoss(bool isLong, decimal quantity, decimal entryPrice, decimal exitPrice)
        {
            if (isLong)
            {
                return (exitPrice - entryPrice) * quantity;
            }
            else
            {
                return (entryPrice - exitPrice) * quantity;
            }
        }

        public decimal CalculatePercentageReturn(bool isLong, decimal entryPrice, decimal exitPrice)
        {
            if (entryPrice == 0) return 0m;

            if (isLong)
            {
                return ((exitPrice - entryPrice) / entryPrice) * 100m;
            }
            else
            {
                return ((entryPrice - exitPrice) / entryPrice) * 100m;
            }
        }

        private static (decimal BaseSize, decimal QuoteValue) CalculateBaseAndQuoteTotals(JsonArray fills)
        {
            decimal baseSize = 0m;
            decimal quoteValue = 0m;

            foreach (var fill in fills)
            {
                var priceStr = fill?["price"]?.GetValue<string>();
                var sizeStr = fill?["size"]?.GetValue<string>();
                var sizeInQuote = string.Equals(
                    fill?["size_in_quote"]?.ToString(),
                    "true",
                    StringComparison.OrdinalIgnoreCase);

                if (!decimal.TryParse(priceStr, out var price) || !decimal.TryParse(sizeStr, out var size))
                {
                    continue;
                }

                if (sizeInQuote)
                {
                    quoteValue += size;
                    if (price > 0m)
                    {
                        baseSize += size / price;
                    }
                }
                else
                {
                    baseSize += size;
                    quoteValue += price * size;
                }
            }

            return (baseSize, quoteValue);
        }
    }
} 