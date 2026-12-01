using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using InfoalMcpAi.Core;
using InfoalMcpAi.Outlook;

namespace InfoalMcpAi.UI
{
    public sealed class ReplyForm : Form
    {
        private readonly dynamic _outlookApp;
        private readonly dynamic _sourceMail;
        private AppConfig _config;
        private bool _autoTriggered;

        private Label _subjectLabel;
        private Label _authorLabel;
        private Label _providerLabel;
        private ComboBox _modelCombo;
        private ComboBox _replyTypeCombo;
        private TextBox _extraInstructionBox;
        private Button _generateBtn;
        private Button _settingsBtn;

        private Panel _statusPanel;
        private ProgressBar _progressBar;
        private Label _statusStageLabel;
        private ListBox _mcpLogList;

        public ReplyForm(dynamic outlookApp, dynamic sourceMail)
        {
            _outlookApp = outlookApp;
            _sourceMail = sourceMail;
            _config = AppConfig.Load();
            InitializeUi();
            PopulateFromConfigAndMail();
            Shown += OnFormShown;
        }

        private void InitializeUi()
        {
            Text = "Responder con IA (MCP) — Outlook";
            Size = new Size(460, 540);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.PageBg;
            Font = UiTheme.RegularFont(9.5f);
            ForeColor = UiTheme.TextMain;
            Icon = IconFactory.CreateWindowIcon();

            int w = 416;
            int x = 14;
            int y = 12;

            // Cabecera
            PictureBox iconBox = new PictureBox();
            iconBox.Image = IconFactory.CreateBrandBitmap(28);
            iconBox.Size = new Size(28, 28);
            iconBox.Location = new Point(x, y);
            Controls.Add(iconBox);

            Label headLbl = new Label();
            headLbl.Text = "Responder con IA (MCP)";
            headLbl.Font = UiTheme.BoldFont(11f);
            headLbl.AutoSize = true;
            headLbl.Location = new Point(x + 36, y + 4);
            Controls.Add(headLbl);

            _settingsBtn = new Button();
            _settingsBtn.Text = "Ajustes";
            _settingsBtn.Size = new Size(76, 28);
            _settingsBtn.Location = new Point(x + w - 76, y);
            UiTheme.StyleSecondaryButton(_settingsBtn);
            _settingsBtn.Click += OnOpenSettingsClick;
            Controls.Add(_settingsBtn);

            y += 38;

            // Tarjeta resumen del correo
            Panel mailCard = UiTheme.CreateCardPanel(w);
            mailCard.Location = new Point(x, y);

            _subjectLabel = new Label();
            _subjectLabel.Font = UiTheme.BoldFont(9.5f);
            _subjectLabel.Location = new Point(12, 10);
            _subjectLabel.Size = new Size(w - 26, 22);
            _subjectLabel.AutoEllipsis = true;
            mailCard.Controls.Add(_subjectLabel);

            _authorLabel = new Label();
            _authorLabel.ForeColor = UiTheme.TextMuted;
            _authorLabel.Font = UiTheme.RegularFont(8.5f);
            _authorLabel.Location = new Point(12, 34);
            _authorLabel.Size = new Size(w - 26, 20);
            _authorLabel.AutoEllipsis = true;
            mailCard.Controls.Add(_authorLabel);

            mailCard.Height = 64;
            Controls.Add(mailCard);
            y += mailCard.Height + 10;

            // Tarjeta opciones de generación
            Panel optsCard = UiTheme.CreateCardPanel(w);
            optsCard.Location = new Point(x, y);
            int cy = 10;

            _providerLabel = new Label();
            _providerLabel.Text = "Modelo";
            _providerLabel.Font = UiTheme.BoldFont(9f);
            _providerLabel.AutoSize = true;
            _providerLabel.Location = new Point(12, cy);
            optsCard.Controls.Add(_providerLabel);
            cy += 20;

            _modelCombo = new ComboBox();
            _modelCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _modelCombo.Location = new Point(12, cy);
            _modelCombo.Width = w - 26;
            optsCard.Controls.Add(_modelCombo);
            cy += 32;

            Label replyLbl = new Label();
            replyLbl.Text = "Tipo de respuesta";
            replyLbl.Font = UiTheme.BoldFont(9f);
            replyLbl.AutoSize = true;
            replyLbl.Location = new Point(12, cy);
            optsCard.Controls.Add(replyLbl);
            cy += 20;

            _replyTypeCombo = new ComboBox();
            _replyTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _replyTypeCombo.Location = new Point(12, cy);
            _replyTypeCombo.Width = w - 26;
            _replyTypeCombo.Items.Add("Responder al remitente");
            _replyTypeCombo.Items.Add("Responder a todos");
            optsCard.Controls.Add(_replyTypeCombo);
            cy += 32;

            Label extraLbl = new Label();
            extraLbl.Text = "Indicación adicional (opcional)";
            extraLbl.Font = UiTheme.BoldFont(9f);
            extraLbl.AutoSize = true;
            extraLbl.Location = new Point(12, cy);
            optsCard.Controls.Add(extraLbl);
            cy += 20;

            _extraInstructionBox = new TextBox();
            _extraInstructionBox.Multiline = true;
            _extraInstructionBox.ScrollBars = ScrollBars.Vertical;
            _extraInstructionBox.Location = new Point(12, cy);
            _extraInstructionBox.Size = new Size(w - 26, 62);
            optsCard.Controls.Add(_extraInstructionBox);
            cy += 72;

            optsCard.Height = cy;
            Controls.Add(optsCard);
            y += optsCard.Height + 10;

            _generateBtn = new Button();
            _generateBtn.Text = "Generar borrador con IA";
            _generateBtn.Location = new Point(x, y);
            _generateBtn.Size = new Size(w, 38);
            UiTheme.StylePrimaryButton(_generateBtn);
            _generateBtn.Click += OnGenerateClick;
            Controls.Add(_generateBtn);
            y += 46;

            // Panel de estado / MCP log
            _statusPanel = UiTheme.CreateCardPanel(w);
            _statusPanel.Location = new Point(x, y);
            _statusPanel.Height = 112;
            _statusPanel.Visible = false;

            _progressBar = new ProgressBar();
            _progressBar.Style = ProgressBarStyle.Marquee;
            _progressBar.MarqueeAnimationSpeed = 30;
            _progressBar.Location = new Point(12, 10);
            _progressBar.Size = new Size(w - 26, 12);
            _statusPanel.Controls.Add(_progressBar);

            _statusStageLabel = new Label();
            _statusStageLabel.Font = UiTheme.BoldFont(8.5f);
            _statusStageLabel.Location = new Point(12, 26);
            _statusStageLabel.Size = new Size(w - 26, 32);
            _statusPanel.Controls.Add(_statusStageLabel);

            _mcpLogList = new ListBox();
            _mcpLogList.Font = UiTheme.RegularFont(8.5f);
            _mcpLogList.Location = new Point(12, 60);
            _mcpLogList.Size = new Size(w - 26, 42);
            _statusPanel.Controls.Add(_mcpLogList);

            Controls.Add(_statusPanel);
        }

