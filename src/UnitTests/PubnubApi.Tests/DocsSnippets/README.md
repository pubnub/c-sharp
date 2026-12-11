# C# docs snippets as live tests

This folder holds the tests that run the code samples of the PubNub C# documentation against real PubNub keysets.
The docs embed code from this repository by URL, so a sample that breaks here breaks the docs.

The folder is its own project, `PubnubApi.DocsSnippets.Tests.csproj`, which targets net8.0. The project is not in
`src/Pubnub.sln`, so a solution restore, build or IDE "Run all tests" never starts the live tests. `docs-snippets.sh`
drives the project. The parent project `PubnubApi.Tests` (net6.0) excludes this folder, so the parent project's tests,
framework and count are unaffected.

## Prerequisites

- .NET 8 SDK or newer as `dotnet` on `PATH`. The tests run on the Microsoft.NETCore.App 8.0 runtime, which the .NET 8 SDK
  installs. A newer SDK alone does not include it. To use another `dotnet` binary, set `DOTNET` to its path.
- Python 3 for reading `groups.json` in the `run` command.

On Windows the script runs in Git Bash, with a native .NET 8 `dotnet` and Python 3 on `PATH` (as `python3` or `python`).
The script converts the paths it passes to those tools with `cygpath -w`. `.gitattributes` keeps this folder's files LF,
because the docs fetch the LF blobs and the raw string fixtures must keep LF.
- The live keys in the repository root file `.env.local` (mode 600, never committed).

## Keys

Copy `.env.example` to `.env.local` at the repository root and fill in the values. The C# code reads the file at run
time. The script never reads or prints it. Process environment variables with the same names win over the file.
`LIVE_ENV_FILE` points the tests at another file.

The names are `CSHARP_PUBLISH_KEY`, `CSHARP_SUBSCRIBE_KEY`, `CSHARP_PAM_*`, `CSHARP_DS_*`, `PUBNUB_ADMIN_API_KEY` and the
three `DOCS_SNIPPETS_CSHARP_*_KEYSET_ID` names. Roles are `open` (no Access Manager), `pam` (Access Manager with the
secret key) and `datasync` (DataSync and Access Manager with the secret key).

## Commands

Run everything from the repository root or from this folder.

| Command | What it does | Keys |
| --- | --- | --- |
| `docs-snippets.sh build` | Builds the project | No |
| `docs-snippets.sh offline` | Runs the offline tests (`PubnubApi.DocsSnippets.Offline`) | No |
| `docs-snippets.sh smoke` | Runs the recorder smoke tests, one live round trip on the open keyset | Open role |
| `docs-snippets.sh run [group] [--filter <expr>]` | Runs the live tests of a group from `groups.json`, a filter expression, or everything | Per role |
| `docs-snippets.sh janitor` | Runs the janitor tests | Per role |
| `docs-snippets.sh preflight` | Runs the preflight tests | Per role |

`run` and the maintenance commands take a lock at `${TMPDIR:-/tmp}/pubnub-csharp-docs-snippets-live.lock`. A second live run
stops with exit code 2 and names the pid that holds the lock.

## Layout

- `Support/`: keys (`Env`), redaction, the recording HTTP service, clients, cleanups and console capture.
- `Live/`: the root setup fixture and the base class of the live tests.
- `Maintenance/`: the janitor, the preflight and the recorder smoke tests. The janitor and preflight are described below.
- `Offline/`: the offline tests.
- `groups.json`: the groups of live test classes, data only.
- `Fixtures/`: data files the offline tests read.

## Support helpers

The helpers in `Support/` keep the tests short and their failures readable. Every timeout names the wait and the
redacted state the test saw.

- `Wait`: `Eventually` and `Settled` poll a probe. A probe returns a value and an `accept` predicate decides whether it is
  the expected one. The waits never take NUnit assertions as their check, because a failed assertion inside a callback is
  recorded on the test even when it is caught. Assert on the returned value. `SleepToProveAbsence` only proves that
  something did not arrive.
