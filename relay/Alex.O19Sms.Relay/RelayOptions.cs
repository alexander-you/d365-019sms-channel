namespace Alex.O19Sms.Relay;

/// <summary>
/// Strongly-typed configuration for the relay, bound from app settings / environment variables.
/// </summary>
public sealed class RelayOptions
{
    /// <summary>Dataverse organization URL, e.g. https://demo-contact-center-en.crm4.dynamics.com.</summary>
    public string DataverseUrl { get; set; } = string.Empty;

    /// <summary>App registration (client) id with a Dataverse application user.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>App registration client secret.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>GUID of the channel definition (msdyn_channeldefinition) this relay serves.</summary>
    public string ChannelDefinitionId { get; set; } = string.Empty;

    /// <summary>
    /// Shared secret expected on inbound push requests (query string <c>s</c> or header
    /// <c>X-019-Secret</c>). Must match the value configured on the 019 account.
    /// </summary>
    public string PushSecret { get; set; } = string.Empty;
}
