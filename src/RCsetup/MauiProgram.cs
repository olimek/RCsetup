using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;

namespace RCsetup;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        RCsetup.Domain.Messages.IsEnglish = () => AppSettings.English;
        builder.Services.AddSingleton<Data.SetupRepository>(_ =>
            new Data.SetupRepository(Path.Combine(FileSystem.AppDataDirectory, "rcsetup.db")));
        return builder.Build();
    }
}
