using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace crypto_bot_api.Models;

[Table("Trade_Executions", Schema = "public")]
public sealed class TradeExecution
{
    [Key]
    public Guid trade_execution_id { get; set; } = Guid.NewGuid();
    public string side { get; set; } = string.Empty;
    public string asset_pair { get; set; } = string.Empty;
    public decimal acquired_price { get; set; }
    public decimal acquired_quantity { get; set; }
    public decimal currency_spent { get; set; }
    public decimal commission_paid { get; set; }
    public DateTime trade_time { get; set; }
}
