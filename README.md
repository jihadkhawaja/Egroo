# Egroo

<img src="docs/icon.png" alt="Egroo icon" width="96" />

Egroo is a self-hosted chat platform for text, file sharing, and voice calls. The Avalonia client runs on Windows, macOS, Linux, Android, iOS, and the web. The .NET 10 API uses ASP.NET Core and SignalR. It stores data in SQLite by default and also supports PostgreSQL.

[Run locally](#run-locally) · [Self-host](#publish-and-self-host) · [Releases](https://github.com/jihadkhawaja/Egroo/releases)

## Features

- Chat in channels with real-time messaging, typing indicators, and presence.
- Send end-to-end encrypted messages and attachments using device keys.
- Join channel voice calls over WebRTC.
- Pair two devices on the same network for encrypted text and voice with [Nearby chat](docs/Avalonia-Client.md#nearby-chat). No account or Egroo server is required.
- Create AI agents, chat with them directly, mention them in channels, or assign [one-time tasks](docs/Agent-Tasks.md).
- Let agents [recall saved notes](#agent-workspaces) across sessions, with separate memory for each agent and channel.
- Set up [two-factor authentication](docs/Avalonia-Client.md#two-factor-authentication) and a [recovery email](docs/Avalonia-Client.md#recovery-email).

## Run locally

Install the .NET 10 SDK. From the repository root, initialize [AgentSpace](https://github.com/jihadkhawaja/AgentSpace) and its MAGICore dependency before building the API.

```sh
git submodule update --init --recursive
```

### Terminal

Start the API in one terminal. The default `Local Debug` profile creates and migrates a SQLite database at `src/Egroo.Server/App_Data/local-debug/egroo.db` and saves `local-debug-secrets.json` alongside it.

```sh
dotnet run --project src/Egroo.Server
```

In a second terminal, start the desktop client and create an account on the sign-in screen. The client connects to `http://localhost:5176/`.

```sh
dotnet run --project src/Egroo.Avalonia/Desktop
```

### VS Code

With the .NET 10 SDK and the [C# extension](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csharp) installed, open `Egroo.code-workspace`, select **Egroo (Desktop + API)** in **Run and Debug**, and press **F5**. VS Code starts the API at `http://localhost:5176`, then opens the Avalonia desktop app. Create an account from the sign-in screen. Stop the API debug session to end both sessions.

Both launch methods reuse the same local database and secrets between runs. Set `ConnectionStrings:Sqlite` to use a different SQLite file. Relative paths resolve from the API content root.

### PostgreSQL setup

Create a PostgreSQL database and a user that can apply migrations. Copy the [configuration template](src/Egroo.Server/appsettings.template.json) to `src/Egroo.Server/appsettings.Development.json` and set these values.

| Setting | Value |
|---|---|
| `Database:Provider` | `PostgreSQL` |
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string for Egroo |
| `Secrets:Jwt` | Random JWT signing secret |
| `Encryption:Key` | Random 32-character ASCII key for server-side encryption |
| `Encryption:IV` | Random 16-character ASCII initialization vector |

Choose **Egroo (Desktop + PostgreSQL API)** in VS Code or start the API and desktop client in separate terminals. The PostgreSQL API listens on `http://localhost:5175`.

```sh
dotnet run --project src/Egroo.Server --launch-profile PostgreSQL
dotnet run --project src/Egroo.Avalonia/Desktop --launch-profile 'Egroo local'
```

See the [Avalonia build and hosting guide](docs/Avalonia-Client.md) for desktop prerequisites, mobile workloads, platform signing, and API address overrides.

### Setup and diagnostics

Run these commands from the repository root on Windows, macOS, or Linux with the .NET 10 SDK. `setup` creates or migrates the configured database and exits. It can be rerun without replacing existing users, messages, or local debug secrets.

```sh
dotnet run --project src/Egroo.Server -- setup
dotnet run --project src/Egroo.Server
```

In a separate terminal, check the running local API and its database.

```sh
dotnet run --project src/Egroo.Server -- doctor
```

For self-hosting, supply the same settings as the service, including its database and secrets. Set `DOTNET_ENVIRONMENT` when your service loads an environment-specific configuration file. For a published server, run `dotnet Egroo.Server.dll setup` or `dotnet Egroo.Server.dll doctor` from its content root.

```sh
dotnet run --project src/Egroo.Server -c Release --no-launch-profile -- setup
dotnet run --project src/Egroo.Server -c Release --no-launch-profile -- doctor --api-url https://api.example.com/ --browser-origin https://chat.example.com
```

`doctor` reads configuration and checks database connectivity, applied migrations, the HTTP runtime, and optionally the browser CORS preflight. It exits with `0` when all requested checks pass, `1` when a check fails, or `2` for invalid or missing arguments.

## Build and test

```sh
dotnet build src/Egroo.slnx
dotnet test src/Egroo.Server.Test
```

The [main solution](src/Egroo.slnx) includes the desktop client, server, libraries, and tests. The [Avalonia solution](src/Egroo.Avalonia/Egroo.Avalonia.slnx) includes the browser and mobile projects for hosts with the corresponding workloads.

## Publish and self-host

Self-hosted APIs default to `App_Data/egroo.db` under their content root. Configure your own JWT and encryption secrets for a hosted deployment. Set `Database:Provider` to `PostgreSQL` and supply `ConnectionStrings:DefaultConnection` to use a PostgreSQL server. [Server configuration](wiki/Configuration.md)

Clients default to `http://localhost:5176/` on the device running the app or browser. Set `EgrooApiUrl` to your server's HTTPS address when publishing for other devices. For WebAssembly, install the workload and replace the example URL below.

```sh
dotnet workload install wasm-tools
dotnet publish src/Egroo.Avalonia/Browser -c Release -p:EgrooApiUrl=https://api.example.com/
```

Serve the published `wwwroot` directory over HTTPS. Add the web app's origin to `Api:AllowedOrigins` on the API and forward WebSocket upgrades to `/chathub`. For voice across networks, configure ICE and TURN in the server's [voice settings](wiki/Configuration.md#voice-call-settings).

The repository also includes Dockerfiles for the [API](src/Egroo.Server/Dockerfile) and the [static WebAssembly client](src/Egroo.Avalonia/Browser/Dockerfile). Replace the example address with your API URL when building the browser image.

```sh
docker build -f src/Egroo.Avalonia/Browser/Dockerfile --build-arg EGROO_API_URL=https://api.example.com/ -t egroo-web .
```

To point an existing browser build at your server, put `{ "apiUrl": "https://api.example.com/" }` in `egroo-config.json` beside `index.html`, using your own API address. This overrides the build setting. See the [container guide](docs/Avalonia-Client.md#container-images) for a Docker example.

### Agent workspaces

On Windows and Linux API hosts, an agent can save, recall, and forget notes in its owner's private chats. Each channel has separate memory for that agent. The agent owner can ask it to save or forget notes from within the channel. One-time tasks can recall the owner's private notes. To remove a note from future recall, ask the agent to forget it. **Reset conversation session** resets the current chat session.

AgentSpace stores notes and their audit history under `App_Data/agent-workspaces`. When deploying in Docker, keep this directory on the API's persistent data volume. Set `AgentSpace:DataPath` to use a different local directory or set `AgentSpace:Enabled` to `false` to disable the memory tools.

## Project layout

| Project | Responsibility |
|---|---|
| [`Egroo.Avalonia`](src/Egroo.Avalonia) | Platform entry points for desktop, Android, iOS, and WebAssembly |
| [`Egroo.UI`](src/Egroo.UI) | Shared Avalonia controls and presentation services |
| [`Egroo.Client`](src/Egroo.Client) | HTTP and SignalR client services |
| [`Egroo.Contracts`](src/Egroo.Contracts) | Shared models and service contracts |
| [`Egroo.Server`](src/Egroo.Server) | API, authorization, persistence, and agent execution |
| [`Egroo.Server.SignalR`](src/Egroo.Server.SignalR) | Chat hub and connection tracking |
| [`Egroo.Server.Test`](src/Egroo.Server.Test) | Server and integration tests |

The server stores message metadata separately from pending encrypted payloads. It deletes each recipient's pending payload after acknowledgment. Device private keys and cached channel history live on the client. [Architecture](wiki/Architecture.md) · [API and SignalR reference](wiki/API-Documentation.md)

## Contributing

Read the [contributing guide](CONTRIBUTING.md) and [code of conduct](CODE_OF_CONDUCT.md). Report bugs or request features through [GitHub Issues](https://github.com/jihadkhawaja/Egroo/issues).

## License

Egroo is licensed under the [Apache License 2.0](LICENSE).