- `Watch`: subscribes and records every event with its arrival time. The `Next*` waits complete with the first matching
  event, recorded or later. Start the watch before the action that produces the events, and call `Stop` at the end.
  `Stop` unsubscribes and makes the watch inert, so later events are ignored. It never removes the listener, because
  `src/Api/PubnubApi/EventEngine/Common/EventEmitter.cs:536` iterates the live listener list while `RemoveListener`
  changes it. The client is destroyed in teardown.
- `Statuses`: `Expect` registers a status listener when it is called, so call it before a sample subscribes by itself.
  `Connected` waits for a connected, subscription changed or reconnected status that covers the given channels and groups.
- `Resources`: the fixed names the tests use, as data. The janitor cleans them and lint rule R1 requires them.
- `Retry`: `Transient` is for setup and cleanup only. Never use it for sample code, for a call whose failure a test asserts,
  or for a non-idempotent create. Creates with a run-unique id go through `CreateWithRunUniqueId`.
- `Unique`: 14 character run-unique suffixes for channels, users and other objects a test creates.
- `Assertions`: shared checks for statuses, timetokens, recorded requests and console error lines.
- `DebugOutputListener`: collects the lines the SDK writes through `System.Diagnostics.Trace`, which `ConsoleCapture` cannot
  see. `Attach` starts it and `Dispose` removes it. The lines are the SDK's log wording, so pin only what a test needs.

## Rules

- Region texts are published text. Never change a region in a test to make it pass without approval.
- One live run at a time on this machine. Never run a live test outside the script.
- Never print, copy or commit a key. Assertion messages name the check, never a value.

## Lint, manifest and groups

The lint and the groups check run offline as part of `docs-snippets.sh offline`. They read the files under `Live/`
and never run a sample. The scanner is line based, so it reads the marker, braces and call shapes it sees and
nothing more.

### Lint rules

- M1: a marker is exactly `// snippet.<id>` alone on its line, and the id uses only `[a-zA-Z0-9_-]`.
- M2: every start has one end, no start sits inside an open region, and no end lacks a start.
- M3: every hide has a show, and every show has a hide.
- M4: an id appears once in each file.
- M5: a region has at least one visible line that is not blank.
- M6: the visible text holds no test-only code (`Assert.`, `Wait.`, `DocsClients`, `WaitFor(` and similar).
- M7: a region with a `catch` has a `.WaitFor(` call after its end marker in the same method. Exception regions are exempt (see below).
- M8: a hidden block holds 1 to 3 lines.
- H1: a region is in a `[Test]` method, or it is the `using` region, or a lint comment follows it, or its id is listed in
  `snippet-exceptions.json` for its file (see below).
- H2: a live region has an assertion after its end marker in the same method.
- H3: no `return` sits at the depth of a region's start, so no return skips the assertions.
- H4: no `[Ignore`, `[Explicit`, `Assert.Ignore`, `Assert.Inconclusive`, `Assume.That` or `Assert.Pass` under this folder.
- H5: a whole-file sample (a file with markers and no test method) is named by the class of some test method.
- H6: no region sits inside an open `Retry.` or `Wait.Eventually` or `Wait.Settled` call.
- W1 (warning): a test method is named the PascalCase of the first region it holds, so `publish_basic_usage` gives `PublishBasicUsage`.
  The comparison ignores case, so `add_datasync_listener` matches `AddDataSyncListener`.
- R1: a string literal that is an argument of `.Channel(`, `.Channels(`, `.ChannelGroup(`, `.ChannelGroups(`, `.Uuid(`, `.Uuids(`,
  `.PushToken(`, `.DeviceId(`, `.Id(`, or of the entity factories `Channel(`, `ChannelGroup(`, `ChannelMetadata(` and
  `UserMetadata(`, in the visible text of a region, must be written in `Support/Resources.cs`.

### Escape comments

- `// lint: used-by <MethodName>` right after `// snippet.end` of a class member or file-scope region names the
  `[Test]` method in the same file that runs it. H2 then looks at that method's body.
- `// lint: compile-only <reason>` right after `// snippet.end` marks a region that is compiled but not run. The reason
  is required.
