using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using iRouteMaintenance;

namespace iRouteDemoControl;

public partial class MainWindow : Window
{
    private const string DemoFileName = "transactions_31072026.csv";
    private const int ExpectedTransactions = 9960;
    private MaintenanceSession? _session;
    private DemoResetReadiness? _readiness;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await RefreshStatusAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshStatusAsync();
    }

    private async Task RefreshStatusAsync()
    {
        SetBusy(true, "Verificando", "Verificando datos…");
        CompletionMessage.Visibility = Visibility.Collapsed;

        try
        {
            if (_session is not null)
            {
                await _session.DisposeAsync();
            }
            _session = MaintenanceRuntime.CreateSession();
            _readiness = await _session.Service.GetDemoResetReadinessAsync(DemoFileName, ExpectedTransactions);
            ShowReadiness(_readiness);
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
        }
        finally
        {
            SetBusy(false, null, null);
        }
    }

    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null || _readiness is null || !_readiness.CanReset)
        {
            return;
        }

        var confirmation = new ResetConfirmationWindow(DemoFileName, _readiness.FileId!.Value, _readiness.RelatedTransactions)
        {
            Owner = this
        };
        if (confirmation.ShowDialog() != true)
        {
            return;
        }

        var progress = new Progress<MaintenanceProgress>(state =>
        {
            var message = state switch
            {
                MaintenanceProgress.Verifying => "Verificando datos…",
                MaintenanceProgress.Deleting => "Eliminando registros de la demostración…",
                MaintenanceProgress.Checking => "Comprobando el estado final…",
                _ => "Trabajando…"
            };
            SetBusy(true, "Reiniciando", message);
        });

        SetBusy(true, "Reiniciando", "Verificando datos…");
        try
        {
            await _session.Service.ResetDemoFileAsync(DemoFileName, ExpectedTransactions, progress);
            await RefreshStatusAsync();
            SetState("Reinicio completado", "✓ iRoute quedó listo para una nueva demostración.", "#0B7A53");
            CompletionMessage.Text = "✓ iRoute quedó listo para una nueva demostración. ProcessedFiles: 0 · Transactions: 0 · CSV físico intacto · Migraciones conservadas.";
            CompletionMessage.Visibility = Visibility.Visible;
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
        }
        finally
        {
            SetBusy(false, null, null);
        }
    }

    private void ShowReadiness(DemoResetReadiness readiness)
    {
        DatabaseValue.Text = $"ProcessedFiles: {readiness.DatabaseProcessedFiles} · Transactions: {readiness.DatabaseTransactions}";
        FileValue.Text = DemoFileName;
        ProcessingValue.Text = readiness.FileId.HasValue ? $"ID {readiness.FileId.Value}" : "No existe";
        TransactionsValue.Text = readiness.RelatedTransactions.ToString("N0");
        PhysicalFileValue.Text = readiness.PhysicalFileExists ? "Disponible en input" : "No disponible";
        MigrationsValue.Text = readiness.MigrationCount.HasValue ? $"{readiness.MigrationCount.Value} conservadas" : "Sin comprobación relacional";

        if (readiness.IsReadyForProcessing)
        {
            SetState("Lista para procesar", readiness.Message, "#0B7A53");
            ResetButton.IsEnabled = false;
            return;
        }
        if (readiness.CanReset)
        {
            SetState("Archivo ya procesado", readiness.Message, "#B7791F");
            ResetButton.IsEnabled = true;
            return;
        }

        SetState("Error", readiness.Message, "#C53030");
        ResetButton.IsEnabled = false;
    }

    private void ShowError(string message)
    {
        DatabaseValue.Text = "No se pudo comprobar";
        SetState("Error", message, "#C53030");
        ResetButton.IsEnabled = false;
    }

    private void SetBusy(bool busy, string? state, string? message)
    {
        BusyProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.IsEnabled = !busy;
        CloseButton.IsEnabled = !busy;
        if (!busy)
        {
            return;
        }

        ResetButton.IsEnabled = false;
        SetState(state ?? "Verificando", message ?? "Verificando datos…", "#0B78B6");
    }

    private void SetState(string state, string message, string color)
    {
        StateText.Text = state;
        StatusMessage.Text = message;
        StateIndicator.Fill = (Brush)new BrushConverter().ConvertFromString(color)!;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_session is not null)
        {
            await _session.DisposeAsync();
        }
    }
}
