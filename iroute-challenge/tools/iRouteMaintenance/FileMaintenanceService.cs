using System.Globalization;
using System.Text.RegularExpressions;
using iRouteApi.Data;
using Microsoft.EntityFrameworkCore;

namespace iRouteMaintenance;

public sealed class FileMaintenanceService
{
    private static readonly Regex BankFileNamePattern = new(
        "^transactions_\\d{8}\\.csv$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private readonly AppDbContext _context;
    private readonly string _inputFolder;

    public FileMaintenanceService(AppDbContext context, string inputFolder)
    {
        _context = context;
        _inputFolder = Path.GetFullPath(inputFolder);
    }

    public async Task<IReadOnlyList<ProcessingListItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ProcessedFiles
            .AsNoTracking()
            .OrderByDescending(file => file.FinishedAt)
            .ThenByDescending(file => file.Id)
            .Select(file => new ProcessingListItem(
                file.Id,
                file.FileName,
                file.Status,
                file.TotalRecords,
                file.ProcessedRecords,
                file.RejectedRecords,
                _context.Transactions.Count(transaction => transaction.ProcessedFileId == file.Id),
                file.FinishedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<ResetFilePreview> PreviewResetAsync(string fileName, CancellationToken cancellationToken = default)
    {
        ValidateFileName(fileName);
        var matches = await FindMatchesAsync(fileName, cancellationToken);
        if (matches.Count != 1)
        {
            throw new MaintenanceException(matches.Count == 0
                ? "No existe un procesamiento con ese nombre exacto."
                : "Se encontraron varios procesamientos con el mismo nombre; no se realizará ninguna acción.");
        }

        var physicalFileExists = File.Exists(GetSafeInputFilePath(fileName));
        if (!physicalFileExists)
        {
            throw new MaintenanceException("El archivo físico no existe en el directorio input configurado.");
        }

        var file = matches[0];
        var transactionCount = await _context.Transactions
            .AsNoTracking()
            .CountAsync(transaction => transaction.ProcessedFileId == file.Id, cancellationToken);

        return new ResetFilePreview(
            file.Id,
            file.FileName,
            file.Status,
            file.TotalRecords,
            file.ProcessedRecords,
            file.RejectedRecords,
            transactionCount,
            physicalFileExists);
    }

    public async Task<ResetFileResult> ResetFileAsync(string fileName, CancellationToken cancellationToken = default)
    {
        ValidateFileName(fileName);
        if (!File.Exists(GetSafeInputFilePath(fileName)))
        {
            throw new MaintenanceException("El archivo físico no existe en el directorio input configurado.");
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var matches = await FindMatchesAsync(fileName, cancellationToken);
            if (matches.Count != 1)
            {
                throw new MaintenanceException(matches.Count == 0
                    ? "El procesamiento ya no existe."
                    : "Se encontraron varios procesamientos con el mismo nombre; se canceló la operación.");
            }

            var file = matches[0];
            var transactions = await _context.Transactions
                .Where(candidate => candidate.ProcessedFileId == file.Id)
                .ToListAsync(cancellationToken);

            var expectedTransactionCount = transactions.Count;
            _context.Transactions.RemoveRange(transactions);
            var deletedTransactions = await _context.SaveChangesAsync(cancellationToken);
            if (deletedTransactions != expectedTransactionCount)
            {
                throw new MaintenanceException("La cantidad de transacciones eliminadas no coincide con la verificación previa.");
            }

            _context.ProcessedFiles.Remove(file);
            var deletedFiles = await _context.SaveChangesAsync(cancellationToken);
            if (deletedFiles != 1)
            {
                throw new MaintenanceException("No se eliminó exactamente un procesamiento; se canceló la operación.");
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return new ResetFileResult(file.Id, file.FileName, deletedTransactions, PhysicalFileDeleted: false);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    private async Task<List<iRouteApi.Entities.ProcessedFile>> FindMatchesAsync(string fileName, CancellationToken cancellationToken)
    {
        return await _context.ProcessedFiles
            .Where(file => file.FileName == fileName)
            .ToListAsync(cancellationToken);
    }

    private string GetSafeInputFilePath(string fileName)
    {
        var path = Path.GetFullPath(Path.Combine(_inputFolder, fileName));
        var rootWithSeparator = _inputFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new MaintenanceException("El nombre de archivo no es seguro.");
        }

        return path;
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Contains(Path.DirectorySeparatorChar) ||
            fileName.Contains(Path.AltDirectorySeparatorChar) ||
            !BankFileNamePattern.IsMatch(fileName))
        {
            throw new MaintenanceException("El nombre debe coincidir exactamente con el formato transactions_DDMMYYYY.csv.");
        }

        var datePart = Path.GetFileNameWithoutExtension(fileName)["transactions_".Length..];
        if (!DateTime.TryParseExact(datePart, "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            throw new MaintenanceException("La fecha incluida en el nombre de archivo no es válida.");
        }
    }
}

public sealed record ProcessingListItem(
    int Id,
    string FileName,
    string Status,
    int TotalRecords,
    int ProcessedRecords,
    int RejectedRecords,
    int RelatedTransactions,
    DateTime? FinishedAt);

public sealed record ResetFilePreview(
    int FileId,
    string FileName,
    string Status,
    int TotalRecords,
    int ProcessedRecords,
    int RejectedRecords,
    int RelatedTransactions,
    bool PhysicalFileExists);

public sealed record ResetFileResult(int DeletedFileId, string FileName, int DeletedTransactions, bool PhysicalFileDeleted);

public sealed class MaintenanceException(string message) : Exception(message);
