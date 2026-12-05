using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace AgentEventHooks.Desktop
{
    internal sealed class HookConfiguration
    {
        public bool Trace = false;
        public bool StreamFold = true;
        public int MaxInjectChars = 1200;
        public List<HookRule> Rules = new List<HookRule>();

        public Dictionary<string, object> ToDictionary()
        {
            var root = new Dictionary<string, object>();
            root["trace"] = Trace;
            root["streamFold"] = StreamFold;
            root["maxInjectChars"] = MaxInjectChars;

            var rules = new List<object>();
            foreach (var rule in Rules)
                rules.Add(rule.ToDictionary());
            root["rules"] = rules;
            return root;
        }

        public static HookConfiguration FromJson(string json)
        {
            var serializer = JsonUtil.Create();
            var raw = serializer.DeserializeObject(json) as Dictionary<string, object>;
            if (raw == null) throw new InvalidOperationException("配置文件根节点必须是 JSON 对象。");

            var config = new HookConfiguration();
            config.Trace = ReadBool(raw, "trace", false);
            config.StreamFold = ReadBool(raw, "streamFold", true);
            config.MaxInjectChars = ReadInt(raw, "maxInjectChars", 1200);

            object rawRules;
            if (raw.TryGetValue("rules", out rawRules))
            {
                var list = rawRules as ArrayList;
                if (list != null)
                {
                    foreach (var item in list)
                    {
                        var rule = HookRule.FromObject(item);
                        if (rule != null) config.Rules.Add(rule);
                    }
                }
            }
            return config;
        }

        private static bool ReadBool(Dictionary<string, object> map, string key, bool fallback)
        {
            object value;
            return map.TryGetValue(key, out value) && value is bool ? (bool)value : fallback;
        }

        private static int ReadInt(Dictionary<string, object> map, string key, int fallback)
        {
            object value;
            int result;
            return map.TryGetValue(key, out value) && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result)
                ? result : fallback;
        }
    }

    internal sealed class HookRule
    {
        public bool Enabled = true;
        public string Id = "";
        public string Event = "agent/pre-step";
        public string Action = "inject";
        public int Priority = 100;
        public string ToolPattern = "";
        public string TextPattern = "(?!)";
        public string Value = "";
        public bool Once;
        public bool OncePerSession;
        public int CooldownMs;
        public int MaxPerSession;
        public string AtTurn = "";
        public string AtAfterMs = "";
        public string AtText = "";
        public string AtSession = "";
        public string AtEvery = "";
        public string ReplaceFind = "";
        public string ReplaceTo = "";
        public string ReplaceFlags = "gi";
        public string AllowPaths = "";
        public bool DenyNet;
        public string AllowNet = "";
        public int MaxOps;
        public string ContractReason = "";

        public Dictionary<string, object> ToDictionary()
        {
            var result = new Dictionary<string, object>();
            result["enabled"] = Enabled;
            result["id"] = Id;
            result["event"] = Event;
            result["action"] = Action;
            result["priority"] = Priority;
            result["value"] = Value;
            result["once"] = Once;
            result["oncePerSession"] = OncePerSession;
            result["cooldownMs"] = CooldownMs;
            result["maxPerSession"] = MaxPerSession;

            var when = new Dictionary<string, object>();
            if (!String.IsNullOrWhiteSpace(ToolPattern)) when["tool"] = ToolPattern;
            if (!String.IsNullOrWhiteSpace(TextPattern)) when["text"] = TextPattern;
            if (when.Count > 0) result["when"] = when;

            var at = new Dictionary<string, object>();
            AddString(at, "turn", AtTurn);
            AddNumber(at, "afterMs", AtAfterMs);
            AddString(at, "text", AtText);
            AddString(at, "session", AtSession);
            AddNumber(at, "every", AtEvery);
            if (at.Count > 0) result["at"] = at;

            var contract = new Dictionary<string, object>();
            var paths = SplitList(AllowPaths);
            var hosts = SplitList(AllowNet);
            if (paths.Count > 0) contract["allowPaths"] = paths;
            if (DenyNet) contract["denyNet"] = true;
            if (hosts.Count > 0) contract["allowNet"] = hosts;
            if (MaxOps > 0) contract["maxOps"] = MaxOps;
            if (!String.IsNullOrWhiteSpace(ContractReason)) contract["reason"] = ContractReason;
            if (contract.Count > 0) result["contract"] = contract;

            if (!String.IsNullOrWhiteSpace(ReplaceFind))
            {
                result["replace"] = new Dictionary<string, object>
                {
                    { "find", ReplaceFind },
                    { "to", ReplaceTo },
                    { "flags", String.IsNullOrWhiteSpace(ReplaceFlags) ? "gi" : ReplaceFlags }
                };
            }
            return result;
        }

        public static HookRule FromObject(object value)
        {
            var map = value as Dictionary<string, object>;
            if (map == null) return null;
            var rule = new HookRule();
            rule.Enabled = ReadBool(map, "enabled", true);
            rule.Id = ReadString(map, "id", "");
            rule.Event = ReadString(map, "event", "agent/pre-step");
            rule.Action = ReadString(map, "action", "inject");
            rule.Priority = ReadInt(map, "priority", 100);
            rule.Value = ReadString(map, "value", "");
            rule.Once = ReadBool(map, "once", false);
            rule.OncePerSession = ReadBool(map, "oncePerSession", false);
            rule.CooldownMs = ReadInt(map, "cooldownMs", 0);
            rule.MaxPerSession = ReadInt(map, "maxPerSession", 0);

            var when = GetMap(map, "when");
            rule.ToolPattern = ReadString(when, "tool", "");
            rule.TextPattern = ReadString(when, "text", "");

            var at = GetMap(map, "at");
            rule.AtTurn = ReadString(at, "turn", "");
            rule.AtAfterMs = ReadString(at, "afterMs", "");
            rule.AtText = ReadString(at, "text", "");
            rule.AtSession = ReadString(at, "session", "");
            rule.AtEvery = ReadString(at, "every", "");

            var contract = GetMap(map, "contract");
            rule.AllowPaths = JoinList(GetObject(contract, "allowPaths"));
            rule.AllowNet = JoinList(GetObject(contract, "allowNet"));
            rule.DenyNet = ReadBool(contract, "denyNet", false);
            rule.MaxOps = ReadInt(contract, "maxOps", 0);
            rule.ContractReason = ReadString(contract, "reason", "");

            var replace = GetMap(map, "replace");
            rule.ReplaceFind = ReadString(replace, "find", "");
            rule.ReplaceTo = ReadString(replace, "to", "");
            rule.ReplaceFlags = ReadString(replace, "flags", "gi");
            return rule;
        }

        private static void AddString(Dictionary<string, object> map, string key, string value)
        {
            if (!String.IsNullOrWhiteSpace(value)) map[key] = value.Trim();
        }

        private static void AddNumber(Dictionary<string, object> map, string key, string value)
        {
            int number;
            if (Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                map[key] = number;
        }

        private static List<string> SplitList(string value)
        {
            var result = new List<string>();
            foreach (var item in (value ?? "").Split(new[] { '\r', '\n', ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = item.Trim();
                if (trimmed.Length > 0) result.Add(trimmed);
            }
            return result;
        }

        private static string JoinList(object value)
        {
            var items = value as IEnumerable;
            if (items == null || value is string) return "";
            var result = new List<string>();
            foreach (var item in items)
                if (item != null) result.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
            return String.Join(Environment.NewLine, result.ToArray());
        }

        private static Dictionary<string, object> GetMap(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
        }

        private static object GetObject(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        private static string ReadString(Dictionary<string, object> map, string key, string fallback)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture) : fallback;
        }

        private static int ReadInt(Dictionary<string, object> map, string key, int fallback)
        {
            int result;
            return Int32.TryParse(ReadString(map, key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out result)
                ? result : fallback;
        }

        private static bool ReadBool(Dictionary<string, object> map, string key, bool fallback)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) && value is bool ? (bool)value : fallback;
        }
    }

    internal static class JsonUtil
    {
        public static JavaScriptSerializer Create()
        {
            return new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024, RecursionLimit = 64 };
        }
    }
}
