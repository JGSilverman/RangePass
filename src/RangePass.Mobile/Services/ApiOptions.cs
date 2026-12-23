using System.Text.Json;

namespace RangePass.Mobile.Services;

public sealed class ApiOptions
{
    public string BaseAddress { get; init; } = "";

    /// <summary>
    /// Reads api-settings.json. When BaseAddress is empty, debug builds fall back to the local
    /// development API (http profile, port 5018); release builds require an explicit address.
    /// </summary>
    public static ApiOptions Load()
    {
        using var stream = FileSystem.OpenAppPackageFileAsync("api-settings.json")
            .GetAwaiter()
            .GetResult();

        var options = JsonSerializer.Deserialize<ApiOptions>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new ApiOptions();

        if (!string.IsNullOrWhiteSpace(options.BaseAddress))
            return options;

#if DEBUG
        // The Android emulator reaches the host PC at 10.0.2.2.
        var devAddress = DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:5018"
            : "http://localhost:5018";
        return new ApiOptions { BaseAddress = devAddress };
#else
        throw new InvalidOperationException("Set BaseAddress in Resources/Raw/api-settings.json for release builds.");
#endif
    }
}
