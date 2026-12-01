using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace InfoalMcpAi.Core
{
    public static class LlmProviders
    {
        private static readonly HashSet<string> UnsupportedGeminiKeys =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "$schema",
                "additionalProperties",
                "$defs",
                "$id",
                "default",
                "examples",
                "$comment",
                "title"
            };

        private static readonly int[] RetryDelaysMs = new int[] { 2000, 4000 };
        private static readonly HttpClient SharedHttp = CreateSharedHttp();

        private static HttpClient CreateSharedHttp()
        {
            BuildInfo.EnsureTls();
            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(120);
            return client;
        }

        public static Dictionary<string, object> SanitizeSchemaForGemini(Dictionary<string, object> schema)
        {
            if (schema == null)
            {
                return new Dictionary<string, object>
                {
                    { "type", "object" },
                    { "properties", new Dictionary<string, object>() }
                };
            }

            Dictionary<string, object> cleaned = CleanNode(schema) as Dictionary<string, object>;
            if (cleaned == null)
            {
                cleaned = new Dictionary<string, object>();
            }
            if (!cleaned.ContainsKey("type"))
            {
                cleaned["type"] = "object";
            }
            if (string.Equals(Convert.ToString(cleaned["type"]), "object", StringComparison.Ordinal) &&
                !cleaned.ContainsKey("properties"))
            {
                cleaned["properties"] = new Dictionary<string, object>();
            }
            return cleaned;
        }

        private static object CleanNode(object node)
        {
            if (node == null)
            {
                return null;
            }
            Dictionary<string, object> dict = JsonHelper.AsDict(node);
            if (dict != null)
            {
                Dictionary<string, object> outDict = new Dictionary<string, object>();
                bool isNullable = false;

                foreach (KeyValuePair<string, object> kv in dict)
                {
                    string key = kv.Key;
                    object val = kv.Value;

                    if (UnsupportedGeminiKeys.Contains(key))
                    {
                        continue;
                    }

                    if (key == "const")
                    {
                        outDict["enum"] = new object[] { val };
                        continue;
                    }

                    if (key == "type")
                    {
                        List<object> typeArr = JsonHelper.AsList(val);
                        if (typeArr != null)
                        {
                            string primary = "string";
                            bool picked = false;
                            for (int i = 0; i < typeArr.Count; i++)
                            {
                                string t = Convert.ToString(typeArr[i]);
                                if (t == "null")
                                {
                                    isNullable = true;
                                }
                                else if (!picked && !string.IsNullOrEmpty(t))
                                {
                                    primary = t;
                                    picked = true;
                                }
                            }
                            outDict["type"] = primary;
                        }
                        else
                        {
                            outDict["type"] = val;
                        }
                        continue;
                    }

                    if (key == "properties")
                    {
                        Dictionary<string, object> props = JsonHelper.AsDict(val);
                        if (props != null)
                        {
                            Dictionary<string, object> cleanProps = new Dictionary<string, object>();
                            foreach (KeyValuePair<string, object> p in props)
                            {
                                cleanProps[p.Key] = CleanNode(p.Value);
                            }
                            outDict["properties"] = cleanProps;
                        }
                        continue;
                    }

                    if (key == "items")
                    {
                        outDict["items"] = CleanNode(val);
                        continue;
                    }

                    if (key == "anyOf" || key == "oneOf")
                    {
                        List<object> variants = JsonHelper.AsList(val);
                        if (variants != null)
                        {
                            List<Dictionary<string, object>> nonNull = new List<Dictionary<string, object>>();
                            for (int i = 0; i < variants.Count; i++)
                            {
                                Dictionary<string, object> vd = JsonHelper.AsDict(variants[i]);
                                if (vd != null && JsonHelper.GetString(vd, "type", "") == "null")
                                {
                                    isNullable = true;
                                }
                                else if (vd != null)
                                {
                                    nonNull.Add(vd);
                                }
                            }
                            if (nonNull.Count > 0)
                            {
                                Dictionary<string, object> chosen = CleanNode(nonNull[0]) as Dictionary<string, object>;
                                if (chosen != null)
                                {
                                    foreach (KeyValuePair<string, object> ck in chosen)
                                    {
                                        outDict[ck.Key] = ck.Value;
                                    }
                                }
                            }
                        }
                        continue;
                    }

                    if (key == "required")
                    {
                        List<object> reqList = JsonHelper.AsList(val);
                        if (reqList != null)
                        {
                            List<string> validReq = new List<string>();
                            for (int i = 0; i < reqList.Count; i++)
                            {
                                string s = reqList[i] as string;
                                if (!string.IsNullOrEmpty(s))
                                {
                                    validReq.Add(s);
                                }
                            }
                            if (validReq.Count > 0)
                            {
                                outDict["required"] = validReq;
                            }
                        }
                        continue;
                    }

                    outDict[key] = CleanNode(val);
                }

                if (isNullable && !outDict.ContainsKey("nullable"))
                {
                    outDict["nullable"] = true;
                }
                if (outDict.ContainsKey("type") &&
                    string.Equals(Convert.ToString(outDict["type"]), "object", StringComparison.Ordinal) &&
                    !outDict.ContainsKey("properties"))
                {
                    outDict["properties"] = new Dictionary<string, object>();
                }
                return outDict;
            }

            List<object> list = JsonHelper.AsList(node);
            if (list != null)
            {
                List<object> outList = new List<object>();
                for (int i = 0; i < list.Count; i++)
                {
                    outList.Add(CleanNode(list[i]));
                }
                return outList;
            }

            return node;
        }

        private static Dictionary<string, object> NormalizeSchemaForJsonTools(Dictionary<string, object> schema)
        {
            Dictionary<string, object> copy = new Dictionary<string, object>();
            if (schema != null)
            {
                foreach (KeyValuePair<string, object> kv in schema)
                {
                    copy[kv.Key] = kv.Value;
                }
            }
            if (!copy.ContainsKey("type"))
            {
                copy["type"] = "object";
            }
            if (string.Equals(Convert.ToString(copy["type"]), "object", StringComparison.Ordinal) &&
                !copy.ContainsKey("properties"))
            {
                copy["properties"] = new Dictionary<string, object>();
            }
            return copy;
        }

        private static string NormalizeBaseUrl(string baseUrl, string fallback)
        {
            string raw = string.IsNullOrWhiteSpace(baseUrl) ? fallback : baseUrl.Trim();
            return raw.TrimEnd('/');
        }

        private static async Task<Dictionary<string, object>> FetchJsonWithRetryAsync(
            HttpMethod method,
            string url,
            Dictionary<string, string> headers,
            string jsonBody,
            string providerLabel,
            Action<string> onStatus)
        {
            for (int attempt = 0; attempt <= RetryDelaysMs.Length; attempt++)
            {
                HttpResponseMessage response;
                try
                {
                    using (HttpRequestMessage req = new HttpRequestMessage(method, url))
                    {
                        if (headers != null)
                        {
                            foreach (KeyValuePair<string, string> kv in headers)
                            {
                                req.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
                            }
                        }
                        if (jsonBody != null)
                        {
                            req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                        }
                        response = await SharedHttp.SendAsync(req).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    throw new Exception(string.Format(
                        "Error de red al conectar con {0}: {1}",
                        providerLabel,
                        ex.Message));
                }

                using (response)
                {
                    int status = (int)response.StatusCode;
                    if ((status == 502 || status == 503 || status == 504) && attempt < RetryDelaysMs.Length)
                    {
                        if (onStatus != null)
                        {
                            onStatus(string.Format(
                                "{0} saturado (HTTP {1}), reintentando ({2}/{3})...",
                                providerLabel,
                                status,
                                attempt + 1,
                                RetryDelaysMs.Length));
                        }
                        await Task.Delay(RetryDelaysMs[attempt]).ConfigureAwait(false);
                        continue;
                    }

                    string text = response.Content != null
                        ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                        : "";

                    Dictionary<string, object> data = null;
                    try
                    {
                        data = JsonHelper.ParseObject(text);
                    }
                    catch
                    {
                        data = null;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        string apiMsg = ExtractApiErrorMessage(data, text, status);
                        if (status == 401 || status == 403)
                        {
                            throw new Exception(string.Format(
                                "API Key inválida o sin permisos en {0} (HTTP {1}): {2}",
                                providerLabel, status, apiMsg));
                        }
                        if (status == 404)
                        {
                            throw new Exception(string.Format(
                                "Modelo o endpoint no encontrado en {0} (HTTP {1}): {2}",
                                providerLabel, status, apiMsg));
                        }
                        if (status == 429)
                        {
                            throw new Exception(string.Format(
                                "Límite de peticiones o cuota superado en {0} (HTTP {1}): {2}",
                                providerLabel, status, apiMsg));
                        }
                        if (status == 503)
                        {
                            throw new Exception(string.Format(
                                "{0} está saturado temporalmente (HTTP 503). Reintenta en unos segundos o elige otro modelo en el desplegable.",
                                providerLabel));
                        }
                        throw new Exception(string.Format(
                            "Error de {0} (HTTP {1}): {2}",
                            providerLabel, status, apiMsg));
                    }

                    if (data == null)
                    {
                        throw new Exception(providerLabel + " devolvió una respuesta vacía o no JSON.");
                    }
                    return data;
                }
            }

            throw new Exception("No se pudo completar la petición con " + providerLabel + ".");
        }

        private static string ExtractApiErrorMessage(Dictionary<string, object> data, string rawText, int status)
        {
            if (data != null)
            {
                if (data.ContainsKey("error"))
                {
                    Dictionary<string, object> errDict = JsonHelper.AsDict(data["error"]);
                    if (errDict != null)
                    {
                        string msg = JsonHelper.GetString(errDict, "message", "");
                        if (msg.Length > 0)
                        {
                            return msg;
                        }
                    }
                }
                string topMsg = JsonHelper.GetString(data, "message", "");
                if (topMsg.Length > 0)
                {
                    return topMsg;
                }
            }
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                return rawText.Length > 260 ? rawText.Substring(0, 260) : rawText;
            }
            return "HTTP " + status;
        }

        public static Task<string> RunAgentLoopAsync(
            AppConfig config,
            string modelOverride,
            string systemPrompt,
            string userPrompt,
            List<McpToolDefinition> mcpTools,
            Func<string, Dictionary<string, object>, Task<McpToolCallResult>> onToolCall,
            Action<string> onStatus)
        {
            string provider = (config.Provider ?? "claude").ToLowerInvariant();
            string model = !string.IsNullOrWhiteSpace(modelOverride)
                ? modelOverride.Trim()
                : config.GetActiveModel(provider);
            string apiKey = config.GetActiveApiKey(provider);
            string baseUrl = (config.BaseUrls != null && config.BaseUrls.ContainsKey(provider))
                ? config.BaseUrls[provider]
                : "";
            int maxRounds = config.MaxToolRounds > 0 ? config.MaxToolRounds : 8;

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new Exception("Falta configurar la API Key para " + provider + ".");
            }
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new Exception("Falta configurar el modelo para " + provider + ".");
            }

            List<McpToolDefinition> tools = mcpTools ?? new List<McpToolDefinition>();

            if (provider == "claude")
            {
                return RunClaudeLoopAsync(model, apiKey, baseUrl, systemPrompt, userPrompt, tools, maxRounds, onToolCall, onStatus);
            }
            if (provider == "gemini")
            {
                return RunGeminiLoopAsync(model, apiKey, baseUrl, systemPrompt, userPrompt, tools, maxRounds, onToolCall, onStatus);
            }
            if (provider == "openai")
            {
                return RunOpenAiLoopAsync(model, apiKey, baseUrl, systemPrompt, userPrompt, tools, maxRounds, onToolCall, onStatus);
            }
            throw new Exception("Proveedor de IA no soportado: " + provider);
        }

        private static async Task<string> RunClaudeLoopAsync(
            string model,
            string apiKey,
            string baseUrl,
            string systemPrompt,
            string userPrompt,
            List<McpToolDefinition> mcpTools,
            int maxRounds,
            Func<string, Dictionary<string, object>, Task<McpToolCallResult>> onToolCall,
            Action<string> onStatus)
        {
            string endpoint = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["claude"].DefaultBaseUrl) + "/v1/messages";
            Dictionary<string, string> headers = new Dictionary<string, string>
            {
                { "x-api-key", apiKey },
                { "anthropic-version", "2023-06-01" },
                { "anthropic-dangerous-direct-browser-access", "true" }
            };

            List<Dictionary<string, object>> claudeTools = new List<Dictionary<string, object>>();
            for (int i = 0; i < mcpTools.Count; i++)
            {
                McpToolDefinition t = mcpTools[i];
                claudeTools.Add(new Dictionary<string, object>
                {
                    { "name", t.Name },
                    { "description", string.IsNullOrWhiteSpace(t.Description) ? ("Herramienta MCP " + t.Name) : t.Description },
                    { "input_schema", NormalizeSchemaForJsonTools(t.InputSchema) }
                });
            }

            List<Dictionary<string, object>> messages = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>
                {
                    { "role", "user" },
                    { "content", userPrompt }
                }
            };

            for (int round = 0; round < maxRounds; round++)
            {
                if (onStatus != null)
                {
                    onStatus(string.Format("Consultando a Claude ({0})...", model));
                }

                Dictionary<string, object> body = new Dictionary<string, object>
                {
                    { "model", model },
                    { "max_tokens", 4096 },
                    { "system", systemPrompt },
                    { "messages", messages }
                };
                if (claudeTools.Count > 0)
                {
                    body["tools"] = claudeTools;
                }

                Dictionary<string, object> response = await FetchJsonWithRetryAsync(
                    HttpMethod.Post,
                    endpoint,
                    headers,
                    JsonHelper.Stringify(body),
                    "Claude (Anthropic)",
                    onStatus).ConfigureAwait(false);

                List<object> rawBlocks = response.ContainsKey("content") ? JsonHelper.AsList(response["content"]) : null;
                List<Dictionary<string, object>> blocks = new List<Dictionary<string, object>>();
                List<Dictionary<string, object>> toolUses = new List<Dictionary<string, object>>();

                if (rawBlocks != null)
                {
                    for (int i = 0; i < rawBlocks.Count; i++)
                    {
                        Dictionary<string, object> b = JsonHelper.AsDict(rawBlocks[i]);
                        if (b != null)
                        {
                            blocks.Add(b);
                            if (JsonHelper.GetString(b, "type", "") == "tool_use")
                            {
                                toolUses.Add(b);
                            }
                        }
                    }
                }

                string stopReason = JsonHelper.GetString(response, "stop_reason", "");
                if (stopReason != "tool_use" || toolUses.Count == 0)
                {
                    List<string> textParts = new List<string>();
                    for (int i = 0; i < blocks.Count; i++)
                    {
                        if (JsonHelper.GetString(blocks[i], "type", "") == "text")
                        {
                            string txt = JsonHelper.GetString(blocks[i], "text", "");
                            if (txt.Length > 0)
                            {
                                textParts.Add(txt);
                            }
                        }
                    }
                    string finalText = string.Join("\n\n", textParts).Trim();
                    if (finalText.Length == 0)
                    {
                        throw new Exception("Claude no devolvió texto en la respuesta final.");
                    }
                    return finalText;
                }

                messages.Add(new Dictionary<string, object>
                {
                    { "role", "assistant" },
                    { "content", blocks }
                });

                List<Dictionary<string, object>> toolResults = new List<Dictionary<string, object>>();
                for (int i = 0; i < toolUses.Count; i++)
                {
                    Dictionary<string, object> tu = toolUses[i];
                    string toolName = JsonHelper.GetString(tu, "name", "");
                    string toolUseId = JsonHelper.GetString(tu, "id", "");
                    Dictionary<string, object> input = tu.ContainsKey("input")
                        ? (JsonHelper.AsDict(tu["input"]) ?? new Dictionary<string, object>())
                        : new Dictionary<string, object>();

                    if (onStatus != null)
                    {
                        onStatus("Ejecutando en MCP: " + toolName + "...");
                    }
                    McpToolCallResult tr = await onToolCall(toolName, input).ConfigureAwait(false);
                    toolResults.Add(new Dictionary<string, object>
                    {
                        { "type", "tool_result" },
                        { "tool_use_id", toolUseId },
                        { "is_error", tr.IsError },
                        { "content", tr.Text }
                    });
                }

                messages.Add(new Dictionary<string, object>
                {
                    { "role", "user" },
                    { "content", toolResults }
                });
            }

            throw new Exception(string.Format(
                "Se alcanzó el límite máximo de {0} rondas de herramientas MCP con Claude.",
                maxRounds));
        }

        private static async Task<string> RunGeminiLoopAsync(
            string model,
            string apiKey,
            string baseUrl,
            string systemPrompt,
            string userPrompt,
            List<McpToolDefinition> mcpTools,
            int maxRounds,
            Func<string, Dictionary<string, object>, Task<McpToolCallResult>> onToolCall,
            Action<string> onStatus)
        {
            string baseClean = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["gemini"].DefaultBaseUrl);
            string endpoint = string.Format(
                "{0}/v1beta/models/{1}:generateContent",
                baseClean,
                Uri.EscapeDataString(model));

            Dictionary<string, string> headers = new Dictionary<string, string>
            {
                { "x-goog-api-key", apiKey }
            };

            List<Dictionary<string, object>> declarations = new List<Dictionary<string, object>>();
            for (int i = 0; i < mcpTools.Count; i++)
            {
                McpToolDefinition t = mcpTools[i];
                declarations.Add(new Dictionary<string, object>
                {
                    { "name", t.Name },
                    { "description", string.IsNullOrWhiteSpace(t.Description) ? ("Herramienta MCP " + t.Name) : t.Description },
                    { "parameters", SanitizeSchemaForGemini(t.InputSchema) }
                });
            }

            List<object> contents = new List<object>
            {
                new Dictionary<string, object>
                {
                    { "role", "user" },
                    { "parts", new object[] { new Dictionary<string, object> { { "text", userPrompt } } } }
                }
            };

            for (int round = 0; round < maxRounds; round++)
            {
                if (onStatus != null)
                {
                    onStatus(string.Format("Consultando a Gemini ({0})...", model));
                }

                Dictionary<string, object> body = new Dictionary<string, object>
                {
                    {
                        "systemInstruction",
                        new Dictionary<string, object>
                        {
                            { "parts", new object[] { new Dictionary<string, object> { { "text", systemPrompt } } } }
                        }
                    },
                    { "contents", contents }
                };
                if (declarations.Count > 0)
                {
                    body["tools"] = new object[]
                    {
                        new Dictionary<string, object> { { "functionDeclarations", declarations } }
                    };
                }

                Dictionary<string, object> response = await FetchJsonWithRetryAsync(
                    HttpMethod.Post,
                    endpoint,
                    headers,
                    JsonHelper.Stringify(body),
                    "Gemini (Google)",
                    onStatus).ConfigureAwait(false);

                List<object> candidates = response.ContainsKey("candidates") ? JsonHelper.AsList(response["candidates"]) : null;
                Dictionary<string, object> candidate = (candidates != null && candidates.Count > 0)
                    ? JsonHelper.AsDict(candidates[0])
                    : null;

                if (candidate == null)
                {
                    string blockReason = "";
                    if (response.ContainsKey("promptFeedback"))
                    {
                        Dictionary<string, object> pf = JsonHelper.AsDict(response["promptFeedback"]);
                        blockReason = JsonHelper.GetString(pf, "blockReason", "");
                    }
                    throw new Exception(blockReason.Length > 0
                        ? ("Gemini bloqueó la solicitud (" + blockReason + ").")
                        : "Gemini no devolvió candidatos de respuesta.");
                }

                // Preservar candidate.content intacto (incluyendo thoughtSignature)
                Dictionary<string, object> assistantContent = candidate.ContainsKey("content")
                    ? JsonHelper.AsDict(candidate["content"])
                    : null;
                if (assistantContent == null)
                {
                    assistantContent = new Dictionary<string, object>
                    {
                        { "role", "model" },
                        { "parts", new object[0] }
                    };
                }

                List<object> rawParts = assistantContent.ContainsKey("parts") ? JsonHelper.AsList(assistantContent["parts"]) : null;
                List<Dictionary<string, object>> functionCalls = new List<Dictionary<string, object>>();
                List<string> textChunks = new List<string>();

                if (rawParts != null)
                {
                    for (int i = 0; i < rawParts.Count; i++)
                    {
                        Dictionary<string, object> p = JsonHelper.AsDict(rawParts[i]);
                        if (p == null)
                        {
                            continue;
                        }
                        if (p.ContainsKey("functionCall"))
                        {
                            Dictionary<string, object> fc = JsonHelper.AsDict(p["functionCall"]);
                            if (fc != null)
                            {
                                functionCalls.Add(fc);
                            }
                        }
                        else if (p.ContainsKey("text") && !JsonHelper.GetBool(p, "thought", false))
                        {
                            string t = JsonHelper.GetString(p, "text", "");
                            if (t.Length > 0)
                            {
                                textChunks.Add(t);
                            }
                        }
                    }
                }

                if (functionCalls.Count == 0)
                {
                    string finalText = string.Join("\n\n", textChunks).Trim();
                    if (finalText.Length == 0)
                    {
                        throw new Exception("Gemini no devolvió texto en la respuesta final.");
                    }
                    return finalText;
                }

                contents.Add(assistantContent);

                List<Dictionary<string, object>> responseParts = new List<Dictionary<string, object>>();
                for (int i = 0; i < functionCalls.Count; i++)
                {
                    Dictionary<string, object> call = functionCalls[i];
                    string name = JsonHelper.GetString(call, "name", "");
                    Dictionary<string, object> callArgs = call.ContainsKey("args")
                        ? (JsonHelper.AsDict(call["args"]) ?? new Dictionary<string, object>())
                        : new Dictionary<string, object>();

                    if (onStatus != null)
                    {
                        onStatus("Ejecutando en MCP: " + name + "...");
                    }
                    McpToolCallResult tr = await onToolCall(name, callArgs).ConfigureAwait(false);
                    responseParts.Add(new Dictionary<string, object>
                    {
                        {
                            "functionResponse",
                            new Dictionary<string, object>
                            {
                                { "name", name },
                                {
                                    "response",
                                    new Dictionary<string, object>
                                    {
                                        { "result", tr.Text },
                                        { "isError", tr.IsError }
                                    }
                                }
                            }
                        }
                    });
                }

                contents.Add(new Dictionary<string, object>
                {
                    { "role", "user" },
                    { "parts", responseParts }
                });
            }

            throw new Exception(string.Format(
                "Se alcanzó el límite máximo de {0} rondas de herramientas MCP con Gemini.",
                maxRounds));
        }

        private static async Task<string> RunOpenAiLoopAsync(
            string model,
            string apiKey,
            string baseUrl,
            string systemPrompt,
            string userPrompt,
            List<McpToolDefinition> mcpTools,
            int maxRounds,
            Func<string, Dictionary<string, object>, Task<McpToolCallResult>> onToolCall,
            Action<string> onStatus)
        {
            string endpoint = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["openai"].DefaultBaseUrl) + "/chat/completions";
            Dictionary<string, string> headers = new Dictionary<string, string>
            {
                { "Authorization", "Bearer " + apiKey }
            };

            List<Dictionary<string, object>> openaiTools = new List<Dictionary<string, object>>();
            for (int i = 0; i < mcpTools.Count; i++)
            {
                McpToolDefinition t = mcpTools[i];
                openaiTools.Add(new Dictionary<string, object>
                {
                    { "type", "function" },
                    {
                        "function",
                        new Dictionary<string, object>
                        {
                            { "name", t.Name },
                            { "description", string.IsNullOrWhiteSpace(t.Description) ? ("Herramienta MCP " + t.Name) : t.Description },
                            { "parameters", NormalizeSchemaForJsonTools(t.InputSchema) }
                        }
                    }
                });
            }

            List<Dictionary<string, object>> messages = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "role", "system" }, { "content", systemPrompt } },
                new Dictionary<string, object> { { "role", "user" }, { "content", userPrompt } }
            };

            bool isReasoning = Regex.IsMatch(model, @"^(o\d|gpt-5|gpt-6)", RegexOptions.IgnoreCase);

            for (int round = 0; round < maxRounds; round++)
            {
                if (onStatus != null)
                {
                    onStatus(string.Format("Consultando a OpenAI ({0})...", model));
                }

                Dictionary<string, object> body = new Dictionary<string, object>
                {
                    { "model", model },
                    { "messages", messages }
                };
                if (isReasoning)
                {
                    body["max_completion_tokens"] = 4096;
                }
                else
                {
                    body["max_tokens"] = 4096;
                }
                if (openaiTools.Count > 0)
                {
                    body["tools"] = openaiTools;
                    body["tool_choice"] = "auto";
                }

                Dictionary<string, object> response = await FetchJsonWithRetryAsync(
                    HttpMethod.Post,
                    endpoint,
                    headers,
                    JsonHelper.Stringify(body),
                    "OpenAI",
                    onStatus).ConfigureAwait(false);

                List<object> choices = response.ContainsKey("choices") ? JsonHelper.AsList(response["choices"]) : null;
                Dictionary<string, object> firstChoice = (choices != null && choices.Count > 0) ? JsonHelper.AsDict(choices[0]) : null;
                Dictionary<string, object> message = (firstChoice != null && firstChoice.ContainsKey("message"))
                    ? JsonHelper.AsDict(firstChoice["message"])
                    : null;

                if (message == null)
                {
                    throw new Exception("OpenAI no devolvió ningún mensaje en la respuesta.");
                }

                List<object> rawToolCalls = message.ContainsKey("tool_calls") ? JsonHelper.AsList(message["tool_calls"]) : null;
                if (rawToolCalls == null || rawToolCalls.Count == 0)
                {
                    string finalText = JsonHelper.GetString(message, "content", "").Trim();
                    if (finalText.Length == 0)
                    {
                        throw new Exception("OpenAI no devolvió texto en la respuesta final.");
                    }
                    return finalText;
                }

                messages.Add(new Dictionary<string, object>
                {
                    { "role", "assistant" },
                    { "content", message.ContainsKey("content") ? message["content"] : null },
                    { "tool_calls", rawToolCalls }
                });

                for (int i = 0; i < rawToolCalls.Count; i++)
                {
                    Dictionary<string, object> tc = JsonHelper.AsDict(rawToolCalls[i]);
                    if (tc == null)
                    {
                        continue;
                    }
                    string tcId = JsonHelper.GetString(tc, "id", "");
                    Dictionary<string, object> fn = tc.ContainsKey("function") ? JsonHelper.AsDict(tc["function"]) : null;
                    string fnName = JsonHelper.GetString(fn, "name", "");
                    string rawArgs = JsonHelper.GetString(fn, "arguments", "");

                    Dictionary<string, object> parsedArgs = new Dictionary<string, object>();
                    if (!string.IsNullOrWhiteSpace(rawArgs))
                    {
                        try
                        {
                            parsedArgs = JsonHelper.ParseObject(rawArgs) ?? new Dictionary<string, object> { { "_raw", rawArgs } };
                        }
                        catch
                        {
                            parsedArgs = new Dictionary<string, object> { { "_raw", rawArgs } };
                        }
                    }

                    if (onStatus != null)
                    {
                        onStatus("Ejecutando en MCP: " + fnName + "...");
                    }
                    McpToolCallResult tr = await onToolCall(fnName, parsedArgs).ConfigureAwait(false);
                    messages.Add(new Dictionary<string, object>
                    {
                        { "role", "tool" },
                        { "tool_call_id", tcId },
                        { "content", tr.Text }
                    });
                }
            }

            throw new Exception(string.Format(
                "Se alcanzó el límite máximo de {0} rondas de herramientas MCP con OpenAI.",
                maxRounds));
        }

        public static async Task<List<ModelOption>> ListProviderModelsAsync(string provider, string apiKey, string baseUrl)
        {
            string cleanKey = (apiKey ?? "").Trim();
            if (cleanKey.Length == 0)
            {
                throw new Exception("Introduce primero la API Key del proveedor seleccionado.");
            }

            string p = (provider ?? "").Trim().ToLowerInvariant();
            List<ModelOption> output = new List<ModelOption>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            if (p == "gemini")
            {
                string baseClean = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["gemini"].DefaultBaseUrl);
                List<Dictionary<string, object>> rawModels = new List<Dictionary<string, object>>();
                string pageToken = "";

                for (int page = 0; page < 5; page++)
                {
                    string qs = string.IsNullOrEmpty(pageToken)
                        ? "pageSize=100"
                        : ("pageSize=100&pageToken=" + Uri.EscapeDataString(pageToken));

                    Dictionary<string, object> data = await FetchJsonWithRetryAsync(
                        HttpMethod.Get,
                        baseClean + "/v1beta/models?" + qs,
                        new Dictionary<string, string> { { "x-goog-api-key", cleanKey } },
                        null,
                        "Gemini (Google)",
                        null).ConfigureAwait(false);

                    List<object> pageItems = data.ContainsKey("models") ? JsonHelper.AsList(data["models"]) : null;
                    if (pageItems != null)
                    {
                        for (int i = 0; i < pageItems.Count; i++)
                        {
                            Dictionary<string, object> m = JsonHelper.AsDict(pageItems[i]);
                            if (m != null)
                            {
                                rawModels.Add(m);
                            }
                        }
                    }

                    string nextToken = JsonHelper.GetString(data, "nextPageToken", "");
                    if (string.IsNullOrEmpty(nextToken))
                    {
                        break;
                    }
                    pageToken = nextToken;
                }

                Regex excludeRegex = new Regex(
                    "(embedding|imagen|veo|aqa|tts|audio|image|live|robotics|computer-use|deep-research|lyria|vision)",
                    RegexOptions.IgnoreCase);

                List<ModelOption> candidates = new List<ModelOption>();
                for (int i = 0; i < rawModels.Count; i++)
                {
                    Dictionary<string, object> m = rawModels[i];
                    List<object> methods = m.ContainsKey("supportedGenerationMethods")
                        ? JsonHelper.AsList(m["supportedGenerationMethods"])
                        : null;
                    bool supportsGen = false;
                    if (methods != null)
                    {
                        for (int k = 0; k < methods.Count; k++)
                        {
                            if (Convert.ToString(methods[k]) == "generateContent")
                            {
                                supportsGen = true;
                                break;
                            }
                        }
                    }
                    string rawName = JsonHelper.GetString(m, "name", "");
                    string id = rawName.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                        ? rawName.Substring(7)
                        : rawName;

                    if (supportsGen &&
                        id.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase) &&
                        !excludeRegex.IsMatch(id) &&
                        seen.Add(id))
                    {
                        string display = JsonHelper.GetString(m, "displayName", "");
                        string label = display.Length > 0 ? string.Format("{0} ({1})", display, id) : id;
                        candidates.Add(new ModelOption(id, label));
                    }
                }

                candidates.Sort(delegate(ModelOption a, ModelOption b)
                {
                    double diff = ScoreGeminiId(b.Id) - ScoreGeminiId(a.Id);
                    if (diff > 0) return 1;
                    if (diff < 0) return -1;
                    return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
                });

                return candidates;
            }

            if (p == "claude")
            {
                string baseClean = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["claude"].DefaultBaseUrl);
                Dictionary<string, object> data = await FetchJsonWithRetryAsync(
                    HttpMethod.Get,
                    baseClean + "/v1/models?limit=100",
                    new Dictionary<string, string>
                    {
                        { "x-api-key", cleanKey },
                        { "anthropic-version", "2023-06-01" },
                        { "anthropic-dangerous-direct-browser-access", "true" }
                    },
                    null,
                    "Claude (Anthropic)",
                    null).ConfigureAwait(false);

                List<object> items = data.ContainsKey("data") ? JsonHelper.AsList(data["data"]) : null;
                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        Dictionary<string, object> m = JsonHelper.AsDict(items[i]);
                        if (m == null) continue;
                        string id = JsonHelper.GetString(m, "id", "").Trim();
                        string disp = JsonHelper.GetString(m, "display_name", "");
                        if (id.Length > 0 && seen.Add(id))
                        {
                            output.Add(new ModelOption(id, disp.Length > 0 ? string.Format("{0} ({1})", disp, id) : id));
                        }
                    }
                }
                return output;
            }

            if (p == "openai")
            {
                string baseClean = NormalizeBaseUrl(baseUrl, AppConfig.ProviderCatalog["openai"].DefaultBaseUrl);
                Dictionary<string, object> data = await FetchJsonWithRetryAsync(
                    HttpMethod.Get,
                    baseClean + "/models",
                    new Dictionary<string, string> { { "Authorization", "Bearer " + cleanKey } },
                    null,
                    "OpenAI",
                    null).ConfigureAwait(false);

                List<object> items = data.ContainsKey("data") ? JsonHelper.AsList(data["data"]) : null;
                Regex includeRe = new Regex(@"^(gpt-|o\d|chatgpt-)", RegexOptions.IgnoreCase);
                Regex excludeRe = new Regex(
                    @"(realtime|audio|tts|transcribe|image|embedding|whisper|dall-e|moderation|search-api)",
                    RegexOptions.IgnoreCase);

                List<KeyValuePair<int, string>> ranked = new List<KeyValuePair<int, string>>();
                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        Dictionary<string, object> m = JsonHelper.AsDict(items[i]);
                        if (m == null) continue;
                        string id = JsonHelper.GetString(m, "id", "").Trim();
                        int created = JsonHelper.GetInt(m, "created", 0);
                        if (id.Length > 0 && includeRe.IsMatch(id) && !excludeRe.IsMatch(id))
                        {
                            ranked.Add(new KeyValuePair<int, string>(created, id));
                        }
                    }
                }

                ranked.Sort(delegate(KeyValuePair<int, string> a, KeyValuePair<int, string> b)
                {
                    int cmp = b.Key.CompareTo(a.Key);
                    return cmp != 0 ? cmp : string.Compare(a.Value, b.Value, StringComparison.Ordinal);
                });

                for (int i = 0; i < ranked.Count; i++)
                {
                    if (seen.Add(ranked[i].Value))
                    {
                        output.Add(new ModelOption(ranked[i].Value, ranked[i].Value));
                    }
                }
                return output;
            }

            throw new Exception("Proveedor de IA no soportado: " + provider);
        }

        private static double ScoreGeminiId(string id)
        {
            Match m = Regex.Match(id ?? "", @"^gemini-(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            double ver = 0;
            if (m.Success)
            {
                double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out ver);
            }
            double bonus = 0;
            if ((id ?? "").EndsWith("-latest", StringComparison.OrdinalIgnoreCase)) bonus += 0.05;
            if ((id ?? "").IndexOf("flash", StringComparison.OrdinalIgnoreCase) >= 0) bonus += 0.01;
            return ver + bonus;
        }
    }
}
