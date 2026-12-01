using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace InfoalMcpAi.Core
{
    public sealed class McpToolDefinition
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public Dictionary<string, object> InputSchema { get; set; }

        public McpToolDefinition()
        {
            Name = "";
            Description = "";
            InputSchema = new Dictionary<string, object>();
        }
    }

    public sealed class McpToolCallResult
    {
        public object Raw { get; set; }
        public string Text { get; set; }
        public bool IsError { get; set; }

        public McpToolCallResult()
        {
            Text = "";
        }
    }

    public sealed class McpTestResult
    {
        public bool Ok { get; set; }
        public string ServerName { get; set; }
        public string ServerVersion { get; set; }
        public string ProtocolVersion { get; set; }
        public List<McpToolDefinition> Tools { get; set; }

        public McpTestResult()
        {
            ServerName = "Servidor MCP";
            ServerVersion = "";
            ProtocolVersion = "";
            Tools = new List<McpToolDefinition>();
        }
    }

    public sealed class McpClient : IDisposable
    {
        private const string DefaultProtocolVersion = "2025-03-26";

        private readonly HttpClient _http;
        private readonly string _url;
        private readonly string _authType;
        private readonly string _authHeader;
        private readonly string _authToken;

        private string _sessionId;
        private string _protocolVersion;
        private string _serverName;
        private string _serverVersion;
        private bool _initialized;
        private int _nextId;

        public McpClient(string url, string authType, string authHeader, string authToken, int timeoutMs)
        {
            BuildInfo.EnsureTls();
            _url = AppConfig.NormalizeMcpUrl(url);
            _authType = string.IsNullOrWhiteSpace(authType) ? "none" : authType.Trim();
            _authHeader = string.IsNullOrWhiteSpace(authHeader) ? "X-API-Key" : authHeader.Trim();
            _authToken = (authToken ?? "").Trim();
            _protocolVersion = DefaultProtocolVersion;
            _serverName = "Servidor MCP";
            _serverVersion = "";
            _nextId = 1;

            _http = new HttpClient();
            _http.Timeout = TimeSpan.FromMilliseconds(timeoutMs > 0 ? timeoutMs : 30000);
        }

        public McpClient(string url, string authType, string authHeader, string authToken)
            : this(url, authType, authHeader, authToken, 30000)
        {
        }

        private void ApplyHeaders(HttpRequestMessage req, bool includeSession)
        {
            req.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");

            if (string.Equals(_authType, "bearer", StringComparison.OrdinalIgnoreCase) && _authToken.Length > 0)
            {
                req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _authToken);
            }
            else if (string.Equals(_authType, "header", StringComparison.OrdinalIgnoreCase) &&
                     _authHeader.Length > 0 && _authToken.Length > 0)
            {
                req.Headers.TryAddWithoutValidation(_authHeader, _authToken);
            }

            if (includeSession && !string.IsNullOrEmpty(_sessionId))
            {
                req.Headers.TryAddWithoutValidation("Mcp-Session-Id", _sessionId);
            }
            if (_initialized && !string.IsNullOrEmpty(_protocolVersion))
            {
                req.Headers.TryAddWithoutValidation("MCP-Protocol-Version", _protocolVersion);
            }
        }

        private static string GetResponseHeader(HttpResponseMessage response, string name)
        {
            IEnumerable<string> values;
            if (response.Headers.TryGetValues(name, out values))
            {
                return values.FirstOrDefault();
            }
            foreach (KeyValuePair<string, IEnumerable<string>> kv in response.Headers)
            {
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value.FirstOrDefault();
                }
            }
            return null;
        }

        private static Dictionary<string, object> ParseSseResponse(string sseText, object targetId)
        {
            string normalized = (sseText ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            string[] blocks = normalized.Split(new string[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            List<Dictionary<string, object>> messages = new List<Dictionary<string, object>>();

            for (int b = 0; b < blocks.Length; b++)
            {
                string block = blocks[b];
                if (string.IsNullOrWhiteSpace(block))
                {
                    continue;
                }
                List<string> dataLines = new List<string>();
                string[] lines = block.Split('\n');
                for (int l = 0; l < lines.Length; l++)
                {
                    string line = lines[l];
                    if (string.IsNullOrEmpty(line) || line.StartsWith(":", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        dataLines.Add(line.Substring(5).TrimStart());
                    }
                }
                if (dataLines.Count == 0)
                {
                    continue;
                }
                string payload = string.Join("\n", dataLines).Trim();
                if (payload.Length == 0 || payload == "[DONE]")
                {
                    continue;
                }
                try
                {
                    object parsed = JsonHelper.ParseAny(payload);
                    List<object> arr = JsonHelper.AsList(parsed);
                    if (arr != null)
                    {
                        for (int k = 0; k < arr.Count; k++)
                        {
                            Dictionary<string, object> d = JsonHelper.AsDict(arr[k]);
                            if (d != null)
                            {
                                messages.Add(d);
                            }
                        }
                    }
                    else
                    {
                        Dictionary<string, object> single = JsonHelper.AsDict(parsed);
                        if (single != null)
                        {
                            messages.Add(single);
                        }
                    }
                }
                catch
                {
                }
            }

            if (targetId != null)
            {
                string targetStr = Convert.ToString(targetId);
                for (int i = 0; i < messages.Count; i++)
                {
                    object msgId;
                    if (messages[i].TryGetValue("id", out msgId) && msgId != null &&
                        string.Equals(Convert.ToString(msgId), targetStr, StringComparison.Ordinal))
                    {
                        return messages[i];
                    }
                }
            }

            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].ContainsKey("result") || messages[i].ContainsKey("error"))
                {
                    return messages[i];
                }
            }

            return messages.Count > 0 ? messages[0] : null;
        }

        private async Task<Dictionary<string, object>> PostJsonRpcAsync(
            Dictionary<string, object> payload,
            bool isNotification,
            bool retryOnSessionExpired)
        {
            string method = JsonHelper.GetString(payload, "method", "");
            string jsonBody = JsonHelper.Stringify(payload);

            HttpResponseMessage response;
            try
            {
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, _url))
                {
                    ApplyHeaders(req, method != "initialize");
                    req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                    response = await _http.SendAsync(req).ConfigureAwait(false);
                }
            }
            catch (TaskCanceledException)
            {
                throw new Exception(string.Format("Tiempo de espera agotado al conectar con el MCP ({0}).", _url));
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("No se pudo conectar con el servidor MCP ({0}): {1}", _url, ex.Message));
            }

            using (response)
            {
                string newSession = GetResponseHeader(response, "Mcp-Session-Id");
                if (!string.IsNullOrWhiteSpace(newSession))
                {
                    _sessionId = newSession.Trim();
                }

                int status = (int)response.StatusCode;
                if (status == 404 && !string.IsNullOrEmpty(_sessionId) && retryOnSessionExpired && method != "initialize")
                {
                    _sessionId = null;
                    _initialized = false;
                    await InitializeAsync().ConfigureAwait(false);
                    return await PostJsonRpcAsync(payload, isNotification, false).ConfigureAwait(false);
                }

                if (status == 401 || status == 403)
                {
                    throw new Exception(string.Format(
                        "Acceso denegado por el servidor MCP (HTTP {0}). Revisa el token o cabecera de autenticación.",
                        status));
                }

                string rawText = response.Content != null
                    ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                    : "";

                if (!response.IsSuccessStatusCode)
                {
                    string preview = rawText.Length > 240 ? rawText.Substring(0, 240) : rawText;
                    throw new Exception(string.Format(
                        "El servidor MCP devolvió HTTP {0}{1}",
                        status,
                        preview.Length > 0 ? ": " + preview : "."));
                }

                if (status == 202 || status == 204 || isNotification || string.IsNullOrWhiteSpace(rawText))
                {
                    return null;
                }

                string contentType = "";
                if (response.Content != null && response.Content.Headers.ContentType != null &&
                    response.Content.Headers.ContentType.MediaType != null)
                {
                    contentType = response.Content.Headers.ContentType.MediaType.ToLowerInvariant();
                }

                object reqId = payload.ContainsKey("id") ? payload["id"] : null;
                Dictionary<string, object> rpcMsg = null;
                string trimmedStart = rawText.TrimStart();

                if (contentType.Contains("text/event-stream") ||
                    trimmedStart.StartsWith("event:", StringComparison.Ordinal) ||
                    trimmedStart.StartsWith("data:", StringComparison.Ordinal))
                {
                    rpcMsg = ParseSseResponse(rawText, reqId);
                }
                else
                {
                    object parsed;
                    try
                    {
                        parsed = JsonHelper.ParseAny(rawText);
                    }
                    catch
                    {
                        string snip = rawText.Length > 180 ? rawText.Substring(0, 180) : rawText;
                        throw new Exception("Respuesta no válida del servidor MCP (no es JSON ni SSE): " + snip);
                    }

                    List<object> batch = JsonHelper.AsList(parsed);
                    if (batch != null)
                    {
                        string idStr = reqId != null ? Convert.ToString(reqId) : null;
                        for (int i = 0; i < batch.Count; i++)
                        {
                            Dictionary<string, object> item = JsonHelper.AsDict(batch[i]);
                            object itemId;
                            if (item != null && idStr != null &&
                                item.TryGetValue("id", out itemId) &&
                                string.Equals(Convert.ToString(itemId), idStr, StringComparison.Ordinal))
                            {
                                rpcMsg = item;
                                break;
                            }
                        }
                        if (rpcMsg == null && batch.Count > 0)
                        {
                            rpcMsg = JsonHelper.AsDict(batch[0]);
                        }
                    }
                    else
                    {
                        rpcMsg = JsonHelper.AsDict(parsed);
                    }
                }

                if (rpcMsg == null)
                {
                    throw new Exception("El servidor MCP devolvió una respuesta vacía sin resultado JSON-RPC.");
                }

                object errObj;
                if (rpcMsg.TryGetValue("error", out errObj) && errObj != null)
                {
                    Dictionary<string, object> errDict = JsonHelper.AsDict(errObj);
                    string code = errDict != null ? JsonHelper.GetString(errDict, "code", "RPC") : "RPC";
                    string msg = errDict != null ? JsonHelper.GetString(errDict, "message", JsonHelper.Stringify(errObj)) : Convert.ToString(errObj);
                    throw new Exception(string.Format("Error del servidor MCP ({0}): {1}", code, msg));
                }

                object resultObj;
                if (rpcMsg.TryGetValue("result", out resultObj))
                {
                    return JsonHelper.AsDict(resultObj) ?? new Dictionary<string, object> { { "_value", resultObj } };
                }
                return new Dictionary<string, object>();
            }
        }

        private Task<Dictionary<string, object>> RequestAsync(string method, Dictionary<string, object> parameters)
        {
            int id = _nextId++;
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["jsonrpc"] = "2.0";
            payload["id"] = id;
            payload["method"] = method;
            payload["params"] = parameters ?? new Dictionary<string, object>();
            return PostJsonRpcAsync(payload, false, true);
        }

        private Task NotifyAsync(string method)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["jsonrpc"] = "2.0";
            payload["method"] = method;
            return PostJsonRpcAsync(payload, true, false);
        }

        public async Task InitializeAsync()
        {
            _sessionId = null;
            _initialized = false;

            Dictionary<string, object> initParams = new Dictionary<string, object>();
            initParams["protocolVersion"] = DefaultProtocolVersion;
            initParams["capabilities"] = new Dictionary<string, object>();
            initParams["clientInfo"] = new Dictionary<string, object>
            {
                { "name", "infoal-outlook-addin" },
                { "version", BuildInfo.Version }
            };

            Dictionary<string, object> result = await RequestAsync("initialize", initParams).ConfigureAwait(false);
            if (result != null)
            {
                string pv = JsonHelper.GetString(result, "protocolVersion", "");
                if (pv.Length > 0)
                {
                    _protocolVersion = pv;
                }
                object serverInfoObj;
                if (result.TryGetValue("serverInfo", out serverInfoObj))
                {
                    Dictionary<string, object> si = JsonHelper.AsDict(serverInfoObj);
                    if (si != null)
                    {
                        _serverName = JsonHelper.GetString(si, "name", "Servidor MCP");
                        _serverVersion = JsonHelper.GetString(si, "version", "");
                    }
                }
            }

            _initialized = true;
            try
            {
                await NotifyAsync("notifications/initialized").ConfigureAwait(false);
            }
            catch
            {
            }
        }

        public async Task<List<McpToolDefinition>> ListToolsAsync()
        {
            if (!_initialized)
            {
                await InitializeAsync().ConfigureAwait(false);
            }

            List<McpToolDefinition> allTools = new List<McpToolDefinition>();
            string cursor = null;

            for (int page = 0; page < 20; page++)
            {
                Dictionary<string, object> p = new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(cursor))
                {
                    p["cursor"] = cursor;
                }
                Dictionary<string, object> res = await RequestAsync("tools/list", p).ConfigureAwait(false);
                if (res != null && res.ContainsKey("tools"))
                {
                    List<object> rawTools = JsonHelper.AsList(res["tools"]);
                    if (rawTools != null)
                    {
                        for (int i = 0; i < rawTools.Count; i++)
                        {
                            Dictionary<string, object> t = JsonHelper.AsDict(rawTools[i]);
                            if (t == null)
                            {
                                continue;
                            }
                            McpToolDefinition def = new McpToolDefinition();
                            def.Name = JsonHelper.GetString(t, "name", "");
                            def.Description = JsonHelper.GetString(t, "description", "");
                            Dictionary<string, object> schema = t.ContainsKey("inputSchema")
                                ? JsonHelper.AsDict(t["inputSchema"])
                                : null;
                            if (schema == null)
                            {
                                schema = new Dictionary<string, object>
                                {
                                    { "type", "object" },
                                    { "properties", new Dictionary<string, object>() }
                                };
                            }
                            def.InputSchema = schema;
                            if (def.Name.Length > 0)
                            {
                                allTools.Add(def);
                            }
                        }
                    }
                }

                string nextCursor = res != null ? JsonHelper.GetString(res, "nextCursor", "") : "";
                if (string.IsNullOrEmpty(nextCursor))
                {
                    break;
                }
                cursor = nextCursor;
            }

            return allTools;
        }

        public async Task<McpToolCallResult> CallToolAsync(string name, Dictionary<string, object> args)
        {
            if (!_initialized)
            {
                await InitializeAsync().ConfigureAwait(false);
            }

            Dictionary<string, object> p = new Dictionary<string, object>();
            p["name"] = name;
            p["arguments"] = args ?? new Dictionary<string, object>();

            Dictionary<string, object> res = await RequestAsync("tools/call", p).ConfigureAwait(false);
            McpToolCallResult outRes = new McpToolCallResult();
            outRes.Raw = res;
            outRes.IsError = res != null && JsonHelper.GetBool(res, "isError", false);

            List<string> parts = new List<string>();
            if (res != null && res.ContainsKey("content"))
            {
                List<object> blocks = JsonHelper.AsList(res["content"]);
                if (blocks != null)
                {
                    for (int i = 0; i < blocks.Count; i++)
                    {
                        Dictionary<string, object> b = JsonHelper.AsDict(blocks[i]);
                        if (b == null)
                        {
                            continue;
                        }
                        string bType = JsonHelper.GetString(b, "type", "");
                        if (bType == "text")
                        {
                            parts.Add(JsonHelper.GetString(b, "text", ""));
                        }
                        else if (bType == "resource" && b.ContainsKey("resource"))
                        {
                            Dictionary<string, object> r = JsonHelper.AsDict(b["resource"]);
                            string rText = r != null ? JsonHelper.GetString(r, "text", JsonHelper.Stringify(r)) : JsonHelper.Stringify(b["resource"]);
                            parts.Add(rText);
                        }
                        else if (bType == "image")
                        {
                            parts.Add("[Imagen " + JsonHelper.GetString(b, "mimeType", "binaria") + "]");
                        }
                        else
                        {
                            parts.Add(JsonHelper.Stringify(b));
                        }
                    }
                }
            }

            if (parts.Count == 0 && res != null && res.ContainsKey("structuredContent"))
            {
                parts.Add(JsonHelper.Stringify(res["structuredContent"], true));
            }

            outRes.Text = parts.Count > 0 ? string.Join("\n\n", parts) : JsonHelper.Stringify(res ?? new Dictionary<string, object>());
            return outRes;
        }

        public async Task<McpTestResult> TestConnectionAsync()
        {
            await InitializeAsync().ConfigureAwait(false);
            List<McpToolDefinition> tools = await ListToolsAsync().ConfigureAwait(false);
            McpTestResult r = new McpTestResult();
            r.Ok = true;
            r.ServerName = _serverName;
            r.ServerVersion = _serverVersion;
            r.ProtocolVersion = _protocolVersion;
            r.Tools = tools;
            return r;
        }

        public async Task CloseAsync()
        {
            if (string.IsNullOrEmpty(_sessionId))
            {
                return;
            }
            string sid = _sessionId;
            _sessionId = null;
            _initialized = false;
            try
            {
                using (HttpRequestMessage req = new HttpRequestMessage(new HttpMethod("DELETE"), _url))
                {
                    ApplyHeaders(req, false);
                    req.Headers.TryAddWithoutValidation("Mcp-Session-Id", sid);
                    using (await _http.SendAsync(req).ConfigureAwait(false))
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}
