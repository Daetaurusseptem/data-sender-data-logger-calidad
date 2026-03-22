using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using NLog;

namespace DataSender
{
    /// <summary>
    /// Modelo de datos para serialización/deserialización del archivo config.json.
    /// </summary>
    public class AppConfig
    {
        [JsonProperty("token")]
        public string Token { get; set; }

        [JsonProperty("api_url")]
        public string ApiUrl { get; set; }

        [JsonProperty("data_file_path")]
        public string DataFilePath { get; set; }

        [JsonProperty("send_frequency_minutes")]
        public int SendFrequencyMinutes { get; set; }

        [JsonProperty("estacion_id")]
        public string EstacionId { get; set; }

        [JsonProperty("param_mapping")]
        public Dictionary<string, string> ParamMapping { get; set; }
    }

    /// <summary>
    /// Maneja la persistencia de configuración en %APPDATA%/data-sender/config.json.
    /// Equivalente a la clase Configuracion del script Node.js original.
    /// </summary>
    public class Configuracion
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly string _configDir;
        private readonly string _configFile;

        public string Token { get; set; }
        public string ApiUrl { get; set; }
        public string EstacionId { get; set; }
        public string DataFilePath { get; set; }
        public int SendFrequencyMinutes { get; set; }
        public Dictionary<string, string> ParamMapping { get; set; }

        public Configuracion()
        {
            _configDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "data-sender"
            );
            _configFile = Path.Combine(_configDir, "config.json");

            if (!Directory.Exists(_configDir))
            {
                Directory.CreateDirectory(_configDir);
            }
        }

        /// <summary>
        /// Carga la configuración desde el archivo JSON.
        /// </summary>
        public void Cargar()
        {
            try
            {
                if (File.Exists(_configFile))
                {
                    var json = File.ReadAllText(_configFile);
                    var config = JsonConvert.DeserializeObject<AppConfig>(json);
                    if (config != null)
                    {
                        Token = config.Token;
                        ApiUrl = config.ApiUrl ?? "http://localhost:3000/api";
                        EstacionId = config.EstacionId;
                        DataFilePath = config.DataFilePath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "CurrentReportData.txt");
                        SendFrequencyMinutes = config.SendFrequencyMinutes;
                        ParamMapping = config.ParamMapping;
                    }
                    Logger.Info("Configuración cargada correctamente.");
                }
                else
                {
                    Logger.Warn("No se encontró archivo de configuración.");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("No se encontró archivo de configuración. " + ex.Message);
            }
        }

        /// <summary>
        /// Guarda la configuración actual en el archivo JSON.
        /// </summary>
        public void Guardar()
        {
            try
            {
                var config = new AppConfig
                {
                    Token = Token,
                    ApiUrl = ApiUrl,
                    EstacionId = EstacionId,
                    DataFilePath = DataFilePath,
                    SendFrequencyMinutes = SendFrequencyMinutes,
                    ParamMapping = ParamMapping
                };
                var json = JsonConvert.SerializeObject(config, Formatting.Indented);
                File.WriteAllText(_configFile, json);
                Logger.Info("Configuración guardada correctamente.");
            }
            catch (Exception ex)
            {
                Logger.Error("Error al guardar la configuración: " + ex.Message);
            }
        }
    }
}
