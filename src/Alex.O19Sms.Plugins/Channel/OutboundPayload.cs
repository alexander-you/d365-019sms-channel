namespace Alex.O19Sms.Plugins.Channel
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.Serialization;

    /// <summary>
    /// Inbound contract of the outbound custom API (input parameter <c>payload</c>),
    /// as defined by Customer Insights - Journeys.
    /// </summary>
    [DataContract]
    public class OutboundPayload
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        [DataMember(Name = "RequestId")]
        public string RequestId { get; set; }

        [DataMember(Name = "IdempotencyId")]
        public string IdempotencyId { get; set; }

        /// <summary>Sender (channel instance) — for 019 this is the <c>source</c>.</summary>
        [DataMember(Name = "From")]
        public string From { get; set; }

        /// <summary>Recipient phone number.</summary>
        [DataMember(Name = "To")]
        public string To { get; set; }

        /// <summary>
        /// Message parts keyed by part name. For an SMS channel the only key is <c>text</c>.
        /// </summary>
        [DataMember(Name = "Message")]
        public Dictionary<string, string> Message { get; set; } = new Dictionary<string, string>();

        [DataMember(Name = "MarketingAppContext")]
        public MarketingAppContext MarketingAppContext { get; set; }
    }
}
