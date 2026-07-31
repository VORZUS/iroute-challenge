using System.Windows;

namespace iRouteDemoControl;

public partial class ResetConfirmationWindow : Window
{
    public ResetConfirmationWindow(string fileName, int fileId, int transactionCount)
    {
        InitializeComponent();
        FileNameText.Text = fileName;
        FileIdText.Text = $"ID {fileId}";
        TransactionCountText.Text = transactionCount.ToString("N0");
    }

    private void AcknowledgementChanged(object sender, RoutedEventArgs e)
    {
        ConfirmButton.IsEnabled = AcknowledgementCheckBox.IsChecked == true;
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
