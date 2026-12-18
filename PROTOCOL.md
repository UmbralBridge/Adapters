# Adapter protocol v1 (experimental)

## Consent and trust

A package contains the [manifest](examples/manifest.json) and raw WebAssembly bytes. The trusted caller supplies an independent grant containing the uppercase SHA-256 digest computed by Protocol.Fingerprint and a subset of capabilities. The digest covers the SDK serialization of the parsed manifest and module bytes, including capability order. Reapproval is required after a change. A digest detects changes to approved content. It cannot authenticate a publisher or protect a grant database from other processes running as the user. Never grant automatically from the manifest.

The desktop app must generate a short opaque session ID per playback, scoped to its authenticated connection and the approved adapter. Never expose player handles, account IDs, credentials or titles. Invalidate IDs on lock, disconnect or disappearance. Group selection stays in Companion. Invoke adapters individually with the same selected target, even when the foreground changes.

## Messages

A trusted client writes a single JSON Invocation to the host's standard input and closes the stream. It contains package (manifest and base64 wasm), grant and request. Only the request crosses into the module. Example request:

```json
{"protocol":1,"session":"source-1","state":"playing","kind":"video","command":{"action":"pause","value":null}}
```

The response echoes the session, protocol and exact command, and declares supported capabilities. Example response:

```json
{"protocol":1,"session":"source-1","state":"playing","kind":"video","command":{"action":"pause","value":null},"capabilities":["observe","play","pause"]}
```

* Use null or omit command for observation. States are playing, paused, stopped and unknown. Kinds are music, video and unknown.
* Every capability list includes observe and contains no duplicates. Pause requires playing and play requires paused. Stop, next and previous also take no value. Volume takes an integer percentage (0–100). Seek takes an absolute integer position in milliseconds (0–86400000).
* Capabilities must be declared in the manifest. The host intersects them with the grant. A command must be both granted and reported. Unknown keys, duplicate keys, changed targets, unexpected commands and invalid values fail closed.
* The host returns one validated response on stdout or exits with code 2 on rejection. The caller must treat any failure as unavailable. Never redirect a failed action to another player. An acknowledgment is not proof of a state change. A trusted player API must independently verify the operation and resulting state.

## Guest ABI

Supply a raw WebAssembly module up to 512 KiB without imports. Export a linear memory called memory with at least one page and a function ub_v1(i32 length) returning i32. Read length bytes of UTF-8 JSON at offset 0. Write up to 32768 bytes of UTF-8 JSON at offset 32768 and return the byte count. No terminator is required. Do not assume object property order. The echo sample copies canonical SDK input only.

The host allows 4 MiB of linear memory, 256 table elements, one memory, one table, one instance and a fuel budget of 2 million units. IPC input is capped at 768 KiB. The SDK uses a three-second worker deadline. A new worker discards module state on every call. These limits do not cap total native memory used during compilation or provide an OS sandbox. The host executable, engine and SDK are trusted. Keep the host and its dependencies in a protected installation directory. Never load this runtime in the Windows power service.
