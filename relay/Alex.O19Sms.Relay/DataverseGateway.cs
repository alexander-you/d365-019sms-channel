using Microsoft.Extensions.Options;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;

namespace Alex.O19Sms.Relay;

/// <summary>
/// Thin abstraction over the Dataverse organization service so functions can call the
/// custom APIs without owning connection lifetime.
/// </summary>
public interface IDataverseGateway
{
    /// <summary>Calls the <c>alex_DeliveryReport</c> custom API with a provider DLR JSON payload.</summary>
    void SendDeliveryReport(string payloadJson);

    /// <summary>Calls the <c>alex_Inbound</c> custom API with a provider inbound JSON payload.</summary>
    void SendInbound(string payloadJson);
}

/// <summary>
/// Default <see cref="IDataverseGateway"/> backed by a singleton <see cref="ServiceClient"/>.
/// </summary>
public sealed class DataverseGateway : IDataverseGateway
{
    private const string PayloadParameter = "payload";
    private const string DeliveryReportApi = "alex_DeliveryReport";
    private const string InboundApi = "alex_Inbound";

    private readonly ServiceClient _client;

    public DataverseGateway(IOptions<RelayOptions> options)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.DataverseUrl) ||
            string.IsNullOrWhiteSpace(o.ClientId) ||
            string.IsNullOrWhiteSpace(o.ClientSecret))
        {
            throw new InvalidOperationException(
                "Dataverse connection is not configured. Set Dataverse:Url, Dataverse:ClientId and Dataverse:ClientSecret.");
        }

        var connectionString =
            $"AuthType=ClientSecret;Url={o.DataverseUrl};ClientId={o.ClientId};ClientSecret={o.ClientSecret};RequireNewInstance=true";

        _client = new ServiceClient(connectionString);
        if (!_client.IsReady)
        {
            throw new InvalidOperationException(
                $"Could not connect to Dataverse: {_client.LastError}", _client.LastException);
        }
    }

    public void SendDeliveryReport(string payloadJson) => Invoke(DeliveryReportApi, payloadJson);

    public void SendInbound(string payloadJson) => Invoke(InboundApi, payloadJson);

    private void Invoke(string apiName, string payloadJson)
    {
        var request = new OrganizationRequest(apiName);
        request[PayloadParameter] = payloadJson;
        _client.Execute(request);
    }
}
