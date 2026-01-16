using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CurrencyConverter.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ConvertController : ControllerBase
{
    private readonly IExchangeRateService _exchangeRateService;

    public ConvertController(IExchangeRateService exchangeRateService)
    {
        _exchangeRateService = exchangeRateService;
    }

    [HttpPost("convert")]
    [Authorize(Policy = "Convert.Execute")]
    public async Task<ActionResult<ConvertResponse>> Convert(
        [FromBody] ConvertRequest request,
        CancellationToken cancellationToken)
    {
        ConvertResponse response =
            await _exchangeRateService.ConvertAsync(request, cancellationToken);

        return Ok(response);
    }
}
