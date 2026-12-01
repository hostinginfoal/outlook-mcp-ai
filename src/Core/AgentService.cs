using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace InfoalMcpAi.Core
{
    public sealed class EmailThreadContext
    {
        public string EntryId { get; set; }
        public string Subject { get; set; }
        public string Author { get; set; }
        public string Recipients { get; set; }
        public int ThreadCount { get; set; }
        public List<string> MyIdentities { get; set; }
        public string FormattedThread { get; set; }

        public EmailThreadContext()
        {
            EntryId = "";
            Subject = "(Sin asunto)";
            Author = "";
            Recipients = "";
            ThreadCount = 1;
            MyIdentities = new List<string>();
            FormattedThread = "";
        }
    }

    public sealed class McpLogEntry
    {
        public string Tool { get; set; }
        public string ResultPreview { get; set; }
        public bool IsError { get; set; }
        public long Timestamp { get; set; }

        public McpLogEntry()
        {
            Tool = "";
            ResultPreview = "";
        }
    }

    public sealed class RevisionHistoryEntry
    {
        public string Correction { get; set; }
        public bool SavedToMcp { get; set; }
        public List<string> McpToolsUsed { get; set; }
        public long Timestamp { get; set; }

        public RevisionHistoryEntry()
        {
            Correction = "";
            McpToolsUsed = new List<string>();
        }
    }

    public sealed class AgentResult
    {
        public string Draft { get; set; }
        public List<McpLogEntry> McpLog { get; set; }
        public string Provider { get; set; }
        public string Model { get; set; }
        public int ToolsAvailableCount { get; set; }

        public AgentResult()
        {
            Draft = "";
            McpLog = new List<McpLogEntry>();
            Provider = "";
            Model = "";
        }
    }

    public static class AgentService
    {
        private static string SanitizeDraftOutput(string text)
        {
            string trimmed = (text ?? "").Trim();
            Match m = Regex.Match(trimmed, @"^```(?:\w+)?\r?\n([\s\S]*?)\r?\n```$");
            if (m.Success)
            {
                return m.Groups[1].Value.Trim();
            }
            return trimmed;
        }

        private static string FormatToolList(List<McpToolDefinition> tools)
        {
            if (tools == null || tools.Count == 0)
            {
                return "(No hay herramientas MCP disponibles en este servidor)";
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < tools.Count; i++)
            {
                McpToolDefinition t = tools[i];
                string desc = string.IsNullOrWhiteSpace(t.Description) ? "(sin descripción)" : t.Description;
                sb.Append("- ").Append(t.Name).Append(": ").Append(desc);
                if (i < tools.Count - 1)
                {
                    sb.Append("\n");
                }
            }
            return sb.ToString();
        }

        private static string BuildReplySystemPrompt(
            AppConfig config,
            EmailThreadContext threadContext,
            List<McpToolDefinition> mcpTools)
        {
            string identityNote = (threadContext.MyIdentities != null && threadContext.MyIdentities.Count > 0)
                ? ("Identidad(es) del usuario que responde: " + string.Join(", ", threadContext.MyIdentities) + ".")
                : "";

            string saveRule = config.AutoSaveEmailKnowledge
                ? "3. GUARDADO AUTOMÁTICO DE CONOCIMIENTO: Si en el hilo del correo hay información nueva, útil y duradera (por ejemplo: nuevos datos técnicos de un cliente, decisiones tomadas, accesos no sensibles, acuerdos, fechas de entrega o contexto relevante de proyecto), guárdala en el MCP usando la herramienta de escritura/guardado disponible ANTES de dar la respuesta final. No guardes saludos ni obviedades sin valor futuro."
                : "3. Solo guarda información en el MCP si el usuario lo pide explícitamente en las instrucciones adicionales.";

            string customNotes = !string.IsNullOrWhiteSpace(config.CustomInstructions)
                ? ("\nINSTRUCCIONES PERSONALIZADAS DEL EQUIPO:\n" + config.CustomInstructions.Trim() + "\n")
                : "";

            return string.Format(
@"Eres el asistente inteligente de correo electrónico del equipo.
{0}

HERRAMIENTAS MCP DISPONIBLES:
{1}

REGLAS DE OBLIGADO CUMPLIMIENTO:
1. CONSULTA SIEMPRE EL MCP ANTES DE REDACTAR: Usa las herramientas MCP disponibles para buscar conocimiento previo, procedimientos, precios, datos del cliente o correcciones/lecciones aprendidas anteriormente relacionadas con el asunto o remitente.
2. NO INVENTES DATOS: No inventes precios, fechas, procedimientos ni información que no esté respaldada por el hilo del correo o por las herramientas MCP. Si falta algún dato imprescindible, indícalo con claridad y educación en el borrador o sugiere confirmarlo.
{2}
4. FORMATO DE SALIDA:
   - Devuelve ÚNICAMENTE el cuerpo del correo de respuesta listo para insertar en Microsoft Outlook.
   - NO incluyas líneas de ""Asunto:"", ""Para:"", ni encabezados técnicos.
   - NO incluyas explicaciones meta como ""Aquí tienes el borrador:"" ni bloques de código markdown.
   - NO repitas el historial citado del correo ni añadas una firma corporativa completa si Outlook ya añade la suya (puedes cerrar con una despedida breve y natural).
   - Responde en el mismo idioma que el correo recibido (español por defecto).
{3}",
                identityNote,
                FormatToolList(mcpTools),
                saveRule,
                customNotes).Trim();
        }

        private static string BuildReviseSystemPrompt(
            AppConfig config,
            List<McpToolDefinition> mcpTools,
            bool saveToMcp)
        {
            string saveStep = saveToMcp
                ? @"1. PASO OBLIGATORIO — GUARDAR APRENDIZAJE EN EL MCP:
   El usuario acaba de corregir el borrador. Antes de reescribir la respuesta, identifica el dato actualizado, regla, criterio, tono o lección que se desprende de su corrección y GUÁRDALO AUTOMÁTICAMENTE en el MCP usando la herramienta de guardado/actualización correspondiente para que futuras respuestas ya apliquen este conocimiento."
                : "1. En esta revisión el usuario ha desactivado el guardado automático en el MCP; NO modifiques la base de conocimiento del MCP salvo que sea imprescindible consultar datos.";

            string customNotes = !string.IsNullOrWhiteSpace(config.CustomInstructions)
                ? ("\nINSTRUCCIONES PERSONALIZADAS DEL EQUIPO:\n" + config.CustomInstructions.Trim() + "\n")
                : "";

            return string.Format(
@"Eres el asistente inteligente de correo electrónico del equipo. Tu tarea es corregir y reescribir un borrador existente siguiendo las indicaciones exactas del usuario.

HERRAMIENTAS MCP DISPONIBLES:
{0}

REGLAS DE OBLIGADO CUMPLIMIENTO:
{1}
2. Si la corrección requiere verificar algún dato adicional en el MCP, consulta primero las herramientas pertinentes.
3. Reescribe el borrador completo incorporando todas las correcciones solicitadas, manteniendo coherencia con el hilo original (si lo hay) y el resto del texto que siga siendo válido.
4. FORMATO DE SALIDA:
   - Devuelve ÚNICAMENTE el texto final del cuerpo del correo corregido.
   - NO incluyas ""Asunto:"", explicaciones previas (""He guardado la corrección y aquí tienes...""), ni bloques markdown.
   - Responde en el mismo idioma que el borrador/correo.
{2}",
                FormatToolList(mcpTools),
                saveStep,
                customNotes).Trim();
        }

        public static async Task<AgentResult> GenerateEmailReplyAsync(
            AppConfig config,
            EmailThreadContext threadContext,
            string extraInstruction,
            string modelOverride,
            Action<string, List<McpLogEntry>> onProgress)
        {
            List<McpLogEntry> mcpLog = new List<McpLogEntry>();

            using (McpClient mcpClient = new McpClient(
                config.McpUrl,
                config.McpAuthType,
                config.McpAuthHeader,
                config.McpAuthToken))
            {
                AgentResult result = null;
                Exception capturedEx = null;
                try
                {
                    if (onProgress != null) onProgress("Conectando con el servidor MCP...", mcpLog);
                    await mcpClient.InitializeAsync().ConfigureAwait(false);

                    if (onProgress != null) onProgress("Descubriendo herramientas MCP...", mcpLog);
                    List<McpToolDefinition> mcpTools = await mcpClient.ListToolsAsync().ConfigureAwait(false);

                    string systemPrompt = BuildReplySystemPrompt(config, threadContext, mcpTools);
                    string extraBlock = !string.IsNullOrWhiteSpace(extraInstruction)
                        ? ("\n\nINSTRUCCIÓN ADICIONAL DEL USUARIO PARA ESTA RESPUESTA:\n" + extraInstruction.Trim())
                        : "";

                    string kind = threadContext.ThreadCount > 1 ? "hilo de correo" : "correo";
                    string userPrompt = string.Format(
                        "Analiza el siguiente {0}, consulta el MCP para obtener todo el contexto/conocimiento relevante (y guarda datos nuevos útiles si procede) y redacta el borrador de respuesta.\n\n{1}{2}",
                        kind,
                        threadContext.FormattedThread,
                        extraBlock);

                    string rawDraft = await LlmProviders.RunAgentLoopAsync(
                        config,
                        modelOverride,
                        systemPrompt,
                        userPrompt,
                        mcpTools,
                        async delegate(string toolName, Dictionary<string, object> args)
                        {
                            McpToolCallResult res;
                            try
                            {
                                res = await mcpClient.CallToolAsync(toolName, args).ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                res = new McpToolCallResult
                                {
                                    Text = "Error al ejecutar la herramienta " + toolName + ": " + ex.Message,
                                    IsError = true
                                };
                            }

                            McpLogEntry logItem = new McpLogEntry
                            {
                                Tool = toolName,
                                ResultPreview = res.Text.Length > 320 ? res.Text.Substring(0, 320) : res.Text,
                                IsError = res.IsError,
                                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                            };
                            mcpLog.Add(logItem);
                            if (onProgress != null) onProgress("MCP ejecutó: " + toolName, mcpLog);
                            return res;
                        },
                        delegate(string stage)
                        {
                            if (onProgress != null) onProgress(stage, mcpLog);
                        }).ConfigureAwait(false);

                    result = new AgentResult();
                    result.Draft = SanitizeDraftOutput(rawDraft);
                    result.McpLog = mcpLog;
                    result.Provider = config.Provider;
                    result.Model = !string.IsNullOrWhiteSpace(modelOverride) ? modelOverride.Trim() : config.GetActiveModel();
                    result.ToolsAvailableCount = mcpTools.Count;
                }
                catch (Exception ex)
                {
                    capturedEx = ex;
                }

                await mcpClient.CloseAsync().ConfigureAwait(false);
                if (capturedEx != null)
                {
                    ExceptionDispatchInfo.Capture(capturedEx).Throw();
                }
                return result;
            }
        }

        public static async Task<AgentResult> ReviseEmailReplyAsync(
            AppConfig config,
            string formattedThread,
            string composeSubject,
            string composeTo,
            string currentDraft,
            string correction,
            bool saveToMcp,
            List<RevisionHistoryEntry> previousHistory,
            string modelOverride,
            Action<string, List<McpLogEntry>> onProgress)
        {
            List<McpLogEntry> mcpLog = new List<McpLogEntry>();

            using (McpClient mcpClient = new McpClient(
                config.McpUrl,
                config.McpAuthType,
                config.McpAuthHeader,
                config.McpAuthToken))
            {
                AgentResult result = null;
                Exception capturedEx = null;
                try
                {
                    if (onProgress != null) onProgress("Conectando con el servidor MCP...", mcpLog);
                    await mcpClient.InitializeAsync().ConfigureAwait(false);

                    if (onProgress != null) onProgress("Descubriendo herramientas MCP...", mcpLog);
                    List<McpToolDefinition> mcpTools = await mcpClient.ListToolsAsync().ConfigureAwait(false);

                    string systemPrompt = BuildReviseSystemPrompt(config, mcpTools, saveToMcp);

                    StringBuilder historySb = new StringBuilder();
                    if (previousHistory != null && previousHistory.Count > 0)
                    {
                        historySb.Append("\nHISTORIAL DE CORRECCIONES PREVIAS EN ESTE BORRADOR:\n");
                        for (int i = 0; i < previousHistory.Count; i++)
                        {
                            historySb.Append(i + 1).Append(". \"").Append(previousHistory[i].Correction).Append("\"\n");
                        }
                    }

                    string threadSection = !string.IsNullOrWhiteSpace(formattedThread)
                        ? ("CONTEXTO DEL CORREO / HILO ORIGINAL:\n" + formattedThread)
                        : string.Format("METADATOS DEL CORREO EN REDACCIÓN:\nAsunto: {0}\nPara: {1}",
                            string.IsNullOrWhiteSpace(composeSubject) ? "(Sin asunto)" : composeSubject,
                            composeTo ?? "");

                    string reminder = saveToMcp
                        ? "Recuerda: primero guarda en el MCP el conocimiento o regla derivada de esta corrección, y después devuelve el borrador reescrito."
                        : "Reescribe el borrador aplicando la corrección.";

                    string userPrompt = string.Format(
@"{0}
{1}
BORRADOR ACTUAL EN LA VENTANA DE REDACCIÓN:
""""""
{2}
""""""

CORRECCIÓN / INSTRUCCIÓN DEL USUARIO:
""""""
{3}
""""""

{4}",
                        threadSection,
                        historySb.ToString(),
                        string.IsNullOrWhiteSpace(currentDraft) ? "(Borrador vacío)" : currentDraft,
                        correction,
                        reminder);

                    string rawDraft = await LlmProviders.RunAgentLoopAsync(
                        config,
                        modelOverride,
                        systemPrompt,
                        userPrompt,
                        mcpTools,
                        async delegate(string toolName, Dictionary<string, object> args)
                        {
                            McpToolCallResult res;
                            try
                            {
                                res = await mcpClient.CallToolAsync(toolName, args).ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                res = new McpToolCallResult
                                {
                                    Text = "Error al ejecutar la herramienta " + toolName + ": " + ex.Message,
                                    IsError = true
                                };
                            }

                            McpLogEntry logItem = new McpLogEntry
                            {
                                Tool = toolName,
                                ResultPreview = res.Text.Length > 320 ? res.Text.Substring(0, 320) : res.Text,
                                IsError = res.IsError,
                                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                            };
                            mcpLog.Add(logItem);
                            if (onProgress != null) onProgress("MCP ejecutó: " + toolName, mcpLog);
                            return res;
                        },
                        delegate(string stage)
                        {
                            if (onProgress != null) onProgress(stage, mcpLog);
                        }).ConfigureAwait(false);

                    result = new AgentResult();
                    result.Draft = SanitizeDraftOutput(rawDraft);
                    result.McpLog = mcpLog;
                    result.Provider = config.Provider;
                    result.Model = !string.IsNullOrWhiteSpace(modelOverride) ? modelOverride.Trim() : config.GetActiveModel();
                    result.ToolsAvailableCount = mcpTools.Count;
                }
                catch (Exception ex)
                {
                    capturedEx = ex;
                }

                await mcpClient.CloseAsync().ConfigureAwait(false);
                if (capturedEx != null)
                {
                    ExceptionDispatchInfo.Capture(capturedEx).Throw();
                }
                return result;
            }
        }
    }
}
