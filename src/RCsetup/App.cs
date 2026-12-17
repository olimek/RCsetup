namespace RCsetup;

public class App(IServiceProvider services) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(new MainPage(services)) { SafeAreaEdges = Microsoft.Maui.SafeAreaEdges.Container, BarBackgroundColor = Ui.Ink, BarTextColor = Colors.White });
    }
}
