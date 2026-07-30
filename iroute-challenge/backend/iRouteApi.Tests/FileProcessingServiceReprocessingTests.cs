using iRouteApi.Data;
using iRouteApi.Entities;
using iRouteApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace iRouteApi.Tests;

public class FileProcessingServiceReprocessingTests
{
    [Fact]
    public async Task UpdateTransactionAmountAsync_MontoCorregido_ProcesaTransaccionYActualizaContadores()
    {
        await using var context = CreateContext();
        var file = CreateFile(total: 2, processed: 1, rejected: 1);
        context.Add(file);
        context.Add(CreateProcessedTransaction(1, 1, "2000000000", 50m));
        context.Add(new Transaction
        {
            Id = 2,
            ProcessedFileId = 1,
            LineNumber = 3,
            RawAccount = "2000000001",
            RawAmount = string.Empty,
            RawDate = "31/07/2026",
            Account = "2000000001",
            Status = "REJECTED",
            RejectionReason = "El monto es obligatorio."
        });
        await context.SaveChangesAsync();

        var result = await CreateService(context).UpdateTransactionAmountAsync(2, 125.678m);
        var updated = await context.Transactions.FindAsync(2);
        var updatedFile = await context.ProcessedFiles.FindAsync(1);

        Assert.NotNull(result);
        Assert.Equal("PROCESSED", result.Status);
        Assert.Null(result.RejectionReason);
        Assert.Equal(125.68m, result.Amount);
        Assert.Equal(1, result.ReprocessCount);
        Assert.NotNull(updated);
        Assert.Equal("125.678", updated.RawAmount);
        Assert.Equal("PROCESSED", updated.Status);
        Assert.Equal(1, updated.ReprocessCount);
        Assert.NotNull(updatedFile);
        Assert.Equal(2, updatedFile.ProcessedRecords);
        Assert.Equal(0, updatedFile.RejectedRecords);
        Assert.Equal(2, updatedFile.TotalRecords);
    }

    [Fact]
    public async Task UpdateTransactionAmountAsync_OtroCampoInvalido_MantieneRechazoYContadores()
    {
        await using var context = CreateContext();
        context.Add(CreateFile(total: 1, processed: 0, rejected: 1));
        context.Add(new Transaction
        {
            Id = 2,
            ProcessedFileId = 1,
            LineNumber = 2,
            RawAccount = string.Empty,
            RawAmount = "500.0",
            RawDate = "31/07/2026",
            Status = "REJECTED",
            RejectionReason = "La cuenta es obligatoria."
        });
        await context.SaveChangesAsync();

        var result = await CreateService(context).UpdateTransactionAmountAsync(2, 100m);
        var updatedFile = await context.ProcessedFiles.FindAsync(1);

        Assert.NotNull(result);
        Assert.Equal("REJECTED", result.Status);
        Assert.Equal("La cuenta es obligatoria.", result.RejectionReason);
        Assert.Null(result.Amount);
        Assert.Equal(1, result.ReprocessCount);
        Assert.NotNull(updatedFile);
        Assert.Equal(0, updatedFile.ProcessedRecords);
        Assert.Equal(1, updatedFile.RejectedRecords);
        Assert.Equal(1, updatedFile.TotalRecords);
    }

    [Fact]
    public async Task UpdateTransactionAmountAsync_DuplicadoCorregido_ProcesaYConservaContadoresTotales()
    {
        await using var context = CreateContext();
        context.Add(CreateFile(total: 2, processed: 1, rejected: 1));
        context.Add(CreateProcessedTransaction(1, 1, "2000000000", 50m));
        context.Add(new Transaction
        {
            Id = 2,
            ProcessedFileId = 1,
            LineNumber = 3,
            RawAccount = "2000000000",
            RawAmount = "50.0",
            RawDate = "31/07/2026",
            Account = "2000000000",
            Amount = 50m,
            TransactionDate = new DateTime(2026, 7, 31),
            Status = "REJECTED",
            RejectionReason = "La transacción está duplicada.",
            DeduplicationKey = "2000000000|50|2026-07-31"
        });
        await context.SaveChangesAsync();

        var result = await CreateService(context).UpdateTransactionAmountAsync(2, 51m);
        var updatedFile = await context.ProcessedFiles.FindAsync(1);

        Assert.NotNull(result);
        Assert.Equal("PROCESSED", result.Status);
        Assert.Null(result.RejectionReason);
        Assert.Equal(51m, result.Amount);
        Assert.Equal(1, result.ReprocessCount);
        Assert.NotNull(updatedFile);
        Assert.Equal(2, updatedFile.ProcessedRecords);
        Assert.Equal(0, updatedFile.RejectedRecords);
        Assert.Equal(2, updatedFile.TotalRecords);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static FileProcessingService CreateService(AppDbContext context) =>
        new(context, new ConfigurationBuilder().Build(), NullLogger<FileProcessingService>.Instance);

    private static ProcessedFile CreateFile(int total, int processed, int rejected) => new()
    {
        Id = 1,
        FileName = "transactions.csv",
        Status = "COMPLETED",
        TotalRecords = total,
        ProcessedRecords = processed,
        RejectedRecords = rejected
    };

    private static Transaction CreateProcessedTransaction(int id, int fileId, string account, decimal amount) => new()
    {
        Id = id,
        ProcessedFileId = fileId,
        LineNumber = id + 1,
        RawAccount = account,
        RawAmount = amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
        RawDate = "31/07/2026",
        Account = account,
        Amount = amount,
        TransactionDate = new DateTime(2026, 7, 31),
        Status = "PROCESSED",
        DeduplicationKey = $"{account}|{amount.ToString(System.Globalization.CultureInfo.InvariantCulture)}|2026-07-31"
    };
}
