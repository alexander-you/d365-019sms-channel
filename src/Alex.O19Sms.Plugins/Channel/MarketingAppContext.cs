namespace Alex.O19Sms.Plugins.Channel
{
    using System;
    using System.Runtime.Serialization;

    /// <summary>
    /// Context of the submission. Only populated when the submission is executed from the
    /// Customer Insights - Journeys application (null fields for test sends).
    /// </summary>
    [DataContract]
    public class MarketingAppContext
    {
        [DataMember(Name = "CustomerJourneyId")]
        public string CustomerJourneyId { get; set; }

        [DataMember(Name = "UserId")]
        public Guid? UserId { get; set; }

        [DataMember(Name = "UserEntityType")]
        public string UserEntityType { get; set; }

        [DataMember(Name = "IsTestSend")]
        public bool IsTestSend { get; set; }
    }
}
