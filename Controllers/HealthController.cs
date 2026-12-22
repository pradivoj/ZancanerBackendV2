using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Data.SqlClient;
using System.Net.Http;
using System.Diagnostics;
using System.Collections.Generic;

namespace BackendV2.Controllers
{
    /// <summary>
    /// Health endpoints for the API.
    /// - GET /api/health/live  : liveness probe (is the process running?)
    /// - GET /api/health/ready : readiness probe (can the app access required dependencies?)
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<HealthController> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public HealthController(IConfiguration configuration, ILogger<HealthController> logger, IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        /// <summary>
        /// Liveness probe. Returns 200 OK if the application process is running.
        /// </summary>
        /// <returns>200 OK with a short alive message.</returns>
        [HttpGet("live")]
        public IActionResult Live()
        {
            return Ok(new { status = "Alive", timestamp = DateTime.UtcNow });
        }

        /// <summary>
        /// Readiness probe. Checks connectivity to the configured database and an optional external endpoint.
        /// Returns 200 OK when ready, or 503 Service Unavailable when not ready.
        /// </summary>
        /// <returns>200 OK with details when ready, 503 otherwise.</returns>
        [HttpGet("ready")]
        public async Task<IActionResult> Ready()
        {
            var healthy = true;

            // Gather configuration provider info for DefaultConnection
            var providerInfo = new List<object>();
            string providerUsed = string.Empty;
            string cs = _configuration.GetConnectionString("DefaultConnection");

            if (_configuration is IConfigurationRoot root)
            {
                foreach (var provider in root.Providers)
                {
                    try
                    {
                        provider.TryGet("ConnectionStrings:DefaultConnection", out var provVal);
                        var has = !string.IsNullOrWhiteSpace(provVal);
                        var masked = has ? (provVal.Length > 60 ? provVal.Substring(0, 60) + "..." : provVal) : string.Empty;

                        providerInfo.Add(new
                        {
                            provider = provider.GetType().Name,
                            hasValue = has,
                            value = masked
                        });

                        if (has && string.IsNullOrWhiteSpace(providerUsed) && provVal == cs)
                        {
                            providerUsed = provider.GetType().Name;
                        }
                    }
                    catch (Exception ex)
                    {
                        // ignore provider errors but log
                        _logger.LogDebug(ex, "Error inspecting configuration provider {Provider}", provider.GetType().FullName);
                    }
                }
            }

            // Enhanced DB check: include timings, server version and a lightweight query result
            object dbCheck = new { ok = true, error = string.Empty };
            if (string.IsNullOrWhiteSpace(cs))
            {
                dbCheck = new { ok = false, error = "DefaultConnection not configured", configProviders = providerInfo };
                healthy = false;
            }
            else
            {
                try
                {
                    var openSw = Stopwatch.StartNew();
                    await using var conn = new SqlConnection(cs);
                    var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await conn.OpenAsync(cts.Token);
                    openSw.Stop();

                    string serverVersion = conn.ServerVersion ?? string.Empty;

                    // Run lightweight query SELECT 1
                    var querySw = Stopwatch.StartNew();
                    await using var cmd = new SqlCommand("SELECT 1", conn);
                    var scalar = await cmd.ExecuteScalarAsync(cts.Token);
                    querySw.Stop();

                    var queryOk = scalar != null && Convert.ToInt32(scalar) == 1;

                    dbCheck = new
                    {
                        ok = queryOk,
                        error = queryOk ? string.Empty : "Query returned unexpected result",
                        serverVersion = serverVersion,
                        connectionOpenMs = openSw.ElapsedMilliseconds,
                        queryMs = querySw.ElapsedMilliseconds,
                        configProviders = providerInfo,
                        providerUsed = providerUsed
                    };

                    if (!queryOk) healthy = false;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health readiness: DB connection or query failed");
                    dbCheck = new { ok = false, error = ex.Message, configProviders = providerInfo };
                    healthy = false;
                }
            }

            object externalCheck = new { ok = true };
            var external = _configuration.GetValue<string>("RecurringService:ExternalEndpoint");
            if (!string.IsNullOrWhiteSpace(external))
            {
                try
                {
                    var client = _httpClientFactory.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(3);

                    // Use GET; some endpoints may not allow HEAD
                    using var resp = await client.GetAsync(external);
                    externalCheck = new { ok = resp.IsSuccessStatusCode, status = (int)resp.StatusCode };
                    if (!resp.IsSuccessStatusCode) healthy = false;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health readiness: external endpoint failed");
                    externalCheck = new { ok = false, error = ex.Message };
                    healthy = false;
                }
            }

            var result = new
            {
                status = healthy ? "Ready" : "NotReady",
                timestamp = DateTime.UtcNow,
                checks = new
                {
                    db = dbCheck,
                    external = externalCheck
                }
            };

            return healthy ? Ok(result) : StatusCode(503, result);
        }

        /// <summary>
        /// General health endpoint, equivalent to <c>/api/health/ready</c>.
        /// </summary>
        [HttpGet]
        public Task<IActionResult> Get() => Ready();

        /// <summary>
        /// Verifica el estado de la API de TOTVS
        /// </summary>
        [HttpGet("totvs")]
        public async Task<IActionResult> CheckTOTVS()
        {
            var result = new Dictionary<string, object>
            {
                ["timestamp"] = DateTime.UtcNow,
                ["service"] = "TOTVS API"
            };

            try
            {
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var username = _configuration.GetValue<string>("TOTVSApi:Username");
                var password = _configuration.GetValue<string>("TOTVSApi:Password");
                var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint") ?? "/rest/api/oauth2/v1/token";

                result["baseUrl"] = baseUrl;
                result["configured"] = !string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(password);

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    result["status"] = "Not Configured";
                    result["error"] = "BaseUrl not set";
                    return StatusCode(503, result);
                }

                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);

                // 1. Verificar que la URL base responda
                var sw = Stopwatch.StartNew();
                try
                {
                    var baseResponse = await client.GetAsync(baseUrl.TrimEnd('/') + "/rest");
                    result["baseUrlAccessible"] = true;
                    result["baseUrlStatusCode"] = (int)baseResponse.StatusCode;
                }
                catch (Exception ex)
                {
                    result["baseUrlAccessible"] = false;
                    result["baseUrlError"] = ex.Message;
                    result["status"] = "Unreachable";
                    return StatusCode(503, result);
                }

                // 2. Verificar autenticación OAuth2
                if (!string.IsNullOrWhiteSpace(password))
                {
                    var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";

                    try
                    {
                        var tokenResponse = await client.PostAsync(tokenUrl, null);
                        sw.Stop();

                        result["authenticationAttempted"] = true;
                        result["authenticationStatusCode"] = (int)tokenResponse.StatusCode;
                        result["responseTimeMs"] = sw.ElapsedMilliseconds;

                        if (tokenResponse.IsSuccessStatusCode)
                        {
                            var content = await tokenResponse.Content.ReadAsStringAsync();
                            var tokenData = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                            result["authenticationSuccess"] = true;
                            result["tokenObtained"] = tokenData?.ContainsKey("access_token") == true;
                            result["status"] = "Healthy";

                            // 3. Verificar endpoints de datos si obtuvimos token
                            if (tokenData?.ContainsKey("access_token") == true)
                            {
                                var accessToken = tokenData["access_token"].ToString();
                                var endpoints = new Dictionary<string, object>();

                                var productsEndpoint = _configuration.GetValue<string>("TOTVSApi:ProductsEndpoint");
                                var customersEndpoint = _configuration.GetValue<string>("TOTVSApi:CustomersEndpoint");
                                var ordersEndpoint = _configuration.GetValue<string>("TOTVSApi:OrdersEndpoint");

                                if (!string.IsNullOrWhiteSpace(productsEndpoint))
                                {
                                    endpoints["products"] = await CheckTOTVSEndpoint(client, baseUrl, productsEndpoint, accessToken);
                                }
                                if (!string.IsNullOrWhiteSpace(customersEndpoint))
                                {
                                    endpoints["customers"] = await CheckTOTVSEndpoint(client, baseUrl, customersEndpoint, accessToken);
                                }
                                if (!string.IsNullOrWhiteSpace(ordersEndpoint))
                                {
                                    endpoints["orders"] = await CheckTOTVSEndpoint(client, baseUrl, ordersEndpoint, accessToken);
                                }

                                result["endpoints"] = endpoints;
                            }

                            return Ok(result);
                        }
                        else
                        {
                            var errorContent = await tokenResponse.Content.ReadAsStringAsync();
                            result["authenticationSuccess"] = false;
                            result["error"] = $"Authentication failed: {tokenResponse.StatusCode}";
                            result["errorDetails"] = errorContent;
                            result["status"] = "Authentication Failed";
                            return StatusCode(503, result);
                        }
                    }
                    catch (Exception ex)
                    {
                        result["authenticationAttempted"] = true;
                        result["authenticationSuccess"] = false;
                        result["error"] = ex.Message;
                        result["status"] = "Authentication Error";
                        return StatusCode(503, result);
                    }
                }
                else
                {
                    result["status"] = "Credentials Not Configured";
                    return StatusCode(503, result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking TOTVS API health");
                result["status"] = "Error";
                result["error"] = ex.Message;
                return StatusCode(500, result);
            }
        }

        private async Task<object> CheckTOTVSEndpoint(HttpClient client, string baseUrl, string endpoint, string accessToken)
        {
            try
            {
                var url = baseUrl.TrimEnd('/') + endpoint;
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Add("Authorization", $"Bearer {accessToken}");

                // Agregar tenantId header si está configurado
                var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    request.Headers.Add("tenantId", tenantId);
                }

                var sw = Stopwatch.StartNew();
                var response = await client.SendAsync(request);
                sw.Stop();

                return new
                {
                    accessible = true,
                    statusCode = (int)response.StatusCode,
                    status = response.StatusCode.ToString(),
                    responseTimeMs = sw.ElapsedMilliseconds,
                    url = url
                };
            }
            catch (Exception ex)
            {
                return new
                {
                    accessible = false,
                    error = ex.Message
                };
            }
        }
    }
}
