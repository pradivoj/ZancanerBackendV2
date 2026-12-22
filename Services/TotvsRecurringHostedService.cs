using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BackendV2.Services
{
    /// <summary>
    /// Servicio hospedado que ejecuta la sincronización TOTVS de forma periódica en segundo plano.
    /// </summary>
    public class TotvsRecurringHostedService : BackgroundService
    {
        private readonly ILogger<TotvsRecurringHostedService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IServiceScopeFactory _scopeFactory;
        private static readonly SemaphoreSlim _executionLock = new SemaphoreSlim(1, 1);

        public TotvsRecurringHostedService(
            ILogger<TotvsRecurringHostedService> logger,
            IConfiguration configuration,
            IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var intervalSeconds = _configuration.GetValue<int?>("RecurringServiceTotvs:IntervalSeconds") ?? 300;
            if (intervalSeconds < 5) intervalSeconds = 5; // Mínimo seguro

            var startupDelayMinutes = _configuration.GetValue<int?>("TOTVSSync:StartupDelayMinutes") ?? 1;
            if (startupDelayMinutes < 0) startupDelayMinutes = 0;

            _logger.LogInformation("TotvsRecurringHostedService iniciado. Intervalo: {Interval}s. Delay inicial: {Startup}min", intervalSeconds, startupDelayMinutes);

            // Espera inicial para evitar que, ante reinicios/reciclados seguidos del proceso,
            // se bombardee inmediatamente la API externa de TOTVS.
            if (startupDelayMinutes > 0)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(startupDelayMinutes), stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    return;
                }
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                // Evita ejecuciones solapadas si por alguna razón externa se dispara más de una instancia del loop.
                var lockAcquired = await _executionLock.WaitAsync(0, stoppingToken);
                if (!lockAcquired)
                {
                    _logger.LogWarning("Sincronización TOTVS ya en ejecución. Se omite esta iteración.");
                }
                else
                {
                    try
                    {
                        _logger.LogInformation("Ejecutando sincronización TOTVS programada...");

                        using var scope = _scopeFactory.CreateScope();
                        var totvsSyncService = scope.ServiceProvider.GetRequiredService<ITOTVSDataSyncService>();
                        var result = await totvsSyncService.SyncAllDataAsync(stoppingToken);

                        _logger.LogInformation(
                            "Sincronización TOTVS completada. Productos: {Products}, Clientes: {Customers}, Pedidos: {Orders}",
                            result.products, result.customers, result.orders);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        // Apagado ordenado
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error no manejado en sincronización TOTVS programada");
                    }
                    finally
                    {
                        _executionLock.Release();
                    }
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    // Apagando
                }
            }

            _logger.LogInformation("TotvsRecurringHostedService detenido.");
        }
    }
}
