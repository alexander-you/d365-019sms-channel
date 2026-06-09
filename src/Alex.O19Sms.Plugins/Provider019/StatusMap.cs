namespace Alex.O19Sms.Plugins.Provider019
{
    using System.Collections.Generic;
    using Alex.O19Sms.Plugins.Channel;

    /// <summary>
    /// Maps 019 DLR numeric status codes to the Customer Insights - Journeys delivery status
    /// and to a human-readable description.
    /// See https://docs.019sms.co.il/sms/errors-and-status.html (DLR statuses).
    /// </summary>
    public static class StatusMap
    {
        // 019 DLR codes that mean the message reached the handset ("הגיע ליעד").
        // Both 0 and 102 are documented as delivered.
        private static readonly HashSet<int> DeliveredCodes = new HashSet<int> { 0, 102 };

        // English descriptions for every documented 019 DLR status code, so the reason
        // is clear in CIJ even when 019 does not populate en_message/he_message.
        private static readonly Dictionary<int, string> Descriptions = new Dictionary<int, string>
        {
            { -1, "Sent - no delivery confirmation" },
            { 0, "Delivered" },
            { 1, "Failed" },
            { 2, "Timeout" },
            { 3, "Failed" },
            { 4, "Failed (cellular)" },
            { 5, "Failed" },
            { 6, "Failed" },
            { 7, "Failed - no balance" },
            { 14, "Failed (cellular) - after store & forward" },
            { 15, "Kosher (restricted) number" },
            { 16, "Not allowed at this sending time" },
            { 17, "Blocked for promotional messages" },
            { 18, "Invalid message" },
            { 101, "Not delivered" },
            { 102, "Delivered" },
            { 103, "Expired" },
            { 104, "Deleted" },
            { 105, "Not delivered" },
            { 106, "Not delivered" },
            { 107, "Not delivered" },
            { 108, "Rejected" },
            { 201, "Blocked by request" },
            { 747, "Subscriber outside local network coverage" },
            { 998, "Not authorized" },
            { 999, "Unknown error" }
        };

        /// <summary>
        /// Returns <see cref="DeliveryStatus.Delivered"/> for codes 0 and 102, otherwise
        /// <see cref="DeliveryStatus.NotDelivered"/> (including -1 "sent, no confirmation",
        /// 101, 103-108, 109-132 and all failure codes).
        /// </summary>
        public static string ToDeliveryStatus(int o19Status)
        {
            return DeliveredCodes.Contains(o19Status)
                ? DeliveryStatus.Delivered
                : DeliveryStatus.NotDelivered;
        }

        /// <summary>
        /// Returns a human-readable English description for a 019 DLR status code.
        /// Codes 109-132 share the documented "Not delivered" meaning; unknown codes
        /// fall back to a generic label.
        /// </summary>
        public static string Describe(int o19Status)
        {
            if (Descriptions.TryGetValue(o19Status, out var description))
            {
                return description;
            }

            if (o19Status >= 109 && o19Status <= 132)
            {
                return "Not delivered";
            }

            return "Unknown status";
        }
    }
}
