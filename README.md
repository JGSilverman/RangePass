# RangePass

RangePass is a mobile-first range-visit journal built with .NET MAUI Blazor Hybrid.

## Current state

The first app scaffold includes:

- Android, iOS, Mac Catalyst, and Windows MAUI targets
- Email/password registration, sign-in and sign-out against the API (ASP.NET Core Identity)
- A mobile visit-entry screen with range, date, rounds, and notes
- A setup state for an unconfigured identity app registration

The local visit entry is UI-only. It is not yet persisted or synchronized with an API.

## Accounts and sign-in

The API uses ASP.NET Core Identity with the existing MySQL Identity tables. Its built-in endpoints are mapped under `/api/v1/auth` (`register`, `login`, `refresh`, `forgotPassword`, and so on), and `GET /api/v1/me` returns the signed-in user. Login returns a bearer access token (1 hour) and a refresh token. The app stores both in platform secure storage and refreshes the access token automatically.

Auth endpoints are rate-limited to 10 requests per minute per IP address. Accounts lock for 15 minutes after 5 failed sign-ins. Passwords need at least 8 characters, with upper and lower case letters, a digit and a symbol.

## API configuration

The connection string is not stored in source. For development, set it in user secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:RangePassDatabase" "<connection string>" --project src/RangePass.Api
```

In other environments, set the `ConnectionStrings__RangePassDatabase` environment variable.

Run the API on the `http` profile (port 5018). Sample requests are in `src/RangePass.Api/RangePass.Api.http`.

```powershell
dotnet run --project src/RangePass.Api --launch-profile http
```

## Tests

```powershell
dotnet test tests/RangePass.Api.Tests
```

The API tests run the real API in memory, using a private in-memory SQLite database in place of MySQL. They need no database, connection string or network access.

## Mobile app configuration

Debug builds call the local API automatically: `http://10.0.2.2:5018` on the Android emulator and `http://localhost:5018` elsewhere. Plain HTTP is allowed only for those development hosts. Release builds require `BaseAddress` in `src/RangePass.Mobile/Resources/Raw/api-settings.json`, and it must be an HTTPS URL.

A physical Android device can't reach `10.0.2.2`. Set `BaseAddress` to an address the device can reach.

## Run on Windows

```powershell
dotnet build src/RangePass.Mobile/RangePass.Mobile.csproj -f net10.0-windows10.0.19041.0
dotnet build src/RangePass.Mobile/RangePass.Mobile.csproj -t:Run -f net10.0-windows10.0.19041.0
```

## Run on Android

```powershell
dotnet build src/RangePass.Mobile/RangePass.Mobile.csproj -f net10.0-android
dotnet build src/RangePass.Mobile/RangePass.Mobile.csproj -t:Run -f net10.0-android
```

## Next phase

Phase 2 should add the ASP.NET Core API, persistence, ownership authorization, evidence uploads, and server-side validation before the local visit form is advertised as saving real records.

## Known limitation

iOS builds are not executable or verifiable from this Windows environment. Sign-in, secure token storage and the localhost transport exception must be verified on macOS before pilot use.
