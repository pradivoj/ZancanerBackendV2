using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using System.Text.Json;
using System.ComponentModel.DataAnnotations;

namespace BackendV2.Controllers
{
    /// <summary>
    /// Controlador para debugging de la API de TOTVS
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TOTVSDebugController : ControllerBase
    {
        private readonly ILogger<TOTVSDebugController> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public TOTVSDebugController(
            ILogger<TOTVSDebugController> logger,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        /// <summary>
        /// Obtiene el token OAuth2 de TOTVS
        /// </summary>
        [HttpGet("token")]
        public async Task<IActionResult> GetToken()
        {
            try
            {
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var username = _configuration.GetValue<string>("TOTVSApi:Username");
                var password = _configuration.GetValue<string>("TOTVSApi:Password");
                var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint");

                var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";

                var httpClient = _httpClientFactory.CreateClient();
                var response = await httpClient.PostAsync(tokenUrl, null);

                var content = await response.Content.ReadAsStringAsync();

                return Ok(new
                {
                    statusCode = (int)response.StatusCode,
                    success = response.IsSuccessStatusCode,
                    response = content,
                    url = tokenUrl.Replace(password, "***")
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Obtiene la respuesta RAW del endpoint de productos
        /// </summary>
        [HttpGet("raw/products")]
        public async Task<IActionResult> GetRawProducts([FromQuery(Name = "FECHA"), Required] DateTime date)
        {
            return await GetRawEndpoint("ProductsEndpoint", "/rest/arapi/01/01/ArProductosGet", date);
        }

        /// <summary>
        /// Obtiene la respuesta RAW del endpoint de clientes
        /// </summary>
        [HttpGet("raw/customers")]
        public async Task<IActionResult> GetRawCustomers([FromQuery(Name = "FECHA"), Required] DateTime date)
        {
            return await GetRawEndpoint("CustomersEndpoint", "/rest/arapi/01/01/ArClientesGet", date);
        }

        /// <summary>
        /// Obtiene la respuesta RAW del endpoint de pedidos
        /// </summary>
        [HttpGet("raw/orders")]
        public async Task<IActionResult> GetRawOrders([FromQuery(Name = "FECHA"), Required] DateTime date)
        {
            return await GetRawEndpoint("OrdersEndpoint", "/rest/arapi/01/01/ArPedidosGet", date);
        }

        private async Task<IActionResult> GetRawEndpoint(string configKey, string defaultEndpoint, DateTime date)
        {
            try
            {
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var username = _configuration.GetValue<string>("TOTVSApi:Username");
                var password = _configuration.GetValue<string>("TOTVSApi:Password");
                var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint");
                var dataEndpoint = _configuration.GetValue<string>($"TOTVSApi:{configKey}") ?? defaultEndpoint;

                // 1. Obtener token
                var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";
                var httpClient = _httpClientFactory.CreateClient();
                var tokenResponse = await httpClient.PostAsync(tokenUrl, null);

                if (!tokenResponse.IsSuccessStatusCode)
                {
                    var errorContent = await tokenResponse.Content.ReadAsStringAsync();
                    return StatusCode((int)tokenResponse.StatusCode, new
                    {
                        error = "Failed to get token",
                        details = errorContent
                    });
                }

                var tokenContent = await tokenResponse.Content.ReadAsStringAsync();
                var tokenData = JsonSerializer.Deserialize<Dictionary<string, object>>(tokenContent);
                var accessToken = tokenData?["access_token"]?.ToString();

                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    return StatusCode(500, new { error = "Token not found in response" });
                }

                // 2. Llamar al endpoint de datos (usar GET; enviar fecha en body si corresponde)
                var dateParameterName = _configuration.GetValue<string>("TOTVSApi:DateParameterName") ?? "lastSyncDate";
                var dateFormat = _configuration.GetValue<string>("TOTVSApi:DateFormat") ?? "yyyy-MM-dd";
                var sendDateInBody = _configuration.GetValue<bool?>("TOTVSApi:SendDateInBody") ?? true;
                var dateBodyWrapper = _configuration.GetValue<string>("TOTVSApi:DateBodyWrapper") ?? "params";
                var dateBodyField = _configuration.GetValue<string>("TOTVSApi:DateBodyFieldName") ?? "fecha";

                // Agregar tenantId header si está configurado
                var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");

                // Construir URL base para GET (sin query cuando se envía en body)
                var dataUrl = baseUrl.TrimEnd('/') + dataEndpoint;
                var request = new HttpRequestMessage(HttpMethod.Get, dataUrl);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    request.Headers.Add("tenantId", tenantId);
                }

                if (sendDateInBody)
                {
                    // Construir body: { "params": { "fecha": "yyyy-MM-dd" } }
                    var inner = new Dictionary<string, string>
                    {
                        { dateBodyField, date.ToString(dateFormat) }
                    };
                    var bodyObj = new Dictionary<string, object>
                    {
                        { dateBodyWrapper, inner }
                    };
                    var json = JsonSerializer.Serialize(bodyObj);
                    request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
                    _logger.LogInformation("Sending GET to {Url} with body: {Body}", dataUrl, json);
                }
                else
                {
                    // Enviar fecha como query param
                    var dateQuery = $"{dateParameterName}={Uri.EscapeDataString(date.ToString(dateFormat))}";
                    var separator = dataEndpoint.Contains("?") ? "&" : "?";
                    dataUrl = baseUrl.TrimEnd('/') + dataEndpoint + separator + dateQuery;
                    request.RequestUri = new Uri(dataUrl);
                    _logger.LogInformation("Sending GET to {Url}", dataUrl);
                }

                var dataResponse = await httpClient.SendAsync(request);
                var dataContent = await dataResponse.Content.ReadAsStringAsync();

                // Intentar formatear el JSON
                object? parsedData = null;
                try
                {
                    parsedData = JsonSerializer.Deserialize<object>(dataContent);
                }
                catch
                {
                    // Si no se puede parsear, devolver como string
                }

                return Ok(new
                {
                    endpoint = dataUrl,
                    statusCode = (int)dataResponse.StatusCode,
                    success = dataResponse.IsSuccessStatusCode,
                    contentType = dataResponse.Content.Headers.ContentType?.ToString(),
                    contentLength = dataContent.Length,
                    rawResponse = dataContent,
                    parsedResponse = parsedData,
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting raw endpoint data");
                return StatusCode(500, new
                {
                    error = ex.Message,
                    stackTrace = ex.StackTrace
                });
            }
        }

        /// <summary>
        /// Prueba completa de conectividad
        /// </summary>
        [HttpGet("test-connection")]
        public async Task<IActionResult> TestConnection()
        {
            var results = new Dictionary<string, object>();

            try
            {
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                results["baseUrl"] = baseUrl;

                // 1. Test URL base
                try
                {
                    var httpClient = _httpClientFactory.CreateClient();
                    var baseResponse = await httpClient.GetAsync(baseUrl.TrimEnd('/') + "/rest");
                    results["baseUrlAccessible"] = baseResponse.IsSuccessStatusCode || baseResponse.StatusCode == System.Net.HttpStatusCode.Unauthorized;
                    results["baseUrlStatusCode"] = (int)baseResponse.StatusCode;
                }
                catch (Exception ex)
                {
                    results["baseUrlAccessible"] = false;
                    results["baseUrlError"] = ex.Message;
                }

                // 2. Test autenticación
                try
                {
                    var username = _configuration.GetValue<string>("TOTVSApi:Username");
                    var password = _configuration.GetValue<string>("TOTVSApi:Password");
                    var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint");
                    var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";

                    var httpClient = _httpClientFactory.CreateClient();
                    var tokenResponse = await httpClient.PostAsync(tokenUrl, null);
                    results["authenticationSuccess"] = tokenResponse.IsSuccessStatusCode;
                    results["authenticationStatusCode"] = (int)tokenResponse.StatusCode;

                    if (tokenResponse.IsSuccessStatusCode)
                    {
                        var content = await tokenResponse.Content.ReadAsStringAsync();
                        results["tokenResponse"] = content;
                    }
                }
                catch (Exception ex)
                {
                    results["authenticationSuccess"] = false;
                    results["authenticationError"] = ex.Message;
                }

                return Ok(results);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}
