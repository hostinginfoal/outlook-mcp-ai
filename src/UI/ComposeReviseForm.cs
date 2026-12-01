using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using InfoalMcpAi.Core;
using InfoalMcpAi.Outlook;

namespace InfoalMcpAi.UI
{
    public sealed class ComposeReviseForm : Form
    {
        private readonly dynamic _composeMail;
        private AppConfig _config;
        private string _sessionId;
        private ComposeSessionData _session;

        private Label _subjectLabel;
        private Label _providerLabel;
        private ComboBox _modelCombo;
        private Label _sessionLogHeader;
        private ListBox _sessionLogList;
        private TextBox _correctionBox;
        private CheckBox _saveToMcpCheck;
        private Button _reviseBtn;
        private Button _settingsBtn;

        private Panel _statusPanel;
        private ProgressBar _progressBar;
        private Label _statusStageLabel;

        public ComposeReviseForm(dynamic composeMail)
        {
            _composeMail = composeMail;
            _config = AppConfig.Load();
            _sessionId = ReplyInjector.GetOrCreateMailSessionId(_composeMail, true);
            _session = SessionStore.GetSession(_sessionId) ?? new ComposeSessionData { SessionId = _sessionId };
            InitializeUi();
            PopulateFromState();
        }

        private void InitializeUi()
        {
            Text = "Corregir / Reescribir con IA (MCP) — Outlook";
            Size = new Size(476, 610);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.PageBg;
            Font = UiTheme.RegularFont(9.5f);
            ForeColor = UiTheme.TextMain;
            Icon = IconFactory.CreateWindowIcon();

            int w = 432;
            int x = 14;
            int y = 12;

            PictureBox iconBox = new PictureBox();
            iconBox.Image = IconFactory.CreateBrandBitmap(28);
            iconBox.Size = new Size(28, 28);
            iconBox.Location = new Point(x, y);
            Controls.Add(iconBox);

            Label headLbl = new Label();
            headLbl.Text = "Corregir / Reescribir con IA";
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

            // Tarjeta contexto y modelo
            Panel topCard = UiTheme.CreateCardPanel(w);
            topCard.Location = new Point(x, y);
            int ty = 10;

            _subjectLabel = new Label();
            _subjectLabel.Font = UiTheme.BoldFont(9.5f);
            _subjectLabel.Location = new Point(12, ty);
            _subjectLabel.Size = new Size(w - 26, 20);
            _subjectLabel.AutoEllipsis = true;
            topCard.Controls.Add(_subjectLabel);
            ty += 24;

            _providerLabel = new Label();
            _providerLabel.Text = "Modelo";
            _providerLabel.Font = UiTheme.BoldFont(9f);
            _providerLabel.AutoSize = true;
            _providerLabel.Location = new Point(12, ty);
            topCard.Controls.Add(_providerLabel);
            ty += 20;

            _modelCombo = new ComboBox();
            _modelCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _modelCombo.Location = new Point(12, ty);
            _modelCombo.Width = w - 26;
            topCard.Controls.Add(_modelCombo);
            ty += 30;

            _sessionLogHeader = new Label();
            _sessionLogHeader.Text = "Actividad MCP acumulada (0):";
            _sessionLogHeader.Font = UiTheme.BoldFont(8.5f);
            _sessionLogHeader.ForeColor = UiTheme.TextMuted;
            _sessionLogHeader.AutoSize = true;
            _sessionLogHeader.Location = new Point(12, ty);
            topCard.Controls.Add(_sessionLogHeader);
            ty += 18;

            _sessionLogList = new ListBox();
            _sessionLogList.Font = UiTheme.RegularFont(8.5f);
            _sessionLogList.Location = new Point(12, ty);
            _sessionLogList.Size = new Size(w - 26, 46);
            topCard.Controls.Add(_sessionLogList);
            ty += 54;

            topCard.Height = ty;
            Controls.Add(topCard);
            y += topCard.Height + 10;

            // Tarjeta corrección
            Panel editCard = UiTheme.CreateCardPanel(w);
            editCard.Location = new Point(x, y);
            int ey = 10;

            Label corrLbl = new Label();
            corrLbl.Text = "¿Qué quieres corregir o cambiar?";
            corrLbl.Font = UiTheme.BoldFont(9f);
            corrLbl.AutoSize = true;
            corrLbl.Location = new Point(12, ey);
            editCard.Controls.Add(corrLbl);
            ey += 20;

            _correctionBox = new TextBox();
            _correctionBox.Multiline = true;
            _correctionBox.ScrollBars = ScrollBars.Vertical;
            _correctionBox.Location = new Point(12, ey);
            _correctionBox.Size = new Size(w - 26, 82);
            editCard.Controls.Add(_correctionBox);
            ey += 88;

            // Botones rápidos (chips)
            AddChipButton(editCard, "Más breve", "Haz la respuesta más breve y directa.", 12, ey, 92);
            AddChipButton(editCard, "Más formal", "Usa un tono más formal y de usted.", 110, ey, 94);
            AddChipButton(editCard, "Más cercano", "Usa un tono más cercano y amable.", 210, ey, 98);
            AddChipButton(editCard, "Próximos pasos", "Añade una lista clara con los próximos pasos.", 314, ey, 106);
            ey += 34;

            _saveToMcpCheck = new CheckBox();
            _saveToMcpCheck.Text = "Guardar esta corrección automáticamente en el MCP para futuras respuestas";
            _saveToMcpCheck.Location = new Point(12, ey);
            _saveToMcpCheck.Size = new Size(w - 24, 36);
            editCard.Controls.Add(_saveToMcpCheck);
            ey += 40;

            editCard.Height = ey;
            Controls.Add(editCard);
            y += editCard.Height + 10;

            _reviseBtn = new Button();
            _reviseBtn.Text = "Corregir y reescribir borrador";
            _reviseBtn.Location = new Point(x, y);
            _reviseBtn.Size = new Size(w, 38);
            UiTheme.StylePrimaryButton(_reviseBtn);
            _reviseBtn.Click += OnReviseClick;
            Controls.Add(_reviseBtn);
            y += 46;

            _statusPanel = UiTheme.CreateCardPanel(w);
            _statusPanel.Location = new Point(x, y);
            _statusPanel.Height = 76;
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
            _statusStageLabel.Size = new Size(w - 26, 40);
            _statusPanel.Controls.Add(_statusStageLabel);

            Controls.Add(_statusPanel);
        }

