using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using InfoalMcpAi.Core;

namespace InfoalMcpAi.UI
{
    public sealed class OptionsForm : Form
    {
        private AppConfig _currentConfig;
        private string _activeProvider;
        private bool _suppressProviderEvents;

        private Label _statusBadge;
        private TextBox _mcpUrlBox;
        private ComboBox _mcpAuthTypeCombo;
        private Label _mcpHeaderLabel;
        private TextBox _mcpAuthHeaderBox;
        private Label _mcpTokenLabel;
        private TextBox _mcpAuthTokenBox;
        private Button _toggleMcpTokenBtn;
        private Button _testMcpBtn;
        private Label _mcpTestStatus;
        private ListBox _mcpToolsList;

        private RadioButton _rbClaude;
        private RadioButton _rbGemini;
        private RadioButton _rbOpenAi;
        private Label _apiKeyLabel;
        private TextBox _apiKeyBox;
        private Button _toggleApiKeyBtn;
        private Button _refreshModelsBtn;
        private Label _modelsStatus;
        private ComboBox _modelSelect;
        private TextBox _customModelBox;
        private TextBox _baseUrlBox;

        private ComboBox _replyTypeCombo;
        private NumericUpDown _maxRoundsUpDown;
        private CheckBox _chkIncludeThread;
        private CheckBox _chkAutoSaveEmail;
        private CheckBox _chkAutoSaveCorrections;
        private CheckBox _chkAutoGenerateOnOpen;
        private TextBox _customInstructionsBox;

        private CheckBox _chkIncludeKeysOnExport;
        private Button _exportBtn;
        private Button _importBtn;
        private Label _saveStatusLabel;
        private Button _saveBtn;

        public OptionsForm()
        {
            _currentConfig = AppConfig.Load();
            _activeProvider = string.IsNullOrWhiteSpace(_currentConfig.Provider) ? "claude" : _currentConfig.Provider;
            InitializeUi();
            ApplyConfigToUi(_currentConfig);
        }

