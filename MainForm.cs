using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using NLog;
using NLog.Config;
using NLog.Layouts;

namespace DataSender
{
    public class MainForm : Form
    {
        // ─── Constants ───────────────────────────────────────────────

        private static readonly string[] ParamNames =
        {
            "temp", "o3", "no", "no2", "nox", "so2", "co",
            "presion", "temp_ambiente", "humedad_rel", "dir_viento",
            "rad_sol", "pm10", "pm2_5", "cot", "co2", "o3_2"
        };

        // ─── UI Controls ────────────────────────────────────────────
        private TextBox txtEmail, txtPassword, txtApiUrl, txtDataFile;
        private Button btnLogin, btnSelectStation, btnStartStop, btnConfigMapping, btnBrowseFile;
        private ComboBox cmbEstaciones, cmbFrequency;
        private RichTextBox rtbLog;
        private Label lblLoginStatus, lblStationInfo, lblMonitorStatus;

        // ─── State ──────────────────────────────────────────────────
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private Configuracion _config;
        private ApiClient _apiClient;
        private MonitorArchivo _monitor;
        private ConcurrentQueue<string> _eventQueue;
        private CancellationTokenSource _monitorCts;
        private bool _isMonitoring;
        private List<JObject> _estaciones;
        private RichTextBoxTarget _uiLogTarget;

        // ─── Constructor ────────────────────────────────────────────
        public MainForm()
        {
            InitializeControls();
        }