        private void AddChipButton(Panel parent, string label, string snippet, int x, int y, int width)
        {
            Button chip = new Button();
            chip.Text = label;
            chip.Location = new Point(x, y);
            chip.Size = new Size(width, 26);
            UiTheme.StyleSecondaryButton(chip);
            chip.Font = UiTheme.BoldFont(8f);
            chip.Click += delegate
            {
                string current = _correctionBox.Text.Trim();
                _correctionBox.Text = current.Length > 0 ? (current + "\r\n" + snippet) : snippet;
                _correctionBox.Focus();
                _correctionBox.SelectionStart = _correctionBox.Text.Length;
            };
            parent.Controls.Add(chip);
        }

        private void PopulateFromState()
        {
            string subj = EmailThreadExtractor.SafeSubject(_composeMail);
            if (subj == "(Sin asunto)" && !string.IsNullOrWhiteSpace(_session.Subject))
            {
                subj = _session.Subject;
            }
            _subjectLabel.Text = subj;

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

            _saveToMcpCheck.Checked = _config.AutoSaveCorrections;
            RefreshSessionLogUi();
        }

        private void RefreshSessionLogUi()
        {
            _sessionLogList.Items.Clear();
            int count = _session.McpLog != null ? _session.McpLog.Count : 0;
            _sessionLogHeader.Text = string.Format("Actividad MCP acumulada ({0}):", count);
            if (count == 0)
            {
                _sessionLogList.Items.Add("(Sin actividad MCP registrada todavía)");
                return;
            }
            for (int i = 0; i < count; i++)
            {
                McpLogEntry item = _session.McpLog[i];
                _sessionLogList.Items.Add(item.Tool + (item.IsError ? " [Error]" : ""));
            }
        }

