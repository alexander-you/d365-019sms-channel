namespace Alex.O19Sms.Plugins.Channel
{
    using System;
    using System.Runtime.Serialization;

    /// <summary>Outbound custom API status values understood by Customer Insights - Journeys.</summary>
    public static class OutboundStatus
    {
        /// <summary>The submission request was successfully accepted by the provider.</summary>
        public const string Sent = "Sent";

        /// <summary>The submission was rejected without a possibility to retry.</summary>
        public const string NotSent = "NotSent";
    }

    /// <summary>
    /// Output contract of the outbound custom API (output parameter <c>response</c>).
    /// </summary>
    [DataContract]
    public class OutboundResponse
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        /// <summary>Optional provider message id (019 <c>shipment_id</c>).</summary>
        [DataMember(Name = "MessageId", EmitDefaultValue = false)]
        public string MessageId { get; set; }

        [DataMember(Name = "RequestId")]
        public string RequestId { get; set; }

        /// <summary><see cref="OutboundStatus"/>.</summary>
        [DataMember(Name = "Status")]
        public string Status { get; set; }

        /// <summary>Optional details, useful when a message is not sent.</summary>
        [DataMember(Name = "Details", EmitDefaultValue = false)]
        public ResponseDetails Details { get; set; }
    }

    /// <summary>Reason/details surfaced in CIJ "Delivery and interaction details" analytics.</summary>
    [DataContract]
    public class ResponseDetails
    {
        [DataMember(Name = "Reason", EmitDefaultValue = false)]
        public string Reason { get; set; }

        [DataMember(Name = "Message", EmitDefaultValue = false)]
        public string Message { get; set; }
    }
}
