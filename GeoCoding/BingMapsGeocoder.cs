using System.Text.Json;

namespace GeoCoding;

public sealed record Coordinates(double Latitude, double Longitude);

public sealed class BingMapsGeocoder : IDisposable
{
    public const int MaxAddressLength = 1024;
    public const int MaxResponseBytes = 1024 * 1024;
    private readonly string _apiKey;
    private readonly HttpClient _client;
    private readonly TimeSpan _timeout;

    public BingMapsGeocoder(string apiKey, HttpMessageHandler? handler = null, TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
        if (_timeout <= TimeSpan.Zero || _timeout > TimeSpan.FromMinutes(2))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        _apiKey = apiKey;
        _client = new HttpClient(handler ?? CreateHandler()) { Timeout = _timeout };
    }

    internal static HttpClientHandler CreateHandler() => new() { AllowAutoRedirect = false };

    public async Task<Coordinates?> GetCoordinatesAsync(string address, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        if (address.Length > MaxAddressLength) throw new ArgumentException("Address is too long.", nameof(address));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        var uri = new Uri("https://dev.virtualearth.net/REST/v1/Locations?q="
            + Uri.EscapeDataString(address) + "&key=" + Uri.EscapeDataString(_apiKey));
        using var response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (!response.IsSuccessStatusCode) return null;
        if (response.Content.Headers.ContentLength > MaxResponseBytes)
            throw new InvalidDataException("Geocoding response exceeds the size limit.");

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var bounded = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
        {
            if (bounded.Length + read > MaxResponseBytes)
                throw new InvalidDataException("Geocoding response exceeds the size limit.");
            await bounded.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
        }

        bounded.Position = 0;
        using var document = await JsonDocument.ParseAsync(bounded, new JsonDocumentOptions { MaxDepth = 32 }, timeout.Token);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("resourceSets", out var sets) || sets.ValueKind != JsonValueKind.Array || sets.GetArrayLength() == 0
            || sets[0].ValueKind != JsonValueKind.Object || !sets[0].TryGetProperty("resources", out var resources)
            || resources.ValueKind != JsonValueKind.Array || resources.GetArrayLength() == 0
            || resources[0].ValueKind != JsonValueKind.Object || !resources[0].TryGetProperty("point", out var point)
            || point.ValueKind != JsonValueKind.Object || !point.TryGetProperty("coordinates", out var coordinates)
            || coordinates.ValueKind != JsonValueKind.Array || coordinates.GetArrayLength() < 2
            || coordinates[0].ValueKind != JsonValueKind.Number || coordinates[1].ValueKind != JsonValueKind.Number
            || !coordinates[0].TryGetDouble(out var latitude) || !coordinates[1].TryGetDouble(out var longitude)
            || !double.IsFinite(latitude) || !double.IsFinite(longitude)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return null;

        return new Coordinates(latitude, longitude);
    }

    public void Dispose() => _client.Dispose();
}
