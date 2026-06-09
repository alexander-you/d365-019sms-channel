namespace Alex.O19Sms.Plugins
{
    using System;
    using System.Net.Http;
    using Alex.O19Sms.Plugins.Channel;
    using Alex.O19Sms.Plugins.Json;
    using Alex.O19Sms.Plugins.Provider019;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Outbound custom API plug-in (registered as <c>alex_Outbound</c>). Reads the CIJ
    /// <c>payload</c>, resolves the customer's 019 credentials, sends the SMS through the
    /// 019 gateway, and returns the <c>response</c> contract.
    /// </summary>
    public sealed class OutboundPlugin : IPlugin
    {
        // Reused across invocations. Timeout kept below the 20s plug-in execution limit.
        private static readonly Lazy<HttpClient> HttpClientInstance = new Lazy<HttpClient>(() =>
            new HttpClient { Timeout = TimeSpan.FromSeconds(15) });

        private const string TextPart = "text";

        public void Execute(IServiceProvider serviceProvider)
        {
            var tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            var service = factory.CreateOrganizationService(null);

            tracing.Trace("alex_Outbound: start");

            var payloadJson = context.InputParameters.Contains(Schema.OutboundInput)
                ? context.InputParameters[Schema.OutboundInput] as string
                : null;

            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                throw new InvalidPluginExecutionException("Outbound custom API requires a 'payload' input parameter.");
            }

            var payload = JsonUtils.Deserialize<OutboundPayload>(payloadJson);

            var response = new OutboundResponse
            {
                ChannelDefinitionId = payload.ChannelDefinitionId,
                RequestId = payload.RequestId
            };

            try
            {
                var creds = new CredentialResolver(service, tracing).Resolve(payload.From);

                var text = ExtractText(payload);
                if (string.IsNullOrEmpty(text))
                {
                    SetNotSent(response, "EmptyMessage", "The message text part is empty.");
                    Write(context, response);
                    return;
                }

                var phone = PhoneNumberFormatter.Normalize(payload.To, creds.PhoneMode);
                if (!phone.IsValid)
                {
                    SetNotSent(response, "InvalidPhoneFormat", phone.Error);
                    Write(context, response);
                    return;
                }

                var client = new Sms019Client(HttpClientInstance.Value);
                var result = client.Send(new Sms019Request
                {
                    BaseUrl = creds.ApiBaseUrl,
                    ApiToken = creds.ApiToken,
                    Username = creds.Username,
                    Source = creds.Source,
                    Phone = phone.Value,
                    ExternalId = DlrCorrelation.Encode(payload.RequestId, payload.From),
                    Message = text,
                    IncludesInternational = phone.IsInternational,
                    TestMode = creds.TestMode
                });

                tracing.Trace("alex_Outbound: 019 status={0} message={1}", result.Status, result.Message);

                if (result.Accepted)
                {
                    response.Status = OutboundStatus.Sent;
                    response.MessageId = result.ShipmentId;
                }
                else
                {
                    // Surface a clear reason in CIJ even when 019 omits a message text.
                    var description = SendErrorMap.Describe(result.Status);
                    var message = !string.IsNullOrWhiteSpace(result.Message) ? result.Message : description;
                    SetNotSent(response, "019Send:" + result.Status + " (" + description + ")", message);
                }
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                tracing.Trace("alex_Outbound: error {0}", ex);
                SetNotSent(response, "ProviderError", ex.Message);
            }

            Write(context, response);
        }

        private static string ExtractText(OutboundPayload payload)
        {
            if (payload.Message != null && payload.Message.TryGetValue(TextPart, out var text))
            {
                return text;
            }

            return null;
        }

        private static void SetNotSent(OutboundResponse response, string reason, string message)
        {
            response.Status = OutboundStatus.NotSent;
            response.Details = new ResponseDetails { Reason = reason, Message = message };
        }

        private static void Write(IPluginExecutionContext context, OutboundResponse response)
        {
            context.OutputParameters[Schema.OutboundOutput] = JsonUtils.Serialize(response);
        }
    }
}