        private void PopulateFromConfigAndMail()
        {
            _subjectLabel.Text = EmailThreadExtractor.SafeSubject(_sourceMail);
            _authorLabel.Text = "De: " + EmailThreadExtractor.FormatAuthor(_sourceMail);

            ProviderMeta meta = AppConfig.ProviderCatalog.ContainsKey(_config.Provider)
                ? AppConfig.ProviderCatalog[_config.Provider]
                : AppConfig.ProviderCatalog["claude"];
            _providerLabel.Text = string.Format("Modelo ({0})", meta.Label);

            string defaultModel = _config.GetActiveModel();
            List<ModelOption> options = _config.GetDownloadedModels();
            bool hasDefault = false;
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Id, defaultModel, StringComparison.Ordinal))
                {
                    hasDefault = true;
                    break;
                }
            }
            if (!string.IsNullOrEmpty(defaultModel) && !hasDefault)
            {
                options.Insert(0, new ModelOption(defaultModel, defaultModel));
            }

            _modelCombo.Items.Clear();
            int selIdx = 0;
            for (int i = 0; i < options.Count; i++)
            {
                _modelCombo.Items.Add(options[i]);
                if (string.Equals(options[i].Id, defaultModel, StringComparison.Ordinal))
                {
                    selIdx = i;
                }
            }
            if (_modelCombo.Items.Count > 0)
            {
                _modelCombo.SelectedIndex = selIdx;
            }

            _replyTypeCombo.SelectedIndex = string.Equals(_config.ReplyType, "replyToAll", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            if (_config.AutoGenerateOnOpen && !_autoTriggered)
            {
                _autoTriggered = true;
                OnGenerateClick(this, EventArgs.Empty);
            }
        }

        private void OnOpenSettingsClick(object sender, EventArgs e)
        {
            using (OptionsForm opts = new OptionsForm())
            {
                opts.ShowDialog(this);
            }
            _config = AppConfig.Load();
            PopulateFromConfigAndMail();
        }

        private void UpdateProgressUi(string stage, List<McpLogEntry> log)
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                List<McpLogEntry> snapshot = log != null ? new List<McpLogEntry>(log) : new List<McpLogEntry>();
                BeginInvoke((MethodInvoker)delegate
                {
                    UpdateProgressUi(stage, snapshot);
                });
                return;
            }

            _statusStageLabel.Text = stage;
            _mcpLogList.Items.Clear();
            if (log != null)
            {
                for (int i = 0; i < log.Count; i++)
                {
                    string suffix = log[i].IsError ? " [Error]" : "";
                    _mcpLogList.Items.Add(log[i].Tool + suffix);
                }
            }
        }

        private async void OnGenerateClick(object sender, EventArgs e)
        {
            List<string> errors = _config.Validate();
            if (errors.Count > 0)
            {
                MessageBox.Show(this, errors[0], "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                OnOpenSettingsClick(sender, e);
                return;
            }

            _generateBtn.Enabled = false;
            _statusPanel.Visible = true;
            _statusPanel.BackColor = UiTheme.CardBg;
            _progressBar.Visible = true;
            _statusStageLabel.ForeColor = UiTheme.TextMain;
            _statusStageLabel.Text = "Leyendo correo y su hilo en Outlook...";
            _mcpLogList.Items.Clear();

            try
            {
                // 1. Extraer hilo en el hilo STA principal de Outlook
                EmailThreadContext threadCtx = EmailThreadExtractor.ExtractThreadContext(
                    _outlookApp,
                    _sourceMail,
                    _config.IncludeThread);

                ModelOption selectedModel = _modelCombo.SelectedItem as ModelOption;
                string modelOverride = selectedModel != null ? selectedModel.Id : "";
                bool replyToAll = _replyTypeCombo.SelectedIndex == 1;
                string extra = _extraInstructionBox.Text.Trim();

                // 2. Ejecutar bucle IA + MCP
                AgentResult result = await AgentService.GenerateEmailReplyAsync(
                    _config,
                    threadCtx,
                    extra,
                    modelOverride,
                    UpdateProgressUi);

                // 3. De vuelta en el hilo STA: abrir borrador en Outlook preservando firma e historial
                string sessionId;
                string originalPlainSuffix;
                ReplyInjector.CreateAndDisplayReplyDraft(
                    _sourceMail,
                    replyToAll,
                    result.Draft,
                    out sessionId,
                    out originalPlainSuffix);

                ComposeSessionData session = new ComposeSessionData();
                session.SessionId = sessionId;
                session.Subject = threadCtx.Subject;
                session.Author = threadCtx.Author;
                session.FormattedThread = threadCtx.FormattedThread;
                session.OriginalPlainSuffix = originalPlainSuffix;
                session.McpLog = result.McpLog;
                SessionStore.SaveSession(session);

                _progressBar.Visible = false;
                _statusPanel.BackColor = UiTheme.OkBg;
                _statusStageLabel.ForeColor = UiTheme.OkText;
                _statusStageLabel.Text = string.Format(
                    "Borrador generado y abierto en Outlook ({0} llamadas MCP).",
                    result.McpLog.Count);
                UpdateProgressUi(_statusStageLabel.Text, result.McpLog);
            }
            catch (Exception ex)
            {
                _progressBar.Visible = false;
                _statusPanel.BackColor = UiTheme.ErrBg;
                _statusStageLabel.ForeColor = UiTheme.ErrText;
                _statusStageLabel.Text = ex.Message;
            }
            finally
            {
                if (!IsDisposed)
                {
                    _generateBtn.Enabled = true;
                }
            }
        }
    }
}