- `// lint: no-request <reason>` right after `// snippet.end` says the region sends no request, for example a local
  check that throws. A catch in such a region needs no `.WaitFor(` (rule M7), and the test asserts the catch's output
  and the state the region left instead. The reason is required.
- A region listed in `snippet-exceptions.json` needs no lint comment. Its file is the `path` of the entry, its id is in
  `ids`, and an empty `ids` list covers the whole file. Its mode in `coverage.json` is `exception`. Use the list only for
  text that is published but is not code, such as a JSON example in a `#if false` block.
  The one other use is a whole-file sample (a byte-identical copy of a published file, with no test method of its own).
  Its regions sit in the sample's own methods, so the list also covers them under rule H1, and rule M7 does not apply to
  them, because the test that names the sample's class (rule H5) runs them. The `getting-started` sample is the case.

### Self-test

`Offline/LintTests.cs` writes one defective file per rule into a temporary folder, checks that each rule reports
on the right line, and checks that a clean example and the brace tracker cases pass. The test output lists the
rule ids it proved.

### Manifest

`coverage.json` lists each region with its class, test method, group, role and mode, and each whole-file sample with
the test that names it. Regenerate it after any marker change:

```bash
src/UnitTests/PubnubApi.Tests/DocsSnippets/docs-snippets.sh manifest
```

`ManifestIsCurrent` fails with "coverage.json is stale" when the committed file differs from the scan. The role of a
region is the first `Role.Open`, `Role.Pam` or `Role.DataSync` in its test method, then in its class, else `open`.
A mode of `exception` comes from `snippet-exceptions.json`, where an empty `ids` list covers the whole file.

### Groups rules

- Each test class under `Live/` is in exactly one group of `groups.json`.
- Each class in `groups.json` exists.
- A class uses only the roles its group lists.
- When `.github/workflows/live-integration.yml` exists, the choices of its `group` input are the group names and `all`.
  Until that file exists, the test prints a note and skips this part.

## Resources, the janitor and preflight

`Support/Resources.cs` lists every fixed name the live tests touch: channels, file channels, channel groups, user ids,
push devices and DataSync ids. It is data only. The janitor cleans exactly these names and never lists objects to find
more. Add a name to it in the same change that adds the test that uses it. Rule R1 enforces this for channel, group and
user literals in a region.

Run-unique names from `Unique` cannot be listed. The per-test cleanup removes them, and the janitor never touches them.

`Maintenance/Janitor.cs` runs before and after a live run, and alone with `docs-snippets.sh janitor`. On each role with
keys it removes the history, files, channel groups, memberships, members and metadata of the listed names, makes the
listed users leave presence, removes the push registrations of the listed device tokens, and removes the DataSync
objects by listed id. On pam and datasync it first revokes the application level grant. It then waits until a client
without a token is refused on those keysets. Every call is made on every pass, and a 404 is not a failure, so a second
pass makes the same calls. Each role prints one line with its `calls`, `removed` and `failures` counts.

`Maintenance/Preflight.cs` runs with `docs-snippets.sh preflight`. When the admin key and the keyset id of a role are
set, it reads the keyset and its config through the Admin API and checks the features that role's tests use, without
changing anything. It always runs the live probes. Each probe prints `ok <feature>` or `FAILED <feature>: <reason>`,
and a failed run lists every failed feature in one message.

## Equivalence and docs check

These checks need no keys. They prove that the published text of each docs sample is what the sample files
contain, and that every C# embed in the docs is covered by a test.

### What each check proves

