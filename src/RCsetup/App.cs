namespace RCsetup;

public class App(IServiceProvider services) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        UserAppTheme = AppTheme.Dark;
        return new Window(new NavigationPage(new MainPage(services)) { BarBackgroundColor = Ui.Paper, BarTextColor = Colors.White });
    }
}
