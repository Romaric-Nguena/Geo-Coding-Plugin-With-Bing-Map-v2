namespace GeoCoding;

internal static class Program
{
    private static Task<int> Main() => RunAsync(
        Environment.GetEnvironmentVariable("BING_MAPS_API_KEY"), Console.In, Console.Out, Console.Error);

    internal static async Task<int> RunAsync(string? apiKey, TextReader input, TextWriter output,
        TextWriter error, Func<string, BingMapsGeocoder>? createGeocoder = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            await error.WriteLineAsync("Set BING_MAPS_API_KEY using a protected environment configuration.");
            return 1;
        }

        await output.WriteLineAsync("Enter the address:");
        var address = await input.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(address) || address.Length > BingMapsGeocoder.MaxAddressLength)
        {
            await error.WriteLineAsync($"Enter a non-empty address of at most {BingMapsGeocoder.MaxAddressLength} characters.");
            return 2;
        }

        try
        {
            using var geocoder = createGeocoder?.Invoke(apiKey) ?? new BingMapsGeocoder(apiKey);
            var coordinates = await geocoder.GetCoordinatesAsync(address.Trim());
            if (coordinates is null)
            {
                await error.WriteLineAsync("No valid coordinates were returned. Check the address and service access.");
                return 3;
            }

            await output.WriteLineAsync("Geo Coding Results:");
            await output.WriteLineAsync($"Latitude: {coordinates.Latitude}");
            await output.WriteLineAsync($"Longitude: {coordinates.Longitude}");
            return 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or InvalidDataException)
        {
            // HTTP/JSON exceptions may contain a request URL, response body, or API key.
            await error.WriteLineAsync("Geocoding request failed or timed out. No credentials or response body are logged.");
            return 3;
        }
    }
}
