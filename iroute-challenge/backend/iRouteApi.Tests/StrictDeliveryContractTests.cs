using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iRouteApi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace iRouteApi.Tests;

public class StrictDeliveryContractTests : IClassFixture<StrictDeliveryWebApplicationFactory>
{
    private readonly StrictDeliveryWebApplicationFactory _factory;

    public StrictDeliveryContractTests(StrictDeliveryWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task OpenApi_ExponeExactamenteLasCincoOperacionesObligatorias()
    {
        using var client = _factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));

        var operations = document.RootElement.GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => $"{method.Name.ToUpperInvariant()} {path.Name}"))
            .OrderBy(operation => operation)
            .ToArray();

        Assert.Equal(new[]
        {
            "GET /files",
            "GET /files/{id}",
            "GET /files/available",
            "POST /files/process",
            "POST /transactions/{id}"
        }, operations);
    }

    [Fact]
    public async Task AvailableFiles_DevuelveSoloArchivoBancarioYNoCreaRegistros()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/files/available");
        var files = await response.Content.ReadFromJsonAsync<List<FileAvailableResponse>>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var file = Assert.Single(files!);
        Assert.Equal("transactions_31072026.csv", file.FileName);

        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await context.ProcessedFiles.ToListAsync());
        Assert.Empty(await context.Transactions.ToListAsync());
    }

    [Fact]
    public async Task FileHistory_EstaVacioYDetalleInexistenteDevuelve404()
    {
        using var client = _factory.CreateClient();

        var historyResponse = await client.GetAsync("/files");
        var detailResponse = await client.GetAsync("/files/1");

        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        Assert.Equal("[]", await historyResponse.Content.ReadAsStringAsync());
        Assert.True(detailResponse.StatusCode == HttpStatusCode.NotFound, await detailResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ProcessFile_RechazaNombreFueraDelPatronBancario()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/files/process", new { fileName = "otro.csv" });

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
    }

    private sealed class FileAvailableResponse
    {
        public string FileName { get; set; } = string.Empty;
    }
}

public sealed class StrictDeliveryWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _inputDirectory = Path.Combine(Path.GetTempPath(), "iroute-strict-contract-" + Guid.NewGuid().ToString("N"));
    private readonly string _databaseName = "iroute-strict-contract-" + Guid.NewGuid();
    private readonly ServiceProvider _inMemoryServiceProvider = new ServiceCollection()
        .AddEntityFrameworkInMemoryDatabase()
        .BuildServiceProvider();

    public StrictDeliveryWebApplicationFactory()
    {
        Directory.CreateDirectory(_inputDirectory);
        File.WriteAllText(Path.Combine(_inputDirectory, "transactions_31072026.csv"), "cuenta,monto,fecha\n2000000000,10.00,31/07/2026");
        File.WriteAllText(Path.Combine(_inputDirectory, "archivo-no-valido.csv"), "cuenta,monto,fecha\n2000000001,20.00,31/07/2026");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileProcessing:InputFolder"] = _inputDirectory,
                ["ConnectionStrings:DefaultConnection"] = null
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<AppDbContext>));
            services.AddDbContext<AppDbContext>(options => options
                .UseInMemoryDatabase(_databaseName)
                .UseInternalServiceProvider(_inMemoryServiceProvider));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_inputDirectory))
        {
            Directory.Delete(_inputDirectory, recursive: true);
        }
        _inMemoryServiceProvider.Dispose();
    }
}
