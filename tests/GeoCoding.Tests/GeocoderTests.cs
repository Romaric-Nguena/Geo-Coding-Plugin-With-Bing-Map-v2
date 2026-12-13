using System.Net;
using Xunit;

namespace GeoCoding.Tests;

public sealed class GeocoderTests
{
    private const string Sample = "{\"resourceSets\":[{\"resources\":[{\"point\":{\"coordinates\":[48.8,2.3]}}]}]}";
    private const string TestKey = "test-key-only&private=value";

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private static BingMapsGeocoder WithBody(string body) => new(TestKey,
        new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) })));

    [Fact]
    public async Task Uses_https_fixed_host_and_encodes_address_and_key()
    {
        Uri? called = null;
        using var geocoder = new BingMapsGeocoder(TestKey, new Handler((request, _) =>
        {
            called = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Sample) });
        }));
        Assert.Equal(new Coordinates(48.8, 2.3), await geocoder.GetCoordinatesAsync("Paris & key=not-a-key"));
        Assert.NotNull(called);
        Assert.Equal("https", called.Scheme);
        Assert.Equal("dev.virtualearth.net", called.Host);
        Assert.Contains("q=Paris%20%26%20key%3Dnot-a-key", called.Query);
        Assert.Contains("key=test-key-only%26private%3Dvalue", called.Query);
    }

    [Fact]
    public void Default_transport_does_not_follow_redirects()
    {
        using var handler = BingMapsGeocoder.CreateHandler();
        Assert.False(handler.AllowAutoRedirect);
    }

    [Fact]
    public async Task Redirects_are_not_accepted_as_results()
    {
        using var geocoder = new BingMapsGeocoder(TestKey, new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://untrusted.example") } })));
        Assert.Null(await geocoder.GetCoordinatesAsync("Paris"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"resourceSets\":[]}")]
    [InlineData("{\"resourceSets\":[null]}")]
    [InlineData("{\"resourceSets\":[{\"resources\":[{\"point\":{\"coordinates\":[1]}}]}]}")]
    [InlineData("{\"resourceSets\":[{\"resources\":[{\"point\":{\"coordinates\":[91,2]}}]}]}")]
    public async Task Invalid_response_shapes_or_coordinates_are_rejected(string body)
    {
        using var geocoder = WithBody(body);
        Assert.Null(await geocoder.GetCoordinatesAsync("Paris"));
    }

    [Fact]
    public async Task Oversized_known_length_response_is_rejected()
    {
        using var geocoder = WithBody(new string('x', BingMapsGeocoder.MaxResponseBytes + 1));
        await Assert.ThrowsAsync<InvalidDataException>(() => geocoder.GetCoordinatesAsync("Paris"));
    }

    [Fact]
    public async Task Oversized_stream_without_content_length_is_rejected()
    {
        using var geocoder = new BingMapsGeocoder(TestKey, new Handler((_, _) =>
        {
            var content = new StreamContent(new NonSeekableStream(new byte[BingMapsGeocoder.MaxResponseBytes + 1]));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => geocoder.GetCoordinatesAsync("Paris"));
    }

    private sealed class NonSeekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    [Fact]
    public async Task Slow_request_is_cancelled()
    {
        using var geocoder = new BingMapsGeocoder(TestKey, new Handler(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }), TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => geocoder.GetCoordinatesAsync("Paris"));
    }

    private sealed class SlowBody : MemoryStream
    {
        public override bool CanSeek => false;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return 0;
        }
    }

    [Fact]
    public async Task Deadline_also_covers_response_body_after_headers_arrive()
    {
        using var geocoder = new BingMapsGeocoder(TestKey, new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SlowBody()) })),
            TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => geocoder.GetCoordinatesAsync("Paris"));
    }

    [Fact]
    public async Task Missing_key_and_empty_input_fail_without_a_network_client()
    {
        var calls = 0;
        using var output = new StringWriter();
        using var error = new StringWriter();
        BingMapsGeocoder Factory(string key) { calls++; return WithBody(Sample); }
        Assert.Equal(1, await Program.RunAsync(null, new StringReader("Paris"), output, error, Factory));
        Assert.Equal(2, await Program.RunAsync(TestKey, new StringReader(""), output, error, Factory));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Network_errors_never_print_credentials_or_request_urls()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var result = await Program.RunAsync(TestKey, new StringReader("Paris"), output, error, key =>
            new BingMapsGeocoder(key, new Handler((_, _) => throw new HttpRequestException("https://example.invalid/?key=" + key))));
        Assert.Equal(3, result);
        Assert.DoesNotContain(TestKey, output.ToString() + error);
        Assert.DoesNotContain("https://", error.ToString());
    }
}
