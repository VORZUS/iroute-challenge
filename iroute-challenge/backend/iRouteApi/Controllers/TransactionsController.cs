using Microsoft.AspNetCore.Mvc;
using iRouteApi.DTOs;
using iRouteApi.Middleware;
using iRouteApi.Services;

namespace iRouteApi.Controllers;

[ApiController]
[Route("transactions")]
public class TransactionsController : ControllerBase
{
    private readonly FileProcessingService _fileProcessingService;

    public TransactionsController(FileProcessingService fileProcessingService)
    {
        _fileProcessingService = fileProcessingService;
    }

    /// <summary>
    /// Corrige el monto de una transacción y la reprocesa.
    /// </summary>
    /// <param name="id">ID de la transacción.</param>
    /// <param name="request">Nuevo monto.</param>
    /// <returns>Transacción actualizada.</returns>
    /// <response code="200">Transacción actualizada y reprocesada.</response>
    /// <response code="400">Monto inválido.</response>
    /// <response code="404">Transacción no encontrada.</response>
    [HttpPost("{id}")]
    [ProducesResponseType(typeof(TransactionDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> UpdateTransactionAmount(int id, [FromBody] UpdateAmountDto request)
    {
        if (request.Amount < 0)
        {
            throw new BadRequestException("El monto no puede ser negativo.");
        }

        var result = await _fileProcessingService.UpdateTransactionAmountAsync(id, request.Amount);
        if (result == null)
        {
            throw new NotFoundException($"Transacción con ID {id} no encontrada.");
        }
        return Ok(result);
    }
}
