namespace Alex.O19Sms.Plugins
{
    using System;
    using System.Collections.Generic;
    using Alex.O19Sms.Plugins.Channel;
    using Alex.O19Sms.Plugins.Json;
    using Alex.O19Sms.Plugins.Provider019;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Inbound custom API plug-in (registered as <c>alex_Inbound</c>). Called by the relay with a
    /// provider-shaped incoming message; translates it and calls the base API
    /// <c>msdyn_D365ChannelsInbound</c> so the reply flows into CIJ.
    /// </summary>
    public sealed class InboundPlugin : IPlugin
    {
        private const string TextPart = "text";

        public void Execute(IServiceProvider serviceProvider)
        {
            var tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            var service = factory.CreateOrganizationService(null);

            tracing.Trace("alex_Inbound: start");

            var payloadJson = context.InputParameters.Contains(Schema.OutboundInput)
                ? context.InputParameters[Schema.OutboundInput] as string
                : null;

            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                throw new InvalidPluginExecutionException("Inbound custom API requires a 'payload' input parameter.");
            }

            var incoming = JsonUtils.Deserialize<ProviderInboundMessage>(payloadJson);

            var inbound = new InboundPayload
            {
                ChannelDefinitionId = incoming.ChannelDefinitionId,
                To = incoming.To,
                From = incoming.From,
                OrganizationId = context.OrganizationId.ToString(),
                Message = new Dictionary<string, string> { { TextPart, incoming.Text ?? string.Empty } }
            };

            var inboundJson = JsonUtils.Serialize(inbound);
            tracing.Trace("alex_Inbound: inboundPayLoad={0}", inboundJson);

            var response = service.Execute(new OrganizationRequest(Schema.InboundApi)
            {
                Parameters = new ParameterCollection
                {
                    { Schema.InboundApiInput, inboundJson }
                }
            });

            if (response.Results.ContainsKey(Schema.InboundApiOutput))
            {
                context.OutputParameters[Schema.OutboundOutput] = response.Results[Schema.InboundApiOutput];
            }
        }
    }
}
