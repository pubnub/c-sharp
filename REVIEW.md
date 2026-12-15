# REVIEW.md

Review instructions for the PubNub C# SDK. The review action provides the general procedure, the severity definitions, the finding format with examples
and the handling of earlier findings; this file only holds what is specific to this repository.

## Scope

- Apply `AGENTS.md`. Before reviewing a changed area, read the rule listed for it in the "Where to find more" table in `AGENTS.md` (`.cursor/rules/*.mdc`) and apply it, naming the rule in each finding.
- Check new operations against `.claude/skills/add-endpoint/SKILL.md`, features ported from other SDKs against `.claude/skills/port-cross-sdk-feature/SKILL.md`, and project and build changes against `.claude/skills/run-checks/SKILL.md`.
- Paths in these instructions are relative to the repository root, which is your working directory.
- You can't build or run tests. Check by reading what the `run-checks` scripts check: project links (`Test-LinkedSources.ps1`), `ConfigureAwait(false)` (`Test-ConfigureAwait.ps1`) and critical warnings (`.github/workflows/build-warnings/critical-warnings.json`).
- Every file under `src/Api/PubnubApi` compiles into four assemblies: `net6.0`, `netstandard2.0` (PCL and Unity), `uap10.0` (UWP), and the Unity DLL, which runs under IL2CPP. Judge changes against all of them.
- Trace production changes from the `Pubnub` factory method (or the `DataSync` facade) through `CreateRequestParameter()`, the transport middleware, the parser registered in `JsonDataParse/DeserializeToInternalObjectUtility.cs`, the result model and the tests.
- Search for overrides, call sites, tests, snippets and project-file entries outside the diff.

## Writing findings

Write the way a helpful teammate would in a code review: plain words, say what you noticed and why it matters, then suggest a fix. Explain, don't just assert.

## Review checklist

### Public API and breaking changes

Applies to `Pubnub.cs`, operation classes and their fluent setters, `PNConfiguration`, `Model/Consumer/**`, `Model/Derived/**`, `SubscribeCallback` and `SubscribeCallbackExt`, `Entity/**`, public enums and interfaces, and any other public declaration.

- Trace every fluent setter and parameter of a new or changed operation to the correct path segment, query name, body property or header. None may be dropped, swapped, or sent when the caller didn't set it.
- Breaking changes may be intentional, but must be declared in the PR description and need a major version. Check removed and changed public declarations:
  - API break: removal, renaming or retyping of a public type or member; changed parameter types, order, `ref`/`out` or return type; a parameter added without a default; a public setter made `internal`; a type made `sealed` or a member made non-`virtual`.
  - Interface break: a new member on a customer-implemented interface (`IHttpClientService`, `ITransportMiddleware`, `IPubnubLogger`, `IJsonPluggableLibrary`, `ICryptor`). Add a new interface instead.
  - Callback break: a new `abstract` member on `SubscribeCallback`. New events are `virtual` with an empty body, like `DataSyncEvent`.
  - Enum break: a member inserted or reordered instead of appended, which changes integer values (`PNOperationType`, `PNStatusCategory` and others).
  - Behavior break: a changed default, timeout, retry policy, ordering, error category, callback count, or a validation failure that now throws instead of returning an error status (or the reverse).
  - Historical misspellings (`PreapareTransportRequest`, `PNStatus.AdditonalData`, `PNHereNowResultEx`) are API; renaming them is a break.
- Replaced APIs stay as working `[Obsolete("Use X instead.")]` forwarders.
- Report one `high` finding for all undeclared breaks. Anchor it to the most significant one, name the others, and prefer a compatibility-preserving `[Obsolete]` forwarder.
- Result models expose public getters with `internal set`. Helpers stay `internal`; there is no `InternalsVisibleTo`, so widening visibility needs a consumer use case, not a test.
- New public members have XML doc comments; the Unity build warns about each missing one (CS1591).

### Operations, requests and parsing

Rule: `.cursor/rules/endpoints.mdc`. Applies to `EndPoint/**`, `Transport/**`, `JsonDataParse/**`, `Model/**`, `PubnubCoreBase.cs` and `Enum/PNOperationType.cs`.

