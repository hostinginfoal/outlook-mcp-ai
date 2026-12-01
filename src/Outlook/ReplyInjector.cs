using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace InfoalMcpAi.Outlook
{
    public static class ReplyInjector
    {
        public const string SessionUserPropName = "InfoalMcpSessionId";
        private const int OlFormatPlain = 1;
        private const int OlTextUserProperty = 1; // olText

        private static readonly Regex WrapperOpenRegex = new Regex(
            @"<div\b[^>]*\bid\s*=\s*[""']?infoal-ai-reply[""']?[^>]*>",
            RegexOptions.IgnoreCase);

        private static readonly Regex DivTagTokenRegex = new Regex(
            @"<(/?)div\b[^>]*>",
            RegexOptions.IgnoreCase);

        private static readonly Regex WordSectionOpenRegex = new Regex(
            @"<div\b[^>]*\bclass\s*=\s*[""']?WordSection1[""']?[^>]*>",
            RegexOptions.IgnoreCase);

        private static readonly Regex BodyOpenRegex = new Regex(
            @"<body\b[^>]*>",
            RegexOptions.IgnoreCase);

        public static string ReplyTextToHtml(string plainText)
        {
            string normalized = (plainText ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            if (normalized.Length == 0)
            {
                return "<p style=\"margin:0 0 10pt 0;font-family:Calibri,Arial,sans-serif;font-size:11pt;\">&nbsp;</p>";
            }

            string[] paragraphs = Regex.Split(normalized, @"\n{2,}");
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < paragraphs.Length; i++)
            {
                string[] lines = paragraphs[i].Split('\n');
                StringBuilder lineSb = new StringBuilder();
                for (int j = 0; j < lines.Length; j++)
                {
                    if (j > 0)
                    {
                        lineSb.Append("<br>");
                    }
                    lineSb.Append(WebUtility.HtmlEncode(lines[j]));
                }
                sb.Append("<p style=\"margin:0 0 10pt 0;font-family:Calibri,Arial,sans-serif;font-size:11pt;\">")
                  .Append(lineSb.ToString())
                  .Append("</p>");
            }
            return sb.ToString();
        }

        public static string InjectReplyIntoHtml(string existingHtml, string replyText)
        {
            string html = string.IsNullOrWhiteSpace(existingHtml)
                ? "<html><body></body></html>"
                : existingHtml;

            string innerHtml = ReplyTextToHtml(replyText);
            string wrapped = "<div id=\"infoal-ai-reply\" data-infoal-ai-reply=\"true\">" + innerHtml + "</div>";

            int existingStart;
            int existingEnd;
            if (TryFindWrapperSpan(html, out existingStart, out existingEnd))
            {
                return html.Substring(0, existingStart) + wrapped + html.Substring(existingEnd);
            }

            string withSpacer = wrapped + "<p style=\"margin:0;\">&nbsp;</p>";

            Match wsMatch = WordSectionOpenRegex.Match(html);
            if (wsMatch.Success)
            {
                int insertPos = wsMatch.Index + wsMatch.Length;
                return html.Substring(0, insertPos) + withSpacer + html.Substring(insertPos);
            }

            Match bodyMatch = BodyOpenRegex.Match(html);
            if (bodyMatch.Success)
            {
                int insertPos = bodyMatch.Index + bodyMatch.Length;
                return html.Substring(0, insertPos) + withSpacer + html.Substring(insertPos);
            }

            return withSpacer + html;
        }

        private static bool TryFindWrapperSpan(string html, out int startIdx, out int endIdx)
        {
            startIdx = -1;
            endIdx = -1;
            if (string.IsNullOrEmpty(html))
            {
                return false;
            }

            Match open = WrapperOpenRegex.Match(html);
            if (!open.Success)
            {
                return false;
            }

            startIdx = open.Index;
            int depth = 0;
            MatchCollection tokens = DivTagTokenRegex.Matches(html, open.Index);
            for (int i = 0; i < tokens.Count; i++)
            {
                Match t = tokens[i];
                bool isClosing = t.Groups[1].Value == "/";
                if (!isClosing)
                {
                    depth++;
                }
                else
                {
                    depth--;
                    if (depth == 0)
                    {
                        endIdx = t.Index + t.Length;
                        return true;
                    }
                }
            }
            return false;
        }

        public static string ExtractCurrentDraftFromHtml(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return "";
            }

            int startIdx;
            int endIdx;
            if (TryFindWrapperSpan(html, out startIdx, out endIdx))
            {
                string wrapperFragment = html.Substring(startIdx, endIdx - startIdx);
                return HtmlToPlainText(wrapperFragment);
            }

            // Si no existe nuestro wrapper (correo redactado a mano), cortar antes de la cita o firma de Outlook
            string bodyPart = html;
            Match bodyOpen = BodyOpenRegex.Match(bodyPart);
            if (bodyOpen.Success)
            {
                bodyPart = bodyPart.Substring(bodyOpen.Index + bodyOpen.Length);
            }

            string[] quoteMarkers = new string[]
            {
                @"<div\b[^>]*\bid\s*=\s*[""']?divRplyFwdMsg[""']?",
                @"<div\b[^>]*border-top\s*:\s*solid",
                @"<blockquote\b",
                @"<div\b[^>]*\bid\s*=\s*[""']?Signature[""']?",
                @"<a\b[^>]*\bname\s*=\s*[""']?_MailAutoSig[""']?"
            };

            int earliestCut = bodyPart.Length;
            for (int i = 0; i < quoteMarkers.Length; i++)
            {
                Match m = Regex.Match(bodyPart, quoteMarkers[i], RegexOptions.IgnoreCase);
                if (m.Success && m.Index < earliestCut)
                {
                    earliestCut = m.Index;
                }
            }

            return HtmlToPlainText(bodyPart.Substring(0, earliestCut));
        }

        public static string HtmlToPlainText(string htmlFragment)
        {
            if (string.IsNullOrWhiteSpace(htmlFragment))
            {
                return "";
            }
            string s = Regex.Replace(htmlFragment, @"<style[\s\S]*?</style>", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<script[\s\S]*?</script>", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"</(p|div|li|tr|h[1-6]|blockquote)>", "\n\n", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<[^>]+>", "");
            s = WebUtility.HtmlDecode(s);
            s = s.Replace('\u00A0', ' ').Replace("\r\n", "\n").Replace("\r", "\n");
            s = Regex.Replace(s, @"[ \t]+\n", "\n");
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }

        public static string InjectReplyIntoPlainText(string existingPlain, string replyText, string savedOriginalSuffix, out string usedSuffix)
        {
            string cleanReply = (replyText ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n").Trim();
            usedSuffix = savedOriginalSuffix != null ? savedOriginalSuffix : (existingPlain ?? "").TrimStart();
            if (usedSuffix.Length == 0)
            {
                return cleanReply;
            }
            return cleanReply + "\r\n\r\n" + usedSuffix;
        }

        public static string ExtractCurrentDraftFromPlainText(string fullPlain, string savedOriginalSuffix)
        {
            string full = fullPlain ?? "";
            if (!string.IsNullOrEmpty(savedOriginalSuffix) && full.EndsWith(savedOriginalSuffix, StringComparison.Ordinal))
            {
                return full.Substring(0, full.Length - savedOriginalSuffix.Length).Trim();
            }
            return full.Trim();
        }

        public static string GetOrCreateMailSessionId(dynamic mailItem, bool createIfMissing)
        {
            try
            {
                dynamic props = mailItem.UserProperties;
                if (props != null)
                {
                    dynamic existing = props.Find(SessionUserPropName);
                    if (existing != null)
                    {
                        string val = Convert.ToString(existing.Value);
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            return val.Trim();
                        }
                    }
                    if (createIfMissing)
                    {
                        string newId = Guid.NewGuid().ToString("N");
                        dynamic prop = props.Add(SessionUserPropName, OlTextUserProperty, false, 1);
                        prop.Value = newId;
                        return newId;
                    }
                }
            }
            catch
            {
            }
            return createIfMissing ? Guid.NewGuid().ToString("N") : "";
        }

        public static void CreateAndDisplayReplyDraft(
            dynamic sourceMail,
            bool replyToAll,
            string draftText,
            out string sessionId,
            out string originalPlainSuffix)
        {
            dynamic replyMail = replyToAll ? sourceMail.ReplyAll() : sourceMail.Reply();

            // Acceder a GetInspector fuerza a Outlook a cargar primero la firma del usuario y el mensaje citado
            try
            {
                object inspectorTrigger = replyMail.GetInspector;
            }
            catch
            {
            }

            sessionId = GetOrCreateMailSessionId(replyMail, true);
            originalPlainSuffix = null;

            int bodyFormat = 2;
            try
            {
                bodyFormat = (int)replyMail.BodyFormat;
            }
            catch
            {
            }

            if (bodyFormat == OlFormatPlain)
            {
                string currentPlain = "";
                try { currentPlain = Convert.ToString(replyMail.Body); } catch { }
                string suffix;
                replyMail.Body = InjectReplyIntoPlainText(currentPlain, draftText, null, out suffix);
                originalPlainSuffix = suffix;
            }
            else
            {
                string currentHtml = "";
                try { currentHtml = Convert.ToString(replyMail.HTMLBody); } catch { }
                replyMail.HTMLBody = InjectReplyIntoHtml(currentHtml, draftText);
            }

            replyMail.Display(false);
        }

        public static string ExtractCurrentDraftFromMail(dynamic composeMail, string savedOriginalSuffix)
        {
            int bodyFormat = 2;
            try { bodyFormat = (int)composeMail.BodyFormat; } catch { }

            if (bodyFormat == OlFormatPlain)
            {
                string plain = "";
                try { plain = Convert.ToString(composeMail.Body); } catch { }
                return ExtractCurrentDraftFromPlainText(plain, savedOriginalSuffix);
            }

            string html = "";
            try { html = Convert.ToString(composeMail.HTMLBody); } catch { }
            return ExtractCurrentDraftFromHtml(html);
        }

        public static void UpdateExistingComposeDraft(
            dynamic composeMail,
            string newDraftText,
            string savedOriginalSuffix,
            out string updatedSuffix)
        {
            int bodyFormat = 2;
            try { bodyFormat = (int)composeMail.BodyFormat; } catch { }

            if (bodyFormat == OlFormatPlain)
            {
                string currentPlain = "";
                try { currentPlain = Convert.ToString(composeMail.Body); } catch { }
                replyPlainUpdate(composeMail, currentPlain, newDraftText, savedOriginalSuffix, out updatedSuffix);
                return;
            }

            updatedSuffix = null;
            string currentHtml = "";
            try { currentHtml = Convert.ToString(composeMail.HTMLBody); } catch { }
            composeMail.HTMLBody = InjectReplyIntoHtml(currentHtml, newDraftText);
        }

        private static void replyPlainUpdate(
            dynamic composeMail,
            string currentPlain,
            string newDraftText,
            string savedOriginalSuffix,
            out string updatedSuffix)
        {
            composeMail.Body = InjectReplyIntoPlainText(currentPlain, newDraftText, savedOriginalSuffix, out updatedSuffix);
        }
    }
}
