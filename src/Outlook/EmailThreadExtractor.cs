using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using InfoalMcpAi.Core;

namespace InfoalMcpAi.Outlook
{
    internal sealed class ThreadMessageItem
    {
        public string EntryId;
        public bool IsCurrent;
        public string Author;
        public string To;
        public string Cc;
        public DateTime ReceivedTime;
        public string Subject;
        public string BodyText;
    }

    public static class EmailThreadExtractor
    {
        private const int OlMailClass = 43;
        private const int MaxSingleBodyChars = 6000;
        private const int MaxTotalThreadChars = 24000;
        private const int MaxThreadMessages = 10;

        public static List<string> GetMyIdentities(dynamic outlookApp)
        {
            List<string> identities = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                dynamic session = outlookApp.Session;
                dynamic accounts = session.Accounts;
                int count = (int)accounts.Count;
                for (int i = 1; i <= count; i++)
                {
                    try
                    {
                        dynamic acc = accounts[i];
                        string smtp = SafeString(acc.SmtpAddress);
                        string disp = SafeString(acc.DisplayName);
                        string label = (!string.IsNullOrWhiteSpace(disp) && !string.Equals(disp, smtp, StringComparison.OrdinalIgnoreCase))
                            ? string.Format("{0} <{1}>", disp, smtp)
                            : smtp;
                        if (!string.IsNullOrWhiteSpace(label) && seen.Add(label))
                        {
                            identities.Add(label);
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return identities;
        }

        public static EmailThreadContext ExtractThreadContext(dynamic outlookApp, dynamic mailItem, bool includeThread)
        {
            EmailThreadContext ctx = new EmailThreadContext();
            ctx.MyIdentities = GetMyIdentities(outlookApp);

            string currentEntryId = SafeEntryId(mailItem);
            ctx.EntryId = currentEntryId;
            ctx.Subject = SafeSubject(mailItem);
            ctx.Author = FormatAuthor(mailItem);
            ctx.Recipients = SafeRecipientsTo(mailItem);

            Dictionary<string, ThreadMessageItem> collected = new Dictionary<string, ThreadMessageItem>(StringComparer.OrdinalIgnoreCase);
            ThreadMessageItem currentMsg = BuildThreadMessage(mailItem, true);
            collected[currentEntryId.Length > 0 ? currentEntryId : "current"] = currentMsg;

            if (includeThread)
            {
                TryCollectFromConversation(mailItem, currentEntryId, collected);
                if (collected.Count < 2)
                {
                    TryCollectFromFolderTopic(mailItem, currentEntryId, collected);
                }
            }

            List<ThreadMessageItem> sorted = new List<ThreadMessageItem>(collected.Values);
            sorted.Sort(delegate(ThreadMessageItem a, ThreadMessageItem b)
            {
                return a.ReceivedTime.CompareTo(b.ReceivedTime);
            });

            if (sorted.Count > MaxThreadMessages)
            {
                sorted = sorted.GetRange(sorted.Count - MaxThreadMessages, MaxThreadMessages);
                bool hasCurrent = false;
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].IsCurrent)
                    {
                        hasCurrent = true;
                        break;
                    }
                }
                if (!hasCurrent)
                {
                    sorted[sorted.Count - 1] = currentMsg;
                }
            }

            int remainingBudget = MaxTotalThreadChars;
            string[] blocks = new string[sorted.Count];

            for (int i = sorted.Count - 1; i >= 0; i--)
            {
                ThreadMessageItem m = sorted[i];
                string tag = m.IsCurrent ? " [MENSAJE ACTUAL AL QUE RESPONDEMOS]" : "";
                StringBuilder head = new StringBuilder();
                head.AppendFormat("--- Mensaje {0} de {1}{2} ---\n", i + 1, sorted.Count, tag);
                head.Append("De: ").Append(m.Author).Append("\n");
                head.Append("Para: ").Append(m.To).Append("\n");
                if (!string.IsNullOrWhiteSpace(m.Cc))
                {
                    head.Append("CC: ").Append(m.Cc).Append("\n");
                }
                if (m.ReceivedTime != DateTime.MinValue)
                {
                    head.Append("Fecha: ").Append(m.ReceivedTime.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n");
                }
                head.Append("Asunto: ").Append(m.Subject);

                string body = m.BodyText ?? "";
                int available = Math.Max(400, remainingBudget - head.Length - 20);
                if (body.Length > available)
                {
                    body = body.Substring(0, available) + "\n[... mensaje antiguo resumido por límite ...]";
                }
                string fullBlock = head.ToString() + "\n\n" + body;
                remainingBudget = Math.Max(0, remainingBudget - fullBlock.Length);
                blocks[i] = fullBlock;
            }

            ctx.ThreadCount = sorted.Count;
            ctx.FormattedThread = string.Join("\n\n", blocks);
            return ctx;
        }

        private static void TryCollectFromConversation(
            dynamic mailItem,
            string currentEntryId,
            Dictionary<string, ThreadMessageItem> collected)
        {
            try
            {
                dynamic conv = mailItem.GetConversation();
                if (conv == null)
                {
                    return;
                }
                dynamic roots = conv.GetRootItems();
                if (roots == null)
                {
                    return;
                }
                int count = (int)roots.Count;
                for (int i = 1; i <= count && collected.Count < 16; i++)
                {
                    WalkConversationNode(conv, roots[i], currentEntryId, collected, 0);
                }
            }
            catch
            {
                // Algunos almacenes IMAP sin indexación de conversaciones devuelven null o excepción
            }
        }

        private static void WalkConversationNode(
            dynamic conv,
            dynamic node,
            string currentEntryId,
            Dictionary<string, ThreadMessageItem> collected,
            int depth)
        {
            if (node == null || depth > 12 || collected.Count >= 16)
            {
                return;
            }
            try
            {
                if ((int)node.Class == OlMailClass)
                {
                    string eid = SafeEntryId(node);
                    if (!string.IsNullOrEmpty(eid) && !collected.ContainsKey(eid))
                    {
                        bool isCur = string.Equals(eid, currentEntryId, StringComparison.OrdinalIgnoreCase);
                        collected[eid] = BuildThreadMessage(node, isCur);
                    }
                }
            }
            catch
            {
            }

            try
            {
                dynamic children = conv.GetChildren(node);
                if (children != null)
                {
                    int childCount = (int)children.Count;
                    for (int i = 1; i <= childCount && collected.Count < 16; i++)
                    {
                        WalkConversationNode(conv, children[i], currentEntryId, collected, depth + 1);
                    }
                }
            }
            catch
            {
            }
        }

        private static void TryCollectFromFolderTopic(
            dynamic mailItem,
            string currentEntryId,
            Dictionary<string, ThreadMessageItem> collected)
        {
            try
            {
                string baseTopic = StripSubjectPrefixes(SafeSubject(mailItem));
                if (string.IsNullOrWhiteSpace(baseTopic))
                {
                    return;
                }

                dynamic folder = mailItem.Parent;
                if (folder == null)
                {
                    return;
                }
                dynamic items = folder.Items;
                if (items == null)
                {
                    return;
                }

                int total = (int)items.Count;
                // Revisar hasta los 80 mensajes más recientes de la carpeta para evitar lentitud en buzones IMAP grandes
                int inspected = 0;
                for (int i = total; i >= 1 && inspected < 80 && collected.Count < MaxThreadMessages; i--)
                {
                    inspected++;
                    try
                    {
                        dynamic candidate = items[i];
                        if (candidate != null && (int)candidate.Class == OlMailClass)
                        {
                            string candTopic = StripSubjectPrefixes(SafeSubject(candidate));
                            if (string.Equals(candTopic, baseTopic, StringComparison.OrdinalIgnoreCase))
                            {
                                string eid = SafeEntryId(candidate);
                                if (!string.IsNullOrEmpty(eid) && !collected.ContainsKey(eid))
                                {
                                    collected[eid] = BuildThreadMessage(candidate, string.Equals(eid, currentEntryId, StringComparison.OrdinalIgnoreCase));
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        private static ThreadMessageItem BuildThreadMessage(dynamic mail, bool isCurrent)
        {
            ThreadMessageItem item = new ThreadMessageItem();
            item.EntryId = SafeEntryId(mail);
            item.IsCurrent = isCurrent;
            item.Author = FormatAuthor(mail);
            item.To = SafeRecipientsTo(mail);
            item.Cc = SafeRecipientsCc(mail);
            item.ReceivedTime = SafeReceivedTime(mail);
            item.Subject = SafeSubject(mail);

            string rawBody = "";
            try
            {
                rawBody = SafeString(mail.Body);
            }
            catch
            {
            }
            rawBody = NormalizePlainText(rawBody);
            if (rawBody.Length > MaxSingleBodyChars)
            {
                rawBody = rawBody.Substring(0, MaxSingleBodyChars) + "\n[... contenido recortado por longitud ...]";
            }
            item.BodyText = rawBody.Length > 0 ? rawBody : "(Correo sin contenido textual)";
            return item;
        }

        private static string NormalizePlainText(string input)
        {
            string s = (input ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            s = Regex.Replace(s, @"[ \t]+\n", "\n");
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }

        public static string StripSubjectPrefixes(string subject)
        {
            return Regex.Replace(subject ?? "", @"^(\s*(re|rv|fw|fwd|aw|wg)\s*:\s*)+", "", RegexOptions.IgnoreCase).Trim();
        }

        private static string SafeEntryId(dynamic mail)
        {
            try { return SafeString(mail.EntryID); } catch { return ""; }
        }

        public static string SafeSubject(dynamic mail)
        {
            try
            {
                string s = SafeString(mail.Subject);
                return string.IsNullOrWhiteSpace(s) ? "(Sin asunto)" : s;
            }
            catch
            {
                return "(Sin asunto)";
            }
        }

        public static string FormatAuthor(dynamic mail)
        {
            string name = "";
            string addr = "";
            try { name = SafeString(mail.SenderName); } catch { }
            try
            {
                string emailType = SafeString(mail.SenderEmailType);
                if (string.Equals(emailType, "EX", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        dynamic exUser = mail.Sender.GetExchangeUser();
                        if (exUser != null)
                        {
                            addr = SafeString(exUser.PrimarySmtpAddress);
                        }
                    }
                    catch
                    {
                    }
                }
                if (string.IsNullOrWhiteSpace(addr))
                {
                    addr = SafeString(mail.SenderEmailAddress);
                }
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(addr) &&
                !string.Equals(name, addr, StringComparison.OrdinalIgnoreCase))
            {
                return string.Format("{0} <{1}>", name, addr);
            }
            if (!string.IsNullOrWhiteSpace(addr)) return addr;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return "(Remitente desconocido)";
        }

        public static string SafeRecipientsTo(dynamic mail)
        {
            try { return SafeString(mail.To); } catch { return ""; }
        }

        private static string SafeRecipientsCc(dynamic mail)
        {
            try { return SafeString(mail.CC); } catch { return ""; }
        }

        private static DateTime SafeReceivedTime(dynamic mail)
        {
            try { return (DateTime)mail.ReceivedTime; } catch { return DateTime.MinValue; }
        }

        private static string SafeString(object val)
        {
            return val == null ? "" : Convert.ToString(val).Trim();
        }
    }
}
