using iRouteApi.Data;
using iRouteApi.Entities;
using iRouteApi.Middleware;
using iRouteApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace iRouteApi.Tests;

public class FileProcessingServiceWorkflowTests : IDisposable
{
    private readonly string _inputDirectory = Path.Combine(Path.GetTempPath(), "iroute-multi-csv-" + Guid.NewGuid().ToString("N"));

    public FileProcessingServiceWorkflowTests()
    {
        Directory.CreateDirectory(_inputDirectory);
    }

    [Fact]
    public async Task GetAvailableFiles_OrdenaPorFechaYExcluyeInvalidosYProcesados_SinCrearRegistros()
    {
        await using var context = CreateContext();
        context.ProcessedFiles.Add(new ProcessedFile { FileName = "transactions_01082026.csv", Status = "COMPLETED" });
        await context.SaveChangesAsync();

        CreateCsv("transactions_31072026.csv");
        CreateCsv("transactions_01082026.csv");
        CreateCsv("transactions_02082026.csv");
        CreateCsv("archivo-invalido.csv");

        var files = CreateService(context).GetAvailableFiles();

        Assert.Equal(new[] { "transactions_02082026.csv", "transactions_31072026.csv" }, files.Select(file => file.FileName));
        Assert.Single(await context.ProcessedFiles.ToListAsync());
        Assert.Empty(await context.Transactions.ToListAsync());
    }

    [Fact]
    public async Task GetFileDetail_OrdenaEnBaseDeDatosYValidaCamposPermitidos()
    {
        await using var context = CreateContext();
        context.ProcessedFiles.Add(new ProcessedFile { Id = 1, FileName = "transactions_31072026.csv", Status = "COMPLETED" });
        context.Transactions.AddRange(
            new Transaction { Id = 1, ProcessedFileId = 1, LineNumber = 2, Account = "2000000002", Amount = 25m, Status = "PROCESSED", ReprocessCount = 1 },
            new Transaction { Id = 2, ProcessedFileId = 1, LineNumber = 3, Account = "2000000001", Amount = 75m, Status = "REJECTED", ReprocessCount = 3 });
        await context.SaveChangesAsync();

        var detail = await CreateService(context).GetFileDetailAsync(1, page: 1, pageSize: 1, sortBy: "amount", sortDirection: "desc");

        Assert.NotNull(detail);
        Assert.Single(detail.Transactions.Items);
        Assert.Equal(2, detail.Transactions.Items[0].Id);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateService(context).GetFileDetailAsync(1, sortBy: "unsafe"));
    }

    [Fact]
    public async Task ProcessFileAsync_SolicitudesConcurrentes_NoDuplicanProcesamientoNiTransacciones()
    {
        CreateCsv("transactions_31072026.csv");
        var databaseName = "iroute-concurrency-" + Guid.NewGuid();
        await using var firstContext = CreateContext(databaseName);
        await using var secondContext = CreateContext(databaseName);

        var firstTask = CreateService(firstContext).ProcessFileAsync("transactions_31072026.csv");
        var secondTask = CreateService(secondContext).ProcessFileAsync("transactions_31072026.csv");

        var firstSucceeded = false;
        var secondSucceeded = false;
        try { await firstTask; firstSucceeded = true; } catch (ConflictException) { }
        try { await secondTask; secondSucceeded = true; } catch (ConflictException) { }

        await using var verificationContext = CreateContext(databaseName);
        Assert.NotEqual(firstSucceeded, secondSucceeded);
        Assert.Single(await verificationContext.ProcessedFiles.ToListAsync());
        Assert.Single(await verificationContext.Transactions.ToListAsync());
    }

    private void CreateCsv(string fileName) =>
        File.WriteAllText(Path.Combine(_inputDirectory, fileName), "cuenta,monto,fecha\n2000000000,10.00,31/07/2026");

    private AppDbContext CreateContext(string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private FileProcessingService CreateService(AppDbContext context) =>
        new(context, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FileProcessing:InputFolder"] = _inputDirectory
        }).Build(), NullLogger<FileProcessingService>.Instance);

    public void Dispose()
    {
        if (Directory.Exists(_inputDirectory))
        {
            Directory.Delete(_inputDirectory, recursive: true);
        }
    }
}
