using iRouteApi.Data;
using iRouteApi.DTOs;
using iRouteApi.Services;
using iRouteMaintenance;
using Microsoft.AspNetCore.Mvc;

namespace iRouteApi.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internal/demo")]
public sealed class DemoResetController : ControllerBase
{
    private const string DemoFileName = "transactions_31072026.csv";
    private const int ExpectedTransactionCount = 9960;
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DemoResetController> _logger;

    public DemoResetController(
        AppDbContext context,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<DemoResetController> logger)
    {
        _context = context;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet("status")]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
    {
        if (!CanUseDemoReset())
        {
            return NotFound();
        }

        try
        {
            var readiness = await CreateMaintenanceService().GetDemoResetReadinessAsync(
                DemoFileName,
                ExpectedTransactionCount,
                cancellationToken);
            return Ok(ToStatus(readiness));
        }
        catch (MaintenanceException exception)
        {
            _logger.LogWarning("No se pudo comprobar la preparación de la demostración: {Message}", exception.Message);
            return Conflict(new { message = "No se pudo comprobar el estado de la demostración de forma segura." });
        }
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken)
    {
        if (!CanUseDemoReset())
        {
            return NotFound();
        }

        try
        {
            var service = CreateMaintenanceService();
            var result = await service.ResetDemoFileAsync(DemoFileName, ExpectedTransactionCount, cancellationToken: cancellationToken);
            _logger.LogInformation("Se reinició la demostración local para {FileName}. Procesamiento {ProcessingId}; transacciones eliminadas {TransactionCount}.", result.FileName, result.DeletedFileId, result.DeletedTransactions);

            return Ok(new DemoResetResultDto(
                "iRoute quedó listo para una nueva demostración.",
                ProcessedFiles: 0,
                Transactions: 0,
                CsvAvailable: DemoFileName,
                Migrations: "conservadas",
                PhysicalFile: "intacto"));
        }
        catch (MaintenanceException exception)
        {
            _logger.LogWarning("Se bloqueó el reinicio de la demostración local: {Message}", exception.Message);
            return Conflict(new { message = exception.Message });
        }
    }

    private bool CanUseDemoReset() =>
        DemoResetAccessPolicy.IsEnabledForLocalDevelopment(_environment, _configuration) &&
        DemoResetAccessPolicy.IsLoopbackRequest(HttpContext);

    private FileMaintenanceService CreateMaintenanceService()
    {
        var inputSetting = _configuration["FileProcessing:InputFolder"] ?? "../input";
        var inputFolder = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), inputSetting));
        return new FileMaintenanceService(_context, inputFolder);
    }

    private static DemoResetStatusDto ToStatus(DemoResetReadiness readiness) => new(
        readiness.IsReadyForProcessing,
        readiness.CanReset,
        readiness.Message,
        DemoFileName,
        readiness.FileId,
        readiness.TotalRecords,
        readiness.ProcessedRecords,
        readiness.RejectedRecords,
        readiness.RelatedTransactions,
        readiness.PhysicalFileExists,
        readiness.MigrationCount);
}
