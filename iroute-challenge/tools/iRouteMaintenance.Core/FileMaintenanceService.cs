using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using iRouteApi.Data;
using iRouteApi.Entities;
using Microsoft.EntityFrameworkCore;

namespace iRouteMaintenance;

public enum MaintenanceProgress
{
    Verifying,
    Deleting,
    Checking
}

public sealed class FileMaintenanceService
{
    private static readonly Regex BankFileNamePattern = new(
        "^transactions_\\d{8}\\.csv$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private readonly AppDbContext _context;
    private readonly string _inputFolder;
    private readonly Func<MaintenanceProgress, CancellationToken, Task>? _progressHook;

    public FileMaintenanceService(
        AppDbContext context,
        string inputFolder,
        Func<MaintenanceProgress, CancellationToken, Task>? progressHook = null)
    {
        _context = context;
        _inputFolder = Path.GetFullPath(inputFolder);
        _progressHook = progressHook;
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

    public async Task<DemoResetReadiness> GetDemoResetReadinessAsync(
        string fileName,
        int expectedTransactionCount,
        CancellationToken cancellationToken = default)
    {
        ValidateFileName(fileName);
        var physicalFileExists = File.Exists(GetSafeInputFilePath(fileName));
        var files = await _context.ProcessedFiles.AsNoTracking().OrderBy(file => file.Id).ToListAsync(cancellationToken);
        var totalTransactions = await _context.Transactions.AsNoTracking().CountAsync(cancellationToken);
        var migrations = await GetMigrationCountAsync(cancellationToken);
        var matches = files.Where(file => file.FileName == fileName).ToList();
        var otherFiles = files.Where(file => file.FileName != fileName).ToList();

        if (matches.Count == 0 && files.Count == 0 && totalTransactions == 0)
        {
            return new DemoResetReadiness(
                true, false, "iRoute ya está listo para una nueva demostración.", null, 0, 0, 0, 0,
                physicalFileExists, migrations, totalTransactions, files.Count);
        }

        if (matches.Count != 1)
        {
            return InvalidReadiness("Se requiere exactamente un procesamiento con el nombre del CSV de demostración.", physicalFileExists, migrations, totalTransactions, files.Count, matches.FirstOrDefault());
        }

        var file = matches[0];
        var relatedTransactions = await _context.Transactions.AsNoTracking()
            .CountAsync(transaction => transaction.ProcessedFileId == file.Id, cancellationToken);

        if (otherFiles.Count > 0)
        {
            return InvalidReadiness("Existen procesamientos de otros archivos. No se eliminará ningún dato.", physicalFileExists, migrations, totalTransactions, files.Count, file, relatedTransactions);
        }
        if (!physicalFileExists)
        {
            return InvalidReadiness("No se encontró el CSV físico en input. No se realizará el reinicio.", physicalFileExists, migrations, totalTransactions, files.Count, file, relatedTransactions);
        }
        if (migrations.HasValue && migrations.Value == 0)
        {
            return InvalidReadiness("No se encontraron migraciones aplicadas. No se realizará el reinicio.", physicalFileExists, migrations, totalTransactions, files.Count, file, relatedTransactions);
        }
        if (file.TotalRecords != expectedTransactionCount || relatedTransactions != expectedTransactionCount || totalTransactions != expectedTransactionCount)
        {
            return InvalidReadiness($"Se esperaban exactamente {expectedTransactionCount} transacciones y los conteos no coinciden.", physicalFileExists, migrations, totalTransactions, files.Count, file, relatedTransactions);
        }
        if (file.ProcessedRecords + file.RejectedRecords != expectedTransactionCount)
        {
            return InvalidReadiness("Los contadores procesados y rechazados no coinciden con el total esperado.", physicalFileExists, migrations, totalTransactions, files.Count, file, relatedTransactions);
        }

        return new DemoResetReadiness(
            false, true, "El archivo ya fue procesado y puede reiniciarse de forma controlada.", file.Id,
            file.TotalRecords, file.ProcessedRecords, file.RejectedRecords, relatedTransactions,
            physicalFileExists, migrations, totalTransactions, files.Count);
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
        var transactionCount = await _context.Transactions.AsNoTracking()
            .CountAsync(transaction => transaction.ProcessedFileId == file.Id, cancellationToken);

        return new ResetFilePreview(file.Id, file.FileName, file.Status, file.TotalRecords, file.ProcessedRecords, file.RejectedRecords, transactionCount, physicalFileExists);
    }

    public async Task<ResetFileResult> ResetFileAsync(string fileName, CancellationToken cancellationToken = default)
    {
        ValidateFileName(fileName);
        if (!File.Exists(GetSafeInputFilePath(fileName)))
        {
            throw new MaintenanceException("El archivo físico no existe en el directorio input configurado.");
        }

        return await DeleteExactFileAsync(fileName, null, null, cancellationToken);
    }

    public async Task<ResetFileResult> ResetDemoFileAsync(
        string fileName,
        int expectedTransactionCount,
        IProgress<MaintenanceProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report(MaintenanceProgress.Verifying);
        await InvokeHookAsync(MaintenanceProgress.Verifying, cancellationToken);
        var readiness = await GetDemoResetReadinessAsync(fileName, expectedTransactionCount, cancellationToken);
        if (!readiness.CanReset)
        {
            throw new MaintenanceException(readiness.Message);
        }

        progress?.Report(MaintenanceProgress.Deleting);
        await InvokeHookAsync(MaintenanceProgress.Deleting, cancellationToken);
        return await DeleteExactFileAsync(fileName, expectedTransactionCount, readiness.MigrationCount, cancellationToken, progress);
    }

    private async Task<ResetFileResult> DeleteExactFileAsync(
        string fileName,
        int? expectedTransactionCount,
        int? expectedMigrationCount,
        CancellationToken cancellationToken,
        IProgress<MaintenanceProgress>? progress = null)
    {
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
            if (!File.Exists(GetSafeInputFilePath(fileName)))
            {
                throw new MaintenanceException("El CSV físico dejó de estar disponible. Se canceló la operación.");
            }
            if (expectedTransactionCount.HasValue && (file.TotalRecords != expectedTransactionCount || file.ProcessedRecords + file.RejectedRecords != expectedTransactionCount))
            {
                throw new MaintenanceException("Los contadores del procesamiento cambiaron antes del reinicio.");
            }

            var allFiles = await _context.ProcessedFiles.AsNoTracking().ToListAsync(cancellationToken);
            if (expectedTransactionCount.HasValue && allFiles.Any(candidate => candidate.Id != file.Id))
            {
                throw new MaintenanceException("Se detectaron otros procesamientos antes de eliminar. Se canceló la operación.");
            }

            var transactions = await _context.Transactions
                .Where(candidate => candidate.ProcessedFileId == file.Id)
                .ToListAsync(cancellationToken);
            var expectedCount = expectedTransactionCount ?? transactions.Count;
            if (transactions.Count != expectedCount || (expectedTransactionCount.HasValue && await _context.Transactions.CountAsync(cancellationToken) != expectedCount))
            {
                throw new MaintenanceException("La cantidad de transacciones relacionadas no coincide con la verificación previa.");
            }

            _context.Transactions.RemoveRange(transactions);
            var deletedTransactions = await _context.SaveChangesAsync(cancellationToken);
            if (deletedTransactions != expectedCount)
            {
                throw new MaintenanceException("La cantidad de transacciones eliminadas no coincide con la verificación previa.");
            }

            _context.ProcessedFiles.Remove(file);
            var deletedFiles = await _context.SaveChangesAsync(cancellationToken);
            if (deletedFiles != 1)
            {
                throw new MaintenanceException("No se eliminó exactamente un procesamiento; se canceló la operación.");
            }

            progress?.Report(MaintenanceProgress.Checking);
            await InvokeHookAsync(MaintenanceProgress.Checking, cancellationToken);
            if (expectedTransactionCount.HasValue)
            {
                if (await _context.ProcessedFiles.CountAsync(cancellationToken) != 0 || await _context.Transactions.CountAsync(cancellationToken) != 0)
                {
                    throw new MaintenanceException("La base no quedó vacía después del reinicio.");
                }
                var migrationsAfter = await GetMigrationCountAsync(cancellationToken);
                if (expectedMigrationCount.HasValue && migrationsAfter != expectedMigrationCount)
                {
                    throw new MaintenanceException("El historial de migraciones cambió inesperadamente.");
                }
                if (migrationsAfter.HasValue && migrationsAfter.Value == 0)
                {
                    throw new MaintenanceException("No se encontraron migraciones aplicadas después del reinicio.");
                }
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

    private async Task InvokeHookAsync(MaintenanceProgress progress, CancellationToken cancellationToken)
    {
        if (_progressHook is not null)
        {
            await _progressHook(progress, cancellationToken);
        }
    }

    private async Task<List<ProcessedFile>> FindMatchesAsync(string fileName, CancellationToken cancellationToken) =>
        await _context.ProcessedFiles.Where(file => file.FileName == fileName).ToListAsync(cancellationToken);

    private async Task<int?> GetMigrationCountAsync(CancellationToken cancellationToken)
    {
        if (!_context.Database.IsRelational())
        {
            return null;
        }

        var connection = _context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory";
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(result, CultureInfo.InvariantCulture);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private string GetSafeInputFilePath(string fileName)
    {
        var path = Path.GetFullPath(Path.Combine(_inputFolder, fileName));
        var rootWithSeparator = _inputFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new MaintenanceException("El nombre de archivo no es seguro.");
        }
        return path;
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains(Path.DirectorySeparatorChar) || fileName.Contains(Path.AltDirectorySeparatorChar) || !BankFileNamePattern.IsMatch(fileName))
        {
            throw new MaintenanceException("El nombre debe coincidir exactamente con el formato transactions_DDMMYYYY.csv.");
        }
        var datePart = Path.GetFileNameWithoutExtension(fileName)["transactions_".Length..];
        if (!DateTime.TryParseExact(datePart, "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            throw new MaintenanceException("La fecha incluida en el nombre de archivo no es válida.");
        }
    }

    private static DemoResetReadiness InvalidReadiness(string message, bool physicalFileExists, int? migrations, int totalTransactions, int totalFiles, ProcessedFile? file, int relatedTransactions = 0) =>
        new(false, false, message, file?.Id, file?.TotalRecords ?? 0, file?.ProcessedRecords ?? 0, file?.RejectedRecords ?? 0, relatedTransactions, physicalFileExists, migrations, totalTransactions, totalFiles);
}

public sealed record ProcessingListItem(int Id, string FileName, string Status, int TotalRecords, int ProcessedRecords, int RejectedRecords, int RelatedTransactions, DateTime? FinishedAt);
public sealed record ResetFilePreview(int FileId, string FileName, string Status, int TotalRecords, int ProcessedRecords, int RejectedRecords, int RelatedTransactions, bool PhysicalFileExists);
public sealed record ResetFileResult(int DeletedFileId, string FileName, int DeletedTransactions, bool PhysicalFileDeleted);
public sealed record DemoResetReadiness(bool IsReadyForProcessing, bool CanReset, string Message, int? FileId, int TotalRecords, int ProcessedRecords, int RejectedRecords, int RelatedTransactions, bool PhysicalFileExists, int? MigrationCount, int DatabaseTransactions, int DatabaseProcessedFiles);
public sealed class MaintenanceException(string message) : Exception(message);
