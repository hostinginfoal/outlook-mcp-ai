using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InfoalMcpAi.Installation;

namespace InfoalMcpAi.Core
{
    public sealed class ModelOption
    {
        public string Id { get; set; }
        public string Label { get; set; }

        public ModelOption()
        {
            Id = "";
            Label = "";
        }

        public ModelOption(string id, string label)
        {
            Id = id ?? "";
            Label = string.IsNullOrWhiteSpace(label) ? Id : label;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    public sealed class ProviderMeta
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string DefaultBaseUrl { get; set; }

        public ProviderMeta(string id, string label, string defaultBaseUrl)
        {
            Id = id;
            Label = label;
            DefaultBaseUrl = defaultBaseUrl;
        }
    }

    public sealed class AppConfig
    {
        public static readonly Dictionary<string, ProviderMeta> ProviderCatalog =
            new Dictionary<string, ProviderMeta>(StringComparer.OrdinalIgnoreCase)
            {
                { "claude", new ProviderMeta("claude", "Claude (Anthropic)", "https://api.anthropic.com") },
                { "gemini", new ProviderMeta("gemini", "Gemini (Google)", "https://generativelanguage.googleapis.com") },
                { "openai", new ProviderMeta("openai", "OpenAI (GPT)", "https://api.openai.com/v1") }
            };

        private static readonly string[] Providers = new string[] { "claude", "gemini", "openai" };

        public string McpUrl { get; set; }
        public string McpAuthType { get; set; } // "none" | "bearer" | "header"
        public string McpAuthHeader { get; set; }
        public string McpAuthToken { get; set; }
        public string Provider { get; set; }
        public Dictionary<string, string> Models { get; set; }
        public Dictionary<string, string> CustomModels { get; set; }
        public Dictionary<string, List<ModelOption>> FetchedModels { get; set; }
        public Dictionary<string, string> ApiKeys { get; set; }
        public Dictionary<string, string> BaseUrls { get; set; }
        public string ReplyType { get; set; } // "replyToSender" | "replyToAll"
        public bool IncludeThread { get; set; }
        public bool AutoSaveEmailKnowledge { get; set; }
        public bool AutoSaveCorrections { get; set; }
        public bool AutoGenerateOnOpen { get; set; }
        public int MaxToolRounds { get; set; }
        public string CustomInstructions { get; set; }

        public AppConfig()
        {
            McpUrl = "";
            McpAuthType = "none";
            McpAuthHeader = "X-API-Key";
            McpAuthToken = "";
            Provider = "claude";
            Models = CreateEmptyProviderMap();
            CustomModels = CreateEmptyProviderMap();
            FetchedModels = new Dictionary<string, List<ModelOption>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Providers.Length; i++)
            {
                FetchedModels[Providers[i]] = new List<ModelOption>();
            }
            ApiKeys = CreateEmptyProviderMap();
            BaseUrls = CreateEmptyProviderMap();
            ReplyType = "replyToSender";
            IncludeThread = true;
            AutoSaveEmailKnowledge = true;
            AutoSaveCorrections = true;
            AutoGenerateOnOpen = false;
            MaxToolRounds = 8;
            CustomInstructions = "";
        }

