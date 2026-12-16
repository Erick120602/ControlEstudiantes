using Microsoft.Extensions.Logging;
using ControlEstudiantes.Pages;
using ControlEstudiantes.Services;

namespace ControlEstudiantes;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Servicios (una sola instancia para toda la app)
        builder.Services.AddSingleton<DatabaseService>();
        builder.Services.AddSingleton<SesionEdicion>();

        // Páginas (reciben los servicios por el constructor)
        builder.Services.AddTransient<RegistroPage>();
        builder.Services.AddTransient<ReportePage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}