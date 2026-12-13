# Security

Use the latest patched .NET 10 runtime and provide `BING_MAPS_API_KEY` through protected process configuration. Do not commit credentials, log request URLs containing a key, or submit customer addresses in public test fixtures.

## Previously committed credential

An earlier Git revision contained a Bing Maps API key. Treat it as compromised and **revoke or regenerate it in the provider account**. Removing the string from new commits cannot invalidate the key, erase existing clones, or guarantee that third parties did not copy it. Rotate first, review provider usage, and update any legitimate consumers securely. No automated test in this repository uses that credential.

The code fixes do not perform provider-side rotation. Full-history secret scanners will continue to report the old revision until a separately coordinated history cleanup; this is not evidence that rotation has occurred.

## Reporting

Use GitHub private vulnerability reporting if available, or ask the maintainer through an existing private channel for a secure reporting route. Never put secrets, private addresses, or raw provider response bodies in public issues.
