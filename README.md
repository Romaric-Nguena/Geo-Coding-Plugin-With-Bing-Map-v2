# Dataverse Geo-Coding example with Bing Maps

A .NET 10 console example that turns an address into geographic coordinates. It is a starting point for an integration, not a packaged Dataverse plugin.

## Security update

A previous revision committed an API key and used an unencrypted HTTP endpoint. **Revoke or regenerate that key at the provider before using this project.** Removing it from the latest source does not revoke it or remove it from existing Git history and clones. The key has not been used to test these changes.

The application now reads `BING_MAPS_API_KEY` from the process environment, uses a fixed HTTPS endpoint, disables redirects, bounds response size and request duration, validates coordinates, and avoids logging credentials or raw network/JSON exceptions. There are no third-party runtime JSON dependencies; parsing uses `System.Text.Json`.

## Requirements

- The latest patched **.NET 10 SDK/runtime**. .NET 8 reached end of support on 10 November 2026; see the [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy).
- An eligible Bing Maps account/key for the Locations API. Provider availability and licensing are separate from this example. Evaluate Azure Maps for new integrations.

## Build and test

```powershell
git clone https://github.com/Romaric-Nguena/Geo-Coding-Plugin-With-Bing-Map-v2.git
cd Geo-Coding-Plugin-With-Bing-Map-v2
dotnet build GeoCoding.sln -c Release
dotnet test GeoCoding.sln -c Release
```

Tests use synthetic keys and mocked HTTP handlers. No Bing request or real address submission is needed. CI restores with dependency security auditing enabled and fails on known NuGet vulnerability warnings.

## Run

Supply `BING_MAPS_API_KEY` through your local protected environment or a secret manager, then run:

```powershell
dotnet run --project GeoCoding
```

Enter an address when prompted. A successful response prints latitude and longitude. Missing credentials, invalid input, service failure, or timeout returns a nonzero exit code. The key must never be embedded in source, passed as a command-line argument, or attached to logs/issues. Addresses are sent to Bing Maps when you explicitly run the application against the service; use only data you are authorized to transmit.

The client uses a 15-second deadline covering both headers and response reading, a 1 MiB response limit, and a 1,024-character input limit. It does not follow redirects to other destinations. A valid result must contain finite latitude/longitude values in their geographic ranges.

## Dataverse integration

`BingMapsGeocoder` contains the geocoding operation and can be adapted to a supported integration architecture. A real Dataverse plugin additionally requires an appropriate plugin project, registration, secure configuration, and execution-time constraints; those are not supplied by this console example.

## Reporting security issues

Read [SECURITY.md](SECURITY.md). Do not include an API key, personal address, or customer data in a public issue. No reuse license has been selected for this repository.
