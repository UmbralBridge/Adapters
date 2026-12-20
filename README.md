# UmbralBridge Adapters

SDK and isolated WebAssembly host for the WinUI 3 client. Run `./Build-Bundle.ps1` to verify the SDK and export the Windows x64 build inputs to `tests/obj/adapter-bundle-v1`. The versioned VLC JSON is also exported separately under `tests/obj`. Only distribute reviewed builds.

## Build and test

Use .NET 10 on Windows x64. Run these commands at the repository root.

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore -warnaserror
dotnet run --project tests -c Release --no-build
```

The test executable returns a nonzero exit code on failure. It compiles the [sample module](examples/echo.wat) from WebAssembly text, starts real disposable worker processes and checks permission and resource boundaries. The example simulates an adapter and needs no installed players or Home Assistant credentials.

## Design

* [SDK](src/Sdk) provides .NET contracts, strict JSON validation and a client for a trusted host installed next to the calling executable. It has no dependency on Wasmtime.
* [AdapterHost](src/Host) runs one WebAssembly module per invocation with Wasmtime. No native adapter DLLs, WASI or host imports are accepted. The worker itself is a normal user process. The WebAssembly runtime enforces the module boundary.
* [Protocol v1](PROTOCOL.md) covers a single session and declarative capabilities. A module can report state or acknowledge an intent. Only trusted Companion code may ultimately act on a player.

## VLC preview

The [VLC module](vlc/vlc.wat) uses the canonical v1 request to return observe and the single applicable play or pause operation. The module receives no URL, password or title. Companion owns the trusted local HTTP transport, checks the process and playlist item, and confirms the resulting player state. The example assumes canonical SDK serialization. Use a JSON parser for more complex modules.

Run the tests with an optional output path to produce the JSON package and print its digest:

    dotnet run --project tests -c Release -- --export-vlc tests/obj/vlc.json

Choose an existing parent directory. The companion build script supplies its own destination. Inspect the module and manifest before trusting a new digest.

## Scope before release

Keep the feature disabled until the desktop client can record consent, bind an adapter to one verified player, recheck permissions and lock state before dispatch, and withdraw access. Validate a first player adapter and end-to-end behavior with Home Assistant before expanding the protocol. Review worker resource usage, packaging, runtime updates and failure handling before accepting untrusted packages. No marketplace, updater or additional player APIs are in this prototype.
