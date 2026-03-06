namespace crypto_bot_api.Models.DTOs.Oms;

public sealed class UpdateOmsStateRequestDto
{
    public required string TrackingMode { get; set; }
}

public sealed class OmsSettingsResponseDto
{
    public required string TrackingMode { get; init; }
    public required string Store { get; init; }
}