- `ExecuteAsync()` returns an error `PNStatus` for invalid input. New code throws only for a missing callback in `Execute(callback)`.
- `Execute(callback)` wraps `ExecuteAsync()` with `ContinueWith`, checks `t.IsFaulted` before reading `t.Result`, and calls the callback exactly once on every path. The legacy `ProcessResponseCallbacks` path only fires for types in `PubnubCoreBase.ResponseToUserCallback`, so a new operation that relies on it never calls back.
- Path segments are raw strings that the middleware encodes; encoding them again double-encodes. Query values are encoded with `UriUtil.EncodeUriComponent(...)`. User `QueryParam` entries never overwrite SDK keys. Numbers use `CultureInfo.InvariantCulture`.
- Request bodies are serialized with the configured `IJsonPluggableLibrary` and set a `Content-Type` header. Operations that must not send `auth` are in `excludedAuthOperationTypes` in `Transport/Middleware.cs`.
- A new `PNOperationType` member is appended last, and the operation has an `internal Retry()` with a matching case in the `PNStatus.Retry()` switch.
- A new result type has a parser registered in `DeserializeToInternalObjectUtility.cs`; an unregistered type silently produces a `null` result. A miss is `major`. New parsers look top-level properties up by name, not by position (`listObject[1]`).
- Error responses go through `GetStatusIfError()`, and transport errors keep their status code and category (`PNStatusCodeHelper`, `PNStatusCategoryHelper`). Report translations that lose the server's error message.
- `HttpClientService` and other `IHttpClientService` code never throw; failures go into `TransportResponse.Error`.
- Data Sync operations follow the `XxxParameters` + `XxxOperation` pairs and the `DataSync.cs` facade (`.cursor/rules/data-sync.mdc`). The swapped operation type names (`PNDataSyncUpdate*` for PUT, `PNDataSyncPatch*` for PATCH) are intentional; new operations follow them.

### Subscribe, presence and listeners

Rule: `.cursor/rules/subscribe-and-presence.mdc`.

- A subscribe or presence behavior change covers both implementations: the event engine (`EnableEventEngine = true`, the default) and the legacy `SubscribeManager` path, unless the PR explains why only one applies.
- `State.Transition(...)` stays pure: no I/O, timers or shared state. Side effects belong in invocations and effect handlers.
- A new event type touches the `EventEmitter` switch, `JsonDataParse/EventDeserializer.cs`, a `virtual` method on `SubscribeCallback`, a `SubscribeCallbackExt` constructor overload, the legacy `Announce` path, and the entity events on `Subscription`, `SubscriptionSet` and `SubscribeCapable`. Each one missing is `major`.
- Listener exceptions stay caught and logged so they can't stop the subscribe loop.
- Retries never retry a 403, and `RetryConfiguration = null` keeps disabling them.

### Async and threading

Rule: `.cursor/rules/async-and-threading.mdc`. Applies to library code under `src/Api/`; tests and snippets are exempt.

- Every `await` ends with `.ConfigureAwait(false)`, including `return await`, `await Task.Delay(...)` and awaits on the SDK's own methods. A miss is `major`: callers on Unity, UWP, WinForms or classic ASP.NET threads can deadlock.
- No `.Result`, `.Wait()` or `GetAwaiter().GetResult()` on tasks, and no new `async void` methods.
- No fire-and-forget calls that CS4014 doesn't catch, such as `_ = SomethingAsync()` or an unobserved `Task.Run`, unless exceptions are observed and logged.
- No `Task.Run` or `Task.Factory.StartNew` around I/O; the transport is already asynchronous.
- State touched by callbacks, listeners and user calls is protected by a lock or a concurrent collection that covers the whole invariant. Report a check-then-act split across lock scopes, and user callbacks invoked under a lock.
- New static state in `PubnubCoreBase` or elsewhere is keyed by `InstanceId`, because several `Pubnub` instances can share a process.

### Platforms and Unity

Rules: `.cursor/rules/projects-and-builds.mdc` and `.cursor/rules/unity-dll.mdc`.