| Check | Test class | What it proves |
| --- | --- | --- |
| Extractor | `Offline/ExtractorFixtureTests` | `Support/SnippetExtractor.cs` returns the stored `expected`, `resolved` and `missingIds` of all 77 fixtures in `Fixtures/extractor-fixtures.json`. Those values come from the docs' TypeScript `extractSnippets` and `resolveSnippet` (`src/helper/codeSnippetFetcher.ts`, unchanged since `3c69203dc`). |
| Remove | `Offline/RemoveFixtureTests` | `ApplyRemove` gives the stored text for the 16 cases in `Fixtures/remove-fixtures.json`. The first case is the whole-file sample with the remove list of its tag. The expected values come from the docs' own `resolveSnippet` (lines 180 to 189, which hold the `remove` loop) on `origin/master` `cad06133d`, run with `tsx`. |
| Equivalence | `Offline/EquivalenceTests` | Each golden in `Fixtures/goldens.json` equals the text the extractor extracts from its new location, byte for byte. It also covers the whole-file golden after the tag's `remove` patterns. A new location is an entry in `repoint.json`. |
| Docs check | `DocsCheck/DocsCheckTests`, `Offline/DocsCheckRepointTests` | Every `<EmbeddedCode>` tag in `docs/sdks/c-sharp.md` and `docs/sdks/c-sharp/**/*.md(x)` whose url points at `pubnub/c-sharp` is covered: its file and id exist, the extractor finds the id with the tag's `remove` and `prefixes`, and `coverage.json` lists it as `live`, `compile-only` or `exception`. The file and id are the ones `repoint.json` gives the embed, or its own when there is no entry, so a repointed embed does not need its old file. Every ref must be `refs/heads/master`. |

The equivalence check reads the new files from the repository working tree and refuses CRLF, because the docs fetch
LF bytes. A difference message names the first differing line and shows both lines, with spaces as `·` and tabs as `→`.

### Files

`Fixtures/goldens.json` holds `snippets`, one entry per (path, id): `{ "path", "id", "found", "text" }`. It also holds
`wholeFiles`: `{ "path", "remove", "text" }`.

`repoint.json` sits in this folder and starts empty: `{ "entries": [], "wholeFiles": [] }`. An id entry is:

```json
{ "oldPath": "src/PubnubApi.Snippets/<Area>/<File>.cs", "oldId": "<id>",
  "newPath": "src/UnitTests/PubnubApi.Tests/DocsSnippets/Live/<Area>/<File>DocsTests.cs", "newId": "<id>",
  "approved": null }
```

A whole-file entry is `{ "oldPath", "newPath", "remove": [...], "approved": null }` in `wholeFiles`. When a docs text
changes on purpose, set `approved` to `{ "date": "YYYY-MM-DD", "note": "...", "text": "<the approved new text>" }`.
The approved text then replaces the golden for that entry.

`Fixtures/extractor-fixtures.json` is `{ "source", "cases": [ { "name", "text", "ids", "prefixes", "expected", "resolved",
"missingIds" } ] }`. `Fixtures/remove-fixtures.json` is `{ "source": { "docsCommit", ... }, "cases": [ { "name", "text",
"remove", "expected" } ] }`, where `remove` is a string or an array of strings, as the docs accept.

The fixtures and goldens were generated outside this repository by a small TypeScript script that imports the
docs' `codeSnippetFetcher.ts` unchanged. The script is not in this repository.

### Commands

```sh
src/UnitTests/PubnubApi.Tests/DocsSnippets/docs-snippets.sh offline
LIVE_EQUIVALENCE_STRICT=1 src/UnitTests/PubnubApi.Tests/DocsSnippets/docs-snippets.sh offline
src/UnitTests/PubnubApi.Tests/DocsSnippets/docs-snippets.sh docs-check <docs repo> --ref origin/master
src/UnitTests/PubnubApi.Tests/DocsSnippets/docs-snippets.sh docs-check <docs repo> --ref origin/master --report-only
```

`offline` runs every offline test, the equivalence tests included. Without `LIVE_EQUIVALENCE_STRICT=1` a golden that
has no new location is only counted (`not yet ported: <n> ids`). With `LIVE_EQUIVALENCE_STRICT=1` it fails and lists
those goldens.

`docs-check` needs a docs checkout. With `--ref`, the script reads `docs/sdks/c-sharp.md` and `docs/sdks/c-sharp` from
that git ref into a temporary folder, which it removes on exit. Without `--ref`, it reads the folder itself. The check
fails on any `NOT COVERED` or `REF` line. `--report-only` (or `DOCS_CHECK_REPORT_ONLY=1`) prints the same report and
does not fail. The test reads `DOCS_CHECK_ROOT`, which the script sets.
