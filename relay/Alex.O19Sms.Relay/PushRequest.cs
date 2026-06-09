using Microsoft.AspNetCore.Http;

namespace Alex.O19Sms.Relay;

/// <summary>
/// Helpers for validating the shared push secret and reading 019's form-encoded callbacks.
/// </summary>
internal static class PushRequest
{
    private const string SecretHeader = "X-019-Secret";
    private const string SecretQuery = "s";

    /// <summary>
    /// Returns true when the request presents the configured shared secret via the
    /// <c>X-019-Secret</c> header or the <c>s</c> query-string parameter.
    /// </summary>
    public static bool HasValidSecret(HttpRequest request, string expectedSecret)
    {
        if (string.IsNullOrEmpty(expectedSecret))
        {
            return false;
        }

        if (request.Headers.TryGetValue(SecretHeader, out var header) &&
            FixedTimeEquals(header.ToString(), expectedSecret))
        {
            return true;
        }

        return request.Query.TryGetValue(SecretQuery, out var query) &&
               FixedTimeEquals(query.ToString(), expectedSecret);
    }

    /// <summary>Reads a value from the form body, falling back to the query string.</summary>
    public static string? Get(IFormCollection form, IQueryCollection query, string key)
    {
        if (form.TryGetValue(key, out var formValue))
        {
            return formValue.ToString();
        }

        return query.TryGetValue(key, out var queryValue) ? queryValue.ToString() : null;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var result = 0;
        for (var i = 0; i < a.Length; i++)
        {
            result |= a[i] ^ b[i];
        }

        return result == 0;
    }
}