        private void OnOpenSettingsClick(object sender, EventArgs e)
        {
            using (OptionsForm opts = new OptionsForm())
            {
                opts.ShowDialog(this);
            }
            _config = AppConfig.Load();
            PopulateFromState();
        }

        private void UpdateProgressStage(string stage)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke((MethodInvoker)delegate { UpdateProgressStage(stage); });
                return;
            }
            _statusStageLabel.Text = stage;
        }

        private async void OnReviseClick(object sender, EventArgs e)
        {
            string correction = _correctionBox.Text.Trim();
            if (correction.Length == 0)
            {
                MessageBox.Show(this, "Escribe qué quieres corregir o mejorar en el borrador.", "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _correctionBox.Focus();
                return;
            }

            List<string> errors = _config.Validate();
            if (errors.Count > 0)
            {
                MessageBox.Show(this, errors[0], "Infoal MCP AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                OnOpenSettingsClick(sender, e);
                return;
            }

            _reviseBtn.Enabled = false;
            _statusPanel.Visible = true;
            _statusPanel.BackColor = UiTheme.CardBg;
            _progressBar.Visible = true;
            _statusStageLabel.ForeColor = UiTheme.TextMain;
            _statusStageLabel.Text = _saveToMcpCheck.Checked
                ? "Guardando aprendizaje en el MCP y reescribiendo..."
                : "Reescribiendo borrador...";

            try
            {
                string currentDraft = ReplyInjector.ExtractCurrentDraftFromMail(
                    _composeMail,
                    _session.OriginalPlainSuffix);
                string composeSubj = EmailThreadExtractor.SafeSubject(_composeMail);
                string composeTo = EmailThreadExtractor.SafeRecipientsTo(_composeMail);

                ModelOption selectedModel = _modelCombo.SelectedItem as ModelOption;
                string modelOverride = selectedModel != null ? selectedModel.Id : "";
                bool saveToMcp = _saveToMcpCheck.Checked;

                AgentResult result = await AgentService.ReviseEmailReplyAsync(
                    _config,
                    _session.FormattedThread,
                    composeSubj,
                    composeTo,
                    currentDraft,
                    correction,
                    saveToMcp,
                    _session.History,
                    modelOverride,
                    delegate(string stage, List<McpLogEntry> log)
                    {
                        UpdateProgressStage(stage);
                    });

                string updatedSuffix;
                ReplyInjector.UpdateExistingComposeDraft(
                    _composeMail,
                    result.Draft,
                    _session.OriginalPlainSuffix,
                    out updatedSuffix);

                if (updatedSuffix != null)
                {
                    _session.OriginalPlainSuffix = updatedSuffix;
                }
                _session.Subject = composeSubj;
                for (int i = 0; i < result.McpLog.Count; i++)
                {
                    _session.McpLog.Add(result.McpLog[i]);
                }

                RevisionHistoryEntry hist = new RevisionHistoryEntry();
                hist.Correction = correction;
                hist.SavedToMcp = saveToMcp;
                for (int i = 0; i < result.McpLog.Count; i++)
                {
                    hist.McpToolsUsed.Add(result.McpLog[i].Tool);
                }
                _session.History.Add(hist);
                SessionStore.SaveSession(_session);

                RefreshSessionLogUi();
                _progressBar.Visible = false;
                _statusPanel.BackColor = UiTheme.OkBg;
                _statusStageLabel.ForeColor = UiTheme.OkText;

                if (result.McpLog.Count > 0)
                {
                    List<string> names = new List<string>();
                    for (int i = 0; i < result.McpLog.Count; i++) names.Add(result.McpLog[i].Tool);
                    _statusStageLabel.Text = "Borrador actualizado. MCP ejecutó: " + string.Join(", ", names) + ".";
                }
                else
                {
                    _statusStageLabel.Text = "Borrador actualizado en la ventana de redacción.";
                }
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
                    _reviseBtn.Enabled = true;
                }
            }
        }
    }
}
