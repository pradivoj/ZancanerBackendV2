using Microsoft.AspNetCore.Mvc;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;

namespace BackendV2.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LogsController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<LogsController> _logger;

        public LogsController(IConfiguration configuration, ILogger<LogsController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetLogs([FromQuery] DateTime fechaInicio, [FromQuery] DateTime fechaFin)
        {
            var cs = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(cs))
            {
                _logger.LogWarning("DefaultConnection not configured.");
                return StatusCode(500, "Connection string not configured.");
            }

            try
            {
                var result = new List<Dictionary<string, object>>();
                await using var conn = new SqlConnection(cs);
                await using var cmd = new SqlCommand("CSP_ZANCANER_BITACORA_GET_LOGS_BY_DATETIME", conn)
                {
                    CommandType = CommandType.StoredProcedure
                };

                cmd.Parameters.AddWithValue("@FECHA_INICIO", fechaInicio.Date);
                cmd.Parameters.AddWithValue("@FECHA_FIN", fechaFin.Date);

                await conn.OpenAsync();
                await using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        var name = reader.GetName(i);
                        var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        row[name] = value;
                    }
                    result.Add(row);
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving logs");
                return StatusCode(500, $"Error retrieving logs: {ex.Message}");
            }
        }
    }
}