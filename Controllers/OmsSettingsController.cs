using crypto_bot_api.Services;
using Microsoft.AspNetCore.Mvc;
using crypto_bot_api.Models.DTOs.Oms;

namespace crypto_bot_api.Controllers;

[ApiController]
[Route("api/oms/settings")]
public class OmsSettingsController : ControllerBase
{
    private readonly IOmsFeatureGateService _omsFeatureGateService;

    public OmsSettingsController(IOmsFeatureGateService omsFeatureGateService)
    {
        _omsFeatureGateService = omsFeatureGateService;
    }

    [HttpGet]
    public async Task<ActionResult<OmsSettingsResponseDto>> GetSettings(CancellationToken cancellationToken)
    {
        var state = await _omsFeatureGateService.GetStateAsync(cancellationToken);
        return Ok(new OmsSettingsResponseDto
        {
            TrackingMode = state.TrackingMode,
            Store = state.Store
        });
    }

    [HttpPost]
    public async Task<ActionResult<OmsSettingsResponseDto>> UpdateSettings(
        [FromBody] UpdateOmsStateRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var state = await _omsFeatureGateService.SetTrackingModeAsync(request.TrackingMode, cancellationToken);
            return Ok(new OmsSettingsResponseDto
            {
                TrackingMode = state.TrackingMode,
                Store = state.Store
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }
}
