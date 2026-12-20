using UmbralBridge.AdapterSdk;
using Wasmtime;

static string Example(string file) => Path.Combine(AppContext.BaseDirectory, "examples", file);
var manifest = Protocol.Decode<Manifest>(File.ReadAllBytes(Example("manifest.json")));
var wasm = Module.ConvertText(File.ReadAllText(Example("echo.wat")));
var package = new Package(manifest, wasm);
var grant = new Grant(Protocol.Fingerprint(package), ["observe", "pause"]);
var request = new Request(1, "source-1", "playing", "video");
var original = new Invocation(package, grant, request);
int passed = 0;
void Check(string name, bool success)
{
    if (!success) throw new Exception("Failed: " + name);
    Console.WriteLine("PASS " + name);
    passed++;
}
async Task Reject(string name, Invocation test)
{
    try { await AdapterClient.InvokeAsync(test); }
    catch (InvalidDataException) { Check(name, true); return; }
    throw new Exception("Unexpected acceptance: " + name);
}
Invocation Fixture(string wat)
{
    var fixture = package with { Wasm = Module.ConvertText(wat) };
    return original with { Package = fixture, Grant = grant with { Digest = Protocol.Fingerprint(fixture) } };
}
var result = await AdapterClient.InvokeAsync(original);
Check("limited capabilities", result.Capabilities.SequenceEqual(grant.Capabilities));
var pause = request with { Command = new("pause") };
var ack = await AdapterClient.InvokeAsync(original with { Request = pause });
Check("explicit pause intent", ack.Command == pause.Command && ack.Session == request.Session);
await Reject("module changed", original with { Package = package with { Wasm = [0] } });
await Reject("manifest changed", original with { Package = package with { Manifest = manifest with { Id = "other" } } });
await Reject("unapproved play", original with { Request = request with { State = "paused", Command = new("play") } });
await Reject("stale pause", original with { Request = pause with { State = "paused" } });
await Reject("version mismatch", original with { Request = request with { Protocol = 2 } });
await Reject("unknown capability", original with { Grant = grant with { Capabilities = ["observe", "launch"] } });
await Reject("implicit arguments", original with { Request = request with { Command = new("pause", 1) } });
await Reject("imports", Fixture("""(module (import "wasi_snapshot_preview1" "fd_read" (func)))"""));
static string Body(string body, int pages = 1) =>
    $"(module (memory (export \"memory\") {pages}) (func (export \"ub_v1\") (param i32) (result i32) {body}))";
await Reject("fuel", Fixture(Body("(loop br 0) i32.const 1")));
await Reject("oversized output", Fixture(Body("i32.const 32769")));
await Reject("trap", Fixture(Body("unreachable")));
await Reject("initial memory", Fixture(Body("i32.const 1", 65)));
var grow = File.ReadAllText(Example("echo.wat")).Replace("1 1)", "1)")
    .Replace("(local.set $prefix", "(if (i32.ne (memory.grow (i32.const 64)) (i32.const -1)) (then unreachable)) (local.set $prefix");
Check("growth beyond 4 MiB denied", (await AdapterClient.InvokeAsync(Fixture(grow))).Session == request.Session);
var tooLarge = grow.Replace("\"memory\") 1)", "\"memory\") 65)");
await Reject("memory exceeds store budget", Fixture(tooLarge));
var loop = File.ReadAllText(Example("echo.wat")).Replace("(local.set $prefix", "(loop br 0) (local.set $prefix");
await Reject("fuel exhaustion before valid reply", Fixture(loop));
using (var cancelled = new CancellationTokenSource())
{
    cancelled.Cancel();
    try { await AdapterClient.InvokeAsync(original, cancelled.Token); throw new Exception("Ignored cancellation"); }
    catch (OperationCanceledException) { Check("caller cancellation", true); }
}
try
{
    await AdapterClient.ReadBoundedAsync(new MemoryStream(new byte[17]), 16, default);
    throw new Exception("Exceeded IPC bound");
}
catch (InvalidDataException) { Check("bounded IPC", true); }
await Reject("missing exports", Fixture("(module)"));
await Reject("wrong target", Fixture(File.ReadAllText(Example("echo.wat")).Replace(
    "(local.set $prefix", $"(i32.store8 (i32.const {System.Text.Encoding.UTF8.GetString(Protocol.Encode(request)).IndexOf("source-1", StringComparison.Ordinal)}) (i32.const 88)) (local.set $prefix")));
foreach (var invalid in new[] { result with { Session = "source-2" }, result with { Command = new("play") },
    result with { Capabilities = ["observe", "volume"] }, result with { Capabilities = ["observe", "observe"] } })
{
    try { Protocol.Validate(package, grant, request, invalid); throw new Exception("Invalid response accepted"); }
    catch (InvalidDataException) { Check("invalid response", true); }
}
foreach (var json in new[] { """{"action":"play","action":"pause"}""", """{"action":"play","script":"x"}""" })
{
    try { Protocol.Decode<Command>(System.Text.Encoding.UTF8.GetBytes(json)); throw new Exception("Invalid JSON accepted"); }
    catch (System.Text.Json.JsonException) { Check("strict JSON", true); }
}
Check("fresh process after failures", (await AdapterClient.InvokeAsync(original)).Session == request.Session);


var vlcDir = Path.Combine(AppContext.BaseDirectory, "vlc");
var vlc = new Package(Protocol.Decode<Manifest>(File.ReadAllBytes(Path.Combine(vlcDir, "manifest.json"))),
    Module.ConvertText(File.ReadAllText(Path.Combine(vlcDir, "vlc.wat"))));
var vlcGrant = new Grant(Protocol.Fingerprint(vlc), ["observe", "play", "pause"]);
foreach (var (state, operation) in new[] { ("playing", "pause"), ("paused", "play"), ("stopped", ""), ("unknown", "") })
{
    var observation = request with { State = state };
    var frame = await AdapterClient.InvokeAsync(new(vlc, vlcGrant, observation));
    Check("VLC " + state, frame.Capabilities.SequenceEqual(operation == "" ? ["observe"] : new[] { "observe", operation }));
    if (operation != "")
    {
        var intent = observation with { Command = new(operation) };
        Check("VLC " + operation, (await AdapterClient.InvokeAsync(new(vlc, vlcGrant, intent))).Command == intent.Command);
    }
}
Console.WriteLine("VLC digest " + vlcGrant.Digest);
if (args is ["--export-vlc", var path]) File.WriteAllBytes(path, Protocol.Encode(vlc));
Console.WriteLine($"{passed} checks passed");
