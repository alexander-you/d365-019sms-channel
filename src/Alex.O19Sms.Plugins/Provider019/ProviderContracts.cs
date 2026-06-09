namespace Alex.O19Sms.Plugins.Provider019
{
    using System;
    using System.Runtime.Serialization;

    /// <summary>
    /// Provider-shaped delivery report sent by the relay to the <c>alex_DeliveryReport</c>
    /// custom API. Mirrors the fields 019 pushes on a DLR callback.
    /// </summary>
    [DataContract]
    public class ProviderDeliveryReport
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        /// <summary>019 <c>external_id</c> = the CIJ RequestId we sent as the phone id.</summary>
        [DataMember(Name = "ExternalId")]
        public string ExternalId { get; set; }

        /// <summary>019 <c>shipment_id</c>.</summary>
        [DataMember(Name = "ShipmentId")]
        public string ShipmentId { get; set; }

        /// <summary>019 numeric DLR status (102 = delivered).</summary>
        [DataMember(Name = "Status")]
        public int Status { get; set; }

        /// <summary>The sender (our 019 source).</summary>
        [DataMember(Name = "From")]
        public string From { get; set; }

        [DataMember(Name = "EnMessage")]
        public string EnMessage { get; set; }

        [DataMember(Name = "HeMessage")]
        public string HeMessage { get; set; }
    }

    /// <summary>
    /// Provider-shaped inbound (MO) message sent by the relay to the <c>alex_Inbound</c>
    /// custom API. Mirrors the fields 019 pushes on an incoming callback.
    /// </summary>
    [DataContract]
    public class ProviderInboundMessage
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        /// <summary>019 <c>dest</c> = the C1 number that received the reply (our source).</summary>
        [DataMember(Name = "To")]
        public string To { get; set; }

        /// <summary>019 <c>phone</c> = the C2 sender who replied.</summary>
        [DataMember(Name = "From")]
        public string From { get; set; }

        /// <summary>The reply text.</summary>
        [DataMember(Name = "Text")]
        public string Text { get; set; }
    }
}
