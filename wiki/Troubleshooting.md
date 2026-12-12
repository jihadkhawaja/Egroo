# Troubleshooting

Use this page when the setup steps are correct on paper but the app still does not start or behave correctly.

## API Will Not Start

### Symptom

The `Egroo.Server` process exits on startup or throws a configuration exception.

### Checks

The `Local Debug` profile supplies development secrets. For other server launches, check the configured secrets and, if using PostgreSQL, the connection string.

1. Make sure `Secrets:Jwt` exists.
2. Make sure `Encryption:Key` and `Encryption:IV` exist.
3. Confirm the encryption lengths are exact:
    - key: 32 characters
    - IV: 16 characters

## Database Connection Errors

### Symptom

Startup fails when opening or migrating the database.

### Checks

For SQLite, confirm that the API can write to the database directory. The default debug path is `src/Egroo.Server/App_Data/local-debug/egroo.db`.

For PostgreSQL, check the following.

1. Confirm PostgreSQL is running and `ConnectionStrings:DefaultConnection` is set.
2. Confirm the database, user, password, and port in `appsettings.Development.json` are correct.
3. Test the connection with a PostgreSQL client using the same credentials.
4. Confirm the target database already exists.

Example connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=5432;User Id=egroo_local_user;Password=change-me;Database=egroo_local;"
  }
}
```

## Web App Loads But Chat Does Not Work

### Symptom

The page opens, but sign-in, channel actions, or real-time chat fail.

### Checks

1. Confirm the API is running on `http://localhost:5176` with the `Local Debug` profile, or `http://localhost:5175` with the `PostgreSQL` profile.
2. Confirm the client is using the API base URL from its launch profile or published configuration.
3. Open browser developer tools and check failed requests and WebSocket errors.

## Messages Cannot Be Decrypted On This Device

### Symptom

Messages arrive, but the UI shows an error such as being unable to decrypt them on the current device.

### Checks

1. Confirm the client still has the correct private key in local storage.
2. Confirm the signed-in user's published `EncryptionKeyId` still matches the local device key.
3. If browser storage was cleared, regenerate the encryption key from the app settings.
4. If you signed in on a new device, make sure that device has generated and published its own key.

## Swagger Does Not Open

### Symptom

The Swagger page at `http://localhost:5176/swagger` does not load under the default local profile.

### Checks

1. Confirm the API is running in development.
2. Confirm the API is listening on the port for its launch profile.
3. Check the server console for configuration or migration failures.

Swagger is enabled only in development.

## SignalR Connection Fails

### Symptom

The app loads but the real-time connection never stabilizes.

### Checks

1. Confirm the browser or reverse proxy allows WebSocket connections.
2. Confirm `/chathub` is reachable through the same API base URL the UI uses.
3. If you are behind a reverse proxy, verify it forwards `Upgrade` and `Connection` headers.

Important detail:

- Egroo uses WebSockets-only transport for the hub.
- There is no long-polling or server-sent events fallback configured for the supported path.

## Docker Compose Does Not Work

### Symptom

The root compose file starts containers incorrectly or fails immediately.

### Checks

1. Confirm you are using the right compose file for your goal.
2. For `docker-compose-egroo.yml`, confirm the external Docker network `internal` exists.
3. Confirm PostgreSQL is provided separately when using the root compose file.
4. Confirm runtime configuration is injected into the containers.

The root compose file is not a complete first-run developer stack.

## Production Build Talks To The Wrong API

### Symptom

The browser's network panel shows requests going to another API host.

### Fix

Check `egroo-config.json` beside `index.html` first. Its `apiUrl` value overrides the embedded address. Set it to your public API URL and reload the page.

To change the embedded address, pass `-p:EgrooApiUrl=https://api.example.com/` to `dotnet publish` or `--build-arg EGROO_API_URL=https://api.example.com/` to `docker build`. Replace the example URL with your own and redeploy the web app.

## Tests Fail After Environment Setup

### Symptom

You can run the app, but test runs fail.

### Checks

1. Run `dotnet build src/Egroo.slnx --configuration Debug` first.
2. Run `dotnet test src/Egroo.Server.Test/Egroo.Server.Test.csproj --verbosity normal`.
3. If package restore is broken, clear NuGet caches and restore again.

```bash
dotnet nuget locals all --clear
dotnet restore src/Egroo.slnx
```

## Still Stuck

When reporting an issue, include:

1. whether you are using manual setup or Docker
2. the exact command you ran
3. the startup error message
4. whether the API, web app, or database is the failing piece
