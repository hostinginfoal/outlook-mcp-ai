using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace InfoalMcpAi.Installation
{
    internal static class InstallerProgram
    {
        private const string EmbeddedDllResourceName = "InfoalMcpAi.dll";

        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool silent = HasFlag(args, "--silent") || HasFlag(args, "/S");
            bool uninstall = HasFlag(args, "--uninstall") || HasFlag(args, "/uninstall");
            bool configureOnly = HasFlag(args, "--configure");

            if (configureOnly)
            {
                OpenInstalledOptionsDialog(null);
                return 0;
            }

            if (uninstall)
            {
                try
                {
                    PerformUninstall();
                    if (!silent)
                    {
                        MessageBox.Show(
                            "Infoal MCP AI se ha desinstalado correctamente de Microsoft Outlook.\nReinicia Outlook si estaba abierto.",
                            "Infoal MCP AI — Desinstalación completada",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    if (!silent)
                    {
                        MessageBox.Show(
                            "Error durante la desinstalación: " + ex.Message,
                            "Infoal MCP AI",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    return 1;
                }
            }

            if (silent)
            {
                try
                {
                    PerformInstall();
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            using (InstallerForm form = new InstallerForm())
            {
                Application.Run(form);
            }
            return 0;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static string PerformInstall()
        {
            string baseDir = RegistryInstaller.GetAppBaseDir();
            string verDir = RegistryInstaller.GetVersionDir(BuildInfo.Version);
            Directory.CreateDirectory(baseDir);
            Directory.CreateDirectory(verDir);

            string targetDll = Path.Combine(verDir, "InfoalMcpAi.dll");
            ExtractEmbeddedDll(targetDll);

            string copiedSetupExe = Path.Combine(baseDir, "InfoalMcpAi-Setup.exe");
            try
            {
                string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                if (!string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(copiedSetupExe), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(currentExe, copiedSetupExe, true);
                }
            }
            catch
            {
                copiedSetupExe = null;
            }

            RegistryInstaller.RegisterPerUser(targetDll, BuildInfo.AssemblyVersionFourPart, copiedSetupExe);
            RegistryInstaller.CleanupOldVersions(BuildInfo.Version);
            return targetDll;
        }

        public static void PerformUninstall()
        {
            RegistryInstaller.UnregisterPerUser();
            RegistryInstaller.CleanupOldVersions("__none__");
        }

        private static void ExtractEmbeddedDll(string destinationPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream(EmbeddedDllResourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("No se encontró el recurso incrustado InfoalMcpAi.dll en el instalador.");
                }
                using (FileStream fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    resStream.CopyTo(fs);
                }
            }
        }

        public static void OpenInstalledOptionsDialog(IWin32Window owner)
        {
            try
            {
                string dllPath = Path.Combine(RegistryInstaller.GetVersionDir(BuildInfo.Version), "InfoalMcpAi.dll");
                if (!File.Exists(dllPath))
                {
                    return;
                }
                Assembly addinAsm = Assembly.LoadFrom(dllPath);
                Type formType = addinAsm.GetType("InfoalMcpAi.UI.OptionsForm", true);
                using (Form opts = (Form)Activator.CreateInstance(formType))
                {
                    if (owner != null)
                    {
                        opts.ShowDialog(owner);
                    }
                    else
                    {
                        opts.ShowDialog();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "El complemento se instaló, pero no se pudo abrir la ventana de ajustes: " + ex.Message,
                    "Infoal MCP AI",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
    }

    internal sealed class InstallerForm : Form
    {
        private CheckBox _openConfigCheck;
        private Button _installBtn;
        private Button _uninstallBtn;
        private Label _statusLabel;

        public InstallerForm()
        {
            Text = "Instalador — Infoal MCP AI para Microsoft Outlook";
            Size = new Size(510, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            ForeColor = Color.FromArgb(15, 23, 42);

            Panel card = new Panel();
            card.BackColor = Color.White;
            card.BorderStyle = BorderStyle.FixedSingle;
            card.Location = new Point(16, 16);
            card.Size = new Size(462, 268);
            Controls.Add(card);

            Label title = new Label();
            title.Text = "Infoal MCP AI para Outlook v" + BuildInfo.Version;
            title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(18, 16);
            card.Controls.Add(title);

            Label desc = new Label();
            desc.Text = "Instala el complemento para Microsoft Outlook de escritorio (compatible con cuentas IMAP, POP3 y Exchange) sin necesidad de permisos de administrador.";
            desc.ForeColor = Color.FromArgb(71, 85, 105);
            desc.Location = new Point(18, 48);
            desc.Size = new Size(426, 44);
            card.Controls.Add(desc);

            Label pathLbl = new Label();
            pathLbl.Text = "Carpeta de usuario: " + RegistryInstaller.GetAppBaseDir();
            pathLbl.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            pathLbl.ForeColor = Color.FromArgb(100, 116, 139);
            pathLbl.Location = new Point(18, 98);
            pathLbl.Size = new Size(426, 20);
            pathLbl.AutoEllipsis = true;
            card.Controls.Add(pathLbl);

            _openConfigCheck = new CheckBox();
            _openConfigCheck.Text = "Abrir ventana de configuración (URL MCP y API Key) al finalizar";
            _openConfigCheck.Checked = true;
            _openConfigCheck.AutoSize = true;
            _openConfigCheck.Location = new Point(18, 128);
            card.Controls.Add(_openConfigCheck);

            _installBtn = new Button();
            _installBtn.Text = "Instalar / Actualizar en Outlook";
            _installBtn.Location = new Point(18, 168);
            _installBtn.Size = new Size(280, 38);
            _installBtn.FlatStyle = FlatStyle.Flat;
            _installBtn.FlatAppearance.BorderSize = 0;
            _installBtn.BackColor = Color.FromArgb(37, 99, 235);
            _installBtn.ForeColor = Color.White;
            _installBtn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _installBtn.Cursor = Cursors.Hand;
            _installBtn.Click += OnInstallClick;
            card.Controls.Add(_installBtn);

            _uninstallBtn = new Button();
            _uninstallBtn.Text = "Desinstalar";
            _uninstallBtn.Location = new Point(310, 168);
            _uninstallBtn.Size = new Size(132, 38);
            _uninstallBtn.FlatStyle = FlatStyle.Flat;
            _uninstallBtn.BackColor = Color.FromArgb(248, 250, 252);
            _uninstallBtn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _uninstallBtn.Cursor = Cursors.Hand;
            _uninstallBtn.Click += OnUninstallClick;
            card.Controls.Add(_uninstallBtn);

            _statusLabel = new Label();
            _statusLabel.Location = new Point(18, 216);
            _statusLabel.Size = new Size(426, 40);
            _statusLabel.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            card.Controls.Add(_statusLabel);
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            _installBtn.Enabled = false;
            _uninstallBtn.Enabled = false;
            try
            {
                InstallerProgram.PerformInstall();
                bool outlookRunning = Process.GetProcessesByName("OUTLOOK").Length > 0;
                _statusLabel.ForeColor = Color.FromArgb(22, 101, 52);
                _statusLabel.Text = outlookRunning
                    ? "Instalado correctamente. Reinicia Microsoft Outlook para ver los botones de Infoal MCP."
                    : "Instalado correctamente. Ya puedes abrir Microsoft Outlook.";

                if (_openConfigCheck.Checked)
                {
                    InstallerProgram.OpenInstalledOptionsDialog(this);
                }
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.FromArgb(153, 27, 27);
                _statusLabel.Text = "Error al instalar: " + ex.Message;
            }
            finally
            {
                _installBtn.Enabled = true;
                _uninstallBtn.Enabled = true;
            }
        }

        private void OnUninstallClick(object sender, EventArgs e)
        {
            _installBtn.Enabled = false;
            _uninstallBtn.Enabled = false;
            try
            {
                InstallerProgram.PerformUninstall();
                _statusLabel.ForeColor = Color.FromArgb(22, 101, 52);
                _statusLabel.Text = "Complemento desinstalado de Outlook (se conserva config.json por si reinstalas).";
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.FromArgb(153, 27, 27);
                _statusLabel.Text = "Error al desinstalar: " + ex.Message;
            }
            finally
            {
                _installBtn.Enabled = true;
                _uninstallBtn.Enabled = true;
            }
        }
    }
}
