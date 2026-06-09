namespace Alex.O19Sms.Plugins
{
    /// <summary>
    /// Logical names of the base Customer Insights - Journeys channel entities and of our
    /// extended (prefix <c>alex</c>) entities, centralized so they are easy to verify and
    /// adjust against live environment metadata.
    /// </summary>
    /// <remarks>
    /// VERIFY-AGAINST-LIVE-METADATA: the base instance→account lookup
    /// (<see cref="InstanceAccountLookup"/>) and the instance sender attribute
    /// (<see cref="ExtInstanceSource"/> vs a base field) should be confirmed once channel
    /// instances exist in the target environment (Phase 5).
    /// </remarks>
    public static class Schema
    {
        // ---- Base channel entities (provided by the CIJ base solution) ----
        public const string BaseInstance = "msdyn_channelinstance";
        public const string BaseInstanceId = "msdyn_channelinstanceid";
        public const string BaseAccount = "msdyn_channelinstanceaccount";
        public const string BaseAccountId = "msdyn_channelinstanceaccountid";

        /// <summary>Polymorphic lookup on the base entities that points to our extended entity.</summary>
        public const string ExtendedEntityLookup = "msdyn_extendedentityid";

        /// <summary>Lookup on the base instance that points to its base account.</summary>
        public const string InstanceAccountLookup = "msdyn_channelinstanceaccountid";

        // ---- Base APIs ----
        public const string NotificationApi = "msdyn_D365ChannelsNotification";
        public const string NotificationApiInput = "notificationPayLoad";
        public const string NotificationApiOutput = "responseMessage";

        public const string InboundApi = "msdyn_D365ChannelsInbound";
        public const string InboundApiInput = "inboundPayLoad";
        public const string InboundApiOutput = "responseMessage";

        // ---- Extended account entity (alex_smsaccount) ----
        // Provider-wide configuration lives at the account (Settings) level: the 019
        // credentials plus the two-options Phone Mode and Test Mode switches.
        public const string ExtAccount = "alex_smsaccount";
        public const string ExtAccountId = "alex_smsaccountid";
        public const string ExtAccountUsername = "alex_username";
        public const string ExtAccountApiToken = "alex_apitoken";
        public const string ExtAccountApiBaseUrl = "alex_apibaseurl";
        public const string ExtAccountPushSecret = "alex_pushsecret";
        public const string ExtAccountPhoneMode = "alex_phonemode";
        public const string ExtAccountTestMode = "alex_testmode";

        // ---- Extended instance entity (alex_smsinstance) ----
        // Per-sender configuration only: the 019 Sender ID (source).
        public const string ExtInstance = "alex_smsinstance";
        public const string ExtInstanceId = "alex_smsinstanceid";
        public const string ExtInstanceSource = "alex_source";

        // ---- Custom API parameter names (CIJ contract) ----
        public const string OutboundInput = "payload";
        public const string OutboundOutput = "response";
    }
}
