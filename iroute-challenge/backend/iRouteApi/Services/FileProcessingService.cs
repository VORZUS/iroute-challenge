using System.Globalization;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;
using iRouteApi.Data;
using iRouteApi.DTOs;
using iRouteApi.Entities;
using iRouteApi.Middleware;
using iRouteApi.Validators;

namespace iRouteApi.Services;

public class FileProcessingService
{
    private static readonly Regex BankFileNamePattern = new(
        "^transactions_\\d{8}\\.csv$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ProcessingLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FileProcessingService> _logger;

    public FileProcessingService(AppDbContext context, IConfiguration configuration, ILogger<FileProcessingService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
    }

    public List<FileAvailableDto> GetAvailableFiles()
    {
        var inputFolder = GetInputFolder();
        var files = new List<FileAvailableDto>();

        if (!Directory.Exists(inputFolder))
        {
            return files;
        }

        // Try to get already processed file names from database.
        // Listing a directory must not create any database record.
        HashSet<string> processedFileNames;
        try
        {
            processedFileNames = _context.ProcessedFiles
                .AsNoTracking()
                .Select(f => f.FileName)
                .ToHashSet();
        }
        catch
        {
            processedFileNames = new HashSet<string>();
        }

        foreach (var filePath in Directory.GetFiles(inputFolder, "*.csv"))
        {
            var fileName = Path.GetFileName(filePath);

            if (!IsValidBankFileName(fileName))
            {
                _logger.LogWarning("Se omitió un archivo con nombre no válido en input: {FileName}", fileName);
                continue;
            }

            if (processedFileNames.Contains(fileName))
            {
                continue;
            }

            var fileInfo = new FileInfo(filePath);
            files.Add(new FileAvailableDto
            {
                FileName = fileName,
                Size = fileInfo.Length,
                LastModified = fileInfo.LastWriteTimeUtc
            });
        }

        return files
            .OrderByDescending(file => GetBankFileDate(file.FileName))
            .ThenBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ProcessFileResponseDto> ProcessFileAsync(string fileName)
    {
        var inputFolder = GetInputFolder();

        // Validate file name (prevent path traversal)
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains("..") || fileName.Contains("/") || fileName.Contains("\\"))
        {
            throw new BadRequestException("Nombre de archivo inválido.");
        }

        if (!IsValidBankFileName(fileName))
        {
            throw new BadRequestException("El nombre del archivo debe seguir el formato transactions_DDMMYYYY.csv.");
        }

        var filePath = Path.Combine(inputFolder, fileName);

        if (!File.Exists(filePath))
        {
            throw new NotFoundException($"El archivo '{fileName}' no fue encontrado.");
        }

        // The UI avoids duplicate clicks, but this server-side lock also prevents two
        // requests for the same file from creating duplicate processing records.
        var processingLock = ProcessingLocks.GetOrAdd(fileName, _ => new SemaphoreSlim(1, 1));
        await processingLock.WaitAsync();
        try
        {
            return await ProcessFileLockedAsync(fileName, filePath);
        }
        finally
        {
            processingLock.Release();
        }
    }

    private async Task<ProcessFileResponseDto> ProcessFileLockedAsync(string fileName, string filePath)
    {

        // Check if already processed
        var alreadyProcessed = await _context.ProcessedFiles
            .AnyAsync(f => f.FileName == fileName);

        if (alreadyProcessed)
        {
            throw new ConflictException($"El archivo '{fileName}' ya fue procesado.");
        }

        _logger.LogInformation("Iniciando procesamiento del archivo: {FileName}", fileName);

        var processedFile = new ProcessedFile
        {
            FileName = fileName,
            Status = "PROCESSING",
            StartedAt = DateTime.UtcNow
        };

        _context.ProcessedFiles.Add(processedFile);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // The unique FileName index is the cross-request/process safeguard.
            _context.Entry(processedFile).State = EntityState.Detached;
            _logger.LogWarning(ex, "El archivo {FileName} ya fue registrado por otra solicitud.", fileName);
            throw new ConflictException($"El archivo '{fileName}' ya fue procesado.");
        }

        try
        {
            // Read CSV
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ",",
                HasHeaderRecord = true,
                TrimOptions = TrimOptions.Trim,
                IgnoreBlankLines = false,
                MissingFieldFound = null,
                HeaderValidated = null,
                BadDataFound = null
            };

            var records = new List<CsvRow>();
            using (var reader = new StreamReader(filePath))
            using (var csv = new CsvReader(reader, config))
            {
                csv.Read();
                csv.ReadHeader();

                int lineNumber = 1; // header is line 1
                while (csv.Read())
                {
                    lineNumber++;
                    records.Add(new CsvRow
                    {
                        LineNumber = lineNumber,
                        Account = csv.GetField(0),
                        Amount = csv.GetField(1),
                        Date = csv.GetField(2)
                    });
                }
            }

            _logger.LogInformation("Archivo leído: {Count} filas encontradas.", records.Count);

            // Get existing deduplication keys
            var existingKeys = await _context.Transactions
                .Where(t => t.DeduplicationKey != null && t.Status == "PROCESSED")
                .Select(t => t.DeduplicationKey!)
                .ToHashSetAsync();

            var validator = new TransactionValidator(existingKeys);
            var transactions = new List<Transaction>();
            int processed = 0;
            int rejected = 0;

            foreach (var record in records)
            {
                var (isValid, rejectionReason, account, amount, transactionDate, dedupKey) =
                    validator.Validate(record.Account, record.Amount, record.Date, record.LineNumber);

                var transaction = new Transaction
                {
                    ProcessedFileId = processedFile.Id,
                    LineNumber = record.LineNumber,
                    RawAccount = record.Account,
                    RawAmount = record.Amount,
                    RawDate = record.Date,
                    Account = account,
                    Amount = amount,
                    TransactionDate = transactionDate,
                    Status = isValid ? "PROCESSED" : "REJECTED",
                    RejectionReason = rejectionReason,
                    DeduplicationKey = dedupKey,
                    CreatedAt = DateTime.UtcNow
                };

                transactions.Add(transaction);

                if (isValid)
                    processed++;
                else
                    rejected++;

                // Batch save every 500 records
                if (transactions.Count >= 500)
                {
                    _context.Transactions.AddRange(transactions);
                    await _context.SaveChangesAsync();
                    transactions.Clear();
                }
            }

            // Save remaining
            if (transactions.Count > 0)
            {
                _context.Transactions.AddRange(transactions);
                await _context.SaveChangesAsync();
            }

            // Update file counters
            processedFile.TotalRecords = processed + rejected;
            processedFile.ProcessedRecords = processed;
            processedFile.RejectedRecords = rejected;
            processedFile.Status = "COMPLETED";
            processedFile.FinishedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Procesamiento completado. Total: {Total}, Procesadas: {Processed}, Rechazadas: {Rejected}",
                processedFile.TotalRecords, processedFile.ProcessedRecords, processedFile.RejectedRecords);

