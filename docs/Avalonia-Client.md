# Avalonia client

Egroo uses the shared Avalonia controls in `src/Egroo.UI` on Windows, macOS, Linux, Android, iOS, and WebAssembly. The client connects directly to `Egroo.Server` for HTTP and SignalR. Native targets use the API's small `/runtime/` page for channel calls, Web Crypto, and local persistence. The WebAssembly build includes the runtime scripts and serves the chat interface from static files.

The main solution is `src/Egroo.slnx`. The Avalonia solution at `src/Egroo.Avalonia/Egroo.Avalonia.slnx` includes the desktop, mobile, and browser targets.

## Nearby chat

Connect two devices to the same Wi-Fi, hotspot, or wired network. Open **Nearby chat without an account** on the sign-in screen or **Nearby** in the workspace. Bluetooth tethering can also provide a shared network when both devices can reach each other over IP.

1. On the first device, select **Create invitation** and share the code with the other person.
2. On the second device, select **I have an invitation**, paste the invitation, and select **Create reply**. Copy the reply and send it back.
3. On the first device, paste the reply and select **Continue to verification**. On both devices, compare the entire verification code in person or over a channel you already trust. Select **Codes match** if every group matches. If a group differs, select **Codes don’t match** to cancel the pairing.
4. Send messages directly or select **Join voice** on both devices and allow microphone access. Disconnect when finished.

Pairing uses direct WebRTC with no configured STUN or TURN servers. The verification code binds the exchanged connection descriptions, including the peers' WebRTC certificate fingerprints. Messages use the WebRTC encrypted data channel, and voice uses DTLS-SRTP. Both devices must confirm before Egroo enables either feature. The conversation is held in memory for the session. [WebRTC security architecture](https://www.rfc-editor.org/rfc/rfc8827.html)

Native apps bundle a local media page, so Nearby can start with the Egroo API offline. In a browser, open the Egroo page while its hosting site is reachable. The devices need a network that permits peer-to-peer traffic. Guest Wi-Fi can isolate clients. Bluetooth-only connections without an IP network are outside the supported transports.

## Desktop

Run the API and desktop client from separate terminals with the .NET 10 SDK:

```sh
dotnet run --project src/Egroo.Server
dotnet run --project src/Egroo.Avalonia/Desktop
```

The default desktop launch profile and packaged clients target `http://localhost:5176/` on the device running the client. For a self-hosted server, add `-p:EgrooApiUrl=https://api.example.com/` to the publish command, replacing the example address with your API URL. To override the packaged address at runtime, set `EGROO_API_URL` before starting the desktop executable.

```sh
dotnet publish src/Egroo.Avalonia/Desktop -c Release -r win-x64 --self-contained
dotnet publish src/Egroo.Avalonia/Desktop -c Release -r osx-arm64 --self-contained
dotnet publish src/Egroo.Avalonia/Desktop -c Release -r linux-x64 --self-contained
```

The macOS publish also creates `Egroo.app`. Linux and macOS hosts place managed assets in `Contents/Resources` and native libraries in `Contents/Frameworks`, with relative links for the .NET host. A Windows cross-publish creates a staging bundle. Publish on macOS to seal the finished app ad hoc for local use and CI. Public distribution outside the Mac App Store requires Developer ID signing and Apple notarization. [Apple notarization documentation](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution)

