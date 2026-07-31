using iRouteApi.Data;
using iRouteApi.Entities;
using iRouteMaintenance;
using Microsoft.EntityFrameworkCore;

namespace iRouteApi.Tests;

public class FileMaintenanceServiceTests : IDisposable
{
    private readonly string _inputDirectory = Path.Combine(Path.GetTempPath(), "iroute-maintenance-" + Guid.NewGuid().ToString("N"));

    public FileMaintenanceServiceTests()
    {
        Directory.CreateDirectory(_inputDirectory);
    }

    [Fact]
    public async Task ListAsync_YDryRun_NoModificanDatos()
    {
        await using var context = CreateContext();
        await SeedAsync(context, "transactions_31072026.csv", 1, 2);
        File.WriteAllText(Path.Combine(_inputDirectory, "transactions_31072026.csv"), "cuenta,monto,fecha");
        var service = new FileMaintenanceService(context, _inputDirectory);

        var list = await service.ListAsync();
        var preview = await service.PreviewResetAsync("transactions_31072026.csv");

        Assert.Single(list);
        Assert.Equal(2, list[0].RelatedTransactions);
        Assert.Equal(2, preview.RelatedTransactions);
        Assert.Single(await context.ProcessedFiles.ToListAsync());
        Assert.Equal(2, await context.Transactions.CountAsync());
        Assert.True(File.Exists(Path.Combine(_inputDirectory, "transactions_31072026.csv")));
    }

    [Fact]
    public async Task ResetFileAsync_EliminaSoloElProcesamientoSeleccionadoYConservaElCsv()
    {
        await using var context = CreateContext();
        await SeedAsync(context, "transactions_31072026.csv", 1, 2);
        await SeedAsync(context, "transactions_01082026.csv", 2, 1);
        File.WriteAllText(Path.Combine(_inputDirectory, "transactions_31072026.csv"), "cuenta,monto,fecha");
        File.WriteAllText(Path.Combine(_inputDirectory, "transactions_01082026.csv"), "cuenta,monto,fecha");
        var service = new FileMaintenanceService(context, _inputDirectory);

        var result = await service.ResetFileAsync("transactions_31072026.csv");

        Assert.Equal(1, result.DeletedFileId);
        Assert.Equal(2, result.DeletedTransactions);
        Assert.False(result.PhysicalFileDeleted);
        Assert.Null(await context.ProcessedFiles.FindAsync(1));
        Assert.NotNull(await context.ProcessedFiles.FindAsync(2));
        Assert.Equal(1, await context.Transactions.CountAsync(transaction => transaction.ProcessedFileId == 2));
        Assert.True(File.Exists(Path.Combine(_inputDirectory, "transactions_31072026.csv")));
    }

    [Fact]
    public async Task ResetFileAsync_NombreInexistenteONoSeguro_NoModificaDatos()
    {
        await using var context = CreateContext();
        await SeedAsync(context, "transactions_31072026.csv", 1, 1);
        File.WriteAllText(Path.Combine(_inputDirectory, "transactions_31072026.csv"), "cuenta,monto,fecha");
        var service = new FileMaintenanceService(context, _inputDirectory);

        await Assert.ThrowsAsync<MaintenanceException>(() => service.PreviewResetAsync("transactions_01082026.csv"));
        await Assert.ThrowsAsync<MaintenanceException>(() => service.PreviewResetAsync("../transactions_31072026.csv"));

        Assert.Single(await context.ProcessedFiles.ToListAsync());
        Assert.Single(await context.Transactions.ToListAsync());
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static async Task SeedAsync(AppDbContext context, string fileName, int id, int transactionCount)
    {
        context.ProcessedFiles.Add(new ProcessedFile
        {
            Id = id,
            FileName = fileName,
            Status = "COMPLETED",
            TotalRecords = transactionCount,
            ProcessedRecords = transactionCount,
            FinishedAt = DateTime.UtcNow
        });
        for (var index = 0; index < transactionCount; index++)
        {
            context.Transactions.Add(new Transaction
            {
                Id = id * 100 + index,
                ProcessedFileId = id,
                LineNumber = index + 2,
                Status = "PROCESSED"
            });
        }
        await context.SaveChangesAsync();
    }

    public void Dispose()
    {
        if (Directory.Exists(_inputDirectory))
        {
            Directory.Delete(_inputDirectory, recursive: true);
        }
    }
}
