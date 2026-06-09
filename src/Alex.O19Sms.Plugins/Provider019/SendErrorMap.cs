namespace Alex.O19Sms.Plugins.Provider019
{
    using System.Collections.Generic;

    /// <summary>
    /// Human-readable descriptions for 019 SMS <b>send</b> error codes (the immediate response
    /// to a send request). This is a different code space from the DLR statuses in
    /// <see cref="StatusMap"/> (e.g. 4 = "no credit" here, but 4 = "failed cellular" in a DLR).
    /// See https://docs.019sms.co.il/sms/errors-and-status.html (Error codes).
    /// </summary>
    public static class SendErrorMap
    {
        private static readonly Dictionary<int, string> Descriptions = new Dictionary<int, string>
        {
            { -1, "No or invalid response from 019" },
            { 0, "Accepted" },
            { 1, "XML parsing problem" },
            { 2, "A required XML field is missing" },
            { 3, "Username/password incorrect or API token invalid" },
            { 4, "Not enough credit" },
            { 5, "No permission to send SMS at this time" },
            { 6, "Process failure" },
            { 7, "Wrong format - must send as a 'bulk' group" },
            { 8, "All numbers are on a blocked list" },
            { 9, "At least one destination number is too short or too long" },
            { 10, "Username/password incorrect or expired API token" },
            { 11, "API token does not match the username (use the newest token)" },
            { 12, "Not enough money" },
            { 502, "Action type not valid" },
            { 503, "Username does not exist in your account" },
            { 504, "Current token not found" },
            { 511, "No permission for this function" },
            { 515, "Unverified source (sender ID)" },
            { 992, "Source is too long or too short" },
            { 993, "Password is too long or too short" },
            { 995, "Username is too long or too short" },
            { 996, "Name is too long or too short" },
            { 997, "Not a valid command sent" },
            { 998, "Unknown error in the request" },
            { 999, "Contact support" }
        };

        /// <summary>
        /// Returns a human-readable English description for a 019 send error code,
        /// or a generic label for undocumented codes.
        /// </summary>
        public static string Describe(int sendStatus)
        {
            return Descriptions.TryGetValue(sendStatus, out var description)
                ? description
                : "Unknown send error";
        }
    }
}
