using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InfoalMcpAi.Core;
using InfoalMcpAi.Installation;

namespace InfoalMcpAi.Outlook
{
    public sealed class ComposeSessionData
    {
        public string SessionId { get; set; }
        public string Subject { get; set; }
        public string Author { get; set; }
        public string FormattedThread { get; set; }
        public string OriginalPlainSuffix { get; set; }
        public List<McpLogEntry> McpLog { get; set; }
        public List<RevisionHistoryEntry> History { get; set; }
        public long UpdatedAt { get; set; }

        public ComposeSessionData()
        {
            SessionId = "";
            Subject = "";
            Author = "";
            FormattedThread = "";
            OriginalPlainSuffix = null;
            McpLog = new List<McpLogEntry>();
            History = new List<RevisionHistoryEntry>();
        }
    }

    public static class SessionStore
    {
        private const int MaxSessions = 30;
        private static readonly object SyncLock = new object();

        private static string GetSessionsFilePath()
        {
            return Path.Combine(RegistryInstaller.GetAppBaseDir(), "sessions.json");
        }

        public static ComposeSessionData GetSession(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return null;
            }

            lock (SyncLock)
            {
                Dictionary<string, ComposeSessionData> all = LoadAllUnsafe();
                ComposeSessionData found;
                if (all.TryGetValue(sessionId, out found))
                {
                    return found;
                }
                return null;
            }
        }

        public static void SaveSession(ComposeSessionData session)
        {
            if (session == null || string.IsNullOrWhiteSpace(session.SessionId))
            {
                return;
            }

            lock (SyncLock)
            {
                Dictionary<string, ComposeSessionData> all = LoadAllUnsafe();
                session.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                all[session.SessionId] = session;

                if (all.Count > MaxSessions)
                {
                    List<ComposeSessionData> list = new List<ComposeSessionData>(all.Values);
                    list.Sort(delegate(ComposeSessionData a, ComposeSessionData b)
                    {
                        return b.UpdatedAt.CompareTo(a.UpdatedAt);
                    });
                    all.Clear();
                    for (int i = 0; i < MaxSessions && i < list.Count; i++)
                    {
                        all[list[i].SessionId] = list[i];
                    }
                }

                SaveAllUnsafe(all);
            }
        }

        private static Dictionary<string, ComposeSessionData> LoadAllUnsafe()
        {
            Dictionary<string, ComposeSessionData> map =
                new Dictionary<string, ComposeSessionData>(StringComparer.Ordinal);
            string path = GetSessionsFilePath();
            if (!File.Exists(path))
            {
                return map;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                Dictionary<string, object> root = JsonHelper.ParseObject(json);
                if (root == null)
                {
                    return map;
                }

                foreach (KeyValuePair<string, object> kv in root)
                {
                    Dictionary<string, object> item = JsonHelper.AsDict(kv.Value);
                    if (item == null)
                    {
                        continue;
                    }

                    ComposeSessionData s = new ComposeSessionData();
                    s.SessionId = kv.Key;
                    s.Subject = JsonHelper.GetString(item, "subject", "");
                    s.Author = JsonHelper.GetString(item, "author", "");
                    s.FormattedThread = JsonHelper.GetString(item, "formattedThread", "");
                    object suffixObj;
                    if (item.TryGetValue("originalPlainSuffix", out suffixObj) && suffixObj != null)
                    {
                        s.OriginalPlainSuffix = Convert.ToString(suffixObj);
                    }
                    long updated = 0;
                    object updObj;
                    if (item.TryGetValue("updatedAt", out updObj) && updObj != null)
                    {
                        long.TryParse(Convert.ToString(updObj), out updated);
                    }
                    s.UpdatedAt = updated;

                    if (item.ContainsKey("mcpLog"))
                    {
                        List<object> rawLog = JsonHelper.AsList(item["mcpLog"]);
                        if (rawLog != null)
                        {
                            for (int i = 0; i < rawLog.Count; i++)
                            {
                                Dictionary<string, object> l = JsonHelper.AsDict(rawLog[i]);
                                if (l != null)
                                {
                                    s.McpLog.Add(new McpLogEntry
                                    {
                                        Tool = JsonHelper.GetString(l, "tool", ""),
                                        ResultPreview = JsonHelper.GetString(l, "resultPreview", ""),
                                        IsError = JsonHelper.GetBool(l, "isError", false)
                                    });
                                }
                            }
                        }
                    }

                    if (item.ContainsKey("history"))
                    {
                        List<object> rawHist = JsonHelper.AsList(item["history"]);
                        if (rawHist != null)
                        {
                            for (int i = 0; i < rawHist.Count; i++)
                            {
                                Dictionary<string, object> h = JsonHelper.AsDict(rawHist[i]);
                                if (h != null)
                                {
                                    s.History.Add(new RevisionHistoryEntry
                                    {
                                        Correction = JsonHelper.GetString(h, "correction", ""),
                                        SavedToMcp = JsonHelper.GetBool(h, "savedToMcp", true)
                                    });
                                }
                            }
                        }
                    }

                    map[kv.Key] = s;
                }
            }
            catch
            {
            }

            return map;
        }

        private static void SaveAllUnsafe(Dictionary<string, ComposeSessionData> all)
        {
            try
            {
                Dictionary<string, object> root = new Dictionary<string, object>();
                foreach (KeyValuePair<string, ComposeSessionData> kv in all)
                {
                    ComposeSessionData s = kv.Value;
                    List<Dictionary<string, object>> logList = new List<Dictionary<string, object>>();
                    for (int i = 0; i < s.McpLog.Count; i++)
                    {
                        logList.Add(new Dictionary<string, object>
                        {
                            { "tool", s.McpLog[i].Tool },
                            { "resultPreview", s.McpLog[i].ResultPreview },
                            { "isError", s.McpLog[i].IsError }
                        });
                    }

                    List<Dictionary<string, object>> histList = new List<Dictionary<string, object>>();
                    for (int i = 0; i < s.History.Count; i++)
                    {
                        histList.Add(new Dictionary<string, object>
                        {
                            { "correction", s.History[i].Correction },
                            { "savedToMcp", s.History[i].SavedToMcp }
                        });
                    }

                    Dictionary<string, object> item = new Dictionary<string, object>
                    {
                        { "subject", s.Subject },
                        { "author", s.Author },
                        { "formattedThread", s.FormattedThread },
                        { "originalPlainSuffix", s.OriginalPlainSuffix },
                        { "mcpLog", logList },
                        { "history", histList },
                        { "updatedAt", s.UpdatedAt }
                    };
                    root[kv.Key] = item;
                }

                string path = GetSessionsFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(path, JsonHelper.Stringify(root, true), Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
