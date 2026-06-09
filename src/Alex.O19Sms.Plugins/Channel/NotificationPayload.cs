namespace Alex.O19Sms.Plugins.Channel
{
    using System;
    using System.Runtime.Serialization;

    /// <summary>Delivery report status values understood by Customer Insights - Journeys.</summary>
    public static class DeliveryStatus
    {
        public const string Delivered = "Delivered";
        public const string NotDelivered = "NotDelivered";
    }

    /// <summary>
    /// Contract passed as <c>notificationPayLoad</c> to the base API
    /// <c>msdyn_D365ChannelsNotification</c> when reporting delivery state.
    /// </summary>
    [DataContract]
    public class NotificationPayload
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        [DataMember(Name = "RequestId")]
        public string RequestId { get; set; }

        [DataMember(Name = "MessageId")]
        public string MessageId { get; set; }

        [DataMember(Name = "From")]
        public string From { get; set; }

        [DataMember(Name = "OrganizationId")]
        public string OrganizationId { get; set; }

        /// <summary><see cref="DeliveryStatus"/>.</summary>
        [DataMember(Name = "Status")]
        public string Status { get; set; }

        [DataMember(Name = "Details", EmitDefaultValue = false)]
        public ResponseDetails Details { get; set; }
    }
}