            return new ProcessFileResponseDto
            {
                FileId = processedFile.Id,
                FileName = fileName,
                Total = processedFile.TotalRecords,
                Processed = processedFile.ProcessedRecords,
                Rejected = processedFile.RejectedRecords,
                Status = processedFile.Status
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error procesando archivo: {FileName}", fileName);

            processedFile.Status = "FAILED";
            processedFile.ErrorMessage = ex.Message;
            processedFile.FinishedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            throw;
        }
    }

    public async Task<List<FileHistoryDto>> GetFileHistoryAsync()
    {
        return await _context.ProcessedFiles
            .AsNoTracking()
            .OrderByDescending(f => f.StartedAt)
            .Select(f => new FileHistoryDto
            {
                Id = f.Id,
                FileName = f.FileName,
                Status = f.Status,
                TotalRecords = f.TotalRecords,
                ProcessedRecords = f.ProcessedRecords,
                RejectedRecords = f.RejectedRecords,
                StartedAt = f.StartedAt,
                FinishedAt = f.FinishedAt
            })
            .ToListAsync();
    }

    public async Task<FileDetailResponseDto?> GetFileDetailAsync(
        int fileId,
        int page = 1,
        int pageSize = 50,
        string? status = null,
        string? account = null,
        string? sortBy = null,
        string? sortDirection = null)
    {
        var normalizedSortBy = NormalizeSortBy(sortBy);
        var descending = NormalizeSortDirection(sortDirection);
        var file = await _context.ProcessedFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == fileId);
        if (file == null) return null;

        var query = _context.Transactions
            .Where(t => t.ProcessedFileId == fileId)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(t => t.Status == status.ToUpper());
        }

        if (!string.IsNullOrWhiteSpace(account))
        {
            query = query.Where(t => t.Account != null && t.Account.Contains(account));
        }

        var totalItems = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var sortedQuery = ApplySort(query, normalizedSortBy, descending);
        var items = await sortedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TransactionDto
            {
                Id = t.Id,
                LineNumber = t.LineNumber,
                RawAccount = t.RawAccount,
                RawAmount = t.RawAmount,
                RawDate = t.RawDate,
                Account = t.Account,
                Amount = t.Amount,
                TransactionDate = t.TransactionDate,
                Status = t.Status,
                RejectionReason = t.RejectionReason,
                ReprocessCount = t.ReprocessCount
            })
            .ToListAsync();

        return new FileDetailResponseDto
        {
            File = new FileDetailDto
            {
                Id = file.Id,
                FileName = file.FileName,
                TotalRecords = file.TotalRecords,
                ProcessedRecords = file.ProcessedRecords,
                RejectedRecords = file.RejectedRecords,
                Status = file.Status
            },
            Transactions = new PaginatedResponseDto<TransactionDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            }
        };
    }

    public async Task<TransactionDto?> UpdateTransactionAmountAsync(int transactionId, decimal newAmount)
    {
        var transaction = await _context.Transactions.FindAsync(transactionId);
        if (transaction == null) return null;

        // Update amount
        transaction.RawAmount = newAmount.ToString(CultureInfo.InvariantCulture);
        transaction.Amount = Math.Round(newAmount, 2);
        transaction.ReprocessCount++;
        transaction.UpdatedAt = DateTime.UtcNow;

        // Get existing deduplication keys (excluding this transaction)
        var existingKeys = await _context.Transactions
            .Where(t => t.DeduplicationKey != null && t.Status == "PROCESSED" && t.Id != transactionId)
            .Select(t => t.DeduplicationKey!)
            .ToHashSetAsync();

        var validator = new TransactionValidator(existingKeys);

        var (isValid, rejectionReason, account, amount, transactionDate, dedupKey) =
            validator.Validate(transaction.RawAccount, transaction.RawAmount, transaction.RawDate, transaction.LineNumber);

        transaction.Account = account;
        transaction.Amount = amount;
        transaction.TransactionDate = transactionDate;
        transaction.Status = isValid ? "PROCESSED" : "REJECTED";
        transaction.RejectionReason = rejectionReason;
        transaction.DeduplicationKey = dedupKey;

        await _context.SaveChangesAsync();

        // Update file counters
        var file = await _context.ProcessedFiles.FindAsync(transaction.ProcessedFileId);
        if (file != null)
        {
            file.ProcessedRecords = await _context.Transactions
                .CountAsync(t => t.ProcessedFileId == file.Id && t.Status == "PROCESSED");
            file.RejectedRecords = await _context.Transactions
                .CountAsync(t => t.ProcessedFileId == file.Id && t.Status == "REJECTED");
            await _context.SaveChangesAsync();
        }

        return new TransactionDto
        {
            Id = transaction.Id,
            LineNumber = transaction.LineNumber,
            RawAccount = transaction.RawAccount,
            RawAmount = transaction.RawAmount,
            RawDate = transaction.RawDate,
            Account = transaction.Account,
            Amount = transaction.Amount,
            TransactionDate = transaction.TransactionDate,
            Status = transaction.Status,
            RejectionReason = transaction.RejectionReason,
            ReprocessCount = transaction.ReprocessCount
        };
    }

    private string GetInputFolder()
    {
        var folder = _configuration["FileProcessing:InputFolder"] ?? "../input";
        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), folder));
    }

    private static bool IsValidBankFileName(string fileName)
    {
        if (!BankFileNamePattern.IsMatch(fileName))
        {
            return false;
        }

        return GetBankFileDate(fileName) != null;
    }

    private static DateTime? GetBankFileDate(string fileName)
    {
        var datePart = Path.GetFileNameWithoutExtension(fileName)["transactions_".Length..];
        return DateTime.TryParseExact(datePart, "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    private static string NormalizeSortBy(string? sortBy)
    {
        var value = string.IsNullOrWhiteSpace(sortBy) ? "id" : sortBy.Trim().ToLowerInvariant();
        return value switch
        {
            "id" or "account" or "amount" or "date" or "status" or "reprocesscount" => value,
            _ => throw new BadRequestException("El campo de ordenamiento no es válido.")
        };
    }

    private static bool NormalizeSortDirection(string? sortDirection)
    {
        var value = string.IsNullOrWhiteSpace(sortDirection) ? "asc" : sortDirection.Trim().ToLowerInvariant();
        return value switch
        {
            "asc" => false,
            "desc" => true,
            _ => throw new BadRequestException("La dirección de ordenamiento debe ser asc o desc.")
        };
    }

    private static IQueryable<Transaction> ApplySort(IQueryable<Transaction> query, string sortBy, bool descending)
    {
        return (sortBy, descending) switch
        {
            ("account", false) => query.OrderBy(transaction => transaction.Account).ThenBy(transaction => transaction.Id),
            ("account", true) => query.OrderByDescending(transaction => transaction.Account).ThenByDescending(transaction => transaction.Id),
            ("amount", false) => query.OrderBy(transaction => transaction.Amount).ThenBy(transaction => transaction.Id),
            ("amount", true) => query.OrderByDescending(transaction => transaction.Amount).ThenByDescending(transaction => transaction.Id),
            ("date", false) => query.OrderBy(transaction => transaction.TransactionDate).ThenBy(transaction => transaction.Id),
            ("date", true) => query.OrderByDescending(transaction => transaction.TransactionDate).ThenByDescending(transaction => transaction.Id),
            ("status", false) => query.OrderBy(transaction => transaction.Status).ThenBy(transaction => transaction.Id),
            ("status", true) => query.OrderByDescending(transaction => transaction.Status).ThenByDescending(transaction => transaction.Id),
            ("reprocesscount", false) => query.OrderBy(transaction => transaction.ReprocessCount).ThenBy(transaction => transaction.Id),
            ("reprocesscount", true) => query.OrderByDescending(transaction => transaction.ReprocessCount).ThenByDescending(transaction => transaction.Id),
            ("id", true) => query.OrderByDescending(transaction => transaction.Id),
            _ => query.OrderBy(transaction => transaction.Id)
        };
    }

    private class CsvRow
    {
        public int LineNumber { get; set; }
        public string? Account { get; set; }
        public string? Amount { get; set; }
        public string? Date { get; set; }
    }
}
