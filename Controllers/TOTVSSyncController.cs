using Microsoft.AspNetCore.Mvc;
using BackendV2.Services;

namespace BackendV2.Controllers
{
    /// <summary>
    /// Controlador para gestionar la sincronización manual con TOTVS
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TOTVSSyncController : ControllerBase
    {
        private readonly ILogger<TOTVSSyncController> _logger;
        private readonly ITOTVSDataSyncService _syncService;

        public TOTVSSyncController(
            ILogger<TOTVSSyncController> logger,
            ITOTVSDataSyncService syncService)
        {
            _logger = logger;
            _syncService = syncService;
        }

        /// <summary>
        /// Ejecuta sincronización completa de todos los datos (productos, clientes y pedidos)
        /// </summary>
        [HttpPost("sync-all")]
        public async Task<IActionResult> SyncAll(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Manual full sync requested from API");
                var results = await _syncService.SyncAllDataAsync(cancellationToken);

                return Ok(new
                {
                    success = true,
                    message = "Synchronization completed successfully",
                    data = new
                    {
                        productsCount = results.products,
                        customersCount = results.customers,
                        ordersCount = results.orders
                    },
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during manual full sync");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Error during synchronization",
                    error = ex.Message,
                    timestamp = DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// Sincroniza solo productos desde TOTVS
        /// </summary>
        [HttpPost("sync-products")]
        public async Task<IActionResult> SyncProducts(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Manual products sync requested from API");
                var count = await _syncService.SyncProductsAsync(cancellationToken);

                return Ok(new
                {
                    success = true,
                    message = "Products synchronization completed successfully",
                    data = new { productsCount = count },
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during manual products sync");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Error during products synchronization",
                    error = ex.Message,
                    timestamp = DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// Sincroniza solo clientes desde TOTVS
        /// </summary>
        [HttpPost("sync-customers")]
        public async Task<IActionResult> SyncCustomers(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Manual customers sync requested from API");
                var count = await _syncService.SyncCustomersAsync(cancellationToken);

                return Ok(new
                {
                    success = true,
                    message = "Customers synchronization completed successfully",
                    data = new { customersCount = count },
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during manual customers sync");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Error during customers synchronization",
                    error = ex.Message,
                    timestamp = DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// Sincroniza solo pedidos desde TOTVS
        /// </summary>
        [HttpPost("sync-orders")]
        public async Task<IActionResult> SyncOrders(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Manual orders sync requested from API");
                var count = await _syncService.SyncOrdersAsync(cancellationToken);

                return Ok(new
                {
                    success = true,
                    message = "Orders synchronization completed successfully",
                    data = new { ordersCount = count },
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during manual orders sync");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Error during orders synchronization",
                    error = ex.Message,
                    timestamp = DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// Obtiene el estado de la configuración de TOTVS
        /// </summary>
        [HttpGet("status")]
        public IActionResult GetStatus([FromServices] IConfiguration configuration)
        {
            var enabled = configuration.GetValue<bool?>("TOTVSSync:Enabled") ?? false;
            var intervalHours = configuration.GetValue<int?>("TOTVSSync:IntervalHours") ?? 24;
            var baseUrl = configuration.GetValue<string>("TOTVSApi:BaseUrl");
            var hasApiKey = !string.IsNullOrWhiteSpace(configuration.GetValue<string>("TOTVSApi:ApiKey"));

            return Ok(new
            {
                enabled,
                intervalHours,
                baseUrl,
                hasApiKey,
                endpoints = new
                {
                    products = configuration.GetValue<string>("TOTVSApi:ProductsEndpoint"),
                    customers = configuration.GetValue<string>("TOTVSApi:CustomersEndpoint"),
                    orders = configuration.GetValue<string>("TOTVSApi:OrdersEndpoint")
                },
                timestamp = DateTime.UtcNow
            });
        }
    }
}
