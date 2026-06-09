namespace Alex.O19Sms.Plugins
{
    using System;
    using System.Collections.Generic;
    using Alex.O19Sms.Plugins.Channel;
    using Alex.O19Sms.Plugins.Json;
    using Alex.O19Sms.Plugins.Provider019;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Delivery report custom API plug-in (registered as <c>alex_DeliveryReport</c>). Called by
    /// the relay with a provider-shaped DLR; translates it and calls the base API
    /// <c>msdyn_D365ChannelsNotification</c> so the status flows into CIJ analytics.
    /// </summary>
    public sealed class DeliveryReportPlugin : IPlugin
    {
        public void Execute(IServiceProvider serviceProvider)
        {
            var tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            var service = factory.CreateOrganizationService(null);

            tracing.Trace("alex_DeliveryReport: start");

            var payloadJson = context.InputParameters.Contains(Schema.OutboundInput)
                ? context.InputParameters[Schema.OutboundInput] as string
                : null;

            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                throw new InvalidPluginExecutionException("Delivery report custom API requires a 'payload' input parameter.");
            }

            var report = JsonUtils.Deserialize<ProviderDeliveryReport>(payloadJson);

            // 019 only echoes the external_id in its DLR push, so the original CIJ sender
            // (channel instance) is recovered from it. The base notification API requires
            // From to be that sender, not the recipient phone number 019 reports.
            DlrCorrelation.Decode(report.ExternalId, out var requestId, out var fromSender);

            var status = StatusMap.ToDeliveryStatus(report.Status);
            var notification = new NotificationPayload
            {
                ChannelDefinitionId = report.ChannelDefinitionId,
                RequestId = requestId,
                MessageId = report.ShipmentId,
                From = !string.IsNullOrEmpty(fromSender) ? fromSender : report.From,
                OrganizationId = context.OrganizationId.ToString(),
                Status = status
            };

            if (status == DeliveryStatus.NotDelivered)
            {
                // Prefer the text 019 pushed; fall back to our documented description so the
                // reason is always clear in CIJ analytics.
                var description = StatusMap.Describe(report.Status);
                var message = !string.IsNullOrWhiteSpace(report.EnMessage)
                    ? report.EnMessage
                    : (!string.IsNullOrWhiteSpace(report.HeMessage) ? report.HeMessage : description);

                notification.Details = new ResponseDetails
                {
                    Reason = "019Status:" + report.Status + " (" + description + ")",
                    Message = message
                };
            }

            var notificationJson = JsonUtils.Serialize(notification);
            tracing.Trace("alex_DeliveryReport: notificationPayLoad={0}", notificationJson);

            var response = service.Execute(new OrganizationRequest(Schema.NotificationApi)
            {
                Parameters = new ParameterCollection
                {
                    { Schema.NotificationApiInput, notificationJson }
                }
            });

            if (response.Results.ContainsKey(Schema.NotificationApiOutput))
            {
                context.OutputParameters[Schema.OutboundOutput] = response.Results[Schema.NotificationApiOutput];
            }
        }
    }
}
