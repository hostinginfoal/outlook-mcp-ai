using System;
using System.Net;
using System.Reflection;

[assembly: AssemblyTitle("Infoal MCP AI for Outlook")]
[assembly: AssemblyDescription("Asistente de correo con IA (Claude, Gemini, OpenAI) conectado a tu servidor MCP.")]
[assembly: AssemblyCompany("Infoal")]
[assembly: AssemblyProduct("Infoal MCP AI")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace InfoalMcpAi
{
    public static class BuildInfo
    {
        public const string Version = "1.0.0";
        public const string AssemblyVersionFourPart = "1.0.0.0";
        public const string AddInGuid = "D7E91A44-8C3A-4F62-9E51-7B2C84D10F93";
        public const string ProgId = "InfoalMcpAi.Connect";
        public const string FriendlyName = "Infoal MCP AI";
        public const string Description = "Asistente de correo con IA (Claude, Gemini, OpenAI) conectado a tu servidor MCP.";
        public const string DefaultUpdateUrl = "https://hostinginfoal.github.io/outlook-mcp-ai/updates.json";

        private static bool _tlsConfigured;

        public static void EnsureTls()
        {
            if (_tlsConfigured)
            {
                return;
            }
            _tlsConfigured = true;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288; // Tls13
                }
                catch
                {
                    // Tls13 puede no existir en versiones antiguas de Windows
                }
            }
            catch
            {
                // Ignorar si el host ya fijó el protocolo
            }
        }
    }
}
