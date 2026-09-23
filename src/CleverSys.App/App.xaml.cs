using CleverSys.App.Services.Printing;

namespace CleverSys.App;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly IReceiptPrintWorker _printWorker;

    public App(IReceiptPrintWorker printWorker)
    {
        InitializeComponent();
        _printWorker = printWorker;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        _printWorker.Start();
        return new Window(new MainPage()) { Title = "CleverSys.App" };
    }
}