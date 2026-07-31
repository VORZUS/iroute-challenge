using iRouteMaintenance;

return await MaintenanceProgram.RunAsync(args);

internal static class MaintenanceProgram
{
    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            await using var session = MaintenanceRuntime.CreateSession();
            var service = session.Service;

            if (args.Length == 1 && string.Equals(args[0], "list", StringComparison.OrdinalIgnoreCase))
            {
                var items = await service.ListAsync();
                if (items.Count == 0)
                {
                    Console.WriteLine("No hay procesamientos registrados.");
                    return 0;
                }

                foreach (var item in items)
                {
                    Console.WriteLine($"ID: {item.Id} | Archivo: {item.FileName} | Estado: {item.Status} | Total: {item.TotalRecords} | Procesadas: {item.ProcessedRecords} | Rechazadas: {item.RejectedRecords} | Transacciones: {item.RelatedTransactions} | Finalizado: {item.FinishedAt:O}");
                }

                return 0;
            }

            if (args.Length >= 3 && string.Equals(args[0], "reset-file", StringComparison.OrdinalIgnoreCase) && string.Equals(args[1], "--file", StringComparison.OrdinalIgnoreCase))
            {
                var fileName = args[2];
                var execute = args.Length == 4 && string.Equals(args[3], "--execute", StringComparison.OrdinalIgnoreCase);
                if (args.Length != 3 && !execute)
                {
                    return PrintUsage();
                }

                var preview = await service.PreviewResetAsync(fileName);
                Console.WriteLine($"Procesamiento encontrado: ID {preview.FileId}, archivo {preview.FileName}, estado {preview.Status}.");
                Console.WriteLine($"Transacciones relacionadas: {preview.RelatedTransactions}. Archivo físico en input: {(preview.PhysicalFileExists ? "sí" : "no")}.");

                if (!execute)
                {
                    Console.WriteLine("Simulación finalizada. No se eliminó ningún registro ni archivo físico.");
                    return 0;
                }

                Console.Write($"Escriba exactamente 'CONFIRMAR {fileName}' para continuar: ");
                var confirmation = Console.ReadLine();
                if (!string.Equals(confirmation, $"CONFIRMAR {fileName}", StringComparison.Ordinal))
                {
                    Console.Error.WriteLine("Confirmación incorrecta. No se realizó ningún cambio.");
                    return 3;
                }

                var result = await service.ResetFileAsync(fileName);
                Console.WriteLine($"Reinicio completado: ID {result.DeletedFileId}, archivo {result.FileName}, transacciones eliminadas {result.DeletedTransactions}, archivo físico eliminado: no.");
                return 0;
            }

            return PrintUsage();
        }
        catch (MaintenanceException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 4;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"No se pudo completar la operación de mantenimiento: {exception.Message}");
            return 1;
        }
    }

    private static int PrintUsage()
    {
        Console.Error.WriteLine("Uso: dotnet run --project tools/iRouteMaintenance -- list");
        Console.Error.WriteLine("     dotnet run --project tools/iRouteMaintenance -- reset-file --file transactions_DDMMYYYY.csv [--execute]");
        return 2;
    }
}
