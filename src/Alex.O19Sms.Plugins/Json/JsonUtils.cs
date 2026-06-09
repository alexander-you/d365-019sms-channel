namespace Alex.O19Sms.Plugins.Json
{
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.Serialization.Json;
    using System.Text;

    /// <summary>
    /// JSON (de)serialization helper based on <see cref="DataContractJsonSerializer"/>.
    /// Uses <c>UseSimpleDictionaryFormat = true</c> so that a
    /// <see cref="Dictionary{TKey,TValue}"/> serializes as <c>{ "text": "..." }</c>
    /// (the shape Customer Insights - Journeys uses for message parts).
    /// </summary>
    public static class JsonUtils
    {
        public static string Serialize<T>(T entity, DataContractJsonSerializerSettings settings = null)
        {
            using (var stream = new MemoryStream())
            using (var streamReader = new StreamReader(stream))
            {
                var serializerSettings = settings
                    ?? new DataContractJsonSerializerSettings
                    {
                        UseSimpleDictionaryFormat = true,
                        KnownTypes = new[] { typeof(string[]), typeof(List<object>) }
                    };

                var serializer = new DataContractJsonSerializer(typeof(T), serializerSettings);
                serializer.WriteObject(stream, entity);
                stream.Position = 0;
                return streamReader.ReadToEnd();
            }
        }

        public static T Deserialize<T>(string json, DataContractJsonSerializerSettings settings = null)
        {
            if (typeof(T) == typeof(string))
            {
                return (T)(object)json;
            }

            using (var memoryStream = new MemoryStream(Encoding.Unicode.GetBytes(json)))
            {
                var serializerSettings = settings
                    ?? new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };

                var serializer = new DataContractJsonSerializer(typeof(T), serializerSettings);
                return (T)serializer.ReadObject(memoryStream);
            }
        }
    }
}