        // ─── UI Setup ───────────────────────────────────────────────
        private void InitializeControls()
        {
            Text = "DataSender — Estación Ambiental";
            Size = new Size(770, 700);
            MinimumSize = new Size(770, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            Icon = SystemIcons.Application;

            // ── Login GroupBox ─────────────────────────────────
            var grpLogin = new GroupBox
            {
                Text = "Conexión",
                Location = new Point(12, 8),
                Size = new Size(730, 135),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            grpLogin.Controls.Add(new Label
            { Text = "Email:", Location = new Point(15, 30), AutoSize = true });

            txtEmail = new TextBox
            { Location = new Point(100, 27), Size = new Size(250, 23) };
            grpLogin.Controls.Add(txtEmail);

            grpLogin.Controls.Add(new Label
            { Text = "Contraseña:", Location = new Point(15, 60), AutoSize = true });

            txtPassword = new TextBox
            {
                Location = new Point(100, 57), Size = new Size(250, 23),
                UseSystemPasswordChar = true
            };
            grpLogin.Controls.Add(txtPassword);

            grpLogin.Controls.Add(new Label
            { Text = "API URL:", Location = new Point(15, 90), AutoSize = true });

            txtApiUrl = new TextBox
            {
                Location = new Point(100, 87), Size = new Size(250, 23)
            };
            grpLogin.Controls.Add(txtApiUrl);

            btnLogin = new Button
            {
                Text = "Conectar",
                Location = new Point(370, 27), Size = new Size(120, 83),
                BackColor = Color.FromArgb(0, 122, 204),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.Click += BtnLogin_Click;
            grpLogin.Controls.Add(btnLogin);

            lblLoginStatus = new Label
            {
                Text = "● Desconectado",
                ForeColor = Color.FromArgb(180, 80, 80),
                Location = new Point(510, 40),
                Size = new Size(200, 23),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            grpLogin.Controls.Add(lblLoginStatus);
            Controls.Add(grpLogin);

            // ── Station GroupBox ───────────────────────────────
            var grpStation = new GroupBox
            {
                Text = "Estación",
                Location = new Point(12, 148),
                Size = new Size(730, 70),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            cmbEstaciones = new ComboBox
            {
                Location = new Point(15, 28), Size = new Size(400, 23),
                DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false
            };
            grpStation.Controls.Add(cmbEstaciones);

            btnSelectStation = new Button
            {
                Text = "Seleccionar",
                Location = new Point(425, 26), Size = new Size(110, 28),
                Enabled = false, Cursor = Cursors.Hand
            };
            btnSelectStation.Click += BtnSelectStation_Click;
            grpStation.Controls.Add(btnSelectStation);

            lblStationInfo = new Label
            {
                Text = "", Location = new Point(545, 30),
                Size = new Size(175, 20), ForeColor = Color.Gray
            };
            grpStation.Controls.Add(lblStationInfo);
            Controls.Add(grpStation);

            // ── Monitoring GroupBox ────────────────────────────
            var grpMonitor = new GroupBox
            {
                Text = "Monitoreo",
                Location = new Point(12, 223),
                Size = new Size(730, 145),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            grpMonitor.Controls.Add(new Label
            { Text = "Archivo:", Location = new Point(15, 30), AutoSize = true });

            txtDataFile = new TextBox
            {
                Location = new Point(80, 27), Size = new Size(580, 23)
            };
            grpMonitor.Controls.Add(txtDataFile);

            btnBrowseFile = new Button
            {
                Text = "...", Location = new Point(665, 26), Size = new Size(40, 25), Cursor = Cursors.Hand
            };
            btnBrowseFile.Click += BtnBrowseFile_Click;
            grpMonitor.Controls.Add(btnBrowseFile);

            grpMonitor.Controls.Add(new Label
            { Text = "Frecuencia:", Location = new Point(15, 60), AutoSize = true });

            cmbFrequency = new ComboBox
            {
                Location = new Point(90, 57), Size = new Size(180, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbFrequency.Items.AddRange(new object[] {
                "Inmediato (al cambiar)",
                "Cada 1 minuto",
                "Cada 5 minutos",
                "Cada 10 minutos",
                "Cada 15 minutos",
                "Cada 30 minutos",
                "Cada 60 minutos"
            });
            cmbFrequency.SelectedIndex = 0;
            grpMonitor.Controls.Add(cmbFrequency);

            btnStartStop = new Button
            {
                Text = "▶  Iniciar Monitoreo",
                Location = new Point(15, 98), Size = new Size(170, 32),
                Enabled = false, Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(92, 184, 92),
                ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnStartStop.FlatAppearance.BorderSize = 0;
            btnStartStop.Click += BtnStartStop_Click;
            grpMonitor.Controls.Add(btnStartStop);

            btnConfigMapping = new Button
            {
                Text = "⚙  Configurar Mapeo",
                Location = new Point(195, 98), Size = new Size(170, 32),
                Enabled = false, Cursor = Cursors.Hand
            };
            btnConfigMapping.Click += BtnConfigMapping_Click;
            grpMonitor.Controls.Add(btnConfigMapping);

            lblMonitorStatus = new Label
            {
                Text = "Detenido",
                Location = new Point(380, 104), Size = new Size(340, 20),
                ForeColor = Color.Gray
            };
            grpMonitor.Controls.Add(lblMonitorStatus);
            Controls.Add(grpMonitor);

            // ── Log GroupBox ──────────────────────────────────
            var grpLog = new GroupBox
            {
                Text = "Registro de actividad",
                Location = new Point(12, 373),
                Size = new Size(730, Height - 430),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom
                       | AnchorStyles.Left | AnchorStyles.Right
            };

            rtbLog = new RichTextBox
            {
                Location = new Point(8, 20),
                Size = new Size(714, grpLog.Height - 30),
                ReadOnly = true,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.FromArgb(204, 204, 204),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom
                       | AnchorStyles.Left | AnchorStyles.Right
            };
            grpLog.Controls.Add(rtbLog);
            Controls.Add(grpLog);

            // Wire up form events
            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { BtnLogin_Click(s, e); e.SuppressKeyPress = true; }
            };
        }

        // ─── Form Lifecycle ─────────────────────────────────────────

        private async void MainForm_Load(object sender, EventArgs e)
        {
            SetupNLog();

            _config = new Configuracion();
            _config.Cargar();

            // Handle default API URL
            if (string.IsNullOrEmpty(_config.ApiUrl))
            {
                _config.ApiUrl = "http://localhost:3000/api";
                _config.Guardar();
            }
            
            txtApiUrl.Text = _config.ApiUrl;
            txtDataFile.Text = _config.DataFilePath;
            
            switch (_config.SendFrequencyMinutes)
            {
                case 1: cmbFrequency.SelectedIndex = 1; break;
                case 5: cmbFrequency.SelectedIndex = 2; break;
                case 10: cmbFrequency.SelectedIndex = 3; break;
                case 15: cmbFrequency.SelectedIndex = 4; break;
                case 30: cmbFrequency.SelectedIndex = 5; break;
                case 60: cmbFrequency.SelectedIndex = 6; break;
                default: cmbFrequency.SelectedIndex = 0; break;
            }
            
            _apiClient = new ApiClient(_config.ApiUrl, _config);

            Logger.Info("DataSender iniciado.");
            Logger.Info($"API: {_config.ApiUrl}");

            // Validate existing token
            if (!string.IsNullOrEmpty(_config.Token))
            {
                Logger.Info("Verificando token guardado...");
                var token = await _apiClient.VerificarToken();
                if (!string.IsNullOrEmpty(token))
                {
                    OnLoginSuccess();
                    await LoadEstaciones();

                    if (!string.IsNullOrEmpty(_config.EstacionId))
                    {
                        lblStationInfo.Text = "ID: " + _config.EstacionId;
                        lblStationInfo.ForeColor = Color.FromArgb(0, 122, 204);
                        EnableMonitoring();
                    }
                }
                else
                {
                    Logger.Warn("Token inválido o expirado. Inicie sesión.");
                }
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            StopMonitoring();
            LogManager.Shutdown();
        }

        // ─── NLog Setup ─────────────────────────────────────────────

        private void SetupNLog()
        {
            _uiLogTarget = new RichTextBoxTarget();
            _uiLogTarget.SetRichTextBox(rtbLog);
            _uiLogTarget.Layout = new SimpleLayout("${longdate} | ${level:uppercase=true} | ${message}");

            var config = LogManager.Configuration ?? new LoggingConfiguration();
            config.AddTarget("ui", _uiLogTarget);
            config.AddRule(LogLevel.Debug, LogLevel.Fatal, _uiLogTarget);
            LogManager.Configuration = config;
        }

        // ─── Login ──────────────────────────────────────────────────

        private async void BtnLogin_Click(object sender, EventArgs e)
        {
            var email = txtEmail.Text.Trim();
            var password = txtPassword.Text;
            var apiUrl = txtApiUrl.Text.Trim();
            
            // Clean up common URL mistakes
            if (apiUrl.EndsWith("/auth/login", StringComparison.OrdinalIgnoreCase))
                apiUrl = apiUrl.Substring(0, apiUrl.Length - "/auth/login".Length);
            else if (apiUrl.EndsWith("/"))
                apiUrl = apiUrl.TrimEnd('/');
                
            txtApiUrl.Text = apiUrl;

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(apiUrl))
            {
                Logger.Warn("Email, contraseña y API URL son requeridos.");
                return;
            }

            // Update configuration and API Client
            _config.ApiUrl = apiUrl;
            _config.Guardar();
            _apiClient = new ApiClient(_config.ApiUrl, _config);

            btnLogin.Enabled = false;
            btnLogin.Text = "Conectando...";
            lblLoginStatus.Text = "● Conectando...";
            lblLoginStatus.ForeColor = Color.FromArgb(240, 173, 78);

            try
            {
                var result = await _apiClient.Login(email, password);

                if (result.Success)
                {
                    OnLoginSuccess();
                    await LoadEstaciones();
                }
                else
                {
                    lblLoginStatus.Text = "● Error";
                    lblLoginStatus.ForeColor = Color.FromArgb(217, 83, 79);
                    Logger.Error("Login falló: " + result.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                lblLoginStatus.Text = "● Error";
                lblLoginStatus.ForeColor = Color.FromArgb(217, 83, 79);
                Logger.Error("Excepción en login: " + ex.Message);
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "Conectar";
            }
        }

        private void OnLoginSuccess()
        {
            lblLoginStatus.Text = "● Conectado";
            lblLoginStatus.ForeColor = Color.FromArgb(92, 184, 92);
            cmbEstaciones.Enabled = true;
            btnSelectStation.Enabled = true;
            btnConfigMapping.Enabled = true;
        }

        // ─── Station Selection ──────────────────────────────────────

        private async Task LoadEstaciones()
        {
            _estaciones = await _apiClient.ObtenerEstacionesDisponibles();
            cmbEstaciones.Items.Clear();

            // Also add the currently saved station if it's assigned
            if (!string.IsNullOrEmpty(_config.EstacionId))
            {
                cmbEstaciones.Items.Add("(Guardada) ID: " + _config.EstacionId);
                cmbEstaciones.SelectedIndex = 0;
            }

            if (_estaciones != null)
            {
                foreach (var est in _estaciones)
                {
                    var nombre = est["nombre"]?.ToString() ?? "Sin nombre";
                    var id = est["_id"]?.ToString() ?? "";
                    cmbEstaciones.Items.Add($"{nombre} (ID: {id})");
                }
            }
        }

        private async void BtnSelectStation_Click(object sender, EventArgs e)
        {
            if (cmbEstaciones.SelectedIndex < 0) return;

            string estacionId;
            int idx = cmbEstaciones.SelectedIndex;

            // Check if it's the saved station entry
            if (!string.IsNullOrEmpty(_config.EstacionId) && idx == 0)
            {
                estacionId = _config.EstacionId;
            }
            else
            {
                int listIdx = string.IsNullOrEmpty(_config.EstacionId) ? idx : idx - 1;
                if (_estaciones == null || listIdx < 0 || listIdx >= _estaciones.Count)
                {
                    Logger.Warn("Selección inválida.");
                    return;
                }
                estacionId = _estaciones[listIdx]["_id"]?.ToString();
            }

            btnSelectStation.Enabled = false;
            var ok = await _apiClient.AsignarEstacion(estacionId);

            if (ok)
            {
                _config.EstacionId = estacionId;
                _config.Guardar();
                lblStationInfo.Text = "ID: " + estacionId;
                lblStationInfo.ForeColor = Color.FromArgb(0, 122, 204);
                EnableMonitoring();
            }
            btnSelectStation.Enabled = true;
        }

        private void EnableMonitoring()
        {
            var hasMapping = _config.ParamMapping != null && _config.ParamMapping.Count > 0;
            btnStartStop.Enabled = hasMapping;
            btnConfigMapping.Enabled = true;

            if (!hasMapping)
            {
                lblMonitorStatus.Text = "Configure el mapeo de parámetros primero.";
                lblMonitorStatus.ForeColor = Color.FromArgb(240, 173, 78);
            }
            else
            {
                lblMonitorStatus.Text = "Listo para monitorear.";
                lblMonitorStatus.ForeColor = Color.Gray;
            }
        }

        // ─── Parameter Mapping ──────────────────────────────────────

        private void BtnConfigMapping_Click(object sender, EventArgs e)
        {
            using (var dlg = new MappingDialog(ParamNames, _config.ParamMapping))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _config.ParamMapping = dlg.Result;
                    _config.Guardar();
                    Logger.Info("Mapeo de parámetros guardado.");
                    EnableMonitoring();
                }
            }
        }

        // ─── Monitoring ─────────────────────────────────────────────

        private void BtnBrowseFile_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Seleccione el archivo de datos";
                ofd.Filter = "Text Files|*.txt|All Files|*.*";
                
                var currentPath = txtDataFile.Text.Trim();
                if (!string.IsNullOrEmpty(currentPath))
                {
                    try {
                        ofd.InitialDirectory = Path.GetDirectoryName(currentPath);
                        ofd.FileName = Path.GetFileName(currentPath);
                    } catch {}
                }
                
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    txtDataFile.Text = ofd.FileName;
                    _config.DataFilePath = ofd.FileName;
                    _config.Guardar();
                }
            }
        }

        private void BtnStartStop_Click(object sender, EventArgs e)
        {
            if (_isMonitoring)
                StopMonitoring();
            else
                StartMonitoring();
        }

        private async void StartMonitoring()
        {
            var dataPath = txtDataFile.Text.Trim();
            if (string.IsNullOrEmpty(dataPath))
            {
                Logger.Error("Debe seleccionar o especificar un archivo para monitorear.");
                return;
            }

            int mins = 0;
            switch (cmbFrequency.SelectedIndex)
            {
                case 1: mins = 1; break;
                case 2: mins = 5; break;
                case 3: mins = 10; break;
                case 4: mins = 15; break;
                case 5: mins = 30; break;
                case 6: mins = 60; break;
            }

            // Persist the selection
            _config.DataFilePath = dataPath;
            _config.SendFrequencyMinutes = mins;
            _config.Guardar();

            _isMonitoring = true;
            _monitorCts = new CancellationTokenSource();

            btnStartStop.Text = "■  Detener";
            btnStartStop.BackColor = Color.FromArgb(217, 83, 79);
            lblMonitorStatus.Text = "Monitoreando " + Path.GetFileName(dataPath) + "...";
            lblMonitorStatus.ForeColor = Color.FromArgb(92, 184, 92);
            
            txtDataFile.Enabled = false;
            btnBrowseFile.Enabled = false;
            cmbFrequency.Enabled = false;

            if (mins == 0)
            {
                _eventQueue = new ConcurrentQueue<string>();
                _monitor = new MonitorArchivo(dataPath, _eventQueue);
                Logger.Info("Monitoreo iniciado (Inmediato): " + Path.GetFullPath(dataPath));
                
                try
                {
                    while (!_monitorCts.Token.IsCancellationRequested)
                    {
                        string evtPath;
                        if (_eventQueue.TryDequeue(out evtPath))
                        {
                            await ProcesarCambio();
                            lblMonitorStatus.Text = "Último procesado: " + DateTime.Now.ToString("HH:mm:ss");
                        }
                        else
                        {
                            await Task.Delay(1000, _monitorCts.Token);
                        }
                    }
                }
                catch (TaskCanceledException) { }
            }
            else
            {
                Logger.Info($"Monitoreo iniciado (Cada {mins} minutos): " + Path.GetFullPath(dataPath));
                try
                {
                    while (!_monitorCts.Token.IsCancellationRequested)
                    {
                        await ProcesarCambio();
                        lblMonitorStatus.Text = "Último procesado: " + DateTime.Now.ToString("HH:mm:ss");
                        
                        await Task.Delay(TimeSpan.FromMinutes(mins), _monitorCts.Token);
                    }
                }
                catch (TaskCanceledException) { }
            }
        }

        private void StopMonitoring()
        {
            if (!_isMonitoring) return;
            _isMonitoring = false;

            _monitorCts?.Cancel();
            _monitor?.Dispose();
            _monitor = null;

            btnStartStop.Text = "▶  Iniciar Monitoreo";
            btnStartStop.BackColor = Color.FromArgb(92, 184, 92);
            lblMonitorStatus.Text = "Detenido";
            lblMonitorStatus.ForeColor = Color.Gray;

            txtDataFile.Enabled = true;
            btnBrowseFile.Enabled = true;
            cmbFrequency.Enabled = true;

            Logger.Info("Monitoreo detenido.");
        }

        // ─── Data Processing ────────────────────────────────────────

        private async Task ProcesarCambio()
        {
            var dataPath = _config.DataFilePath;
            if (string.IsNullOrEmpty(dataPath)) return;

            await Task.Delay(100);
            Logger.Info($"Archivo {Path.GetFileName(dataPath)} modificado.");

            try
            {
                var data = File.ReadAllText(dataPath);
                var rawLines = data.Split('\n');
                var lines = new List<string>();
                foreach (var line in rawLines)
                {
                    var t = line.Trim();
                    if (!string.IsNullOrEmpty(t)) lines.Add(t);
                }

                if (lines.Count == 0)
                {
                    Logger.Error("El archivo está vacío.");
                    return;
                }

                // Build indexed data blocks
                var dataBlocks = new Dictionary<string, List<string>>();
                string currentIndex = null;
                var currentBlock = new List<string>();

                foreach (var line in lines)
                {
                    if (!line.Contains(","))
                    {
                        double num;
                        if (double.TryParse(line, NumberStyles.Any,
                            CultureInfo.InvariantCulture, out num))
                        {
                            if (currentIndex != null)
                                dataBlocks[currentIndex] = currentBlock;
                            currentIndex = line;
                            currentBlock = new List<string>();
                        }
                        else currentBlock.Add(line);
                    }
                    else currentBlock.Add(line);
                }
                if (currentIndex != null)
                    dataBlocks[currentIndex] = currentBlock;

                // Map indices to sensor params
                var datosSensor = new Dictionary<string, object>();
                foreach (var kvp in _apiClient.Config.ParamMapping)
                {
                    var paramName = kvp.Key;
                    var indexStr = kvp.Value;
                    List<string> dataLines;

                    if (dataBlocks.TryGetValue(indexStr, out dataLines)
                        && dataLines.Count > 0)
                    {
                        var campos = dataLines[0].Split(',');
                        if (campos.Length > 0)
                        {
                            var valueStr = campos[0].Trim();
                            double value;
                            if (double.TryParse(valueStr, NumberStyles.Any,
                                CultureInfo.InvariantCulture, out value))
                            {
                                datosSensor[paramName] = Math.Round(value, 2);
                            }
                            else
                            {
                                datosSensor[paramName] = null;
                                Logger.Warn($"Valor no numérico: '{valueStr}' idx {indexStr}");
                            }
                        }
                    }
                    else
                    {
                        Logger.Debug($"Sin datos para idx {indexStr} ({paramName})");
                    }
                }

                if (datosSensor.Count > 0 && !string.IsNullOrEmpty(_config.EstacionId))
                {
                    await _apiClient.ActualizarDatosSensor(_config.EstacionId, datosSensor);
                }
                else if (datosSensor.Count == 0)
                {
                    Logger.Error("No se pudieron extraer datos del archivo.");
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Error procesando archivo: " + ex.Message);
            }
        }
    }
}