- APIs missing from .NET Standard 2.0 (`Convert.FromHexString`, `HttpVersionPolicy`, `System.Security.Cryptography.AesGcm`, `System.Text.Json` and others) are guarded with `#if NET6_0_OR_GREATER || NET60` and have a fallback. `NET60` alone is defined only by the Unity project, so the `Pubnub` and PCL `net6.0` builds would silently take the fallback.
- No code for the dead `NETSTANDARD10`, `NETSTANDARD11` or `NET35` to `NET48` branches.
- The Unity DLL runs under IL2CPP. Report `dynamic`, `Reflection.Emit`, `Expression.Compile()`, generic types or methods built at runtime through reflection, and other runtime code generation; these compile everywhere and fail only on device.
- Keep the IL2CPP workarounds in `NewtonsoftJsonDotNet.cs`.

### Build and release integrity

CI does not catch these.

- Every added, renamed or deleted file under `src/Api/PubnubApi` needs a matching `<Compile Include="..\PubnubApi\..." Link="..." />` change in `src/Api/PubnubApiPCL/PubnubApiPCL.csproj`, `src/Api/PubnubApiUWP/PubnubApiUWP.csproj` and `src/Api/PubnubApiUnity/PubnubApiUnity.csproj`. A file whose types nothing else uses compiles without the link but is missing from that package. A miss is `major`.
- Every added, renamed or deleted test file under `src/UnitTests/PubnubApi.Tests` needs a matching link in `src/UnitTests/PubnubApiPCL.Tests/PubnubApiPCL.Tests.csproj`, because CI runs only that project. A miss is `major`.
- No new dependency, and no changed version of Newtonsoft.Json or BouncyCastle.Cryptography, without a stated reason. A new dependency must ship with Unity or be merged in `src/Api/PubnubApiUnity/ILRepack.targets`, with its input-count check updated. Newtonsoft.Json stays unmerged.
- Critical warning IDs aren't suppressed (`#pragma warning disable`, `<NoWarn>`) or removed from `critical-warnings.json` without stated agreement.
- Test projects keep `LangVersion 10`, except the docs snippets project (`DocsSnippets/`, net8.0), which uses `LangVersion 12`.
- The release bot owns versions and the changelog. A hand edit is `minor`: `AssemblyVersion`/`AssemblyFileVersion` in `src/Api/PubnubApi/Properties/AssemblyInfo.cs`, `PackageVersion` and `PackageReleaseNotes` in the library `.csproj` files, `version` and `changelog` in `.pubnub.yml`, and `CHANGELOG`.
- No changes to `pubnub.snk`, strong-name signing, `bin/`, `obj/`, `src/packages/` or `.github/.release/`.

### Security and crypto

Rule: `.cursor/rules/crypto.mdc` for `Security/**` and crypto tests.

- Never log publish, subscribe or secret keys, auth keys, tokens, cipher keys, signatures or decrypted payloads. A miss is `critical`. Expensive log messages use the lazy overload, `logger?.Debug(() => $"...")`.
- No real keys or tokens in the diff, including tests, snippets and examples. Tests read keys from `PubnubCommon`, which reads the `PN_*` environment variables.
- The crypto header (`PNED`, version, 4-byte cryptor ID, length, cryptor data) is shared by every PubNub SDK and never changes.
- The default encryptor doesn't change; new formats ship as decryptors first. `AesGcmCryptor` stays decrypt-only.
- IVs and nonces come from a cryptographically secure generator. Authentication failures are reported, never ignored. No partially decrypted data is returned.
- Failures surface as the generic `PNException` messages (`"Decrypt Error"`, `"decryption error"`, `"unknown cryptor error"`), never BouncyCastle or padding details.
- Don't recommend removing `LegacyCryptor` or its static IV; it exists for compatibility. New code doesn't build on the obsolete `PubnubCrypto`/`PubnubCryptoBase`.
- New code paths that create a crypto module from a cipher key reuse `CryptoModule.CreateFromCipherKey(...)` with the cryptor order of the path they belong to, instead of adding another lazy `config.CryptoModule ??= ...` with a different default.
- Request signing keeps its inputs and order, and the secret key is used only for signing.

### Cross-SDK parity

Rule: the `port-cross-sdk-feature` skill.

