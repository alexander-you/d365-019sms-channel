namespace Alex.O19Sms.Plugins.Channel
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.Serialization;

    /// <summary>
    /// Contract passed as <c>inboundPayLoad</c> to the base API
    /// <c>msdyn_D365ChannelsInbound</c> when relaying an inbound (MO) message.
    /// </summary>
    [DataContract]
    public class InboundPayload
    {
        [DataMember(Name = "ChannelDefinitionId")]
        public Guid ChannelDefinitionId { get; set; }

        /// <summary>The C1 phone number (channel instance / our 019 source).</summary>
        [DataMember(Name = "To")]
        public string To { get; set; }

        /// <summary>The C2 user contact point (the sender who replied).</summary>
        [DataMember(Name = "From")]
        public string From { get; set; }

        [DataMember(Name = "OrganizationId")]
        public string OrganizationId { get; set; }

        /// <summary>Message parts. For SMS the only key is <c>text</c>.</summary>
        [DataMember(Name = "Message")]
        public Dictionary<string, string> Message { get; set; } = new Dictionary<string, string>();
    }
}