Windows uses the Edge WebView2 Runtime. Linux uses WPE WebKit or WebKitGTK for the media runtime. [Avalonia WebView prerequisites](https://docs.avaloniaui.net/docs/app-development/embedding-web-content)

## Android and iOS

Use an HTTPS Egroo API address reachable from the device. Add `-p:EgrooApiUrl=https://api.example.com/` to either build for a self-hosted API. Android requires Android SDK Platform 36 and a .NET-compatible JDK. iOS device and distribution builds use Xcode and Apple signing on macOS.

```sh
dotnet workload install android
dotnet build src/Egroo.Avalonia/Android -t:Run

dotnet workload install ios
dotnet build src/Egroo.Avalonia/iOS -t:Run -p:RuntimeIdentifier=iossimulator-arm64
```

Use the [physical-device release checklist](Release-Acceptance.md) for signed-device testing and release handoff.

## WebAssembly

```sh
dotnet workload install wasm-tools
dotnet publish src/Egroo.Avalonia/Browser -c Release -p:EgrooApiUrl=https://api.example.com/
```

Serve the published `wwwroot` directory over HTTPS. The API must allow the browser origin in `Api:AllowedOrigins`. The browser Dockerfile builds and serves these static assets on port 8080. Set its `EGROO_API_URL` build argument for a self-hosted API.

When upgrading from the Blazor client, sign in again. Avalonia restores only sessions saved for the configured API and does not import the older client's channel history. Existing browser data stays in its original storage. A device key can be reused on the same origin if it is registered to the signed-in account.

## Two-factor authentication

In Settings, open **Two-factor authentication**, enter your current password, and select **Set up authenticator**. Add the setup key to your authenticator app as a time-based account. Use its six-digit code to finish setup. Save the recovery codes when Egroo displays them. Each code can be used once.

New sign-ins ask for an authenticator code or a recovery code after the password. If you just activated the authenticator or signed in, wait for the next code. Your current signed-in sessions continue to work. To turn off two-factor authentication, enter your password and an authenticator code or an unused recovery code in Settings.

Accounts without two-factor authentication can still sign in with a password from older clients. Upgrade the client before enabling two-factor authentication if you use more than one device. Self-hosters should retain their `Encryption:Key` with database backups. Changing it prevents decryption of the existing authenticator setup keys. An unused recovery code can still be used with the password to sign in or disable two-factor authentication.

## Recovery email

If your server supports recovery email, open **Settings**, enter an email address and your current password, and select **Send confirmation email**. Enter the code from that inbox to verify it. For accounts with an authenticator, setting, replacing, or removing a recovery address also requires an authenticator or unused recovery code. A replacement takes effect after confirmation.

At sign-in, select **Forgot password?** and enter your username and verified recovery address. Enter the code from the email and choose a new password. If your account uses an authenticator, Egroo also asks for your authenticator code or an unused recovery code. After the reset, sign in again on your devices. The reset leaves your authenticator enrollment and local encryption keys in place.

Confirmation and reset codes expire after 15 minutes. An existing reset code may remain valid when you ask for another during that window.

## Encrypted channel delivery

Messages from people and configured channel agents are delivered to every active session for each addressed channel member. A device can decrypt its copy when the message includes that device's enrolled key.

On reconnect, the requesting session receives that user's pending messages in sent order. A message remains pending for the user until one device saves and acknowledges it. Each device keeps its own local message history, and newly enrolled devices start with their own history.

## Container images

The **Avalonia containers** workflow builds and smoke-tests both images on pull requests. After the workflow reaches the default branch, a maintainer can run it there to publish a paired release to GitHub Container Registry. A separate runner pulls both Linux x64 images by their registry digests and smoke-tests the pair. The workflow summary lists the paired tags and immutable references after verification succeeds.

Both image names share a release tag derived from the source revision, workflow run, and attempt. Use the same tag for the API and browser. Use image digests if your deployment needs immutable references. Public images can be pulled anonymously. For a private package, sign in to `ghcr.io` with a GitHub personal access token (classic) that has `read:packages` and access to the package.

Create `egroo-api.env` with the following settings. Supply your own values and protect the file as you would your server configuration.

```dotenv
Secrets__Jwt=<random secret of at least 32 characters>
Encryption__Key=<random 32-character ASCII key>
Encryption__IV=<random 16-character ASCII IV>
Api__AllowedOrigins__0=https://chat.example.com
```

Create `egroo-config.json` beside it with the URL that browsers use to reach the API. This file is served publicly, so keep credentials in the API configuration.

```json
{
  "apiUrl": "https://api.example.com/"
}
```

Use the tag from the workflow and start the pair. These commands bind locally for a reverse proxy and use SQLite in a persistent Docker volume.

```sh
tag='<paired release tag>'
docker run -d --name egroo-api --restart unless-stopped \
  -p 127.0.0.1:8081:8080 --env-file ./egroo-api.env \
  --mount type=volume,source=egroo-data,target=/app/App_Data \
  "ghcr.io/jihadkhawaja/egroo-api:$tag"
docker run -d --name egroo-browser --restart unless-stopped \
  -p 127.0.0.1:8080:8080 \
  --mount "type=bind,source=$PWD/egroo-config.json,target=/usr/share/nginx/html/egroo-config.json,readonly" \
  "ghcr.io/jihadkhawaja/egroo-browser:$tag"
```

Serve the browser and API over HTTPS and forward WebSocket upgrades to the API's `/chathub` endpoint. A static deployment can set the same `egroo-config.json` beside `index.html`. An empty JSON object (`{}`) uses the API URL selected at build time. The browser container serves the precompressed WebAssembly assets when the client accepts gzip.

Record the installed pair and back up the API database before upgrading. To roll back, recreate both containers with the previous pair and preserve the API settings and persistent volume. If the newer API applied incompatible migrations, restore the corresponding database backup before restarting it.
