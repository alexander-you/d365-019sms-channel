namespace Alex.O19Sms.Plugins.Provider019
{
    using System.Text.RegularExpressions;

    /// <summary>Phone-number handling mode, configured per channel instance (<c>alex_phonemode</c>).</summary>
    public enum PhoneMode
    {
        /// <summary>Israel-only: accept lenient local/international forms and normalize to 0XXXXXXXXX.</summary>
        Israel = 0,

        /// <summary>Strict E.164: require <c>+&lt;country&gt;&lt;number&gt;</c>; reject anything else.</summary>
        E164 = 1
    }

    /// <summary>Result of a phone-number normalization attempt.</summary>
    public sealed class PhoneResult
    {
        public bool IsValid { get; private set; }

        /// <summary>The value to send to 019 (local <c>0XXXXXXXXX</c> or E.164 digits without '+').</summary>
        public string Value { get; private set; }

        /// <summary>True when the number is outside Israel (drives 019 <c>includes_international</c>).</summary>
        public bool IsInternational { get; private set; }

        public string Error { get; private set; }

        public static PhoneResult Ok(string value, bool international) =>
            new PhoneResult { IsValid = true, Value = value, IsInternational = international };

        public static PhoneResult Invalid(string error) =>
            new PhoneResult { IsValid = false, Error = error };
    }

    /// <summary>
    /// Normalizes/validates recipient phone numbers for the 019 gateway according to the
    /// configured <see cref="PhoneMode"/>.
    /// </summary>
    public static class PhoneNumberFormatter
    {
        private const string IsraelCountryCode = "972";
        private static readonly Regex E164Regex = new Regex(@"^\+[1-9]\d{6,14}$", RegexOptions.Compiled);
        private static readonly Regex NonDigits = new Regex(@"[^\d]", RegexOptions.Compiled);

        /// <summary>
        /// Normalizes <paramref name="raw"/>.
        /// <para>Israel mode: accepts <c>054-1234511</c>, <c>54-1234511</c>, <c>0541234511</c>,
        /// <c>+972541234511</c>, <c>972541234511</c> and returns <c>0541234511</c>. Non-Israeli
        /// E.164 numbers are passed through (digits only) and flagged international.</para>
        /// <para>E.164 mode: requires a valid <c>+&lt;digits&gt;</c> value and returns the digits
        /// without the leading '+'. Any other format is rejected.</para>
        /// </summary>
        public static PhoneResult Normalize(string raw, PhoneMode mode)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return PhoneResult.Invalid("Empty phone number.");
            }

            var trimmed = raw.Trim();

            if (mode == PhoneMode.E164)
            {
                // Tolerate a missing '+' only if the rest already looks like E.164 digits is NOT allowed:
                // E.164 mode must be strict per requirement.
                if (!E164Regex.IsMatch(trimmed))
                {
                    return PhoneResult.Invalid(
                        "Phone number is not in E.164 format (expected like +972541234511).");
                }

                var digits = trimmed.Substring(1); // drop '+'
                var international = !digits.StartsWith(IsraelCountryCode);
                return PhoneResult.Ok(digits, international);
            }

            // Israel (lenient) mode.
            var hadPlus = trimmed.StartsWith("+");
            var onlyDigits = NonDigits.Replace(trimmed, string.Empty);
            if (onlyDigits.Length == 0)
            {
                return PhoneResult.Invalid("Phone number contains no digits.");
            }

            // International (explicit + and not Israel) -> pass through as digits.
            if (hadPlus && !onlyDigits.StartsWith(IsraelCountryCode))
            {
                return PhoneResult.Ok(onlyDigits, true);
            }

            // Strip an Israeli country code if present (with or without '+').
            if (onlyDigits.StartsWith(IsraelCountryCode))
            {
                onlyDigits = onlyDigits.Substring(IsraelCountryCode.Length);
            }

            // Ensure a single leading zero for the local Israeli form.
            var local = onlyDigits.TrimStart('0');
            local = "0" + local;

            return PhoneResult.Ok(local, false);
        }
    }
}
