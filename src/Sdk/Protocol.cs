using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UmbralBridge.AdapterSdk;

public sealed record Manifest(int Protocol, string Id, string Version, string[] Capabilities);
public sealed record Package(Manifest Manifest, byte[] Wasm);
public sealed record Grant(string Digest, string[] Capabilities);
public sealed record Command(string Action, int? Value = null);
public sealed record Request(int Protocol, string Session, string State, string Kind, Command? Command = null);
public sealed record Response(int Protocol, string Session, string State, string Kind, string[] Capabilities,
    Command? Command = null);

// Trusted clients supply the grant independently. Never read it from the package.
public static class Protocol
{
    public const int Version = 1;
    public const int MaxModule = 512 * 1024;
    public const int MaxFrame = 32768;
    public const int MaxEnvelope = 768 * 1024;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 8
    };

    public static byte[] Encode<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
    public static T Decode<T>(ReadOnlySpan<byte> bytes) =>
        JsonSerializer.Deserialize<T>(bytes, Options) ?? throw new InvalidDataException();

    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok)
    {
        if (!ok) throw new InvalidDataException("Invalid adapter contract");
    }

    private static bool Identifier(string? s) => s is { Length: > 0 and <= 64 } &&
        s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    private static void CheckSet(string[]? set)
    {
        Require(set is { Length: > 0 and <= 8 } && set.Distinct().Count() == set.Length &&
            set.Contains("observe") && set.All(c => c is "observe" or "play" or "pause" or
                "stop" or "next" or "previous" or "volume" or "seek"));
    }

    public static string Fingerprint(Package package)
    {
        Require(package is { Manifest.Protocol: Version, Wasm.Length: > 0 and <= MaxModule });
        var m = package.Manifest;
        Require(Identifier(m.Id) && Identifier(m.Version));
        CheckSet(m.Capabilities);
        return Convert.ToHexString(SHA256.HashData(Encode(package)));
    }

    public static void Authorize(Package package, Grant grant, Request request)
    {
        Require(grant != null && grant.Digest == Fingerprint(package));
        CheckSet(grant.Capabilities);
        Require(grant.Capabilities.All(package.Manifest.Capabilities.Contains));
        Require(request is { Protocol: Version, State: "playing" or "paused" or "stopped" or "unknown",
            Kind: "video" or "music" or "unknown" } && Identifier(request.Session));
        if (request.Command is not { } cmd) return;
        Require(grant.Capabilities.Contains(cmd.Action));
        Require(cmd.Action switch {
            "volume" => cmd.Value is >= 0 and <= 100,
            "seek" => cmd.Value is >= 0 and <= 86400000,
            "pause" => cmd.Value is null && request.State == "playing",
            "play" => cmd.Value is null && request.State == "paused",
            "stop" or "previous" or "next" => cmd.Value is null,
            _ => false
        });
    }

    public static Response Validate(Package package, Grant grant, Request request, Response response)
    {
        Authorize(package, grant, request);
        Require(response is { Protocol: Version, State: "playing" or "paused" or "stopped" or "unknown",
            Kind: "video" or "music" or "unknown" } && response.Session == request.Session);
        CheckSet(response.Capabilities);
        Require(response.Capabilities.All(package.Manifest.Capabilities.Contains));
        Require(response.Command == request.Command &&
            (response.Command == null || response.Capabilities.Contains(response.Command.Action)));
        return response with { Capabilities = response.Capabilities.Intersect(grant.Capabilities).ToArray() };
    }
}
