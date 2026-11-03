using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using ContextStudy.Explanations.ScriptableObjects;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public static class ManualJson
    {
        // =========================
        // Public API
        // =========================

        public static string ToJson(UserModel user)
        {
            if (user == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendStringOrNull(sb, "participantId", user.participantId, comma: true);
            AppendInt(sb, "sessionIndex", user.sessionIndex, comma: true);

            // Enums as names
            AppendInt(sb, "ageGroup", user.age, comma: true);
            AppendEnumOrNull(sb, "drivingExperience", user.drivingExperience, comma: true);
            AppendEnumOrNull(sb, "aiLiteracy", user.aiLiteracy, comma: true);
            AppendEnumOrNull(sb, "digitalLiteracy", user.digitalLiteracy, comma: true);
            AppendEnumOrNull(sb, "needsReassurance", user.needsReassurance, comma: true);

            AppendFloat(sb, "mentalModelAccuracy", user.mentalModelAccuracy, comma: true);

            // These types are not included in the uploaded files, so we serialize them via reflection fallback.
            //AppendAny(sb, "prefs", user.prefs, comma: true);
            AppendAny(sb, "history", user.history, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        public static string ToJson(ScenarioSetting scenarioSetting)
        {
            if (scenarioSetting == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendEnumOrNull(sb, "trafficDensity", scenarioSetting.trafficDensity, comma: true);
            AppendEnumOrNull(sb, "eventCriticality", scenarioSetting.eventCriticality, comma: true);
            AppendEnumOrNull(sb, "roadType", scenarioSetting.roadType, comma: true);

            //AppendFloat(sb, "egoSpeedMps", env.egoSpeedKmH, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        public static string ToJson(PromptConstraints constraints)
        {
            if (constraints == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendInt(sb, "maxSentences", constraints.maxSentences, comma: true);
            AppendBool(sb, "avoidJargon", constraints.avoidJargon, comma: true);
            AppendBool(sb, "includeContrast", constraints.includeContrast, comma: true);
            AppendBool(sb, "includeReassurance", constraints.includeReassurance, comma: true);

            AppendFloat(sb, "targetVerbosity", constraints.targetVerbosity, comma: true);
            AppendFloat(sb, "targetTechnicality", constraints.targetTechnicality, comma: true);
            AppendFloat(sb, "targetEmpathy", constraints.targetEmpathy, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        public static string ToJson(CapabilityModel model)
        {
            if (model == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendStringOrNull(sb, "modeSummary", model.modeSummary, comma: true);
            AppendStringOrNull(sb, "knownLimitations", model.knownLimitations, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        public static string ToJson(AgentSnapshot snapshot)
        {
            if (snapshot == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendStringOrNull(sb, "role", snapshot.role, comma: true);
            AppendFloat(sb, "distanceInM", snapshot.distanceM, comma: true);
            AppendFloat(sb, "relSpeedKmH", snapshot.relSpeedKmH, comma: true);
            AppendStringOrNull(sb, "behavior", snapshot.behavior, comma: false);

            sb.Append("}");
            return sb.ToString();
        }

        public static string ToJson(List<AgentSnapshot> snapshots)
        {
            if (snapshots == null) return "null";

            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < snapshots.Count; i++)
            {
                sb.Append(ToJson(snapshots[i]));
                if (i < snapshots.Count - 1) sb.Append(',');
            }

            sb.Append(']');
            return sb.ToString();
        }


        public static string ToJson(IncidentEvent incident)
        {
            if (incident == null) return "null";

            var sb = new StringBuilder();
            sb.Append("{");

            AppendStringOrNull(sb, "incidentId", incident.incidentId, comma: true);


            AppendEnumOrNull(sb, "eventType", incident.eventType, comma: true);
            AppendStringOrNull(sb, "description", incident.description, comma: true);


            /*
            // List<AgentSnapshot>
            AppendRawJson(sb, "agentSnapshots", ToJson(incident.agents), comma: true);
            */

            sb.Append("}");
            return sb.ToString();
        }

        // =========================
        // Core helpers (manual JSON)
        // =========================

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

        private static void AppendLong(StringBuilder sb, string key, long value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(value);
            if (comma) sb.Append(',');
        }

        private static void AppendBool(StringBuilder sb, string key, bool value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(value ? "true" : "false");
            if (comma) sb.Append(',');
        }

        private static void AppendFloat(StringBuilder sb, string key, float value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(FloatToJson(value));
            if (comma) sb.Append(',');
        }

        private static void AppendEnumOrNull<TEnum>(StringBuilder sb, string key, TEnum value, bool comma)
            where TEnum : struct, Enum
        {
            sb.Append('"').Append(key).Append("\":");
            sb.Append('"').Append(value.ToString()).Append('"'); // enum name, not int
            if (comma) sb.Append(',');
        }

        private static void AppendAny(StringBuilder sb, string key, object value, bool comma)
        {
            sb.Append('"').Append(key).Append("\":");
            sb.Append(SerializeAny(value));
            if (comma) sb.Append(',');
        }

        private static void AppendRawJson(StringBuilder sb, string key, string rawJson, bool comma)
        {
            sb.Append('"').Append(key).Append("\":").Append(rawJson ?? "null");
            if (comma) sb.Append(',');
        }

        private static string Escape(string s)
        {
            // Minimal JSON escaping
            return s
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }

        private static string FloatToJson(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return "null";
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        // =========================
        // Generic serializer (no JSON libs)
        // - Used for AgentSnapshot, ExplanationPreferences, UserModelHistory, etc.
        // =========================

        private static string SerializeAny(object value)
        {
            if (value == null) return "null";

            // Strings
            if (value is string s) return $"\"{Escape(s)}\"";

            // Primitives
            if (value is bool b) return b ? "true" : "false";
            if (value is int i) return i.ToString(CultureInfo.InvariantCulture);
            if (value is long l) return l.ToString(CultureInfo.InvariantCulture);
            if (value is float f) return FloatToJson(f);
            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
                return d.ToString("R", CultureInfo.InvariantCulture);
            }

            // Enums as names
            var t = value.GetType();
            if (t.IsEnum) return $"\"{value.ToString()}\"";

            // Unity structs commonly found in snapshots
            if (value is Vector2 v2) return $"{{\"x\":{FloatToJson(v2.x)},\"y\":{FloatToJson(v2.y)}}}";
            if (value is Vector3 v3)
                return $"{{\"x\":{FloatToJson(v3.x)},\"y\":{FloatToJson(v3.y)},\"z\":{FloatToJson(v3.z)}}}";
            if (value is Vector4 v4)
                return
                    $"{{\"x\":{FloatToJson(v4.x)},\"y\":{FloatToJson(v4.y)},\"z\":{FloatToJson(v4.z)},\"w\":{FloatToJson(v4.w)}}}";
            if (value is Quaternion q)
                return
                    $"{{\"x\":{FloatToJson(q.x)},\"y\":{FloatToJson(q.y)},\"z\":{FloatToJson(q.z)},\"w\":{FloatToJson(q.w)}}}";
            if (value is Color c)
                return
                    $"{{\"r\":{FloatToJson(c.r)},\"g\":{FloatToJson(c.g)},\"b\":{FloatToJson(c.b)},\"a\":{FloatToJson(c.a)}}}";

            // Arrays / Lists
            if (value is IEnumerable enumerable && value is not string)
            {
                var sbArr = new StringBuilder();
                sbArr.Append('[');
                bool first = true;
                foreach (var item in enumerable)
                {
                    if (!first) sbArr.Append(',');
                    sbArr.Append(SerializeAny(item));
                    first = false;
                }

                sbArr.Append(']');
                return sbArr.ToString();
            }

            // UnityEngine.Object references: serialize basic identity to avoid deep engine graphs
            if (value is UnityEngine.Object uo)
            {
                // If it's a ScriptableObject, it’s safe-ish to reflect its fields too;
                // but UnityEngine.Object graphs can explode, so keep it shallow by default.
                return $"{{\"name\":\"{Escape(uo.name)}\",\"type\":\"{Escape(uo.GetType().Name)}\"}}";
            }

            // Fallback: reflect public instance fields (manual string building)
            return SerializeByPublicFields(value);
        }

        private static string SerializeByPublicFields(object obj)
        {
            var t = obj.GetType();
            var fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance);

            var sb = new StringBuilder();
            sb.Append('{');

            for (int idx = 0; idx < fields.Length; idx++)
            {
                var f = fields[idx];
                var v = f.GetValue(obj);

                sb.Append('"').Append(f.Name).Append("\":");
                sb.Append(SerializeAny(v));

                if (idx < fields.Length - 1) sb.Append(',');
            }

            sb.Append('}');
            return sb.ToString();
        }
    }
}