        private static Dictionary<string, string> CreateEmptyProviderMap()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Providers.Length; i++)
            {
                map[Providers[i]] = "";
            }
            return map;
        }

        public static string GetConfigFilePath()
        {
            return Path.Combine(RegistryInstaller.GetAppBaseDir(), "config.json");
        }

        public static string NormalizeMcpUrl(string rawUrl)
        {
            string trimmed = (rawUrl ?? "").Trim();
            if (trimmed.Length == 0)
            {
                return "";
            }
            string withScheme = (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                 trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                ? trimmed
                : "https://" + trimmed;

            Uri parsed;
            if (!Uri.TryCreate(withScheme, UriKind.Absolute, out parsed))
            {
                throw new ArgumentException("La URL del servidor MCP no tiene un formato válido.");
            }
            if (!string.Equals(parsed.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(parsed.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("La URL del servidor MCP debe usar http:// o https://.");
            }
            return parsed.AbsoluteUri;
        }

        public static AppConfig Load()
        {
            string path = GetConfigFilePath();
            if (!File.Exists(path))
            {
                return new AppConfig();
            }
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return FromJson(json);
            }
            catch
            {
                return new AppConfig();
            }
        }

        public void Save()
        {
            if (!string.IsNullOrWhiteSpace(McpUrl))
            {
                McpUrl = NormalizeMcpUrl(McpUrl);
            }
            else
            {
                McpUrl = "";
            }

            if (MaxToolRounds < 1 || MaxToolRounds > 20)
            {
                MaxToolRounds = 8;
            }

            string path = GetConfigFilePath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, ToJson(true), Encoding.UTF8);
        }

        public AppConfig Clone()
        {
            return FromJson(ToJson(true));
        }

        public string ToJson(bool includeSecrets)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["mcpUrl"] = McpUrl ?? "";
            root["mcpAuthType"] = string.IsNullOrWhiteSpace(McpAuthType) ? "none" : McpAuthType;
            root["mcpAuthHeader"] = string.IsNullOrWhiteSpace(McpAuthHeader) ? "X-API-Key" : McpAuthHeader;
            root["mcpAuthToken"] = includeSecrets ? (McpAuthToken ?? "") : "";
            root["provider"] = string.IsNullOrWhiteSpace(Provider) ? "claude" : Provider.ToLowerInvariant();
            root["models"] = CopyStringMap(Models, true);
            root["customModels"] = CopyStringMap(CustomModels, true);

            Dictionary<string, object> fetchedOut = new Dictionary<string, object>();
            for (int i = 0; i < Providers.Length; i++)
            {
                string p = Providers[i];
                List<Dictionary<string, object>> listOut = new List<Dictionary<string, object>>();
                List<ModelOption> opts = GetDownloadedModels(p);
                for (int j = 0; j < opts.Count; j++)
                {
                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["id"] = opts[j].Id;
                    item["label"] = opts[j].Label;
                    listOut.Add(item);
                }
                fetchedOut[p] = listOut;
            }
            root["fetchedModels"] = fetchedOut;

            root["apiKeys"] = CopyStringMap(ApiKeys, includeSecrets);
            root["baseUrls"] = CopyStringMap(BaseUrls, true);
            root["replyType"] = string.IsNullOrWhiteSpace(ReplyType) ? "replyToSender" : ReplyType;
            root["includeThread"] = IncludeThread;
            root["autoSaveEmailKnowledge"] = AutoSaveEmailKnowledge;
            root["autoSaveCorrections"] = AutoSaveCorrections;
            root["autoGenerateOnOpen"] = AutoGenerateOnOpen;
            root["maxToolRounds"] = MaxToolRounds;
            root["customInstructions"] = CustomInstructions ?? "";

            return JsonHelper.Stringify(root, true);
        }

        private static Dictionary<string, object> CopyStringMap(Dictionary<string, string> src, bool includeValues)
        {
            Dictionary<string, object> map = new Dictionary<string, object>();
            for (int i = 0; i < Providers.Length; i++)
            {
                string p = Providers[i];
                string v = "";
                if (includeValues && src != null && src.ContainsKey(p) && src[p] != null)
                {
                    v = src[p];
                }
                map[p] = v;
            }
            return map;
        }

        public static AppConfig FromJson(string json)
        {
            AppConfig cfg = new AppConfig();
            Dictionary<string, object> data = JsonHelper.ParseObject(json);
            if (data == null)
            {
                return cfg;
            }

            cfg.McpUrl = JsonHelper.GetString(data, "mcpUrl", "").Trim();
            if (cfg.McpUrl.Length > 0)
            {
                try
                {
                    cfg.McpUrl = NormalizeMcpUrl(cfg.McpUrl);
                }
                catch
                {
                    // Preservar valor crudo para que Validate() muestre el aviso
                }
            }
            cfg.McpAuthType = JsonHelper.GetString(data, "mcpAuthType", "none");
            cfg.McpAuthHeader = JsonHelper.GetString(data, "mcpAuthHeader", "X-API-Key");
            cfg.McpAuthToken = JsonHelper.GetString(data, "mcpAuthToken", "");
            cfg.Provider = JsonHelper.GetString(data, "provider", "claude").ToLowerInvariant();
            if (!ProviderCatalog.ContainsKey(cfg.Provider))
            {
                cfg.Provider = "claude";
            }

            ReadStringMapInto(data, "models", cfg.Models);
            ReadStringMapInto(data, "customModels", cfg.CustomModels);
            ReadStringMapInto(data, "apiKeys", cfg.ApiKeys);
            ReadStringMapInto(data, "baseUrls", cfg.BaseUrls);

            object fetchedObj;
            if (data.TryGetValue("fetchedModels", out fetchedObj))
            {
                Dictionary<string, object> fetchedDict = JsonHelper.AsDict(fetchedObj);
                if (fetchedDict != null)
                {
                    for (int i = 0; i < Providers.Length; i++)
                    {
                        string p = Providers[i];
                        object listObj;
                        if (fetchedDict.TryGetValue(p, out listObj))
                        {
                            List<object> rawList = JsonHelper.AsList(listObj);
                            if (rawList != null)
                            {
                                List<ModelOption> parsedList = new List<ModelOption>();
                                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                                for (int j = 0; j < rawList.Count; j++)
                                {
                                    Dictionary<string, object> itemDict = JsonHelper.AsDict(rawList[j]);
                                    if (itemDict != null)
                                    {
                                        string id = JsonHelper.GetString(itemDict, "id", "").Trim();
                                        string label = JsonHelper.GetString(itemDict, "label", id);
                                        if (id.Length > 0 && seen.Add(id))
                                        {
                                            parsedList.Add(new ModelOption(id, label));
                                        }
                                    }
                                }
                                cfg.FetchedModels[p] = parsedList;
                            }
                        }
                    }
                }
            }

            cfg.ReplyType = JsonHelper.GetString(data, "replyType", "replyToSender");
            cfg.IncludeThread = JsonHelper.GetBool(data, "includeThread", true);
            cfg.AutoSaveEmailKnowledge = JsonHelper.GetBool(data, "autoSaveEmailKnowledge", true);
            cfg.AutoSaveCorrections = JsonHelper.GetBool(data, "autoSaveCorrections", true);
            cfg.AutoGenerateOnOpen = JsonHelper.GetBool(data, "autoGenerateOnOpen", false);

            int rounds = JsonHelper.GetInt(data, "maxToolRounds", 8);
            cfg.MaxToolRounds = (rounds >= 1 && rounds <= 20) ? rounds : 8;
            cfg.CustomInstructions = JsonHelper.GetString(data, "customInstructions", "");

            return cfg;
        }

        private static void ReadStringMapInto(Dictionary<string, object> root, string key, Dictionary<string, string> target)
        {
            object subObj;
            if (!root.TryGetValue(key, out subObj))
            {
                return;
            }
            Dictionary<string, object> subDict = JsonHelper.AsDict(subObj);
            if (subDict == null)
            {
                return;
            }
            for (int i = 0; i < Providers.Length; i++)
            {
                string p = Providers[i];
                object val;
                if (subDict.TryGetValue(p, out val) && val != null)
                {
                    target[p] = Convert.ToString(val).Trim();
                }
            }
        }

        public string GetActiveModel(string providerOverride)
        {
            string p = string.IsNullOrWhiteSpace(providerOverride) ? Provider : providerOverride;
            string custom = "";
            if (CustomModels != null && CustomModels.ContainsKey(p))
            {
                custom = (CustomModels[p] ?? "").Trim();
            }
            if (custom.Length > 0)
            {
                return custom;
            }
            if (Models != null && Models.ContainsKey(p))
            {
                return (Models[p] ?? "").Trim();
            }
            return "";
        }

        public string GetActiveModel()
        {
            return GetActiveModel(null);
        }

        public string GetActiveApiKey(string providerOverride)
        {
            string p = string.IsNullOrWhiteSpace(providerOverride) ? Provider : providerOverride;
            if (ApiKeys != null && ApiKeys.ContainsKey(p))
            {
                return (ApiKeys[p] ?? "").Trim();
            }
            return "";
        }

        public string GetActiveApiKey()
        {
            return GetActiveApiKey(null);
        }

        public List<ModelOption> GetDownloadedModels(string providerOverride)
        {
            string p = string.IsNullOrWhiteSpace(providerOverride) ? Provider : providerOverride;
            List<ModelOption> result = new List<ModelOption>();
            if (FetchedModels == null || !FetchedModels.ContainsKey(p) || FetchedModels[p] == null)
            {
                return result;
            }
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<ModelOption> source = FetchedModels[p];
            for (int i = 0; i < source.Count; i++)
            {
                ModelOption m = source[i];
                if (m != null && !string.IsNullOrWhiteSpace(m.Id) && seen.Add(m.Id.Trim()))
                {
                    result.Add(new ModelOption(m.Id.Trim(), m.Label));
                }
            }
            return result;
        }

        public List<ModelOption> GetDownloadedModels()
        {
            return GetDownloadedModels(null);
        }

        public List<string> Validate()
        {
            List<string> errors = new List<string>();

            if (string.IsNullOrWhiteSpace(McpUrl))
            {
                errors.Add("Falta configurar la URL del servidor MCP (ej. https://mcp.tudominio.com/mcp).");
            }
            else
            {
                try
                {
                    NormalizeMcpUrl(McpUrl);
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }
            }

            if (string.Equals(McpAuthType, "bearer", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrWhiteSpace(McpAuthToken))
            {
                errors.Add("Has seleccionado autenticación Bearer, pero falta el token MCP.");
            }
            if (string.Equals(McpAuthType, "header", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(McpAuthHeader))
                {
                    errors.Add("Falta el nombre de la cabecera HTTP para autenticar el MCP.");
                }
                if (string.IsNullOrWhiteSpace(McpAuthToken))
                {
                    errors.Add("Falta el token o API key de la cabecera MCP.");
                }
            }

            ProviderMeta meta;
            if (string.IsNullOrWhiteSpace(Provider) || !ProviderCatalog.TryGetValue(Provider, out meta))
            {
                errors.Add("Proveedor de IA no válido.");
            }
            else
            {
                if (GetActiveApiKey(Provider).Length == 0)
                {
                    errors.Add("Falta la API Key de " + meta.Label + ".");
                }
                if (GetActiveModel(Provider).Length == 0)
                {
                    errors.Add("Carga los modelos desde la API y selecciona un modelo por defecto para " + meta.Label + ".");
                }
            }

            return errors;
        }
    }
}
