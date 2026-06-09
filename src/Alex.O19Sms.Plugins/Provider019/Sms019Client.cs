namespace Alex.O19Sms.Plugins.Provider019
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Xml.Linq;

    /// <summary>Parsed result of a 019 send request.</summary>
    public sealed class Sms019SendResult
    {
        /// <summary>019 status code; 0 means accepted.</summary>
        public int Status { get; set; }

        /// <summary>Human-readable status message from 019.</summary>
        public string Message { get; set; }

        /// <summary>019 shipment id (used as the provider message id).</summary>
        public string ShipmentId { get; set; }

        public bool Accepted => Status == 0;
    }

    /// <summary>Credentials and routing for a single 019 send.</summary>
    public sealed class Sms019Request
    {
        public string BaseUrl { get; set; }
        public string ApiToken { get; set; }
        public string Username { get; set; }
        public string Source { get; set; }
        public string Phone { get; set; }
        public string ExternalId { get; set; }
        public string Message { get; set; }
        public bool IncludesInternational { get; set; }
        public bool TestMode { get; set; }
    }

    /// <summary>
    /// Thin client for the 019 SMS gateway. Sends XML (the only form that supports the
    /// per-phone <c>id</c> attribute used for DLR correlation) and parses the XML response.
    /// </summary>
    public sealed class Sms019Client
    {
        private const string DefaultBaseUrl = "https://019sms.co.il/api";
        private readonly HttpClient _http;

        public Sms019Client(HttpClient http)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
        }

        /// <summary>Builds the 019 <c>sms</c> XML payload, escaping all values.</summary>
        public static string BuildSendXml(Sms019Request r)
        {
            var sms = new XElement("sms",
                new XElement("user", new XElement("username", r.Username)),
                new XElement("source", r.Source),
                new XElement("destinations",
                    new XElement("phone", new XAttribute("id", r.ExternalId ?? string.Empty), r.Phone)),
                new XElement("message", r.Message));

            if (r.IncludesInternational)
            {
                sms.Add(new XElement("includes_international", "1"));
            }

            var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null), sms);
            return doc.Declaration + Environment.NewLine + doc;
        }

        /// <summary>Posts a send request to 019 and returns the parsed result.</summary>
        public Sms019SendResult Send(Sms019Request request)
        {
            // 019 requires TLS 1.2 or higher.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var url = string.IsNullOrWhiteSpace(request.BaseUrl) ? DefaultBaseUrl : request.BaseUrl.TrimEnd('/');
            if (request.TestMode && !url.EndsWith("/test", StringComparison.OrdinalIgnoreCase))
            {
                url += "/test";
            }

            var xml = BuildSendXml(request);

            using (var content = new StringContent(xml, Encoding.UTF8))
            {
                content.Headers.ContentType = new MediaTypeHeaderValue("application/xml");

                using (var message = new HttpRequestMessage(HttpMethod.Post, url) { Content = content })
                {
                    message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiToken);

                    // Synchronous wait is acceptable inside the Dataverse plug-in execution model.
                    var response = _http.SendAsync(message).GetAwaiter().GetResult();
                    var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    return Parse(body);
                }
            }
        }

        /// <summary>Parses a 019 XML response (<c>status</c>, <c>message</c>, <c>shipment_id</c>).</summary>
        public static Sms019SendResult Parse(string responseBody)
        {
            var result = new Sms019SendResult { Status = -1, Message = responseBody };
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                result.Message = "Empty response from 019.";
                return result;
            }

            try
            {
                var root = XDocument.Parse(responseBody).Root;
                if (root == null)
                {
                    return result;
                }

                var statusText = (string)root.Element("status");
                if (int.TryParse(statusText, out var status))
                {
                    result.Status = status;
                }

                result.Message = (string)root.Element("message") ?? result.Message;
                result.ShipmentId = (string)root.Element("shipment_id");
            }
            catch (Exception ex)
            {
                result.Message = "Failed to parse 019 response: " + ex.Message;
            }

            return result;
        }
    }
}
