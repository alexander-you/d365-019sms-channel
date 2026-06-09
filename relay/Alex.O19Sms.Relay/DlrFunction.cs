using System.Globalization;
using System.ServiceModel;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Xrm.Sdk;

namespace Alex.O19Sms.Relay;

/// <summary>
/// Receives 019 delivery-report (DLR) push callbacks and forwards them to the
/// <c>alex_DeliveryReport</c> custom API.
/// </summary>
public sealed class DlrFunction
{
    private readonly IDataverseGateway _gateway;
    private readonly RelayOptions _options;
    private readonly ILogger<DlrFunction> _logger;

    public DlrFunction(IDataverseGateway gateway, IOptions<RelayOptions> options, ILogger<DlrFunction> logger)
    {
        _gateway = gateway;
        _options = options.Value;
        _logger = logger;
    }

    [Function("Dlr")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "dlr")] HttpRequest request)
    {
        if (!PushRequest.HasValidSecret(request, _options.PushSecret))
        {
            _logger.LogWarning("DLR push rejected: invalid or missing shared secret.");
            return new UnauthorizedResult();
        }

        var form = await request.ReadFormAsync();
        var query = request.Query;

        var statusRaw = PushRequest.Get(form, query, "status");
        _ = int.TryParse(statusRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var status);

        var report = new
        {
            ChannelDefinitionId = _options.ChannelDefinitionId,
            ExternalId = PushRequest.Get(form, query, "external_id"),
            ShipmentId = PushRequest.Get(form, query, "shipment_id"),
            Status = status,
            From = PushRequest.Get(form, query, "phone"),
            EnMessage = PushRequest.Get(form, query, "en_message"),
            HeMessage = PushRequest.Get(form, query, "he_message")
        };

        try
        {
            _gateway.SendDeliveryReport(JsonSerializer.Serialize(report));
        }
        catch (FaultException<OrganizationServiceFault> ex)
        {
            // Dataverse processed the request and rejected it (e.g. an unknown contact point,
            // or a legacy message whose external_id predates sender correlation). This is
            // permanent for this payload, so acknowledge with 200 to stop 019 from retrying
            // indefinitely (019 treats any non-200 as a transient failure and re-pushes).
            _logger.LogWarning(
                ex,
                "DLR for external_id {ExternalId} permanently rejected by Dataverse; acknowledging to stop retries.",
                report.ExternalId);
            return new OkResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to forward DLR for external_id {ExternalId}.", report.ExternalId);
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }

        return new OkResult();
    }
}
