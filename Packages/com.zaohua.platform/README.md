# Zaohua Platform SDK For Unity

UPM source package for Zaohua platform integration in Unity WebGL games. The package uses Unity's
WebGL `.jslib` interop and does not replace the WebGL template, edit Player Settings, patch exported
HTML, or control compression and hosting.

## Install

Copy this complete directory into the Unity project's `Packages/com.zaohua.platform` directory and
keep the package contents together. The project must own this SDK copy: do not reference a Skill,
Plugin cache, source checkout, or another external absolute path from `Packages/manifest.json`.

For updates, compare the installed and bundled `package.json` versions and then compare their file
contents. Do not overwrite project-local changes without explicit approval.

The supported runtime is a Unity WebGL player running in Chrome. Other Unity targets still compile,
but `Zaohua.IsSupported` is `false` and initialization returns a `PlatformUnavailable` error.

## Initialize

Declare only capabilities the game actually implements and uses:

```csharp
using System.Threading.Tasks;
using Zaohua.Platform;
using ZaohuaSdk = Zaohua.Platform.Zaohua;

public async Task ConnectPlatformAsync()
{
    await ZaohuaSdk.InitializeAsync(new ZaohuaOptions
    {
        Capabilities = new[]
        {
            ZaohuaCapability.GameLoading,
            ZaohuaCapability.GameLifecycle,
        },
    });
}
```

Initialization is idempotent. Concurrent calls with the same options share one task; a later call
with different capabilities or timeout fails with `InitializationConflict`.

## FPS Telemetry

Embedded WebGL builds automatically report FPS diagnostics through the host's Duko-compatible
`VAG_FPS_STATS` message. Collection starts when the JavaScript bridge loads and does not require
SDK initialization, a validation session, a declared capability, or calls from game code. The host
may control collection with `VAG_START_FPS` and `VAG_STOP_FPS` messages.

This telemetry is diagnostic only. It does not change validation, adaptation scoring, or upload
acceptance.

## Loading

Call loading around real game loading work. `Loaded` is idempotent, but the game must call it when it
is actually playable; the SDK does not infer that point.

```csharp
ZaohuaSdk.Game.Loading("{\"scene\":\"main\"}");
// Load scenes, addressables, and required online state.
ZaohuaSdk.Game.Loaded();
```

## Lifecycle

The SDK only forwards lifecycle requests. It never changes `Time.timeScale`, audio, input, or other
game state. Register a handler for the playable lifetime and dispose the registration during
shutdown:

```csharp
sealed class GameLifecycle : IZaohuaLifecycleHandler
{
    public bool IsPaused { get; private set; }

    public Task PauseAsync()
    {
        // Pause the real game loop, animation, input, and audio here.
        IsPaused = true;
        return Task.CompletedTask;
    }

    public Task ResumeAsync()
    {
        // Restore the game state here.
        IsPaused = false;
        return Task.CompletedTask;
    }
}

IDisposable registration = ZaohuaSdk.Lifecycle.Register(new GameLifecycle());
```

Offline validation waits for the handler to complete and checks `IsPaused`. Pause and resume must
finish within three seconds and report `true` and `false`, respectively. Without a registered
handler, the SDK does not send a false acknowledgement.

## User, Storage, And Logging

```csharp
ZaohuaUser user = await ZaohuaSdk.User.GetCurrentAsync();

await ZaohuaSdk.Storage.SetJsonAsync("save", "{\"level\":3}");
string saveJson = await ZaohuaSdk.Storage.GetJsonAsync("save");

ZaohuaSdk.Studio.Log(
    ZaohuaLogLevel.Info,
    "Level completed",
    "{\"level\":3}");
```

Storage intentionally crosses the WebGL boundary as raw JSON. This avoids adding a JSON dependency
or relying on reflection that IL2CPP may strip. The online platform client is optional: current user
falls back to an anonymous user and storage becomes a no-op when no host client is present.

## Hosting Boundary

This SDK does not configure Unity builds or static hosting. For Game Builder preview and upload, the
project must provide `build-web.ps1`, `build-web.bat`, or `build-web.sh` at its root. The script is
project-owned and must place the complete Web export under `dist/`, including `dist/index.html`.
Game Builder does not assume a Unity version, installation path, build API, or generated asset name.

A compressed or multithreaded Unity WebGL export still needs the HTTP headers required by that
Unity build in production. Fix those in the project's normal deployment pipeline; do not modify
this package or add SDK scripts to generated HTML.
