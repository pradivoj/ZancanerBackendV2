using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

namespace BackendV2.Services
{
    /// <summary>
    /// Health check para verificar la disponibilidad de la API de TOTVS
    /// </summary>
    public class TOTVSApiHealthCheck : IHealthCheck
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<TOTVSApiHealthCheck> _logger;

        public TOTVSApiHealthCheck(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<TOTVSApiHealthCheck> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            var data = new Dictionary<string, object>();

            try
            {
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var username = _configuration.GetValue<string>("TOTVSApi:Username");
                var password = _configuration.GetValue<string>("TOTVSApi:Password");
                var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint") ?? "/rest/api/oauth2/v1/token";

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    return HealthCheckResult.Unhealthy("TOTVS API BaseUrl not configured", null, data);
                }

                data["baseUrl"] = baseUrl;
                data["tokenEndpoint"] = tokenEndpoint;

                // 1. Verificar que la URL base responda
                var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(10);

                var baseUrlCheck = await CheckUrlAccessibility(httpClient, baseUrl.TrimEnd('/') + "/rest", cancellationToken);
                data["baseUrlAccessible"] = baseUrlCheck;

                if (!baseUrlCheck)
                {
                    return HealthCheckResult.Degraded(
                        "TOTVS API base URL is not accessible",
                        null,
                        data);
                }

                // 2. Verificar autenticación OAuth2
                if (!string.IsNullOrWhiteSpace(password))
                {
                    var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";

                    try
                    {
                        var tokenResponse = await httpClient.PostAsync(tokenUrl, null, cancellationToken);

                        if (tokenResponse.IsSuccessStatusCode)
                        {
                            var content = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);
                            var tokenData = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                            data["authenticationStatus"] = "Success";
                            data["tokenObtained"] = true;

                            // 3. Verificar endpoints de datos
                            var accessToken = tokenData?["access_token"]?.ToString();
                            if (!string.IsNullOrWhiteSpace(accessToken))
                            {
                                var endpointsStatus = await CheckDataEndpoints(httpClient, baseUrl, accessToken, cancellationToken);
                                data["endpoints"] = endpointsStatus;
                            }

                            return HealthCheckResult.Healthy("TOTVS API is accessible and authenticated", data);
                        }
                        else
                        {
                            var errorContent = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);
                            data["authenticationStatus"] = "Failed";
                            data["statusCode"] = (int)tokenResponse.StatusCode;
                            data["error"] = errorContent;

                            return HealthCheckResult.Degraded(
                                $"TOTVS API authentication failed: {tokenResponse.StatusCode}",
                                null,
                                data);
                        }
                    }
                    catch (TaskCanceledException)
                    {
                        data["authenticationStatus"] = "Timeout";
                        return HealthCheckResult.Degraded("TOTVS API authentication timeout", null, data);
                    }
                    catch (HttpRequestException ex)
                    {
                        data["authenticationStatus"] = "Error";
                        data["error"] = ex.Message;
                        return HealthCheckResult.Unhealthy("TOTVS API authentication error", ex, data);
                    }
                }
                else
                {
                    data["authenticationStatus"] = "Not configured";
                    return HealthCheckResult.Degraded("TOTVS API credentials not configured", null, data);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking TOTVS API health");
                data["error"] = ex.Message;
                return HealthCheckResult.Unhealthy("TOTVS API health check failed", ex, data);
            }
        }

        private async Task<bool> CheckUrlAccessibility(HttpClient httpClient, string url, CancellationToken cancellationToken)
        {
            try
            {
                var response = await httpClient.GetAsync(url, cancellationToken);
                return true; // Si responde (aunque sea 401, 404, etc), la URL es accesible
            }
            catch (TaskCanceledException)
            {
                return false; // Timeout
            }
            catch (HttpRequestException)
            {
                return false; // Error de red
            }
        }

        private async Task<Dictionary<string, object>> CheckDataEndpoints(
            HttpClient httpClient,
            string baseUrl,
            string accessToken,
            CancellationToken cancellationToken)
        {
            var endpoints = new Dictionary<string, object>();
            var productsEndpoint = _configuration.GetValue<string>("TOTVSApi:ProductsEndpoint") ?? "/rest/arapi/01/01/ArProductosGet";
            var customersEndpoint = _configuration.GetValue<string>("TOTVSApi:CustomersEndpoint") ?? "/rest/arapi/01/01/ArClientesGet";
            var ordersEndpoint = _configuration.GetValue<string>("TOTVSApi:OrdersEndpoint") ?? "/rest/arapi/01/01/ArPedidosGet";

            endpoints["products"] = await CheckEndpoint(httpClient, baseUrl, productsEndpoint, accessToken, cancellationToken);
            endpoints["customers"] = await CheckEndpoint(httpClient, baseUrl, customersEndpoint, accessToken, cancellationToken);
            endpoints["orders"] = await CheckEndpoint(httpClient, baseUrl, ordersEndpoint, accessToken, cancellationToken);

            return endpoints;
        }

        private async Task<object> CheckEndpoint(
            HttpClient httpClient,
            string baseUrl,
            string endpoint,
            string accessToken,
            CancellationToken cancellationToken)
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

                var response = await httpClient.SendAsync(request, cancellationToken);

                return new
                {
                    accessible = true,
                    statusCode = (int)response.StatusCode,
                    status = response.StatusCode.ToString()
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