        private void InitializeUi()
        {
            Text = "Configuración — Infoal MCP AI (Outlook)";
            Size = new Size(760, 820);
            MinimumSize = new Size(720, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.PageBg;
            Font = UiTheme.RegularFont(9.5f);
            ForeColor = UiTheme.TextMain;
            Icon = IconFactory.CreateWindowIcon();

            Panel scrollHost = new Panel();
            scrollHost.Dock = DockStyle.Fill;
            scrollHost.AutoScroll = true;
            scrollHost.Padding = new Padding(18, 16, 18, 76);
            Controls.Add(scrollHost);

            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = 58;
            bottomBar.BackColor = UiTheme.CardBg;
            bottomBar.Padding = new Padding(18, 10, 18, 10);
            Controls.Add(bottomBar);

            _saveStatusLabel = new Label();
            _saveStatusLabel.AutoSize = false;
            _saveStatusLabel.Location = new Point(18, 18);
            _saveStatusLabel.Size = new Size(490, 22);
            _saveStatusLabel.Font = UiTheme.BoldFont(9f);
            bottomBar.Controls.Add(_saveStatusLabel);

            _saveBtn = new Button();
            _saveBtn.Text = "Guardar configuración";
            _saveBtn.Size = new Size(190, 36);
            _saveBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _saveBtn.Location = new Point(bottomBar.Width - 208, 11);
            UiTheme.StylePrimaryButton(_saveBtn);
            _saveBtn.Click += OnSaveClick;
            bottomBar.Controls.Add(_saveBtn);

            int cardWidth = 696;
            int y = 14;

            // CABECERA
            Panel headerPanel = new Panel();
            headerPanel.Location = new Point(18, y);
            headerPanel.Size = new Size(cardWidth, 54);
            scrollHost.Controls.Add(headerPanel);

            PictureBox logoBox = new PictureBox();
            logoBox.Image = IconFactory.CreateBrandBitmap(40);
            logoBox.Size = new Size(40, 40);
            logoBox.Location = new Point(0, 6);
            headerPanel.Controls.Add(logoBox);

            Label titleLbl = new Label();
            titleLbl.Text = "Infoal MCP AI";
            titleLbl.Font = UiTheme.BoldFont(14f);
            titleLbl.AutoSize = true;
            titleLbl.Location = new Point(50, 2);
            headerPanel.Controls.Add(titleLbl);

            Label subLbl = new Label();
            subLbl.Text = "Configura el servidor MCP de tu empresa y tu proveedor de IA (Claude, Gemini u OpenAI).";
            subLbl.ForeColor = UiTheme.TextMuted;
            subLbl.AutoSize = true;
            subLbl.Location = new Point(50, 28);
            headerPanel.Controls.Add(subLbl);

            _statusBadge = new Label();
            _statusBadge.AutoSize = false;
            _statusBadge.TextAlign = ContentAlignment.MiddleCenter;
            _statusBadge.Font = UiTheme.BoldFont(8.5f);
            _statusBadge.Size = new Size(165, 26);
            _statusBadge.Location = new Point(cardWidth - 165, 10);
            headerPanel.Controls.Add(_statusBadge);

            y += 64;

            // SECCIÓN 1: SERVIDOR MCP
            Panel card1 = UiTheme.CreateCardPanel(cardWidth);
            card1.Location = new Point(18, y);
            int c1y = 14;

            AddSectionHeader(card1, "1. Servidor MCP (Conocimiento y Aprendizaje)", "Streamable HTTP (JSON-RPC 2.0)", ref c1y);

            AddFieldLabel(card1, "URL del endpoint MCP *", 14, ref c1y);
            _mcpUrlBox = new TextBox();
            _mcpUrlBox.Location = new Point(14, c1y);
            _mcpUrlBox.Width = cardWidth - 30;
            card1.Controls.Add(_mcpUrlBox);
            c1y += 28;

            Label mcpHint = new Label();
            mcpHint.Text = "Cada cliente puede apuntar a su propia URL MCP (ej. https://mcp.tudominio.com/mcp).";
            mcpHint.ForeColor = UiTheme.TextMuted;
            mcpHint.Font = UiTheme.RegularFont(8.5f);
            mcpHint.AutoSize = true;
            mcpHint.Location = new Point(14, c1y);
            card1.Controls.Add(mcpHint);
            c1y += 24;

            Label authLbl = new Label();
            authLbl.Text = "Autenticación MCP";
            authLbl.Font = UiTheme.BoldFont(9f);
            authLbl.AutoSize = true;
            authLbl.Location = new Point(14, c1y);
            card1.Controls.Add(authLbl);

            _mcpHeaderLabel = new Label();
            _mcpHeaderLabel.Text = "Nombre de la cabecera HTTP";
            _mcpHeaderLabel.Font = UiTheme.BoldFont(9f);
            _mcpHeaderLabel.AutoSize = true;
            _mcpHeaderLabel.Location = new Point(360, c1y);
            card1.Controls.Add(_mcpHeaderLabel);
            c1y += 20;

            _mcpAuthTypeCombo = new ComboBox();
            _mcpAuthTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _mcpAuthTypeCombo.Location = new Point(14, c1y);
            _mcpAuthTypeCombo.Width = 330;
            _mcpAuthTypeCombo.Items.Add("Sin autenticación");
            _mcpAuthTypeCombo.Items.Add("Bearer Token (Authorization: Bearer ...)");
            _mcpAuthTypeCombo.Items.Add("Cabecera HTTP personalizada");
            _mcpAuthTypeCombo.SelectedIndexChanged += delegate { UpdateAuthVisibility(); };
            card1.Controls.Add(_mcpAuthTypeCombo);

            _mcpAuthHeaderBox = new TextBox();
            _mcpAuthHeaderBox.Location = new Point(360, c1y);
            _mcpAuthHeaderBox.Width = cardWidth - 376;
            card1.Controls.Add(_mcpAuthHeaderBox);
            c1y += 34;

            _mcpTokenLabel = new Label();
            _mcpTokenLabel.Text = "Token / API Key del MCP";
            _mcpTokenLabel.Font = UiTheme.BoldFont(9f);
            _mcpTokenLabel.AutoSize = true;
            _mcpTokenLabel.Location = new Point(14, c1y);
            card1.Controls.Add(_mcpTokenLabel);
            c1y += 20;

            _mcpAuthTokenBox = new TextBox();
            _mcpAuthTokenBox.UseSystemPasswordChar = true;
            _mcpAuthTokenBox.Location = new Point(14, c1y);
            _mcpAuthTokenBox.Width = cardWidth - 110;
            card1.Controls.Add(_mcpAuthTokenBox);

            _toggleMcpTokenBtn = new Button();
            _toggleMcpTokenBtn.Text = "Ver";
            _toggleMcpTokenBtn.Size = new Size(72, 25);
            _toggleMcpTokenBtn.Location = new Point(cardWidth - 88, c1y - 1);
            UiTheme.StyleSecondaryButton(_toggleMcpTokenBtn);
            _toggleMcpTokenBtn.Click += delegate
            {
                ToggleSecret(_mcpAuthTokenBox, _toggleMcpTokenBtn);
            };
            card1.Controls.Add(_toggleMcpTokenBtn);
            c1y += 34;

            _testMcpBtn = new Button();
            _testMcpBtn.Text = "Probar conexión MCP";
            _testMcpBtn.Size = new Size(165, 32);
            _testMcpBtn.Location = new Point(14, c1y);
            UiTheme.StyleSecondaryButton(_testMcpBtn);
            _testMcpBtn.Click += OnTestMcpClick;
            card1.Controls.Add(_testMcpBtn);

            _mcpTestStatus = new Label();
            _mcpTestStatus.AutoSize = false;
            _mcpTestStatus.Location = new Point(188, c1y + 6);
            _mcpTestStatus.Size = new Size(cardWidth - 204, 22);
            card1.Controls.Add(_mcpTestStatus);
            c1y += 40;

            _mcpToolsList = new ListBox();
            _mcpToolsList.Location = new Point(14, c1y);
            _mcpToolsList.Size = new Size(cardWidth - 30, 82);
            _mcpToolsList.Visible = false;
            card1.Controls.Add(_mcpToolsList);

            card1.Height = c1y + 12;
            scrollHost.Controls.Add(card1);
            y += card1.Height + 14;

            // SECCIÓN 2: PROVEEDOR Y MODELO DE IA
            Panel card2 = UiTheme.CreateCardPanel(cardWidth);
            card2.Location = new Point(18, y);
            int c2y = 14;

            AddSectionHeader(card2, "2. Proveedor y Modelo de IA", "Las claves se guardan por proveedor", ref c2y);

            _rbClaude = new RadioButton();
            _rbClaude.Text = "Claude (Anthropic)";
            _rbClaude.Font = UiTheme.BoldFont(9.5f);
            _rbClaude.AutoSize = true;
            _rbClaude.Location = new Point(14, c2y);
            _rbClaude.CheckedChanged += OnProviderRadioChanged;
            card2.Controls.Add(_rbClaude);

            _rbGemini = new RadioButton();
            _rbGemini.Text = "Gemini (Google)";
            _rbGemini.Font = UiTheme.BoldFont(9.5f);
            _rbGemini.AutoSize = true;
            _rbGemini.Location = new Point(240, c2y);
            _rbGemini.CheckedChanged += OnProviderRadioChanged;
            card2.Controls.Add(_rbGemini);

            _rbOpenAi = new RadioButton();
            _rbOpenAi.Text = "OpenAI (GPT)";
            _rbOpenAi.Font = UiTheme.BoldFont(9.5f);
            _rbOpenAi.AutoSize = true;
            _rbOpenAi.Location = new Point(460, c2y);
            _rbOpenAi.CheckedChanged += OnProviderRadioChanged;
            card2.Controls.Add(_rbOpenAi);
            c2y += 30;

            _apiKeyLabel = new Label();
            _apiKeyLabel.Text = "API Key *";
            _apiKeyLabel.Font = UiTheme.BoldFont(9f);
            _apiKeyLabel.AutoSize = true;
            _apiKeyLabel.Location = new Point(14, c2y);
            card2.Controls.Add(_apiKeyLabel);
            c2y += 20;

            _apiKeyBox = new TextBox();
            _apiKeyBox.UseSystemPasswordChar = true;
            _apiKeyBox.Location = new Point(14, c2y);
            _apiKeyBox.Width = cardWidth - 110;
            card2.Controls.Add(_apiKeyBox);

            _toggleApiKeyBtn = new Button();
            _toggleApiKeyBtn.Text = "Ver";
            _toggleApiKeyBtn.Size = new Size(72, 25);
            _toggleApiKeyBtn.Location = new Point(cardWidth - 88, c2y - 1);
            UiTheme.StyleSecondaryButton(_toggleApiKeyBtn);
            _toggleApiKeyBtn.Click += delegate
            {
                ToggleSecret(_apiKeyBox, _toggleApiKeyBtn);
            };
            card2.Controls.Add(_toggleApiKeyBtn);
            c2y += 32;

            _refreshModelsBtn = new Button();
            _refreshModelsBtn.Text = "Cargar modelos de la API";
            _refreshModelsBtn.Size = new Size(190, 30);
            _refreshModelsBtn.Location = new Point(14, c2y);
            UiTheme.StyleSecondaryButton(_refreshModelsBtn);
            _refreshModelsBtn.Click += OnRefreshModelsClick;
            card2.Controls.Add(_refreshModelsBtn);

            _modelsStatus = new Label();
            _modelsStatus.AutoSize = false;
            _modelsStatus.Location = new Point(214, c2y + 6);
            _modelsStatus.Size = new Size(cardWidth - 230, 22);
            card2.Controls.Add(_modelsStatus);
            c2y += 40;

            Label defModelLbl = new Label();
            defModelLbl.Text = "Modelo por defecto (cargado de la API)";
            defModelLbl.Font = UiTheme.BoldFont(9f);
            defModelLbl.AutoSize = true;
            defModelLbl.Location = new Point(14, c2y);
            card2.Controls.Add(defModelLbl);

            Label customModelLbl = new Label();
            customModelLbl.Text = "Modelo personalizado (opcional)";
            customModelLbl.Font = UiTheme.BoldFont(9f);
            customModelLbl.AutoSize = true;
            customModelLbl.Location = new Point(360, c2y);
            card2.Controls.Add(customModelLbl);
            c2y += 20;

            _modelSelect = new ComboBox();
            _modelSelect.DropDownStyle = ComboBoxStyle.DropDownList;
            _modelSelect.Location = new Point(14, c2y);
            _modelSelect.Width = 330;
            card2.Controls.Add(_modelSelect);

            _customModelBox = new TextBox();
            _customModelBox.Location = new Point(360, c2y);
            _customModelBox.Width = cardWidth - 376;
            card2.Controls.Add(_customModelBox);
            c2y += 32;

            AddFieldLabel(card2, "URL base personalizada de la API (opcional — déjalo vacío para el endpoint oficial)", 14, ref c2y);
            _baseUrlBox = new TextBox();
            _baseUrlBox.Location = new Point(14, c2y);
            _baseUrlBox.Width = cardWidth - 30;
            card2.Controls.Add(_baseUrlBox);
            c2y += 34;

            card2.Height = c2y + 8;
            scrollHost.Controls.Add(card2);
            y += card2.Height + 14;

            // SECCIÓN 3: COMPORTAMIENTO Y CONOCIMIENTO
            Panel card3 = UiTheme.CreateCardPanel(cardWidth);
            card3.Location = new Point(18, y);
            int c3y = 14;

            AddSectionHeader(card3, "3. Comportamiento y Aprendizaje en MCP", "", ref c3y);

            Label replyModeLbl = new Label();
            replyModeLbl.Text = "Modo de respuesta predeterminado";
            replyModeLbl.Font = UiTheme.BoldFont(9f);
            replyModeLbl.AutoSize = true;
            replyModeLbl.Location = new Point(14, c3y);
            card3.Controls.Add(replyModeLbl);

            Label roundsLbl = new Label();
            roundsLbl.Text = "Máximo de llamadas MCP por turno";
            roundsLbl.Font = UiTheme.BoldFont(9f);
            roundsLbl.AutoSize = true;
            roundsLbl.Location = new Point(360, c3y);
            card3.Controls.Add(roundsLbl);
            c3y += 20;

            _replyTypeCombo = new ComboBox();
            _replyTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _replyTypeCombo.Location = new Point(14, c3y);
            _replyTypeCombo.Width = 330;
            _replyTypeCombo.Items.Add("Responder solo al remitente");
            _replyTypeCombo.Items.Add("Responder a todos");
            card3.Controls.Add(_replyTypeCombo);

            _maxRoundsUpDown = new NumericUpDown();
            _maxRoundsUpDown.Minimum = 1;
            _maxRoundsUpDown.Maximum = 20;
            _maxRoundsUpDown.Value = 8;
            _maxRoundsUpDown.Location = new Point(360, c3y);
            _maxRoundsUpDown.Width = 120;
            card3.Controls.Add(_maxRoundsUpDown);
            c3y += 34;

            _chkIncludeThread = AddCheckRow(
                card3,
                "Analizar todo el hilo del correo (conversación), no solo el último mensaje",
                ref c3y);
            _chkAutoSaveEmail = AddCheckRow(
                card3,
                "Permitir guardar automáticamente en el MCP datos nuevos relevantes encontrados en los correos",
                ref c3y);
            _chkAutoSaveCorrections = AddCheckRow(
                card3,
                "Marcar por defecto \"Guardar corrección automáticamente en el MCP\" al reescribir borradores",
                ref c3y);
            _chkAutoGenerateOnOpen = AddCheckRow(
                card3,
                "Generar borrador automáticamente en 1 clic al pulsar \"Responder con IA\" en un correo",
                ref c3y);

            c3y += 6;
            AddFieldLabel(card3, "Instrucciones adicionales para el asistente (opcional)", 14, ref c3y);
            _customInstructionsBox = new TextBox();
            _customInstructionsBox.Multiline = true;
            _customInstructionsBox.ScrollBars = ScrollBars.Vertical;
            _customInstructionsBox.Location = new Point(14, c3y);
            _customInstructionsBox.Size = new Size(cardWidth - 30, 62);
            card3.Controls.Add(_customInstructionsBox);
            c3y += 72;

            card3.Height = c3y + 6;
            scrollHost.Controls.Add(card3);
            y += card3.Height + 14;

            // SECCIÓN 4: IMPORTAR / EXPORTAR JSON
            Panel card4 = UiTheme.CreateCardPanel(cardWidth);
            card4.Location = new Point(18, y);
            int c4y = 14;

            AddSectionHeader(card4, "4. Compartir o respaldar configuración (JSON)", "100% compatible con Thunderbird", ref c4y);

            _chkIncludeKeysOnExport = new CheckBox();
            _chkIncludeKeysOnExport.Text = "Incluir API Keys y tokens al exportar";
            _chkIncludeKeysOnExport.AutoSize = true;
            _chkIncludeKeysOnExport.Location = new Point(14, c4y + 5);
            card4.Controls.Add(_chkIncludeKeysOnExport);

            _exportBtn = new Button();
            _exportBtn.Text = "Exportar JSON";
            _exportBtn.Size = new Size(130, 30);
            _exportBtn.Location = new Point(390, c4y);
            UiTheme.StyleSecondaryButton(_exportBtn);
            _exportBtn.Click += OnExportClick;
            card4.Controls.Add(_exportBtn);

            _importBtn = new Button();
            _importBtn.Text = "Importar JSON";
            _importBtn.Size = new Size(130, 30);
            _importBtn.Location = new Point(530, c4y);
            UiTheme.StyleSecondaryButton(_importBtn);
            _importBtn.Click += OnImportClick;
            card4.Controls.Add(_importBtn);
            c4y += 42;

            card4.Height = c4y;
            scrollHost.Controls.Add(card4);
        }

        private static void AddSectionHeader(Panel card, string title, string rightHint, ref int y)
        {
            Label h = new Label();
            h.Text = title;
            h.Font = UiTheme.BoldFont(10.5f);
            h.AutoSize = true;
            h.Location = new Point(14, y);
            card.Controls.Add(h);

            if (!string.IsNullOrEmpty(rightHint))
            {
                Label hint = new Label();
                hint.Text = rightHint;
                hint.ForeColor = UiTheme.TextMuted;
                hint.Font = UiTheme.RegularFont(8.5f);
                hint.AutoSize = true;
                hint.Location = new Point(card.Width - 230, y + 3);
                card.Controls.Add(hint);
            }

            y += 28;
            Panel sep = new Panel();
            sep.BackColor = UiTheme.BorderColor;
            sep.Location = new Point(14, y);
            sep.Size = new Size(card.Width - 30, 1);
            card.Controls.Add(sep);
            y += 12;
        }

        private static void AddFieldLabel(Panel card, string text, int x, ref int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = UiTheme.BoldFont(9f);
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            card.Controls.Add(lbl);
            y += 20;
        }

        private static CheckBox AddCheckRow(Panel card, string text, ref int y)
        {
            CheckBox chk = new CheckBox();
            chk.Text = text;
            chk.AutoSize = true;
            chk.Location = new Point(14, y);
            card.Controls.Add(chk);
            y += 26;
            return chk;
        }

        private static void ToggleSecret(TextBox box, Button btn)
        {
            box.UseSystemPasswordChar = !box.UseSystemPasswordChar;
            btn.Text = box.UseSystemPasswordChar ? "Ver" : "Ocultar";
        }

        private string SelectedAuthTypeCode()
        {
            if (_mcpAuthTypeCombo.SelectedIndex == 1) return "bearer";
            if (_mcpAuthTypeCombo.SelectedIndex == 2) return "header";
            return "none";
        }

        private void UpdateAuthVisibility()
        {
            string mode = SelectedAuthTypeCode();
            bool hasToken = mode != "none";
            bool isHeader = mode == "header";

            _mcpHeaderLabel.Visible = isHeader;
            _mcpAuthHeaderBox.Visible = isHeader;
            _mcpTokenLabel.Visible = hasToken;
            _mcpAuthTokenBox.Visible = hasToken;
            _toggleMcpTokenBtn.Visible = hasToken;
        }

        private void StoreCurrentProviderInputsIntoDraft()
        {
            _currentConfig.Provider = _activeProvider;
            ModelOption selectedOpt = _modelSelect.SelectedItem as ModelOption;
            if (selectedOpt != null && !string.IsNullOrEmpty(selectedOpt.Id))
            {
                _currentConfig.Models[_activeProvider] = selectedOpt.Id;
            }
            _currentConfig.CustomModels[_activeProvider] = _customModelBox.Text.Trim();
            _currentConfig.ApiKeys[_activeProvider] = _apiKeyBox.Text.Trim();
            _currentConfig.BaseUrls[_activeProvider] = _baseUrlBox.Text.Trim();
        }

        private void RenderProviderFields(string provider)
        {
            _suppressProviderEvents = true;
            try
            {
                _activeProvider = AppConfig.ProviderCatalog.ContainsKey(provider) ? provider : "claude";
                ProviderMeta meta = AppConfig.ProviderCatalog[_activeProvider];

                _rbClaude.Checked = _activeProvider == "claude";
                _rbGemini.Checked = _activeProvider == "gemini";
                _rbOpenAi.Checked = _activeProvider == "openai";

                _apiKeyLabel.Text = "API Key de " + meta.Label + " *";
                _apiKeyBox.Text = _currentConfig.ApiKeys.ContainsKey(_activeProvider) ? _currentConfig.ApiKeys[_activeProvider] : "";
                _customModelBox.Text = _currentConfig.CustomModels.ContainsKey(_activeProvider) ? _currentConfig.CustomModels[_activeProvider] : "";
                _baseUrlBox.Text = _currentConfig.BaseUrls.ContainsKey(_activeProvider) ? _currentConfig.BaseUrls[_activeProvider] : "";

                List<ModelOption> downloaded = _currentConfig.GetDownloadedModels(_activeProvider);
                string savedModel = _currentConfig.Models.ContainsKey(_activeProvider)
                    ? (_currentConfig.Models[_activeProvider] ?? "").Trim()
                    : "";

                _modelSelect.Items.Clear();
                if (downloaded.Count == 0)
                {
                    if (savedModel.Length > 0)
                    {
                        ModelOption opt = new ModelOption(savedModel, savedModel + " (pulsa «Cargar modelos de la API»)");
                        _modelSelect.Items.Add(opt);
                        _modelSelect.SelectedIndex = 0;
                        _modelSelect.Enabled = true;
                    }
                    else
                    {
                        _modelSelect.Items.Add(new ModelOption("", "Pulsa «Cargar modelos de la API» primero"));
                        _modelSelect.SelectedIndex = 0;
                        _modelSelect.Enabled = false;
                    }
                }
                else
                {
                    _modelSelect.Enabled = true;
                    int selIdx = 0;
                    for (int i = 0; i < downloaded.Count; i++)
                    {
                        _modelSelect.Items.Add(downloaded[i]);
                        if (string.Equals(downloaded[i].Id, savedModel, StringComparison.Ordinal))
                        {
                            selIdx = i;
                        }
                    }
                    _modelSelect.SelectedIndex = selIdx;
                }

                _modelsStatus.Text = "";
            }
            finally
            {
                _suppressProviderEvents = false;
            }
        }

        private void OnProviderRadioChanged(object sender, EventArgs e)
        {
            if (_suppressProviderEvents)
            {
                return;
            }
            RadioButton rb = sender as RadioButton;
            if (rb == null || !rb.Checked)
            {
                return;
            }
            StoreCurrentProviderInputsIntoDraft();
            if (rb == _rbClaude) RenderProviderFields("claude");
            else if (rb == _rbGemini) RenderProviderFields("gemini");
            else if (rb == _rbOpenAi) RenderProviderFields("openai");
        }

        private AppConfig CollectFormToConfig()
        {
            StoreCurrentProviderInputsIntoDraft();
            AppConfig next = _currentConfig.Clone();
            next.McpUrl = _mcpUrlBox.Text.Trim();
            next.McpAuthType = SelectedAuthTypeCode();
            next.McpAuthHeader = string.IsNullOrWhiteSpace(_mcpAuthHeaderBox.Text) ? "X-API-Key" : _mcpAuthHeaderBox.Text.Trim();
            next.McpAuthToken = _mcpAuthTokenBox.Text.Trim();
            next.Provider = _activeProvider;
            next.ReplyType = _replyTypeCombo.SelectedIndex == 1 ? "replyToAll" : "replyToSender";
            next.MaxToolRounds = (int)_maxRoundsUpDown.Value;
            next.IncludeThread = _chkIncludeThread.Checked;
            next.AutoSaveEmailKnowledge = _chkAutoSaveEmail.Checked;
            next.AutoSaveCorrections = _chkAutoSaveCorrections.Checked;
            next.AutoGenerateOnOpen = _chkAutoGenerateOnOpen.Checked;
            next.CustomInstructions = _customInstructionsBox.Text;
            return next;
        }

        private void ApplyConfigToUi(AppConfig cfg)
        {
            _currentConfig = cfg.Clone();
            _mcpUrlBox.Text = cfg.McpUrl ?? "";
            if (string.Equals(cfg.McpAuthType, "bearer", StringComparison.OrdinalIgnoreCase))
                _mcpAuthTypeCombo.SelectedIndex = 1;
            else if (string.Equals(cfg.McpAuthType, "header", StringComparison.OrdinalIgnoreCase))
                _mcpAuthTypeCombo.SelectedIndex = 2;
            else
                _mcpAuthTypeCombo.SelectedIndex = 0;

            _mcpAuthHeaderBox.Text = string.IsNullOrWhiteSpace(cfg.McpAuthHeader) ? "X-API-Key" : cfg.McpAuthHeader;
            _mcpAuthTokenBox.Text = cfg.McpAuthToken ?? "";

            _replyTypeCombo.SelectedIndex = string.Equals(cfg.ReplyType, "replyToAll", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _maxRoundsUpDown.Value = Math.Max(1, Math.Min(20, cfg.MaxToolRounds));
            _chkIncludeThread.Checked = cfg.IncludeThread;
            _chkAutoSaveEmail.Checked = cfg.AutoSaveEmailKnowledge;
            _chkAutoSaveCorrections.Checked = cfg.AutoSaveCorrections;
            _chkAutoGenerateOnOpen.Checked = cfg.AutoGenerateOnOpen;
            _customInstructionsBox.Text = cfg.CustomInstructions ?? "";

            UpdateAuthVisibility();
            RenderProviderFields(cfg.Provider);
            RenderStatusBadge(cfg);
        }

        private void RenderStatusBadge(AppConfig cfg)
        {
            List<string> errors = cfg.Validate();
            if (errors.Count == 0)
            {
                _statusBadge.Text = "Configurado";
                _statusBadge.BackColor = UiTheme.OkBg;
                _statusBadge.ForeColor = UiTheme.OkText;
            }
            else
            {
                _statusBadge.Text = "Configuración incompleta";
                _statusBadge.BackColor = UiTheme.WarnBg;
                _statusBadge.ForeColor = UiTheme.WarnText;
            }
        }

        private async void OnTestMcpClick(object sender, EventArgs e)
        {
            AppConfig draft = CollectFormToConfig();
            _testMcpBtn.Enabled = false;
            _mcpTestStatus.ForeColor = UiTheme.TextMuted;
            _mcpTestStatus.Text = "Conectando...";
            _mcpToolsList.Items.Clear();

            try
            {
                using (McpClient client = new McpClient(
                    draft.McpUrl,
                    draft.McpAuthType,
                    draft.McpAuthHeader,
                    draft.McpAuthToken))
                {
                    McpTestResult res = await client.TestConnectionAsync();
                    string ver = string.IsNullOrWhiteSpace(res.ServerVersion) ? "" : (" v" + res.ServerVersion);
                    _mcpTestStatus.ForeColor = UiTheme.OkText;
                    _mcpTestStatus.Text = string.Format(
                        "Conectado a {0}{1} ({2} herramientas).",
                        res.ServerName, ver, res.Tools.Count);

                    for (int i = 0; i < res.Tools.Count; i++)
                    {
                        McpToolDefinition t = res.Tools[i];
                        string line = string.IsNullOrWhiteSpace(t.Description)
                            ? t.Name
                            : (t.Name + " — " + t.Description);
                        _mcpToolsList.Items.Add(line);
                    }
                    if (!_mcpToolsList.Visible && res.Tools.Count > 0)
                    {
                        _mcpToolsList.Visible = true;
                        _mcpToolsList.Parent.Height += 90;
                    }
                    await client.CloseAsync();
                }
            }
            catch (Exception ex)
            {
                _mcpTestStatus.ForeColor = UiTheme.ErrText;
                _mcpTestStatus.Text = ex.Message;
            }
            finally
            {
                _testMcpBtn.Enabled = true;
            }
        }

        private async void OnRefreshModelsClick(object sender, EventArgs e)
        {
            StoreCurrentProviderInputsIntoDraft();
            _refreshModelsBtn.Enabled = false;
            _modelsStatus.ForeColor = UiTheme.TextMuted;
            _modelsStatus.Text = "Cargando modelos...";

            try
            {
                List<ModelOption> models = await LlmProviders.ListProviderModelsAsync(
                    _activeProvider,
                    _apiKeyBox.Text.Trim(),
                    _baseUrlBox.Text.Trim());

                if (models == null || models.Count == 0)
                {
                    _modelsStatus.ForeColor = UiTheme.ErrText;
                    _modelsStatus.Text = "La API no devolvió modelos compatibles.";
                    return;
                }

                ModelOption prev = _modelSelect.SelectedItem as ModelOption;
                string prevId = prev != null ? prev.Id : "";
                bool keepPrev = false;
                for (int i = 0; i < models.Count; i++)
                {
                    if (string.Equals(models[i].Id, prevId, StringComparison.Ordinal))
                    {
                        keepPrev = true;
                        break;
                    }
                }

                _currentConfig.FetchedModels[_activeProvider] = models;
                _currentConfig.Models[_activeProvider] = keepPrev ? prevId : models[0].Id;
                RenderProviderFields(_activeProvider);

                AppConfig toSave = CollectFormToConfig();
                toSave.Save();
                ApplyConfigToUi(toSave);

                _modelsStatus.ForeColor = UiTheme.OkText;
                _modelsStatus.Text = string.Format("{0} modelos cargados y guardados. Elige el modelo por defecto.", models.Count);
            }
            catch (Exception ex)
            {
                _modelsStatus.ForeColor = UiTheme.ErrText;
                _modelsStatus.Text = ex.Message;
            }
            finally
            {
                _refreshModelsBtn.Enabled = true;
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            try
            {
                AppConfig next = CollectFormToConfig();
                next.Save();
                ApplyConfigToUi(next);

                List<string> errors = next.Validate();
                if (errors.Count == 0)
                {
                    _saveStatusLabel.ForeColor = UiTheme.OkText;
                    _saveStatusLabel.Text = "Configuración guardada y lista para usar.";
                }
                else
                {
                    _saveStatusLabel.ForeColor = UiTheme.ErrText;
                    _saveStatusLabel.Text = "Guardada con avisos: " + errors[0];
                }
            }
            catch (Exception ex)
            {
                _saveStatusLabel.ForeColor = UiTheme.ErrText;
                _saveStatusLabel.Text = ex.Message;
            }
        }

        private void OnExportClick(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "Archivo JSON (*.json)|*.json";
                sfd.FileName = "infoal-mcp-ai-config.json";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        AppConfig draft = CollectFormToConfig();
                        File.WriteAllText(sfd.FileName, draft.ToJson(_chkIncludeKeysOnExport.Checked), Encoding.UTF8);
                        _saveStatusLabel.ForeColor = UiTheme.OkText;
                        _saveStatusLabel.Text = "Archivo JSON exportado correctamente.";
                    }
                    catch (Exception ex)
                    {
                        _saveStatusLabel.ForeColor = UiTheme.ErrText;
                        _saveStatusLabel.Text = "Error al exportar: " + ex.Message;
                    }
                }
            }
        }

        private void OnImportClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "Archivo JSON (*.json)|*.json";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        string text = File.ReadAllText(ofd.FileName, Encoding.UTF8);
                        AppConfig imported = AppConfig.FromJson(text);
                        imported.Save();
                        ApplyConfigToUi(imported);
                        _saveStatusLabel.ForeColor = UiTheme.OkText;
                        _saveStatusLabel.Text = "Configuración importada y guardada correctamente.";
                    }
                    catch (Exception ex)
                    {
                        _saveStatusLabel.ForeColor = UiTheme.ErrText;
                        _saveStatusLabel.Text = "Error al importar JSON: " + ex.Message;
                    }
                }
            }
        }
    }
}
