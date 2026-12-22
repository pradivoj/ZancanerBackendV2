using BackendV2.DTOs;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;

namespace BackendV2.Services
{
    /// <summary>
    /// Servicio para sincronizar datos desde la API de TOTVS Protheus hacia la base de datos local
    /// </summary>
    public class TOTVSDataSyncService : ITOTVSDataSyncService
    {
        private readonly ILogger<TOTVSDataSyncService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDbLogService _dbLogService;
        private string? _cachedAccessToken;
        private DateTime _tokenExpiration;

        public TOTVSDataSyncService(
            ILogger<TOTVSDataSyncService> logger,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            IDbLogService dbLogService)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _dbLogService = dbLogService;
            _tokenExpiration = DateTime.MinValue;
        }

        // Read the LastSyncDate from TOTVS_Params table. Assumes table contains a single row
        // with column LastSyncDate. If not present, returns yesterday (so next processed date is today).
        private async Task<DateTime> GetLastSyncDateAsync()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                await using var conn = new SqlConnection(connectionString);
                await conn.OpenAsync();

                using var cmd = new SqlCommand("SELECT TOP 1 LastSyncDate FROM TOTVS_Params", conn);
                var val = await cmd.ExecuteScalarAsync();
                if (val == null || val == DBNull.Value) return new DateTime(2026, 8, 7);
                return Convert.ToDateTime(val).Date;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read LastSyncDate from TOTVS_Params. Falling back to yesterday");
                return new DateTime(2026, 8, 7);
            }
        }

        // Update LastSyncDate in TOTVS_Params. If table empty, try insert; otherwise update all rows.
        private async Task UpdateLastSyncDateAsync(DateTime date)
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                await using var conn = new SqlConnection(connectionString);
                await conn.OpenAsync();

                using var cmd = new SqlCommand(@"IF EXISTS(SELECT 1 FROM TOTVS_Params)
    UPDATE TOTVS_Params SET LastSyncDate = @d
ELSE
    INSERT INTO TOTVS_Params(LastSyncDate) VALUES(@d)", conn);
                cmd.Parameters.AddWithValue("@d", date);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to update LastSyncDate in TOTVS_Params");
            }
        }

        /// <summary>
        /// Obtiene un token de acceso OAuth2 de la API de TOTVS
        /// </summary>
        private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            // Reutilizar token si a\u00fan es v\u00e1lido
            if (!string.IsNullOrWhiteSpace(_cachedAccessToken) && DateTime.UtcNow < _tokenExpiration)
            {
                return _cachedAccessToken;
            }

            var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
            var username = _configuration.GetValue<string>("TOTVSApi:Username") ?? "integraciones_protheus";
            var password = _configuration.GetValue<string>("TOTVSApi:Password");
            var tokenEndpoint = _configuration.GetValue<string>("TOTVSApi:TokenEndpoint") ?? "/rest/api/oauth2/v1/token";

            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("TOTVS API credentials not configured");
            }

            var tokenUrl = $"{baseUrl.TrimEnd('/')}{tokenEndpoint}?grant_type=password&username={username}&password={password}";

            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = TimeSpan.FromSeconds(30);

            _logger.LogInformation("Requesting OAuth2 token from TOTVS API");

            var response = await httpClient.PostAsync(tokenUrl, null, cancellationToken);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var tokenResponse = JsonSerializer.Deserialize<TOTVSOAuthResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (tokenResponse == null || string.IsNullOrWhiteSpace(tokenResponse.access_token))
            {
                throw new InvalidOperationException("Failed to obtain access token from TOTVS API");
            }

            _cachedAccessToken = tokenResponse.access_token;
            _tokenExpiration = DateTime.UtcNow.AddSeconds(tokenResponse.expires_in - 60); // Renovar 1 minuto antes

            _logger.LogInformation("OAuth2 token obtained successfully. Expires in {Seconds} seconds", tokenResponse.expires_in);

            return _cachedAccessToken;
        }

        public async Task<int> SyncProductsAsync(CancellationToken cancellationToken)
        {
            var correlationId = Guid.NewGuid();
            try
            {
                _logger.LogInformation("Starting TOTVS products synchronization. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_PRODUCTS_START", "Starting products sync from TOTVS", correlationId, string.Empty);

                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var productsEndpoint = _configuration.GetValue<string>("TOTVSApi:ProductsEndpoint") ?? "/rest/arapi/01/01/ArProductosGet";
                var timeoutSeconds = _configuration.GetValue<int?>("TOTVSApi:TimeoutSeconds") ?? 60;

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    _logger.LogWarning("TOTVS BaseUrl not configured. Skipping products sync.");
                    return 0;
                }

                var accessToken = await GetAccessTokenAsync(cancellationToken);
                var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");
                var url = baseUrl.TrimEnd('/') + productsEndpoint;

                var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                // Agregar tenantId header si está configurado
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    httpClient.DefaultRequestHeaders.Add("tenantId", tenantId);
                }

                _logger.LogInformation("Calling TOTVS products endpoint: {Url} with tenantId: {TenantId}", url, tenantId);

                // Process all dates from last sync up to today (incluye el último día sincronizado), but DO NOT advance LastSyncDate here.
                var totalSynced = 0;
                var lastSync = await GetLastSyncDateAsync();
                var dateToProcess = lastSync;

                while (dateToProcess <= DateTime.UtcNow.Date)
                {
                    var syncedCount = await ProcessProductsForDateAsync(dateToProcess, cancellationToken, correlationId, url, httpClient);
                    totalSynced += syncedCount;
                    dateToProcess = dateToProcess.AddDays(1);
                }

                _logger.LogInformation("TOTVS products synchronization completed. Total synced: {Count}. CorrelationId: {CorrelationId}", totalSynced, correlationId);
                return totalSynced;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing products from TOTVS. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_PRODUCTS_ERROR", $"Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
        }

        public async Task<int> SyncCustomersAsync(CancellationToken cancellationToken)
        {
            var correlationId = Guid.NewGuid();
            try
            {
                _logger.LogInformation("Starting TOTVS customers synchronization. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_CUSTOMERS_START", "Starting customers sync from TOTVS", correlationId, string.Empty);

                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var customersEndpoint = _configuration.GetValue<string>("TOTVSApi:CustomersEndpoint") ?? "/rest/arapi/01/01/ArClientesGet";
                var timeoutSeconds = _configuration.GetValue<int?>("TOTVSApi:TimeoutSeconds") ?? 60;

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    _logger.LogWarning("TOTVS BaseUrl not configured. Skipping customers sync.");
                    return 0;
                }

                var accessToken = await GetAccessTokenAsync(cancellationToken);
                var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");
                var url = baseUrl.TrimEnd('/') + customersEndpoint;

                var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                // Agregar tenantId header si está configurado
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    httpClient.DefaultRequestHeaders.Add("tenantId", tenantId);
                }

                _logger.LogInformation("Calling TOTVS customers endpoint: {Url} with tenantId: {TenantId}", url, tenantId);

                var totalSynced = 0;
                var lastSync = await GetLastSyncDateAsync();
                var dateToProcess = lastSync;

                while (dateToProcess <= DateTime.UtcNow.Date)
                {
                    var syncedCount = await ProcessCustomersForDateAsync(dateToProcess, cancellationToken, correlationId, url, httpClient);
                    totalSynced += syncedCount;
                    dateToProcess = dateToProcess.AddDays(1);
                }

                _logger.LogInformation("TOTVS customers synchronization completed. Total synced: {Count}. CorrelationId: {CorrelationId}", totalSynced, correlationId);
                return totalSynced;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing customers from TOTVS. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_CUSTOMERS_ERROR", $"Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
        }

        public async Task<int> SyncOrdersAsync(CancellationToken cancellationToken)
        {
            var correlationId = Guid.NewGuid();
            try
            {
                _logger.LogInformation("Starting TOTVS orders synchronization. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ORDERS_START", "Starting orders sync from TOTVS", correlationId, string.Empty);

                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var ordersEndpoint = _configuration.GetValue<string>("TOTVSApi:OrdersEndpoint") ?? "/rest/arapi/01/01/ArPedidosGet";
                var timeoutSeconds = _configuration.GetValue<int?>("TOTVSApi:TimeoutSeconds") ?? 60;

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    _logger.LogWarning("TOTVS BaseUrl not configured. Skipping orders sync.");
                    return 0;
                }

                var accessToken = await GetAccessTokenAsync(cancellationToken);
                var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");
                var url = baseUrl.TrimEnd('/') + ordersEndpoint;

                var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                // Agregar tenantId header si está configurado
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    httpClient.DefaultRequestHeaders.Add("tenantId", tenantId);
                }

                _logger.LogInformation("Calling TOTVS orders endpoint: {Url} with tenantId: {TenantId}", url, tenantId);

                var totalSynced = 0;
                var lastSync = await GetLastSyncDateAsync();
                var dateToProcess = lastSync;

                while (dateToProcess <= DateTime.UtcNow.Date)
                {
                    var syncedCount = await ProcessOrdersForDateAsync(dateToProcess, cancellationToken, correlationId, url, httpClient);
                    totalSynced += syncedCount;
                    dateToProcess = dateToProcess.AddDays(1);
                }

                _logger.LogInformation("TOTVS orders synchronization completed. Total synced: {Count}. CorrelationId: {CorrelationId}", totalSynced, correlationId);
                return totalSynced;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing orders from TOTVS. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ORDERS_ERROR", $"Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
        }

        public async Task<(int products, int customers, int orders)> SyncAllDataAsync(CancellationToken cancellationToken)
        {
            var correlationId = Guid.NewGuid();
            try
            {
                _logger.LogInformation("Starting full TOTVS data synchronization. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ALL_START", "Starting full sync from TOTVS", correlationId, string.Empty);

                // Iterate day by day: for each date call the three endpoints, and only when all three succeed for that
                // date advance LastSyncDate. This ensures LastSyncDate reflects dates for which all resources were fetched.
                var productsCount = 0;
                var customersCount = 0;
                var ordersCount = 0;

                var lastSync = await GetLastSyncDateAsync();
                var dateToProcess = lastSync;
                var baseUrl = _configuration.GetValue<string>("TOTVSApi:BaseUrl");
                var productsEndpoint = _configuration.GetValue<string>("TOTVSApi:ProductsEndpoint") ?? "/rest/arapi/01/01/ArProductosGet";
                var customersEndpoint = _configuration.GetValue<string>("TOTVSApi:CustomersEndpoint") ?? "/rest/arapi/01/01/ArClientesGet";
                var ordersEndpoint = _configuration.GetValue<string>("TOTVSApi:OrdersEndpoint") ?? "/rest/arapi/01/01/ArPedidosGet";
                var timeoutSeconds = _configuration.GetValue<int?>("TOTVSApi:TimeoutSeconds") ?? 60;

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    _logger.LogWarning("TOTVS BaseUrl not configured. Skipping full sync.");
                }
                else
                {
                    var client = _httpClientFactory.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                    var accessToken = await GetAccessTokenAsync(cancellationToken);
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                    var tenantId = _configuration.GetValue<string>("TOTVSApi:TenantId");
                    if (!string.IsNullOrWhiteSpace(tenantId)) client.DefaultRequestHeaders.Add("tenantId", tenantId);

                    var productsUrl = baseUrl.TrimEnd('/') + productsEndpoint;
                    var customersUrl = baseUrl.TrimEnd('/') + customersEndpoint;
                    var ordersUrl = baseUrl.TrimEnd('/') + ordersEndpoint;

                    while (dateToProcess <= DateTime.UtcNow.Date)
                    {
                        _logger.LogInformation("Processing TOTVS date {Date} for full sync", dateToProcess.ToString("yyyy-MM-dd"));
                        try
                        {
                            var p = await ProcessProductsForDateAsync(dateToProcess, cancellationToken, correlationId, productsUrl, client);
                            var c = await ProcessCustomersForDateAsync(dateToProcess, cancellationToken, correlationId, customersUrl, client);
                            var o = await ProcessOrdersForDateAsync(dateToProcess, cancellationToken, correlationId, ordersUrl, client);

                            // only update LastSyncDate after all three succeed
                            await UpdateLastSyncDateAsync(dateToProcess);

                            productsCount += p;
                            customersCount += c;
                            ordersCount += o;

                            _logger.LogInformation("Successfully processed date {Date} -- products:{P} customers:{C} orders:{O}", dateToProcess.ToString("yyyy-MM-dd"), p, c, o);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error processing full sync for date {Date}. Stopping further dates.", dateToProcess.ToString("yyyy-MM-dd"));
                            await _dbLogService.LogAsync(0, "TOTVS_SYNC_ALL_ERROR", $"Date={dateToProcess:yyyy-MM-dd} Error: {ex.Message}", correlationId, ex.ToString());
                            throw;
                        }

                        dateToProcess = dateToProcess.AddDays(1);
                    }
                }

                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ALL_SUCCESS", 
                    $"Full sync completed. Products: {productsCount}, Customers: {customersCount}, Orders: {ordersCount}", 
                    correlationId, string.Empty);

                _logger.LogInformation("Full TOTVS synchronization completed. Products: {Products}, Customers: {Customers}, Orders: {Orders}. CorrelationId: {CorrelationId}",
                    productsCount, customersCount, ordersCount, correlationId);

                return (productsCount, customersCount, ordersCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in full TOTVS synchronization. CorrelationId: {CorrelationId}", correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ALL_ERROR", $"Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
        }

        private async Task<int> SaveProductsToDatabase(List<TOTVSProductDto> products, Guid correlationId)
        {
            
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            var procedureName = _configuration.GetValue<string>("TOTVSApi:ProductsSyncProcedure") ?? "CSP_TOTVS_SYNC_PRODUCTS";

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            var savedCount = 0;
            foreach (var product in products)
            {
                try
                {
                    using var command = new SqlCommand(procedureName, connection);
                    command.CommandType = CommandType.StoredProcedure;
                    command.CommandTimeout = 30;

                    command.Parameters.AddWithValue("@B1_COD", product.B1_COD ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_CODCOCL", product.B1_CODCOCL ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_DESC", product.B1_DESC ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_SEGUM", product.B1_SEGUM ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_UM", product.B1_UM ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XCILIND", product.B1_XCILIND ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XCODCLI", product.B1_XCODCLI ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XETMP", product.B1_XETMP ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XFAMILI", product.B1_XFAMILI ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XGRAMMA", product.B1_XGRAMMA ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XHEIGHT", product.B1_XHEIGHT ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XOBSNPS", product.B1_XOBSNPS ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XOBSOLE", product.B1_XOBSOLE ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XREEMIT", product.B1_XREEMIT ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XREFITE", product.B1_XREFITE ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XSCPSNP", product.B1_XSCPSNP ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@B1_XWIDTH", product.B1_XWIDTH ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@FECHA_LIB", product.FECHA_LIB ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@FECHA_REG", product.FECHA_REG ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@LIB_APROB", product.LIB_APROB ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@CorrelationId", correlationId);

                    await command.ExecuteNonQueryAsync();
                    savedCount++;
                }
                catch (Exception ex)
                {
                    // Log full exception and payload for easier debugging
                    try
                    {
                        var payload = JsonSerializer.Serialize(product);
                        _logger.LogError(ex, "Failed to save product {ProductCode} to database. Payload: {Payload}", product.B1_COD, payload);
                    }
                    catch
                    {
                        _logger.LogError(ex, "Failed to save product {ProductCode} to database. (Failed to serialize payload)", product.B1_COD);
                    }
                }
            }

            return savedCount;
        }

        // Processors for a single date. These post to the endpoint with { params: { fecha: "yyyy-MM-dd" } }
        private async Task<int> ProcessProductsForDateAsync(DateTime date, CancellationToken cancellationToken, Guid correlationId, string url, HttpClient httpClient)
        {
            HttpResponseMessage? response = null;
            try
            {
                var body = JsonSerializer.Serialize(new { @params = new { fecha = date.ToString("yyyy-MM-dd") } });
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                // Log outgoing request body and url for debugging
                _logger.LogInformation("TOTVS Products request to {Url} with body: {Body}", url, body);
                // Some TOTVS endpoints expect a GET with a JSON body containing { params: { fecha: "yyyy-MM-dd" } }
                // Use an explicit HttpRequestMessage with GET and Content instead of PostAsync
                var request = new HttpRequestMessage(HttpMethod.Get, url)
                {
                    Content = content
                };
                response = await httpClient.SendAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();

                var respText = await response.Content.ReadAsStringAsync(cancellationToken);
                // Log response body for debugging
                _logger.LogInformation("TOTVS Products response for date {Date}: {Response}", date.ToString("yyyy-MM-dd"), respText);
                var responseWrapper = JsonSerializer.Deserialize<TOTVSProductsResponse>(respText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var products = responseWrapper?.ArProductosGet ?? new List<TOTVSProductDto>();

                // If direct deserialization didn't find products, try to extract nested structure like:
                // { "resultado": "ejecutado", "respuesta": [ { "ArProductosGet": [ ... ] } ] }
                if ((products == null || products.Count == 0) && !string.IsNullOrWhiteSpace(respText))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(respText);
                        if (doc.RootElement.TryGetProperty("respuesta", out var respuesta) && respuesta.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in respuesta.EnumerateArray())
                            {
                                if (item.TryGetProperty("ArProductosGet", out var ar))
                                {
                                    var arJson = ar.GetRawText();
                                    var extracted = JsonSerializer.Deserialize<List<TOTVSProductDto>>(arJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                    if (extracted != null && extracted.Count > 0)
                                    {
                                        products = products.Concat(extracted).ToList();
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to extract nested ArProductosGet from response JSON");
                    }
                }

                _logger.LogInformation("Retrieved {Count} products from TOTVS API for date {Date}", products.Count, date.ToString("yyyy-MM-dd"));

                var syncedCount = await SaveProductsToDatabase(products, correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_PRODUCTS_SUCCESS", $"Synced {syncedCount} products from TOTVS for date {date:yyyy-MM-dd}", correlationId, string.Empty);
                return syncedCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing products from TOTVS for date {Date}", date.ToString("yyyy-MM-dd"));
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_PRODUCTS_ERROR", $"Date={date:yyyy-MM-dd} Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
            finally
            {
                response?.Dispose();
            }
        }

        private async Task<int> ProcessCustomersForDateAsync(DateTime date, CancellationToken cancellationToken, Guid correlationId, string url, HttpClient httpClient)
        {
            HttpResponseMessage? response = null;
            try
            {
                var body = JsonSerializer.Serialize(new { @params = new { fecha = date.ToString("yyyy-MM-dd") } });
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                _logger.LogInformation("TOTVS Customers request to {Url} with body: {Body}", url, body);
                var request = new HttpRequestMessage(HttpMethod.Get, url)
                {
                    Content = content
                };
                response = await httpClient.SendAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();

                var respText = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogInformation("TOTVS Customers response for date {Date}: {Response}", date.ToString("yyyy-MM-dd"), respText);
                var responseWrapper = JsonSerializer.Deserialize<TOTVSCustomersResponse>(respText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var customers = responseWrapper?.ArClientesGet ?? new List<TOTVSCustomerDto>();

                if ((customers == null || customers.Count == 0) && !string.IsNullOrWhiteSpace(respText))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(respText);
                        if (doc.RootElement.TryGetProperty("respuesta", out var respuesta) && respuesta.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in respuesta.EnumerateArray())
                            {
                                if (item.TryGetProperty("ArClientesGet", out var ar))
                                {
                                    var arJson = ar.GetRawText();
                                    var extracted = JsonSerializer.Deserialize<List<TOTVSCustomerDto>>(arJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                    if (extracted != null && extracted.Count > 0)
                                    {
                                        customers = customers.Concat(extracted).ToList();
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to extract nested ArClientesGet from response JSON");
                    }
                }

                _logger.LogInformation("Retrieved {Count} customers from TOTVS API for date {Date}", customers.Count, date.ToString("yyyy-MM-dd"));

                var syncedCount = await SaveCustomersToDatabase(customers, correlationId);
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_CUSTOMERS_SUCCESS", $"Synced {syncedCount} customers from TOTVS for date {date:yyyy-MM-dd}", correlationId, string.Empty);
                return syncedCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing customers from TOTVS for date {Date}", date.ToString("yyyy-MM-dd"));
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_CUSTOMERS_ERROR", $"Date={date:yyyy-MM-dd} Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
            finally
            {
                response?.Dispose();
            }
        }

        private async Task<int> ProcessOrdersForDateAsync(DateTime date, CancellationToken cancellationToken, Guid correlationId, string url, HttpClient httpClient)
        {
            HttpResponseMessage? response = null;
            try
            {
                var body = JsonSerializer.Serialize(new { @params = new { fecha = date.ToString("yyyy-MM-dd") } });
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                _logger.LogInformation("TOTVS Orders request to {Url} with body: {Body}", url, body);
                await _dbLogService.LogAsync(0, "TOTVS_ORDERS_REQUEST", $"Requesting orders for date {date:yyyy-MM-dd} from {url}", correlationId, body);

                var request = new HttpRequestMessage(HttpMethod.Get, url)
                {
                    Content = content
                };
                response = await httpClient.SendAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();

                var respText = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogInformation("TOTVS Orders response for date {Date}: {Response}", date.ToString("yyyy-MM-dd"), respText);
                await _dbLogService.LogAsync(0, "TOTVS_ORDERS_RESPONSE", $"Orders response for {date:yyyy-MM-dd}", correlationId, 
                    respText.Length > 2000 ? respText.Substring(0, 2000) + "..." : respText);

                var responseWrapper = JsonSerializer.Deserialize<TOTVSOrdersResponse>(respText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var flatOrders = responseWrapper?.ArPedidosGet ?? new List<TOTVSOrderDto>();

                _logger.LogInformation("Deserialized flat orders count: {Count} for date {Date}", flatOrders.Count, date.ToString("yyyy-MM-dd"));

                // Try alternative JSON structures
                if ((flatOrders == null || flatOrders.Count == 0) && !string.IsNullOrWhiteSpace(respText))
                {
                    _logger.LogInformation("Orders deserialization returned 0 or null. Attempting alternative structures.");
                    try
                    {
                        using var doc = JsonDocument.Parse(respText);

                        // Try structure 1: { "respuesta": [ { "ArPedidosGet": [ ... ] } ] }
                        if (doc.RootElement.TryGetProperty("respuesta", out var respuesta) && respuesta.ValueKind == JsonValueKind.Array)
                        {
                            _logger.LogInformation("Found 'respuesta' array with {Count} items", respuesta.GetArrayLength());
                            foreach (var item in respuesta.EnumerateArray())
                            {
                                if (item.TryGetProperty("ArPedidosGet", out var ar))
                                {
                                    var arJson = ar.GetRawText();
                                    _logger.LogInformation("Extracting ArPedidosGet from respuesta: {Json}", arJson.Length > 500 ? arJson.Substring(0, 500) + "..." : arJson);
                                    var extracted = JsonSerializer.Deserialize<List<TOTVSOrderDto>>(arJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                    if (extracted != null && extracted.Count > 0)
                                    {
                                        _logger.LogInformation("Successfully extracted {Count} flat orders from nested structure", extracted.Count);
                                        flatOrders = extracted;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to extract nested ArPedidosGet from response JSON");
                    }
                }

                _logger.LogInformation("Retrieved {Count} flat order rows from TOTVS API for date {Date}", flatOrders.Count, date.ToString("yyyy-MM-dd"));

                // Log first few rows to see if C6_* fields are populated
                if (flatOrders.Count > 0)
                {
                    _logger.LogInformation("Sample of first flat order row - C5_NUM={C5_NUM}, C6_PRODUTO={C6_PRODUTO}, LINEA={LINEA}, C6_QTDVEN={C6_QTDVEN}",
                        flatOrders[0].C5_NUM ?? "NULL",
                        flatOrders[0].C6_PRODUTO ?? "NULL",
                        flatOrders[0].LINEA ?? "NULL",
                        flatOrders[0].C6_QTDVEN ?? 0);
                }

                // GROUP flat orders by C5_NUM to create proper order structure with items
                var ordersGrouped = GroupFlatOrdersIntoStructure(flatOrders, correlationId);
                _logger.LogInformation("Grouped {FlatCount} flat rows into {OrderCount} orders with items", flatOrders.Count, ordersGrouped.Count);

                var syncedCount = await SaveOrdersToDatabase(ordersGrouped, correlationId);

                // Log summary of synced orders
                var totalItems = ordersGrouped.Sum(o => o.ITEM?.Count ?? 0);
                var totalValue = ordersGrouped.Sum(o => o.ITEM?.Sum(i => i.C6_VALOR ?? 0) ?? 0);
                var orderSummaryMsg = $"Synced {syncedCount} orders from TOTVS for date {date:yyyy-MM-dd} with {totalItems} total items and total value {totalValue}";

                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ORDERS_SUCCESS", orderSummaryMsg, correlationId, string.Empty);
                return syncedCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing orders from TOTVS for date {Date}", date.ToString("yyyy-MM-dd"));
                await _dbLogService.LogAsync(0, "TOTVS_SYNC_ORDERS_ERROR", $"Date={date:yyyy-MM-dd} Error: {ex.Message}", correlationId, ex.ToString());
                throw;
            }
            finally
            {
                response?.Dispose();
            }
        }

        private async Task<int> SaveCustomersToDatabase(List<TOTVSCustomerDto> customers, Guid correlationId)
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            var procedureName = _configuration.GetValue<string>("TOTVSApi:CustomersSyncProcedure") ?? "CSP_TOTVS_SYNC_CUSTOMERS";

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            var savedCount = 0;
            foreach (var customer in customers)
            {
                try
                {
                    using var command = new SqlCommand(procedureName, connection);
                    command.CommandType = CommandType.StoredProcedure;
                    command.CommandTimeout = 30;

                    command.Parameters.AddWithValue("@A1_BAIRRO", customer.A1_BAIRRO ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_CEP", customer.A1_CEP ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_CGC", customer.A1_CGC ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_COD", customer.A1_COD ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_CONTATO", customer.A1_CONTATO ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_EMAIL", customer.A1_EMAIL ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_END", customer.A1_END ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_EST", customer.A1_EST ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_LOJA", customer.A1_LOJA ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_MUN", customer.A1_MUN ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_NOME", customer.A1_NOME ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_NREDUZ", customer.A1_NREDUZ ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_PAIS", customer.A1_PAIS ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_TEL", customer.A1_TEL ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_VEND", customer.A1_VEND ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_XCODMET", customer.A1_XCODMET ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_XMOEDA", customer.A1_XMOEDA ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@A1_XREFERE", customer.A1_XREFERE ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@FECHA_ALTA_MODI", customer.FECHA_ALTA_MODI ?? (object)DBNull.Value);
                    command.Parameters.AddWithValue("@CorrelationId", correlationId);

                    await command.ExecuteNonQueryAsync();
                    savedCount++;
                }
                catch (Exception ex)
                {
                    try
                    {
                        var payload = JsonSerializer.Serialize(customer);
                        _logger.LogError(ex, "Failed to save customer {CustomerCode} to database. Payload: {Payload}", customer.A1_COD, payload);
                    }
                    catch
                    {
                        _logger.LogError(ex, "Failed to save customer {CustomerCode} to database. (Failed to serialize payload)", customer.A1_COD);
                    }
                }
            }

            return savedCount;
        }

        private List<TOTVSOrderDto> GroupFlatOrdersIntoStructure(List<TOTVSOrderDto> flatOrders, Guid correlationId)
        {
            // TOTVS returns one row per item, so we need to group by C5_NUM to reconstruct the order structure
            var groupedDict = new Dictionary<string, TOTVSOrderDto>();

            _logger.LogInformation("GroupFlatOrdersIntoStructure: Starting with {FlatCount} flat order rows", flatOrders.Count);

            foreach (var row in flatOrders)
            {
                if (string.IsNullOrWhiteSpace(row.C5_NUM))
                {
                    _logger.LogWarning("GroupFlatOrdersIntoStructure: Skipping row with empty C5_NUM");
                    continue;
                }

                _logger.LogInformation("GroupFlatOrdersIntoStructure: Processing row - C5_NUM={OrderNum}, LINEA={Line}, C6_PRODUTO={Product}, C6_QTDVEN={Qty}",
                    row.C5_NUM, row.LINEA ?? "NULL", row.C6_PRODUTO ?? "NULL", row.C6_QTDVEN ?? 0);

                if (!groupedDict.ContainsKey(row.C5_NUM))
                {
                    // First row for this order - create the order with header data
                    var order = new TOTVSOrderDto
                    {
                        C5_CLIENT = row.C5_CLIENT,
                        C5_CLIENTE = row.C5_CLIENTE,
                        C5_CONDPAG = row.C5_CONDPAG,
                        C5_EMISSAO = row.C5_EMISSAO,
                        C5_FECENT = row.C5_FECENT,
                        C5_LOJACLI = row.C5_LOJACLI,
                        C5_LOJAENT = row.C5_LOJAENT,
                        C5_NUM = row.C5_NUM,
                        C5_PAISENT = row.C5_PAISENT,
                        C5_TABELA = row.C5_TABELA,
                        C5_TRANSP = row.C5_TRANSP,
                        C5_TXMOEDA = row.C5_TXMOEDA,
                        C5_VEND1 = row.C5_VEND1,
                        C5_XBRRENT = row.C5_XBRRENT,
                        C5_XCPENTR = row.C5_XCPENTR,
                        C5_XDIRENT = row.C5_XDIRENT,
                        C5_XFECHOC = row.C5_XFECHOC,
                        C5_XMUNENT = row.C5_XMUNENT,
                        C5_XNOME = row.C5_XNOME,
                        C5_XOCCLI = row.C5_XOCCLI,
                        MONEDA = row.MONEDA,
                        ITEM = new List<TOTVSOrderItemDto>()
                    };

                    groupedDict[row.C5_NUM] = order;
                    _logger.LogInformation("GroupFlatOrdersIntoStructure: Created new order header for C5_NUM={OrderNum}", row.C5_NUM);
                }

                // The TOTVS API can return the data already nested (each order row includes its own
                // "ITEM" array with all its lines), instead of one flat row per item. If the row already
                // has a populated ITEM list, use it directly rather than relying on the flat C6_*/LINEA fields,
                // which won't be set in that case.
                if (row.ITEM != null && row.ITEM.Count > 0)
                {
                    foreach (var nestedItem in row.ITEM)
                    {
                        groupedDict[row.C5_NUM].ITEM.Add(nestedItem);
                    }

                    _logger.LogInformation("GroupFlatOrdersIntoStructure: Added {Count} nested items from row.ITEM to order {OrderNumber}. Total items now: {Total}",
                        row.ITEM.Count, row.C5_NUM, groupedDict[row.C5_NUM].ITEM.Count);
                }
                // Add the item (current row has item data in C6_* fields)
                // ALWAYS add item if LINEA is present (even if C6_PRODUTO is empty in rare cases)
                else if (!string.IsNullOrWhiteSpace(row.LINEA))
                {
                    var item = new TOTVSOrderItemDto
                    {
                        C6_DESCRI = row.C6_DESCRI,
                        C6_ENTREG = row.C6_ENTREG,
                        C6_PRODUTO = row.C6_PRODUTO,
                        C6_QTDVEN = row.C6_QTDVEN,
                        C6_UM = row.C6_UM,
                        C6_UNSVEN = row.C6_UNSVEN,
                        C6_VALOR = row.C6_VALOR,
                        C6_XCODCLI = row.C6_XCODCLI,
                        C6_XFECLI = row.C6_XFECLI,
                        C6_XFEREEN = row.C6_XFEREEN,
                        LINEA = row.LINEA,
                        NUM_ORD_PROD = row.NUM_ORD_PROD
                    };

                    groupedDict[row.C5_NUM].ITEM.Add(item);
                    _logger.LogInformation("GroupFlatOrdersIntoStructure: Added item LINEA={Line} to order {OrderNumber}. Total items now: {Count}", 
                        item.LINEA, row.C5_NUM, groupedDict[row.C5_NUM].ITEM.Count);
                }
                else
                {
                    _logger.LogWarning("GroupFlatOrdersIntoStructure: Skipping item for order {OrderNum} - LINEA is empty and no nested ITEM present", row.C5_NUM);
                }
            }

            var result = groupedDict.Values.ToList();

            // Log summary
            _logger.LogInformation("GroupFlatOrdersIntoStructure: Completed grouping. Result has {OrderCount} orders", result.Count);
            foreach (var order in result)
            {
                _logger.LogInformation("GroupFlatOrdersIntoStructure Summary - Order {OrderNumber}: {ItemCount} items", order.C5_NUM, order.ITEM?.Count ?? 0);
            }

            return result;
        }

        private async Task<int> SaveOrdersToDatabase(List<TOTVSOrderDto> orders, Guid correlationId)
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");

            _logger.LogInformation("SaveOrdersToDatabase: Starting to save {Count} orders", orders.Count);

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            var savedCount = 0;
            foreach (var order in orders)
            {
                using var transaction = connection.BeginTransaction();
                try
                {
                    _logger.LogInformation("SaveOrdersToDatabase: Processing order {OrderNumber}, Items count: {ItemsCount}", 
                        order.C5_NUM, order.ITEM?.Count ?? 0);

                    // 1. Guardar cabecera del pedido
                    using var headerCommand = new SqlCommand("CSP_TOTVS_SYNC_ORDER_HEADER", connection, transaction);
                    headerCommand.CommandType = CommandType.StoredProcedure;
                    headerCommand.CommandTimeout = 30;

                    headerCommand.Parameters.AddWithValue("@C5_CLIENT", order.C5_CLIENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_CLIENTE", order.C5_CLIENTE ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_CONDPAG", order.C5_CONDPAG ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_EMISSAO", order.C5_EMISSAO ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_FECENT", order.C5_FECENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_LOJACLI", order.C5_LOJACLI ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_LOJAENT", order.C5_LOJAENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_NUM", order.C5_NUM ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_PAISENT", order.C5_PAISENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_TABELA", order.C5_TABELA ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_TRANSP", order.C5_TRANSP ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_TXMOEDA", order.C5_TXMOEDA ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_VEND1", order.C5_VEND1 ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XBRRENT", order.C5_XBRRENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XCPENTR", order.C5_XCPENTR ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XDIRENT", order.C5_XDIRENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XFECHOC", order.C5_XFECHOC ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XMUNENT", order.C5_XMUNENT ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XNOME", order.C5_XNOME ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@C5_XOCCLI", order.C5_XOCCLI ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@MONEDA", order.MONEDA ?? (object)DBNull.Value);
                    headerCommand.Parameters.AddWithValue("@CorrelationId", correlationId);

                    var orderIdParam = new SqlParameter("@OrderId", SqlDbType.Int) { Direction = ParameterDirection.Output };
                    headerCommand.Parameters.Add(orderIdParam);

                    await headerCommand.ExecuteNonQueryAsync();
                    var orderId = (int)orderIdParam.Value;
                    _logger.LogInformation("SaveOrdersToDatabase: Order header saved with OrderId: {OrderId}", orderId);

                    // Log order header to database
                    var headerDetails = $"ORDER_NUMBER={order.C5_NUM} | CLIENTE={order.C5_CLIENTE} | CLIENTE_DESC={order.C5_XNOME} | EMISION={order.C5_EMISSAO} | MONEDA={order.MONEDA} | VENDEDOR={order.C5_VEND1}";
                    await _dbLogService.LogAsync(0, "TOTVS_ORDER_HEADER_SAVED", headerDetails, correlationId, string.Empty);

                    // 2. Guardar ítems del pedido
                    if (order.ITEM != null && order.ITEM.Any())
                    {
                        _logger.LogInformation("SaveOrdersToDatabase: Saving {ItemCount} items for order {OrderNumber}", order.ITEM.Count, order.C5_NUM);

                        int itemCount = 0;
                        foreach (var item in order.ITEM)
                        {
                            try
                            {
                                using var itemCommand = new SqlCommand("CSP_TOTVS_SYNC_ORDER_ITEM", connection, transaction);
                                itemCommand.CommandType = CommandType.StoredProcedure;
                                itemCommand.CommandTimeout = 30;

                                itemCommand.Parameters.AddWithValue("@OrderId", orderId);
                                itemCommand.Parameters.AddWithValue("@C5_NUM", order.C5_NUM ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@LINEA", item.LINEA ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_PRODUTO", item.C6_PRODUTO ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_DESCRI", item.C6_DESCRI ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_QTDVEN", item.C6_QTDVEN ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_UM", item.C6_UM ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_UNSVEN", item.C6_UNSVEN ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_VALOR", item.C6_VALOR ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_XCODCLI", item.C6_XCODCLI ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_ENTREG", item.C6_ENTREG ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_XFECLI", item.C6_XFECLI ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@C6_XFEREEN", item.C6_XFEREEN ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@NUM_ORD_PROD", item.NUM_ORD_PROD ?? (object)DBNull.Value);
                                itemCommand.Parameters.AddWithValue("@CorrelationId", correlationId);

                                await itemCommand.ExecuteNonQueryAsync();
                                itemCount++;

                                // Log item details
                                _logger.LogInformation("SaveOrdersToDatabase: Item {ItemLine} saved for order {OrderNumber}", item.LINEA, order.C5_NUM);

                                // Log item details to database
                                var itemDetails = $"LINEA={item.LINEA} | PRODUCTO={item.C6_PRODUTO} | DESCRIPCION={item.C6_DESCRI} | QTD={item.C6_QTDVEN} | UM={item.C6_UM} | VALOR={item.C6_VALOR} | ENTREG={item.C6_ENTREG}";
                                await _dbLogService.LogAsync(0, "TOTVS_ORDER_ITEM_SAVED", $"Order {order.C5_NUM} - {itemDetails}", correlationId, string.Empty);
                            }
                            catch (Exception itemEx)
                            {
                                _logger.LogError(itemEx, "SaveOrdersToDatabase: Failed to save item {ItemLine} for order {OrderNumber}", item.LINEA, order.C5_NUM);
                                await _dbLogService.LogAsync(0, "TOTVS_ORDER_ITEM_ERROR", $"Order {order.C5_NUM} Line {item.LINEA}: {itemEx.Message}", correlationId, itemEx.ToString());
                                throw;
                            }
                        }

                        _logger.LogInformation("SaveOrdersToDatabase: Successfully saved {ItemCount} items for order {OrderNumber}", itemCount, order.C5_NUM);

                        // Log order summary with all items
                        var orderSummary = $"ORDER_NUMBER={order.C5_NUM} | CLIENTE={order.C5_CLIENTE} | ITEMS_COUNT={itemCount} | TOTAL_VALUE={order.ITEM?.Sum(x => x.C6_VALOR ?? 0) ?? 0}";
                        await _dbLogService.LogAsync(0, "TOTVS_ORDER_WITH_ITEMS_SAVED", orderSummary, correlationId, string.Empty);
                    }
                    else
                    {
                        _logger.LogWarning("SaveOrdersToDatabase: Order {OrderNumber} has no items or ITEM is null", order.C5_NUM);
                        await _dbLogService.LogAsync(0, "TOTVS_ORDER_NO_ITEMS_WARNING", $"Order {order.C5_NUM} has no items", correlationId, string.Empty);
                    }

                    transaction.Commit();
                    savedCount++;
                    _logger.LogInformation("SaveOrdersToDatabase: Order {OrderNumber} committed successfully", order.C5_NUM);
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    try
                    {
                        var payload = JsonSerializer.Serialize(order);
                        _logger.LogError(ex, "Failed to save order {OrderNumber} to database. Payload: {Payload}", order.C5_NUM, payload);
                        await _dbLogService.LogAsync(0, "TOTVS_SYNC_ORDER_ERROR", $"Order {order.C5_NUM}: {ex.Message}", correlationId, payload);
                    }
                    catch
                    {
                        _logger.LogError(ex, "Failed to save order {OrderNumber} to database. (Failed to serialize payload)", order.C5_NUM);
                    }
                }
            }

            _logger.LogInformation("SaveOrdersToDatabase: Completed. Total saved: {SavedCount} of {TotalCount}", savedCount, orders.Count);
            return savedCount;
        }
    }
}
