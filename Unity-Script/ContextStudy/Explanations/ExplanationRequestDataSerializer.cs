using System.Text;
using ContextStudy.Explanations.ScriptableObjects;

namespace ContextStudy.Explanations
{
    public static class ExplanationRequestDataSerializer
    {
        public static string ToJson(ExplanationRequestData data)
        {
            if (data == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendString(sb, "requestId", data.requestId, comma: true);
            AppendStringOrNull(sb, "participantId", data.participantId, comma: true);
            AppendInt(sb, "sessionIndex", data.sessionIndex, comma: true);
            AppendStringOrNull(sb, "incidentId", data.incidentId, comma: true);

            // Plug in the per-type manual serializers
            AppendRawJson(sb, "user", ManualJson.ToJson(data.user), comma: true);
            AppendRawJson(sb, "scenarioSetting", ManualJson.ToJson(data.scenarioSetting), comma: true);
            AppendRawJson(sb, "incident", ManualJson.ToJson(data.incident), comma: true);

            AppendRawJson(sb, "constraints", ManualJson.ToJson(data.constraints), comma: true);
            //AppendRawJson(sb, "capabilityModel", ManualJson.ToJson(data.capabilityModel), comma: true);

            // Enums should be names, not int values:
            AppendEnumArray(sb, "allowedTypes", data.allowedTypes, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        // ---------------------------
        // Helpers
        // ---------------------------

        private static void AppendString(StringBuilder sb, string key, string value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":\"").Append(Escape(value ?? "")).Append('"');
            if (comma) sb.Append(',');
        }

        private static void AppendStringOrNull(StringBuilder sb, string key, string value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":");
            if (value == null) sb.Append("null");
            else sb.Append('"').Append(Escape(value)).Append('"');
            if (comma) sb.Append(',');
        }

        private static void AppendInt(StringBuilder sb, string key, int value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(value);
            if (comma) sb.Append(',');
        }

        private static void AppendRawJson(StringBuilder sb, string key, string rawJson, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(rawJson ?? "null");
            if (comma) sb.Append(',');
        }

        private static void AppendEnumArray<TEnum>(StringBuilder sb, string key, TEnum[] values, bool comma)
            where TEnum : struct
        {
            sb.Append('"').Append(key).Append("\":[");

            if (values != null)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    // Enum as name string
                    sb.Append('"').Append(values[i].ToString()).Append('"');
                    if (i < values.Length - 1) sb.Append(',');
                }
            }

            sb.Append(']');
            if (comma) sb.Append(',');
        }

        private static string Escape(string s)
        {
            return s
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }
    }
}