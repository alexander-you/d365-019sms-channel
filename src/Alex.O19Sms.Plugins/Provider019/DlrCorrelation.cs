namespace Alex.O19Sms.Plugins.Provider019
{
    using System;

    /// <summary>
    /// Encodes the CIJ sender (<c>From</c> = channel instance) into the 019
    /// <c>external_id</c> so the delivery report can report it back to CIJ.
    /// The 019 DLR push only echoes the <c>external_id</c> (it never returns the
    /// source), and the base <c>msdyn_D365ChannelsNotification</c> API requires
    /// <c>From</c> to be the channel-instance sender. We therefore piggy-back the
    /// sender on the external_id and recover it when the DLR arrives.
    /// </summary>
    public static class DlrCorrelation
    {
        private const char Separator = '~';

        /// <summary>Combines the request id and sender into a single external_id value.</summary>
        public static string Encode(string requestId, string from)
        {
            return string.IsNullOrEmpty(from) ? requestId : requestId + Separator + from;
        }

        /// <summary>Splits an external_id back into the original request id and sender.</summary>
        public static void Decode(string externalId, out string requestId, out string from)
        {
            requestId = externalId;
            from = null;

            if (string.IsNullOrEmpty(externalId))
            {
                return;
            }

            var index = externalId.IndexOf(Separator);
            if (index >= 0)
            {
                requestId = externalId.Substring(0, index);
                from = externalId.Substring(index + 1);
            }
        }
    }
}
