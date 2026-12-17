namespace RCsetup;

public class App(IServiceProvider services) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(new MainPage(services)) { BarBackgroundColor = Ui.Ink, BarTextColor = Colors.White });
    }
}
