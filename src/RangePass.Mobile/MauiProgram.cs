using Microsoft.Extensions.Logging;
using MudBlazor.Services;
using RangePass.Mobile.Services;

namespace RangePass.Mobile;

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
			});

		builder.Services.AddMauiBlazorWebView();
		builder.Services.AddMudServices();

		builder.Services.AddSingleton(ApiOptions.Load());
		builder.Services.AddSingleton<AuthService>();
		builder.Services.AddSingleton<FirearmsApiClient>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
