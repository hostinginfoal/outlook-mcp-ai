using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;

namespace InfoalMcpAi.Core
{
    public static class JsonHelper
    {
        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 100;
            return s;
        }

        public static object ParseAny(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            return CreateSerializer().DeserializeObject(json);
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            object raw = ParseAny(json);
            return AsDict(raw);
        }

        public static string Stringify(object value, bool pretty)
        {
            if (!pretty)
            {
                return CreateSerializer().Serialize(value);
            }
            StringBuilder sb = new StringBuilder();
            WritePretty(value, sb, 0);
            return sb.ToString();
        }

        public static string Stringify(object value)
        {
            return Stringify(value, false);
        }

        private static void WritePretty(object value, StringBuilder sb, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            string s = value as string;
            if (s != null)
            {
                sb.Append(CreateSerializer().Serialize(s));
                return;
            }

            if (value is bool)
            {
                sb.Append(((bool)value) ? "true" : "false");
                return;
            }

            if (value is int || value is long || value is short || value is byte ||
                value is double || value is float || value is decimal)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            IDictionary dict = value as IDictionary;
            if (dict != null)
            {
                if (dict.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }
                sb.Append("{\n");
                int i = 0;
                int count = dict.Count;
                foreach (DictionaryEntry entry in dict)
                {
                    sb.Append(new string(' ', (indent + 1) * 2));
                    sb.Append(CreateSerializer().Serialize(Convert.ToString(entry.Key)));
                    sb.Append(": ");
                    WritePretty(entry.Value, sb, indent + 1);
                    if (i < count - 1)
                    {
                        sb.Append(",");
                    }
                    sb.Append("\n");
                    i++;
                }
                sb.Append(new string(' ', indent * 2));
                sb.Append("}");
                return;
            }

            IEnumerable list = value as IEnumerable;
            if (list != null)
            {
                List<object> items = new List<object>();
                foreach (object item in list)
                {
                    items.Add(item);
                }
                if (items.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }
                sb.Append("[\n");
                for (int i = 0; i < items.Count; i++)
                {
                    sb.Append(new string(' ', (indent + 1) * 2));
                    WritePretty(items[i], sb, indent + 1);
                    if (i < items.Count - 1)
                    {
                        sb.Append(",");
                    }
                    sb.Append("\n");
                }
                sb.Append(new string(' ', indent * 2));
                sb.Append("]");
                return;
            }

            sb.Append(CreateSerializer().Serialize(value));
        }

        public static Dictionary<string, object> AsDict(object obj)
        {
            if (obj == null)
            {
                return null;
            }
            Dictionary<string, object> typed = obj as Dictionary<string, object>;
            if (typed != null)
            {
                return typed;
            }
            IDictionary raw = obj as IDictionary;
            if (raw != null)
            {
                Dictionary<string, object> converted = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in raw)
                {
                    if (entry.Key != null)
                    {
                        converted[entry.Key.ToString()] = entry.Value;
                    }
                }
                return converted;
            }
            return null;
        }

        public static List<object> AsList(object obj)
        {
            if (obj == null || obj is string || obj is IDictionary)
            {
                return null;
            }
            IEnumerable enumerable = obj as IEnumerable;
            if (enumerable == null)
            {
                return null;
            }
            List<object> list = new List<object>();
            foreach (object item in enumerable)
            {
                list.Add(item);
            }
            return list;
        }

        public static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            if (dict == null)
            {
                return fallback;
            }
            object val;
            if (!dict.TryGetValue(key, out val) || val == null)
            {
                return fallback;
            }
            return Convert.ToString(val);
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            if (dict == null)
            {
                return fallback;
            }
            object val;
            if (!dict.TryGetValue(key, out val) || val == null)
            {
                return fallback;
            }
            if (val is bool)
            {
                return (bool)val;
            }
            bool parsed;
            if (bool.TryParse(Convert.ToString(val), out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            if (dict == null)
            {
                return fallback;
            }
            object val;
            if (!dict.TryGetValue(key, out val) || val == null)
            {
                return fallback;
            }
            try
            {
                return Convert.ToInt32(val, CultureInfo.InvariantCulture);
            }
            catch
            {
                return fallback;
            }
        }
    }
}
