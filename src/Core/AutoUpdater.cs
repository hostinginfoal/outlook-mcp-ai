using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using InfoalMcpAi.Installation;

namespace InfoalMcpAi.Core
{
    public static class AutoUpdater
    {
        private const string FallbackReleaseUpdateUrl = "https://github.com/hostinginfoal/outlook-mcp-ai/releases/latest/download/updates.json";

        public static void CheckForUpdatesInBackground()
        {
            Task.Run(async delegate
            {
                try
                {
                    await Task.Delay(8000).ConfigureAwait(false);
                    RegistryInstaller.CleanupOldVersions(BuildInfo.Version);
                    bool ok = false;
                    try
                    {
                        ok = await CheckAndStageUpdateAsync(BuildInfo.DefaultUpdateUrl).ConfigureAwait(false);
                    }
                    catch
                    {
                        ok = false;
                    }
                    if (!ok)
                    {
                        await CheckAndStageUpdateAsync(FallbackReleaseUpdateUrl).ConfigureAwait(false);
                    }
                }
                catch
                {
                    // Actualización silenciosa: nunca interrumpir al usuario si no hay red o aún no existe el repo
                }
            });
        }

        public static async Task<bool> CheckAndStageUpdateAsync(string updateUrl)
        {
            if (string.IsNullOrWhiteSpace(updateUrl))
            {
                return false;
            }

            BuildInfo.EnsureTls();
            using (HttpClient http = new HttpClient())
            {
                http.Timeout = TimeSpan.FromSeconds(20);
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "InfoalMcpAi-Outlook/" + BuildInfo.Version);

                string json = await http.GetStringAsync(updateUrl).ConfigureAwait(false);
                Dictionary<string, object> manifest = JsonHelper.ParseObject(json);
                if (manifest == null)
                {
                    return false;
                }

                string remoteVer = JsonHelper.GetString(manifest, "version", "").Trim();
                string downloadUrl = JsonHelper.GetString(manifest, "dll_url", "").Trim();
                string expectedHash = JsonHelper.GetString(manifest, "dll_sha256", "").Trim();
                string assemblyVer = JsonHelper.GetString(manifest, "assembly_version", remoteVer + ".0").Trim();

                if (remoteVer.Length == 0 || downloadUrl.Length == 0)
                {
                    return false;
                }

                Version currentParsed;
                Version remoteParsed;
                if (!Version.TryParse(BuildInfo.Version, out currentParsed) ||
                    !Version.TryParse(remoteVer, out remoteParsed) ||
                    remoteParsed <= currentParsed)
                {
                    return false;
                }

                string targetDir = RegistryInstaller.GetVersionDir(remoteVer);
                string targetDll = Path.Combine(targetDir, "InfoalMcpAi.dll");
                if (File.Exists(targetDll))
                {
                    // Ya descargada previamente; asegurar registro para el próximo inicio de Outlook
                    RegistryInstaller.RegisterPerUser(targetDll, assemblyVer, null);
                    return true;
                }

                byte[] dllBytes = await http.GetByteArrayAsync(downloadUrl).ConfigureAwait(false);
                if (expectedHash.Length > 0)
                {
                    string cleanExpected = expectedHash.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                        ? expectedHash.Substring(7)
                        : expectedHash;
                    string actualHash = ComputeSha256Hex(dllBytes);
                    if (!string.Equals(cleanExpected, actualHash, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                Directory.CreateDirectory(targetDir);
                File.WriteAllBytes(targetDll, dllBytes);
                RegistryInstaller.RegisterPerUser(targetDll, assemblyVer, null);
                return true;
            }
        }

        private static string ComputeSha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }
}
