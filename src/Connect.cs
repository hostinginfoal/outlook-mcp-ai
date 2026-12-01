using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using InfoalMcpAi.Core;
using InfoalMcpAi.UI;

namespace InfoalMcpAi
{
    [ComVisible(true)]
    [Guid(BuildInfo.AddInGuid)]
    [ProgId(BuildInfo.ProgId)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public class Connect : IDTExtensibility2, IRibbonExtensibility
    {
        private const int OlMailClass = 43;

        private dynamic _application;
        private IRibbonUI _ribbon;

        public void OnConnection(object application, int connectMode, object addInInst, ref Array custom)
        {
            _application = application;
            BuildInfo.EnsureTls();
            try
            {
                Application.EnableVisualStyles();
            }
            catch
            {
            }
        }

        public void OnDisconnection(int removeMode, ref Array custom)
        {
            _ribbon = null;
            _application = null;
        }

        public void OnAddInsUpdate(ref Array custom)
        {
        }

        public void OnStartupComplete(ref Array custom)
        {
            AutoUpdater.CheckForUpdatesInBackground();
        }

        public void OnBeginShutdown(ref Array custom)
        {
        }

        public string GetCustomUI(string ribbonId)
        {
            if (string.Equals(ribbonId, "Microsoft.Outlook.Explorer", StringComparison.OrdinalIgnoreCase))
            {
                return @"<customUI xmlns=""http://schemas.microsoft.com/office/2009/07/customui"" onLoad=""OnRibbonLoad"">
  <ribbon>
    <tabs>
      <tab idMso=""TabMail"">
        <group id=""InfoalMcpExplorerGroup"" label=""Infoal MCP"">
          <button id=""btnExplorerReplyAi""
                  label=""Responder con IA (MCP)""
                  size=""large""
                  getImage=""GetButtonImage""
                  onAction=""OnExplorerReplyWithAi""
                  screentip=""Responder con IA (MCP)""
                  supertip=""Analiza el correo o hilo con tu servidor MCP y genera un borrador de respuesta en Outlook."" />
          <button id=""btnExplorerSettings""
                  label=""Configuración IA""
                  size=""normal""
                  imageMso=""ControlProperties""
                  onAction=""OnOpenSettings"" />
        </group>
      </tab>
    </tabs>
    <contextualTabs>
      <tabSet idMso=""TabComposeTools"">
        <tab idMso=""TabMessage"">
          <group id=""InfoalMcpInlineComposeGroup"" label=""Infoal MCP"">
            <button id=""btnInlineReviseAi""
                    label=""Corregir / Reescribir IA""
                    size=""large""
                    getImage=""GetButtonImage""
                    onAction=""OnInlineReviseWithAi""
                    screentip=""Corregir / Reescribir con IA (MCP)""
                    supertip=""Corrige el borrador en curso y guarda automáticamente el aprendizaje en tu MCP."" />
            <button id=""btnInlineSettings""
                    label=""Configuración IA""
                    size=""normal""
                    imageMso=""ControlProperties""
                    onAction=""OnOpenSettings"" />
          </group>
        </tab>
      </tabSet>
    </contextualTabs>
  </ribbon>
</customUI>";
            }

            if (string.Equals(ribbonId, "Microsoft.Outlook.Mail.Read", StringComparison.OrdinalIgnoreCase))
            {
                return @"<customUI xmlns=""http://schemas.microsoft.com/office/2009/07/customui"" onLoad=""OnRibbonLoad"">
  <ribbon>
    <tabs>
      <tab idMso=""TabReadMessage"">
        <group id=""InfoalMcpReadGroup"" label=""Infoal MCP"">
          <button id=""btnReadReplyAi""
                  label=""Responder con IA (MCP)""
                  size=""large""
                  getImage=""GetButtonImage""
                  onAction=""OnReadInspectorReplyWithAi""
                  screentip=""Responder con IA (MCP)""
                  supertip=""Analiza el correo o hilo con tu servidor MCP y genera un borrador de respuesta en Outlook."" />
          <button id=""btnReadSettings""
                  label=""Configuración IA""
                  size=""normal""
                  imageMso=""ControlProperties""
                  onAction=""OnOpenSettings"" />
        </group>
      </tab>
    </tabs>
  </ribbon>
</customUI>";
            }

            if (string.Equals(ribbonId, "Microsoft.Outlook.Mail.Compose", StringComparison.OrdinalIgnoreCase))
            {
                return @"<customUI xmlns=""http://schemas.microsoft.com/office/2009/07/customui"" onLoad=""OnRibbonLoad"">
  <ribbon>
    <tabs>
      <tab idMso=""TabNewMailMessage"">
        <group id=""InfoalMcpComposeGroup"" label=""Infoal MCP"">
          <button id=""btnComposeReviseAi""
                  label=""Corregir / Reescribir con IA""
                  size=""large""
                  getImage=""GetButtonImage""
                  onAction=""OnComposeInspectorReviseWithAi""
                  screentip=""Corregir / Reescribir con IA (MCP)""
                  supertip=""Corrige el borrador actual y guarda automáticamente la corrección en el MCP para futuras respuestas."" />
          <button id=""btnComposeSettings""
                  label=""Configuración IA""
                  size=""normal""
                  imageMso=""ControlProperties""
                  onAction=""OnOpenSettings"" />
        </group>
      </tab>
    </tabs>
  </ribbon>
</customUI>";
            }

            return null;
        }

        public void OnRibbonLoad(IRibbonUI ribbonUi)
        {
            _ribbon = ribbonUi;
        }

        public object GetButtonImage(IRibbonControl control)
        {
            try
            {
                return PictureConverter.ImageToPictureDisp(IconFactory.GetRibbonBitmap32());
            }
            catch
            {
                return null;
            }
        }

        public void OnOpenSettings(IRibbonControl control)
        {
            try
            {
                using (OptionsForm form = new OptionsForm())
                {
                    form.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al abrir la configuración: " + ex.Message, "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool EnsureConfiguredOrPrompt()
        {
            AppConfig cfg = AppConfig.Load();
            List<string> errors = cfg.Validate();
            if (errors.Count == 0)
            {
                return true;
            }

            DialogResult dr = MessageBox.Show(
                errors[0] + "\n\n¿Quieres abrir la configuración ahora?",
                "Infoal MCP AI — Configuración necesaria",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (dr == DialogResult.Yes)
            {
                using (OptionsForm opts = new OptionsForm())
                {
                    opts.ShowDialog();
                }
                return AppConfig.Load().Validate().Count == 0;
            }
            return false;
        }

        public void OnExplorerReplyWithAi(IRibbonControl control)
        {
            try
            {
                if (!EnsureConfiguredOrPrompt())
                {
                    return;
                }

                dynamic explorer = (control != null && control.Context != null)
                    ? control.Context
                    : _application.ActiveExplorer();
                if (explorer == null)
                {
                    return;
                }

                dynamic selection = explorer.Selection;
                if (selection == null || (int)selection.Count < 1)
                {
                    MessageBox.Show(
                        "Selecciona primero un correo electrónico en la bandeja para responder.",
                        "Infoal MCP AI",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                dynamic item = selection[1];
                if (item == null || (int)item.Class != OlMailClass)
                {
                    MessageBox.Show(
                        "El elemento seleccionado no es un mensaje de correo.",
                        "Infoal MCP AI",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                ReplyForm form = new ReplyForm(_application, item);
                form.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al iniciar respuesta con IA: " + ex.Message, "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void OnReadInspectorReplyWithAi(IRibbonControl control)
        {
            try
            {
                if (!EnsureConfiguredOrPrompt())
                {
                    return;
                }

                dynamic inspector = (control != null && control.Context != null)
                    ? control.Context
                    : _application.ActiveInspector();
                if (inspector == null)
                {
                    return;
                }

                dynamic item = inspector.CurrentItem;
                if (item == null || (int)item.Class != OlMailClass)
                {
                    return;
                }

                ReplyForm form = new ReplyForm(_application, item);
                form.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al iniciar respuesta con IA: " + ex.Message, "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void OnComposeInspectorReviseWithAi(IRibbonControl control)
        {
            try
            {
                if (!EnsureConfiguredOrPrompt())
                {
                    return;
                }

                dynamic inspector = (control != null && control.Context != null)
                    ? control.Context
                    : _application.ActiveInspector();
                if (inspector == null)
                {
                    return;
                }

                dynamic item = inspector.CurrentItem;
                if (item == null || (int)item.Class != OlMailClass)
                {
                    return;
                }

                ComposeReviseForm form = new ComposeReviseForm(item);
                form.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al abrir corrección con IA: " + ex.Message, "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void OnInlineReviseWithAi(IRibbonControl control)
        {
            try
            {
                if (!EnsureConfiguredOrPrompt())
                {
                    return;
                }

                dynamic explorer = (control != null && control.Context != null)
                    ? control.Context
                    : _application.ActiveExplorer();
                if (explorer == null)
                {
                    return;
                }

                dynamic inlineItem = explorer.ActiveInlineResponse;
                if (inlineItem == null)
                {
                    MessageBox.Show(
                        "No hay ninguna respuesta en línea activa en el panel de lectura.",
                        "Infoal MCP AI",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                ComposeReviseForm form = new ComposeReviseForm(inlineItem);
                form.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al abrir corrección en línea: " + ex.Message, "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
