using Alex.O19Sms.Relay;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices(services =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();

        // Relay configuration bound from app settings / environment variables.
        services.AddOptions<RelayOptions>().Configure<IConfiguration>((options, config) =>
        {
            options.DataverseUrl = config["Dataverse:Url"] ?? string.Empty;
            options.ClientId = config["Dataverse:ClientId"] ?? string.Empty;
            options.ClientSecret = config["Dataverse:ClientSecret"] ?? string.Empty;
            options.ChannelDefinitionId = config["Channel:DefinitionId"] ?? string.Empty;
            options.PushSecret = config["Push:Secret"] ?? string.Empty;
        });

        // One ServiceClient per process; it is thread-safe and pools connections.
        services.AddSingleton<IDataverseGateway, DataverseGateway>();
    })
    .Build();

host.Run();
