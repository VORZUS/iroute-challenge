using Microsoft.AspNetCore.Mvc;
using iRouteApi.DTOs;
using iRouteApi.Middleware;
using iRouteApi.Services;

namespace iRouteApi.Controllers;

[ApiController]
[Route("files")]
public class FilesController : ControllerBase
{
    private readonly FileProcessingService _fileProcessingService;

    public FilesController(FileProcessingService fileProcessingService)
    {
        _fileProcessingService = fileProcessingService;
    }

    /// <summary>
    /// Obtiene la lista de archivos CSV disponibles para procesar.
    /// </summary>
    /// <returns>Lista de archivos CSV no procesados.</returns>
    /// <response code="200">Lista de archivos disponibles.</response>
    [HttpGet("available")]
    [ProducesResponseType(typeof(List<FileAvailableDto>), 200)]
    public IActionResult GetAvailableFiles()
    {
        var files = _fileProcessingService.GetAvailableFiles();
        return Ok(files);
    }

    /// <summary>
    /// Procesa un archivo CSV.
    /// </summary>
    /// <param name="request">Nombre del archivo a procesar.</param>
    /// <returns>Resultado del procesamiento.</returns>
    /// <response code="200">Archivo procesado exitosamente.</response>
    /// <response code="400">Nombre de archivo inválido.</response>
    /// <response code="404">Archivo no encontrado.</response>
    /// <response code="409">Archivo ya procesado.</response>
    [HttpPost("process")]
    [ProducesResponseType(typeof(ProcessFileResponseDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> ProcessFile([FromBody] ProcessFileRequestDto request)
    {
        var result = await _fileProcessingService.ProcessFileAsync(request.FileName);
        return Ok(result);
    }

    /// <summary>
    /// Obtiene el historial de archivos procesados.
    /// </summary>
    /// <returns>Lista de archivos procesados ordenados del más reciente al más antiguo.</returns>
    /// <response code="200">Historial de archivos.</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<FileHistoryDto>), 200)]
    public async Task<IActionResult> GetFileHistory()
    {
        var history = await _fileProcessingService.GetFileHistoryAsync();
        return Ok(history);
    }

    /// <summary>
    /// Obtiene el detalle de un archivo procesado con sus transacciones paginadas.
    /// </summary>
    /// <param name="id">ID del archivo.</param>
    /// <param name="page">Número de página (por defecto 1).</param>
    /// <param name="pageSize">Tamaño de página (por defecto 50).</param>
    /// <param name="status">Filtrar por estado (PROCESSED o REJECTED).</param>
    /// <param name="account">Filtrar por cuenta.</param>
    /// <param name="sortBy">Campo de ordenamiento: id, account, amount, date, status o reprocessCount.</param>
    /// <param name="sortDirection">Dirección de ordenamiento: asc o desc.</param>
    /// <returns>Detalle del archivo y transacciones paginadas.</returns>
    /// <response code="200">Detalle del archivo.</response>
    /// <response code="404">Archivo no encontrado.</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(FileDetailResponseDto), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetFileDetail(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? status = null,
        [FromQuery] string? account = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        if (page < 1)
        {
            throw new BadRequestException("El número de página debe ser mayor o igual a 1.");
        }

        if (pageSize < 1)
        {
            throw new BadRequestException("El tamaño de página debe ser mayor o igual a 1.");
        }

        pageSize = Math.Min(pageSize, 100);
        var result = await _fileProcessingService.GetFileDetailAsync(id, page, pageSize, status, account, sortBy, sortDirection);
        if (result == null)
        {
            throw new NotFoundException($"Archivo con ID {id} no encontrado.");
        }
        return Ok(result);
    }
}
