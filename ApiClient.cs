using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using Polly;

namespace DataSender
{
    /// <summary>
    /// Cliente REST para la API de sensores ambientales.
    /// Equivalente a la clase APIClient del script Node.js original.
    /// Maneja autenticación (login + validación de token), envío/consulta/eliminación
    /// de datos de sensores, y asignación de estaciones.
    /// </summary>
    public class ApiClient
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly string _baseUrl;
        private readonly Configuracion _config;
        private readonly HttpClient _httpClient;

        public Configuracion Config => _config;

        public ApiClient(string baseUrl, Configuracion config)
        {
            _baseUrl = baseUrl;
            _config = config;
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            
            // Add a default User-Agent to prevent 403 Forbidden from WAF/CDNs
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "DataSender/1.0 (Windows NT)");
        }

        // ─── Autenticación ───────────────────────────────────────────

        /// <summary>
        /// Verifica si el token actual es válido. Si no lo es, inicia login.
        /// </summary>
        public async Task<string> VerificarToken()
        {
            if (!string.IsNullOrEmpty(_config.Token))
            {
                var url = $"{_baseUrl}/auth/validate-token";
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue("Bearer", _config.Token);

                    var response = await _httpClient.SendAsync(request);

                    if (response.IsSuccessStatusCode)
                    {
                        // Auto-renew: the backend returns a fresh token
                        try
                        {
                            var body = await response.Content.ReadAsStringAsync();
                            var data = JObject.Parse(body);
                            var newToken = data["token"]?.ToString();
                            if (!string.IsNullOrEmpty(newToken))
                            {
                                _config.Token = newToken;
                                _config.Guardar();
                            }
                        }
                        catch { }

                        Logger.Info("Token válido.");
                        return _config.Token;
                    }

                    Logger.Warn("Token expirado. Inicie sesión nuevamente.");
                }
                catch (Exception ex)
                {
                    Logger.Error("Error al verificar el token: " + ex.Message);
                }
            }
            return null;
        }

        /// <summary>
        /// Realiza login contra la API con las credenciales proporcionadas.
        /// </summary>
        public async Task<LoginResult> Login(string email, string password)
        {
            try
            {
                var url = $"{_baseUrl}/auth/login";
                var payload = JsonConvert.SerializeObject(new { email, password });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(url, content);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    var data = JObject.Parse(responseBody);
                    var token = data["token"]?.ToString();

                    if (!string.IsNullOrEmpty(token))
                    {
                        _config.Token = token;
                        _config.Guardar();
                        Logger.Info("Inicio de sesión exitoso.");
                        return new LoginResult { Success = true, Token = token };
                    }
                }

                // Extract error message from backend response
                string errorMsg = "Credenciales inválidas";
                try
                {
                    var errData = JObject.Parse(responseBody);
                    errorMsg = errData["msg"]?.ToString()
                            ?? errData["message"]?.ToString()
                            ?? errorMsg;
                }
                catch { }

                Logger.Error($"{errorMsg} (HTTP {(int)response.StatusCode})");
                return new LoginResult { Success = false, ErrorMessage = errorMsg };
            }
            catch (HttpRequestException ex)
            {
                var msg = "Error de conexión: " + ex.Message;
                Logger.Error(msg);
                return new LoginResult { Success = false, ErrorMessage = msg };
            }
            catch (Exception ex)
            {
                var msg = "Error en login: " + ex.Message;
                Logger.Error(msg);
                return new LoginResult { Success = false, ErrorMessage = msg };
            }
        }

        // ─── Operaciones CRUD de Sensores ────────────────────────────

        /// <summary>
        /// Envía datos de sensores con retry exponencial (5 reintentos, 1s–60s).
        /// Equivalente a enviarDatosSensores con async-retry del original.
        /// </summary>
        public async Task EnviarDatosSensores(string estacionId, Dictionary<string, object> datosSensor)
        {
            var retryPolicy = Policy
                .Handle<Exception>(ex => !(ex is InvalidOperationException))
                .WaitAndRetryAsync(
                    5,
                    retryAttempt => TimeSpan.FromSeconds(
                        Math.Min(Math.Pow(2, retryAttempt), 60)
                    ),
                    (exception, timeSpan, retryCount, context) =>
                    {
                        Logger.Warn(
                            $"Reintento {retryCount}/5 en {timeSpan.TotalSeconds:F0}s: {exception.Message}"
                        );
                    }
                );

            try
            {
                await retryPolicy.ExecuteAsync(async () =>
                {
                    var token = await VerificarToken();
                    if (string.IsNullOrEmpty(token))
                    {
                        throw new InvalidOperationException("No se pudo obtener un token válido.");
                    }

                    var url = $"{_baseUrl}/sensores/{estacionId}";
                    var payload = JsonConvert.SerializeObject(datosSensor);
                    var request = new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = new StringContent(payload, Encoding.UTF8, "application/json")
                    };
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue("Bearer", token);

                    var response = await _httpClient.SendAsync(request);

                    if ((int)response.StatusCode == 201)
                    {
                        Logger.Info($"Datos enviados correctamente a la estación {estacionId}.");
                    }
                    else
                    {
                        var msg = $"Error al enviar datos: {(int)response.StatusCode}";
                        Logger.Error(msg);
                        throw new HttpRequestException(msg);
                    }
                });
            }
            catch (InvalidOperationException ex)
            {
                Logger.Error(ex.Message);
            }
            catch (Exception ex)
            {
                Logger.Error("Fallo al enviar datos después de múltiples intentos: " + ex.Message);
            }
        }

        /// <summary>
        /// Obtiene el último registro de sensor para una estación.
        /// </summary>
        public async Task<JObject> ObtenerUltimoRegistro(string estacionId)
        {
            var token = await VerificarToken();
            if (string.IsNullOrEmpty(token))
            {
                Logger.Error("No se pudo obtener un token válido.");
                return null;
            }

            // El backend ya ordena por timestamp DESC y no soporta limit/sort como query params
            var url = $"{_baseUrl}/sensores/{estacionId}";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    var datos = JArray.Parse(body);
                    if (datos.Count > 0)
                    {
                        // El backend devuelve todos los registros ordenados DESC,
                        // tomamos solo el primero (el más reciente)
                        return (JObject)datos[0];
                    }
                    Logger.Info("No se encontraron registros para esta estación.");
                }
                else
                {
                    Logger.Error(
                        $"Error al obtener el último registro: {(int)response.StatusCode}"
                    );
                }
            }
            catch (Exception ex)
            {
                Logger.Error(
                    "Error de conexión al obtener el último registro: " + ex.Message
                );
            }
            return null;
        }


        /// <summary>
        /// Elimina un registro de sensor por su ID.
        /// </summary>
        public async Task EliminarRegistroSensor(string sensorId)
        {
            var token = await VerificarToken();
            if (string.IsNullOrEmpty(token))
            {
                Logger.Error("No se pudo obtener un token válido.");
                return;
            }

            var url = $"{_baseUrl}/sensores/dato/{sensorId}";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Delete, url);
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    Logger.Info($"Registro de sensor {sensorId} eliminado correctamente.");
                }
                else
                {
                    Logger.Error(
                        $"Error al eliminar el registro: {(int)response.StatusCode}"
                    );
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Error de conexión al eliminar el registro: " + ex.Message);
            }
        }

        /// <summary>
        /// Actualiza datos: elimina el último registro y envía uno nuevo.
        /// Replica la lógica exacta de actualizarDatosSensor del original.
        /// </summary>
        public async Task ActualizarDatosSensor(
            string estacionId,
            Dictionary<string, object> datosSensor)
        {
            var ultimoRegistro = await ObtenerUltimoRegistro(estacionId);
            if (ultimoRegistro != null)
            {
                var sensorId = ultimoRegistro["_id"]?.ToString();
                if (!string.IsNullOrEmpty(sensorId))
                {
                    await EliminarRegistroSensor(sensorId);
                }
            }
            await EnviarDatosSensores(estacionId, datosSensor);
        }

        // ─── Estaciones ──────────────────────────────────────────────

        /// <summary>
        /// Lista las estaciones disponibles desde la API.
        /// </summary>
        public async Task<List<JObject>> ObtenerEstacionesDisponibles()
        {
            var token = await VerificarToken();
            if (string.IsNullOrEmpty(token))
            {
                Logger.Error("No se pudo obtener un token válido.");
                return new List<JObject>();
            }

            var url = $"{_baseUrl}/estaciones/disponibles";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    var estaciones = JsonConvert.DeserializeObject<List<JObject>>(body);

                    if (estaciones != null && estaciones.Count > 0)
                    {
                        ConsoleHelper.WriteColor(
                            "Estaciones disponibles:", ConsoleColor.Cyan
                        );
                        for (int i = 0; i < estaciones.Count; i++)
                        {
                            var nombre =
                                estaciones[i]["nombre"]?.ToString() ?? "Sin nombre";
                            var id = estaciones[i]["_id"]?.ToString() ?? "Sin ID";

                            Console.Write("  ");
                            ConsoleHelper.WriteColor($"{i + 1}", ConsoleColor.Blue, false);
                            Console.Write(". ");
                            ConsoleHelper.WriteColor(nombre, ConsoleColor.Cyan, false);
                            Console.Write(" (ID: ");
                            ConsoleHelper.WriteColor(id, ConsoleColor.Yellow, false);
                            Console.WriteLine(")");
                        }
                        return estaciones;
                    }

                    Logger.Warn("No hay estaciones disponibles.");
                }
                else
                {
                    Logger.Error(
                        $"Error al obtener estaciones: {(int)response.StatusCode}"
                    );
                }
            }
            catch (Exception ex)
            {
                Logger.Error(
                    "Error de conexión al obtener estaciones: " + ex.Message
                );
            }
            return new List<JObject>();
        }

        /// <summary>
        /// Asigna una estación al usuario autenticado en el servidor.
        /// </summary>
        public async Task<bool> AsignarEstacion(string estacionId)
        {
            var token = await VerificarToken();
            if (string.IsNullOrEmpty(token))
            {
                Logger.Error("No se pudo obtener un token válido.");
                return false;
            }

            var url = $"{_baseUrl}/estaciones/asignar";
            try
            {
                var payload = JsonConvert.SerializeObject(
                    new { estacion_id = estacionId }
                );
                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(
                        payload, Encoding.UTF8, "application/json"
                    )
                };
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    Logger.Info(
                        $"Estación {estacionId} asignada correctamente en el servidor."
                    );
                    return true;
                }

                var errorBody = await response.Content.ReadAsStringAsync();

                // Handle "already assigned" as success (normal on app restart)
                if ((int)response.StatusCode == 400
                    && errorBody.Contains("ya asignada"))
                {
                    Logger.Info($"Estación {estacionId} ya estaba asignada.");
                    return true;
                }

                Logger.Error(
                    $"Error al asignar la estación: {(int)response.StatusCode} - {errorBody}"
                );
            }
            catch (Exception ex)
            {
                Logger.Error(
                    "Error de conexión al asignar la estación: " + ex.Message
                );
            }
            return false;
        }
    }
}
