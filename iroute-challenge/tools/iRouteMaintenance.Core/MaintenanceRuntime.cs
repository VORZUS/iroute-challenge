using iRouteApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace iRouteMaintenance;

public sealed class MaintenanceSession : IAsyncDisposable
{
    internal MaintenanceSession(AppDbContext context, FileMaintenanceService service)
    {
        Context = context;
        Service = service;
    }

    public AppDbContext Context { get; }
    public FileMaintenanceService Service { get; }

    public ValueTask DisposeAsync() => Context.DisposeAsync();
}

public static class MaintenanceRuntime
{
    public static MaintenanceSession CreateSession()
    {
        var apiDirectory = FindApiDirectory();
        var configuration = new ConfigurationBuilder()
            .SetBasePath(apiDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new MaintenanceException("No se encontró una configuración local de base de datos para la herramienta de mantenimiento.");
        }

        var inputSetting = configuration["FileProcessing:InputFolder"] ?? "../../input";
        var inputFolder = Path.GetFullPath(Path.Combine(apiDirectory, inputSetting));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql(connectionString, ServerVersion.Parse("8.0.0"))
            .Options;
        var context = new AppDbContext(options);
        return new MaintenanceSession(context, new FileMaintenanceService(context, inputFolder));
    }

    private static string FindApiDirectory()
    {
        foreach (var startDirectory in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var directory = new DirectoryInfo(startDirectory);
            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, "backend", "iRouteApi");
                if (File.Exists(Path.Combine(candidate, "appsettings.json")))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }

        throw new MaintenanceException("No se pudo localizar la configuración local del backend.");
    }
}
