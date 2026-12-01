using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace InfoalMcpAi.Installation
{
    public static class RegistryInstaller
    {
        private const string NetComponentCategory = "{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}";

        public static string GetAppBaseDir()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "InfoalMcpAi");
        }

        public static string GetVersionsRootDir()
        {
            return Path.Combine(GetAppBaseDir(), "versions");
        }

        public static string GetVersionDir(string version)
        {
            return Path.Combine(GetVersionsRootDir(), version);
        }

        public static void RegisterPerUser(string dllPath, string fourPartVersion, string setupExePath)
        {
            if (string.IsNullOrEmpty(dllPath) || !File.Exists(dllPath))
            {
                throw new FileNotFoundException("No se encontró InfoalMcpAi.dll en la ruta indicada.", dllPath);
            }

            string codeBaseUri = new Uri(Path.GetFullPath(dllPath)).AbsoluteUri;
            string clsidBraced = "{" + BuildInfo.AddInGuid + "}";
            string assemblyFullName = string.Format(
                "InfoalMcpAi, Version={0}, Culture=neutral, PublicKeyToken=null",
                fourPartVersion);

            string sysRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string mscoree64 = Path.Combine(sysRoot, @"System32\mscoree.dll");
            string mscoree32 = Path.Combine(sysRoot, @"SysWOW64\mscoree.dll");
            if (!File.Exists(mscoree32))
            {
                mscoree32 = mscoree64;
            }

            RegisterForView(RegistryView.Registry64, mscoree64, clsidBraced, assemblyFullName, fourPartVersion, codeBaseUri);
            if (Environment.Is64BitOperatingSystem)
            {
                RegisterForView(RegistryView.Registry32, mscoree32, clsidBraced, assemblyFullName, fourPartVersion, codeBaseUri);
            }

            if (!string.IsNullOrEmpty(setupExePath) && File.Exists(setupExePath))
            {
                using (RegistryKey uninstall = Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\InfoalMcpAi"))
                {
                    if (uninstall != null)
                    {
                        uninstall.SetValue("DisplayName", "Infoal MCP AI para Microsoft Outlook");
                        uninstall.SetValue("DisplayVersion", BuildInfo.Version);
                        uninstall.SetValue("Publisher", "Infoal");
                        uninstall.SetValue("DisplayIcon", setupExePath);
                        uninstall.SetValue("InstallLocation", GetAppBaseDir());
                        uninstall.SetValue("UninstallString", "\"" + setupExePath + "\" --uninstall");
                        uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }
                }
            }
        }

        private static void RegisterForView(
            RegistryView view,
            string mscoreePath,
            string clsidBraced,
            string assemblyFullName,
            string fourPartVersion,
            string codeBaseUri)
        {
            using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view))
            {
                // 1. ProgID
                using (RegistryKey progKey = hkcu.CreateSubKey(@"Software\Classes\" + BuildInfo.ProgId))
                {
                    if (progKey != null)
                    {
                        progKey.SetValue("", BuildInfo.ProgId);
                        using (RegistryKey clsidSub = progKey.CreateSubKey("CLSID"))
                        {
                            if (clsidSub != null)
                            {
                                clsidSub.SetValue("", clsidBraced);
                            }
                        }
                    }
                }

                // 2. CLSID + InprocServer32
                string clsidKeyPath = @"Software\Classes\CLSID\" + clsidBraced;
                using (RegistryKey clsidKey = hkcu.CreateSubKey(clsidKeyPath))
                {
                    if (clsidKey != null)
                    {
                        clsidKey.SetValue("", BuildInfo.ProgId);

                        using (RegistryKey progSub = clsidKey.CreateSubKey("ProgId"))
                        {
                            if (progSub != null)
                            {
                                progSub.SetValue("", BuildInfo.ProgId);
                            }
                        }

                        using (RegistryKey catSub = clsidKey.CreateSubKey(@"Implemented Categories\" + NetComponentCategory))
                        {
                            // Clave vacía requerida por COM/.NET
                        }

                        using (RegistryKey inproc = clsidKey.CreateSubKey("InprocServer32"))
                        {
                            if (inproc != null)
                            {
                                inproc.SetValue("", mscoreePath);
                                inproc.SetValue("ThreadingModel", "Both");
                                inproc.SetValue("Class", BuildInfo.ProgId);
                                inproc.SetValue("Assembly", assemblyFullName);
                                inproc.SetValue("RuntimeVersion", "v4.0.30319");
                                inproc.SetValue("CodeBase", codeBaseUri);

                                using (RegistryKey verSub = inproc.CreateSubKey(fourPartVersion))
                                {
                                    if (verSub != null)
                                    {
                                        verSub.SetValue("Class", BuildInfo.ProgId);
                                        verSub.SetValue("Assembly", assemblyFullName);
                                        verSub.SetValue("RuntimeVersion", "v4.0.30319");
                                        verSub.SetValue("CodeBase", codeBaseUri);
                                    }
                                }
                            }
                        }
                    }
                }

                // 3. Registro del complemento en Outlook
                string addinPath = @"Software\Microsoft\Office\Outlook\Addins\" + BuildInfo.ProgId;
                using (RegistryKey addinKey = hkcu.CreateSubKey(addinPath))
                {
                    if (addinKey != null)
                    {
                        addinKey.SetValue("FriendlyName", BuildInfo.FriendlyName);
                        addinKey.SetValue("Description", BuildInfo.Description);
                        addinKey.SetValue("LoadBehavior", 3, RegistryValueKind.DWord);
                        addinKey.SetValue("CommandLineSafe", 0, RegistryValueKind.DWord);
                    }
                }

                // 4. Evitar desactivación silenciosa por resiliencia en Outlook 2013/2016/2019/2021/2024/365
                string[] officeVersions = new string[] { "15.0", "16.0" };
                for (int i = 0; i < officeVersions.Length; i++)
                {
                    string ver = officeVersions[i];
                    try
                    {
                        using (RegistryKey doNotDisable = hkcu.CreateSubKey(
                            string.Format(@"Software\Microsoft\Office\{0}\Outlook\Resiliency\DoNotDisableAddinList", ver)))
                        {
                            if (doNotDisable != null)
                            {
                                doNotDisable.SetValue(BuildInfo.ProgId, 1, RegistryValueKind.DWord);
                            }
                        }

                        ClearResiliencyBlockEntries(
                            hkcu,
                            string.Format(@"Software\Microsoft\Office\{0}\Outlook\Resiliency\DisabledItems", ver));
                        ClearResiliencyBlockEntries(
                            hkcu,
                            string.Format(@"Software\Microsoft\Office\{0}\Outlook\Resiliency\CrashingAddinList", ver));
                    }
                    catch
                    {
                        // Ignorar si no existe esa versión de Office
                    }
                }
            }
        }

        private static void ClearResiliencyBlockEntries(RegistryKey hkcu, string subKeyPath)
        {
            try
            {
                using (RegistryKey key = hkcu.OpenSubKey(subKeyPath, true))
                {
                    if (key == null)
                    {
                        return;
                    }
                    string[] valueNames = key.GetValueNames();
                    for (int i = 0; i < valueNames.Length; i++)
                    {
                        string valName = valueNames[i];
                        byte[] raw = key.GetValue(valName) as byte[];
                        if (raw != null && raw.Length > 0)
                        {
                            string decodedUnicode = Encoding.Unicode.GetString(raw);
                            string decodedAscii = Encoding.ASCII.GetString(raw);
                            if (decodedUnicode.IndexOf("infoalmcpai", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                decodedAscii.IndexOf("infoalmcpai", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                key.DeleteValue(valName, false);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static void UnregisterPerUser()
        {
            string clsidBraced = "{" + BuildInfo.AddInGuid + "}";
            UnregisterForView(RegistryView.Registry64, clsidBraced);
            if (Environment.Is64BitOperatingSystem)
            {
                UnregisterForView(RegistryView.Registry32, clsidBraced);
            }

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\InfoalMcpAi",
                    false);
            }
            catch
            {
            }
        }

        private static void UnregisterForView(RegistryView view, string clsidBraced)
        {
            using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view))
            {
                TryDeleteSubKeyTree(hkcu, @"Software\Microsoft\Office\Outlook\Addins\" + BuildInfo.ProgId);
                TryDeleteSubKeyTree(hkcu, @"Software\Classes\" + BuildInfo.ProgId);
                TryDeleteSubKeyTree(hkcu, @"Software\Classes\CLSID\" + clsidBraced);
            }
        }

        private static void TryDeleteSubKeyTree(RegistryKey root, string subKey)
        {
            try
            {
                root.DeleteSubKeyTree(subKey, false);
            }
            catch
            {
            }
        }

        public static void CleanupOldVersions(string keepVersion)
        {
            try
            {
                string root = GetVersionsRootDir();
                if (!Directory.Exists(root))
                {
                    return;
                }
                string[] dirs = Directory.GetDirectories(root);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dirName = Path.GetFileName(dirs[i]);
                    if (!string.Equals(dirName, keepVersion, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            Directory.Delete(dirs[i], true);
                        }
                        catch
                        {
                            // Si una instancia de Outlook aún la mantiene abierta, se limpiará en el siguiente arranque
                        }
                    }
                }
            }
            catch
            {
            }
        }
    }
}
