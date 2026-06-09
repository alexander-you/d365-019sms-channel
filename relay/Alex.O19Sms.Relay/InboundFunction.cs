using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Alex.O19Sms.Relay;

/// <summary>
/// Receives 019 incoming (MO) message push callbacks and forwards them to the
/// <c>alex_Inbound</c> custom API.
/// </summary>
public sealed class InboundFunction
{
    private readonly IDataverseGateway _gateway;
    private readonly RelayOptions _options;
    private readonly ILogger<InboundFunction> _logger;

    public InboundFunction(IDataverseGateway gateway, IOptions<RelayOptions> options, ILogger<InboundFunction> logger)
    {
        _gateway = gateway;
        _options = options.Value;
        _logger = logger;
    }

    [Function("Inbound")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "inbound")] HttpRequest request)
    {
        if (!PushRequest.HasValidSecret(request, _options.PushSecret))
        {
            _logger.LogWarning("Inbound push rejected: invalid or missing shared secret.");
            return new UnauthorizedResult();
        }

        var form = await request.ReadFormAsync();
        var query = request.Query;

        var message = new
        {
            ChannelDefinitionId = _options.ChannelDefinitionId,
            To = PushRequest.Get(form, query, "dest"),
            From = PushRequest.Get(form, query, "phone"),
            Text = PushRequest.Get(form, query, "message")
        };

        try
        {
            _gateway.SendInbound(JsonSerializer.Serialize(message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to forward inbound message from {From}.", message.From);
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }

        return new OkResult();
    }
}