- Wire formats, query names, body shapes, crypto layouts, signatures and error semantics match the other PubNub SDKs. Report differences the PR doesn't explain.
- Shared test vectors are used as-is. Non-ASCII literals are written as `\u....` escapes, and derived values (hashes, hex) are asserted so that a wrong literal fails.

### Tests

Rule: `.cursor/rules/tests.mdc`.

- A bug fix or behavior change comes with a test that would fail without it, preferably offline: an injected `HttpMessageHandler` (`new Pubnub(config, httpTransportService: new HttpClientService(handler, false))`), WireMock.Net, an event-engine `*StateTransition` test or a crypto vector. A miss is `major`.
- A new operation's tests assert the request (method, path, encoded query, body) and the parsed result, and cover an error response and the `Execute(callback)` path, as in the `add-endpoint` skill.
- Every new event-engine state, event or transition has a transition test case.
- Failure tests assert `Status.Error` and the error information or category, not only a `null` result. Expected values are written inline, not derived from the code under test.
- Offline tests await the operation or a `TaskCompletionSource` instead of waiting on fixed `Task.Delay` or `Thread.Sleep` calls, and don't depend on test order or static state.
- New live tests derive from `TestHarness`, read keys from `PubnubCommon`, and call `Assert.Ignore` when a special keyset's variables are missing.

### Snippets

Rule: `.cursor/rules/snippets.mdc`. The docs samples are live tests in `src/UnitTests/PubnubApi.Tests/DocsSnippets/`, a net8.0 project that `src/Pubnub.sln` does not include. The `Live tests` workflow builds it and runs its offline checks, and runs the live samples against the real keysets, on non-draft pull requests into master from this repository. Check that the samples teach correctly and still run, not only that they compile.

- Preserve `// snippet.<id>` and `// snippet.end` markers and their ids. The docs embed the samples by id and as written, so a change to a region's text is a docs change.
- Each live region sits in a `[Test]` method with an assertion after its end marker. Don't use `[Ignore]`, `[Explicit]`, `Assert.Pass` or `Assume` there.
- Use `"demo"` or placeholder keys, always set a `UserId`, and show idiomatic customer code with only public API. `ConfigureAwait(false)` isn't needed.
- New public API gets a sample in the feature's class under `Live/<Area>/`, modeled on the nearest sample. After a marker change, run `docs-snippets.sh manifest` so `coverage.json` stays current.

### Documentation comments

- Comment claims match the code: parameter names, defaults, `null` and empty-value behavior, which thread callbacks run on, and whether errors are returned or thrown.
- Retries, ordering, persistence and thread safety are promised only when the code establishes them.
- Public comments describe what callers observe, not internal classes.
- Shipped comments, snippets and messages name no unreleased or internal feature, ticket ID or internal URL.
- Wording and punctuation problems in shipped docs are `nitpick`.

## Do not report

- Formatting and style the repository doesn't enforce: tabs or spaces (files differ), block or file-scoped namespaces, `var`, brace placement, line length.
- Taste and vague suggestions: naming preferences, new abstractions, and performance concerns without a concrete hot path. Doc wording is exempt.
- Redesigns outside the PR's scope: `CancellationToken` parameters, nullable reference types, `System.Text.Json`, making `Pubnub` `IDisposable`.
- The existing behaviors listed under "Known quirks" in `AGENTS.md`, the existing `async void` methods and blocking `Sync()` calls listed in `async-and-threading.mdc`, and the two unlinked test files. Do report new code that copies them or makes them worse.
- Missing XML docs and CS1591 on existing members.
- Compile errors and critical warnings that required CI reports: the `Tests` workflow builds PubnubApi, PCL and UWP, the `Live tests` workflow builds the docs snippets, and the `Validations` workflow builds PubnubApi, PCL and Unity and fails on critical warnings on changed lines. Do report the project-link, IL2CPP and runtime problems above, which CI doesn't catch.
- Failures of live tests without keys or network.
- Generated, vendored and out-of-scope paths: `bin/`, `obj/`, `src/packages/`, `.github/.release/`, `src/Examples/`, `src/UnitTests/MockServerPubnubApi*/`, the feature files CI copies into `src/UnitTests/AcceptanceTests/Features/`, and lockfiles.
