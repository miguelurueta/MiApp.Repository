
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Globalization;

namespace MiApp.Repository.Repositorio.DataAccess
{
    /// <summary>
    /// Conversor JSON personalizado para fechas, formateando:
    /// - "yyyy-MM-dd" si la hora es 00:00:00
    /// - "yyyy-MM-dd HH:mm:ss" si incluye hora
    /// </summary>
    public class JsonDateConverter : JsonConverter<DateTime?>
    {
        public override void WriteJson(JsonWriter writer, DateTime? value, JsonSerializer serializer)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            DateTime fecha = value.Value;

            // Si la hora es 00:00:00 → solo fecha
            string formato = fecha.TimeOfDay.TotalSeconds == 0
                ? "yyyy-MM-dd"
                : "yyyy-MM-dd HH:mm:ss";

            writer.WriteValue(fecha.ToString(formato, CultureInfo.InvariantCulture));
        }

        public override DateTime? ReadJson(JsonReader reader, Type objectType, DateTime? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            if (reader.TokenType == JsonToken.Date)
                return (DateTime?)reader.Value;

            if (reader.TokenType == JsonToken.String)
            {
                var texto = reader.Value?.ToString();

                if (string.IsNullOrWhiteSpace(texto))
                    return null;

                if (DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed))
                    return parsed;
            }

            return null;
        }
    }
}
