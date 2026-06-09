namespace Alex.O19Sms.Plugins
{
    using System;
    using Alex.O19Sms.Plugins.Provider019;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>Resolved 019 configuration for a given sender (<c>From</c>).</summary>
    public sealed class ResolvedCredentials
    {
        public string Username { get; set; }
        public string ApiToken { get; set; }
        public string ApiBaseUrl { get; set; }
        public string Source { get; set; }
        public bool TestMode { get; set; }
        public PhoneMode PhoneMode { get; set; }
    }

    /// <summary>
    /// Resolves the 019 credentials for an outbound message by walking
    /// <c>alex_smsinstance</c> (matched on <c>alex_source = From</c>) → base
    /// <c>msdyn_channelinstance</c> → base <c>msdyn_channelinstanceaccount</c> →
    /// <c>alex_smsaccount</c> (the credential record). Fully data-driven: onboarding a
    /// customer requires only creating these rows and pasting the token.
    /// </summary>
    public sealed class CredentialResolver
    {
        private readonly IOrganizationService _service;
        private readonly ITracingService _trace;

        public CredentialResolver(IOrganizationService service, ITracingService trace)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _trace = trace;
        }

        public ResolvedCredentials Resolve(string from)
        {
            if (string.IsNullOrWhiteSpace(from))
            {
                throw new InvalidPluginExecutionException("Outbound payload is missing 'From' (sender/source).");
            }

            // 1) Extended instance by source.
            var instance = RetrieveFirst(
                Schema.ExtInstance,
                new ColumnSet(Schema.ExtInstanceId),
                new ConditionExpression(Schema.ExtInstanceSource, ConditionOperator.Equal, from));

            if (instance == null)
            {
                throw new InvalidPluginExecutionException(
                    $"No {Schema.ExtInstance} found with {Schema.ExtInstanceSource} = '{from}'.");
            }

            // 2) Base instance referencing this extended instance -> its account.
            var baseInstance = RetrieveFirst(
                Schema.BaseInstance,
                new ColumnSet(Schema.InstanceAccountLookup),
                new ConditionExpression(Schema.ExtendedEntityLookup, ConditionOperator.Equal, instance.Id));

            var accountRef = baseInstance?.GetAttributeValue<EntityReference>(Schema.InstanceAccountLookup);
            if (accountRef == null)
            {
                throw new InvalidPluginExecutionException(
                    $"Sender '{from}' is not linked to a channel instance account.");
            }

            // 3) Base account -> extended account (credential record).
            var baseAccount = _service.Retrieve(
                Schema.BaseAccount, accountRef.Id, new ColumnSet(Schema.ExtendedEntityLookup));
            var extAccountRef = baseAccount.GetAttributeValue<EntityReference>(Schema.ExtendedEntityLookup);
            if (extAccountRef == null)
            {
                throw new InvalidPluginExecutionException(
                    $"Channel instance account for '{from}' has no linked {Schema.ExtAccount} credentials.");
            }

            // 4) Extended account credentials and provider-wide switches. The 019 API base
            // URL is defaulted in the client, so only the username and token are stored.
            // Phone Mode and Test Mode are two-options (boolean) fields on the account.
            var extAccount = _service.Retrieve(
                Schema.ExtAccount,
                extAccountRef.Id,
                new ColumnSet(
                    Schema.ExtAccountUsername,
                    Schema.ExtAccountApiToken,
                    Schema.ExtAccountPhoneMode,
                    Schema.ExtAccountTestMode));

            var username = extAccount.GetAttributeValue<string>(Schema.ExtAccountUsername);
            var token = extAccount.GetAttributeValue<string>(Schema.ExtAccountApiToken);

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidPluginExecutionException(
                    $"019 credentials are incomplete for sender '{from}' (username/token missing).");
            }

            return new ResolvedCredentials
            {
                Username = username,
                ApiToken = token,
                ApiBaseUrl = null,
                Source = from,
                TestMode = ReadTestMode(extAccount),
                PhoneMode = ReadPhoneMode(extAccount)
            };
        }

        private PhoneMode ReadPhoneMode(Entity account)
        {
            // Two-options field: true => E.164, false (default) => lenient Israeli numbers.
            return account.GetAttributeValue<bool>(Schema.ExtAccountPhoneMode)
                ? PhoneMode.E164
                : PhoneMode.Israel;
        }

        private bool ReadTestMode(Entity account)
        {
            // Two-options field: true => route through the 019 /api/test endpoint.
            return account.GetAttributeValue<bool>(Schema.ExtAccountTestMode);
        }

        private Entity RetrieveFirst(string entity, ColumnSet columns, ConditionExpression condition)
        {
            var query = new QueryExpression(entity)
            {
                ColumnSet = columns,
                TopCount = 1,
                Criteria = new FilterExpression()
            };
            query.Criteria.AddCondition(condition);

            var result = _service.RetrieveMultiple(query);
            return result.Entities.Count > 0 ? result.Entities[0] : null;
        }
    }
}
