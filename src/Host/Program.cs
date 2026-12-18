using UmbralBridge.AdapterSdk;
using Wasmtime;

try
{
    var input = await AdapterClient.ReadBoundedAsync(Console.OpenStandardInput(), Protocol.MaxEnvelope, default);
    var (package, grant, request) = Protocol.Decode<Invocation>(input);
    Protocol.Authorize(package, grant, request);
    var frame = Protocol.Encode(request);
    if (frame.Length > Protocol.MaxFrame) return 2;
    using var config = new Config().WithFuelConsumption(true).WithWasmThreads(false);
    using var engine = new Engine(config);
    using var module = Module.FromBytes(engine, "adapter", package.Wasm);
    if (module.Imports.Count != 0) return 2;
    using var store = new Store(engine);
    store.SetLimits(4 * 1024 * 1024, 256, 1, 1, 1);
    store.Fuel = 2_000_000;
    using var linker = new Linker(engine);
    var instance = linker.Instantiate(store, module);
    var memory = instance.GetMemory("memory") ?? throw new InvalidDataException();
    var invoke = instance.GetFunction<int, int>("ub_v1") ?? throw new InvalidDataException();
    frame.CopyTo(memory.GetSpan(0, frame.Length));
    var length = invoke(frame.Length);
    if (length is <= 0 or > Protocol.MaxFrame) return 2;
    var reply = Protocol.Decode<Response>(memory.GetSpan(Protocol.MaxFrame, length));
    var output = Protocol.Encode(Protocol.Validate(package, grant, request, reply));
    if (output.Length > Protocol.MaxFrame) return 2;
    Console.OpenStandardOutput().Write(output);
    return 0;
}
catch (Exception)
{
    // No module-supplied diagnostics, paths or metadata cross this boundary.
    return 2;
}
