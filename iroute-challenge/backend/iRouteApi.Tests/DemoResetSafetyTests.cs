using iRouteApi.Data;
using iRouteApi.Entities;
using iRouteMaintenance;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace iRouteApi.Tests;

public class DemoResetSafetyTests : IDisposable
{
    private const string DemoFile = "transactions_31072026.csv";
    private readonly string _inputDirectory = Path.Combine(Path.GetTempPath(), "iroute-demo-reset-" + Guid.NewGuid().ToString("N"));

    public DemoResetSafetyTests()
    {
        Directory.CreateDirectory(_inputDirectory);
    }

    [Fact]
    public async Task EstadoLimpio_IndicaListaParaProcesar_YNoPermiteReinicio()
    {
        await using var context = CreateInMemoryContext();
        CreatePhysicalFile();

        var readiness = await new FileMaintenanceService(context, _inputDirectory).GetDemoResetReadinessAsync(DemoFile, 9960);

        Assert.True(readiness.IsReadyForProcessing);
        Assert.False(readiness.CanReset);
        Assert.True(readiness.PhysicalFileExists);
    }

    [Fact]
    public async Task DatosInesperados_BloqueanReinicio_SinModificarRegistros()
    {
        await using var context = CreateInMemoryContext();
        await SeedAsync(context, DemoFile, 1, 2);
        await SeedAsync(context, "transactions_01082026.csv", 2, 1);
        CreatePhysicalFile();

        var readiness = await new FileMaintenanceService(context, _inputDirectory).GetDemoResetReadinessAsync(DemoFile, 9960);

        Assert.False(readiness.CanReset);
        Assert.Contains("otros archivos", readiness.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, await context.ProcessedFiles.CountAsync());
        Assert.Equal(3, await context.Transactions.CountAsync());
    }

    [Fact]
    public async Task ArchivoFisicoAusente_OConteoInvalido_BloqueanReinicio()
    {
        await using var context = CreateInMemoryContext();
        await SeedAsync(context, DemoFile, 1, 2);

        var missingFileReadiness = await new FileMaintenanceService(context, _inputDirectory).GetDemoResetReadinessAsync(DemoFile, 9960);
        Assert.False(missingFileReadiness.CanReset);
        Assert.Contains("CSV físico", missingFileReadiness.Message, StringComparison.OrdinalIgnoreCase);

        CreatePhysicalFile();
        var invalidCountReadiness = await new FileMaintenanceService(context, _inputDirectory).GetDemoResetReadinessAsync(DemoFile, 9960);
        Assert.False(invalidCountReadiness.CanReset);
        Assert.Contains("9960", invalidCountReadiness.Message);
        Assert.Single(await context.ProcessedFiles.ToListAsync());
        Assert.Equal(2, await context.Transactions.CountAsync());
    }

    [Fact]
    public async Task ProcesamientosDuplicados_BloqueanReinicio()
    {
        await using var context = CreateInMemoryContext();
        await SeedAsync(context, DemoFile, 1, 1);
        await SeedAsync(context, DemoFile, 2, 1);
        CreatePhysicalFile();

        var readiness = await new FileMaintenanceService(context, _inputDirectory).GetDemoResetReadinessAsync(DemoFile, 9960);

        Assert.False(readiness.CanReset);
        Assert.Contains("exactamente un", readiness.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, await context.ProcessedFiles.CountAsync());
    }

    [Fact]
    public async Task ReinicioValido_EliminaSoloDatosEsperados_YConservaCsv()
    {
        await using var context = CreateInMemoryContext();
        await SeedAsync(context, DemoFile, 1, 9960);
        CreatePhysicalFile();
        var hashBefore = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(_inputDirectory, DemoFile))));
        var service = new FileMaintenanceService(context, _inputDirectory);

        var result = await service.ResetDemoFileAsync(DemoFile, 9960);

        Assert.Equal(1, result.DeletedFileId);
        Assert.Equal(9960, result.DeletedTransactions);
        Assert.Empty(await context.ProcessedFiles.ToListAsync());
        Assert.Empty(await context.Transactions.ToListAsync());
        Assert.True(File.Exists(Path.Combine(_inputDirectory, DemoFile)));
        Assert.Equal(hashBefore, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(_inputDirectory, DemoFile)))));
    }

    [Fact]
    public async Task ErrorDuranteReinicio_RestauraDatosYMigracionesEnTransaccion()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL, ProductVersion TEXT NOT NULL);");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('InitialCreate', '8.0.0');");
        await SeedAsync(context, DemoFile, 1, 2);
        CreatePhysicalFile();
        var service = new FileMaintenanceService(context, _inputDirectory, (step, _) =>
            step == MaintenanceProgress.Checking
                ? Task.FromException(new InvalidOperationException("Fallo simulado durante la comprobación final."))
                : Task.CompletedTask);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ResetDemoFileAsync(DemoFile, 2));

        Assert.Single(await context.ProcessedFiles.ToListAsync());
        Assert.Equal(2, await context.Transactions.CountAsync());
        Assert.Equal(1, await GetMigrationCountAsync(connection));
        Assert.True(File.Exists(Path.Combine(_inputDirectory, DemoFile)));
    }

    private AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private void CreatePhysicalFile() => File.WriteAllText(Path.Combine(_inputDirectory, DemoFile), "cuenta,monto,fecha");

    private static async Task SeedAsync(AppDbContext context, string fileName, int id, int transactionCount)
    {
        context.ProcessedFiles.Add(new ProcessedFile
        {
            Id = id,
            FileName = fileName,
            Status = "COMPLETED",
            TotalRecords = transactionCount,
            ProcessedRecords = transactionCount,
            RejectedRecords = 0,
            FinishedAt = DateTime.UtcNow
        });
        for (var index = 0; index < transactionCount; index++)
        {
            context.Transactions.Add(new Transaction
            {
                Id = id * 100000 + index,
                ProcessedFileId = id,
                LineNumber = index + 2,
                Status = "PROCESSED"
            });
        }
        await context.SaveChangesAsync();
    }

    private static async Task<int> GetMigrationCountAsync(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public void Dispose()
    {
        if (Directory.Exists(_inputDirectory))
        {
            Directory.Delete(_inputDirectory, recursive: true);
        }
    }
}
