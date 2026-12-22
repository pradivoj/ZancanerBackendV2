using BackendV2.DTOs;

namespace BackendV2.Services
{
    /// <summary>
    /// Interface para el servicio de sincronización con la API de TOTVS
    /// </summary>
    public interface ITOTVSDataSyncService
    {
        /// <summary>
        /// Sincroniza productos desde la API de TOTVS a la base de datos local
        /// </summary>
        Task<int> SyncProductsAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Sincroniza clientes desde la API de TOTVS a la base de datos local
        /// </summary>
        Task<int> SyncCustomersAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Sincroniza pedidos desde la API de TOTVS a la base de datos local
        /// </summary>
        Task<int> SyncOrdersAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Ejecuta la sincronización completa de todos los datos
        /// </summary>
        Task<(int products, int customers, int orders)> SyncAllDataAsync(CancellationToken cancellationToken);
    }
}
