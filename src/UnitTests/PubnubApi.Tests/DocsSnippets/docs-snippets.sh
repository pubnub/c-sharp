#!/usr/bin/env bash
# Runs the C# docs snippet tests. See README.md in this folder.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$SCRIPT_DIR/PubnubApi.DocsSnippets.Tests.csproj"
GROUPS_FILE="$SCRIPT_DIR/groups.json"
LOCK_DIR="${TMPDIR:-/tmp}/pubnub-csharp-docs-snippets-live.lock"
LIVE_NAMESPACE="PubnubApi.DocsSnippets.Live"

DOTNET="${DOTNET:-dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

# Converts a path for a native tool (dotnet, Python, git). Under Git Bash on Windows, cygpath -w gives the Windows form.
# Elsewhere the path is returned unchanged.
to_native_path() {
    if command -v cygpath >/dev/null 2>&1; then
        cygpath -w "$1"
    else
        printf '%s\n' "$1"
    fi
}

# Sets PYTHON to python3 when it runs, else python. Exits with a message when neither is Python 3.
PYTHON=""
find_python() {
    local candidate
    for candidate in python3 python; do
        if "$candidate" -c 'import sys; sys.exit(0 if sys.version_info[0] >= 3 else 1)' >/dev/null 2>&1; then
            PYTHON="$candidate"
            return 0
        fi
    done
    echo "Python 3 is needed to read groups.json. Install it and put python3 or python on PATH." >&2
    exit 1
}

GROUP_CLASSES_PY='
import json, sys
path, group = sys.argv[1], sys.argv[2]
with open(path, encoding="utf-8") as handle:
    groups = json.load(handle).get("groups", [])
matches = [item for item in groups if item.get("name") == group]
if not matches:
    sys.exit("unknown group: " + group)
classes = matches[0].get("classes", [])
if not classes:
    sys.exit("group has no test classes: " + group)
print("\n".join(classes))
'

usage() {
    cat <<'EOF'
Usage: docs-snippets.sh <command>

  build                          Build the docs snippet tests
  offline                        Run the offline tests (no keys needed)
  manifest                       Regenerate coverage.json from the scan (offline, writes the file)
  smoke                          Run the recorder smoke tests (live, open keyset)
  run [group] [--filter <expr>]  Run live tests, one run at a time on this machine
  janitor                        Run the janitor tests (live)
  preflight                      Run the preflight tests (live)
  docs-check <docs repo> [--ref <git ref>] [--report-only]
                                 Check the C# embeds of a docs checkout (no keys needed)
EOF
}

# Prints the age of a path in seconds. Tries GNU stat (Linux), then BSD stat (macOS).
path_age() {
    local mtime
    mtime="$(stat -c %Y "$1" 2>/dev/null || stat -f %m "$1" 2>/dev/null || true)"
    case "$mtime" in
        ''|*[!0-9]*) return 1 ;;
    esac
    echo $(( $(date +%s) - mtime ))
}

# Removes the lock only when pid still names this process.
release_lock() {
    if [ "$(cat "$LOCK_DIR/pid" 2>/dev/null || true)" = "$$" ]; then
        rm -rf "$LOCK_DIR"
    fi
}

# Takes the machine-wide lock. The trap releases it on exit.
# A lock dir is stale only when its pid file names a process that is not running.
# A lock dir without a pid file is held, unless it is over 60 seconds old.
acquire_lock() {
    if ! mkdir "$LOCK_DIR" 2>/dev/null; then
        local holder="" age="" reason
        if [ -f "$LOCK_DIR/pid" ]; then
            holder="$(cat "$LOCK_DIR/pid" 2>/dev/null || true)"
        fi
        if [ -n "$holder" ]; then
            if kill -0 "$holder" 2>/dev/null; then
                echo "another live run holds the lock (pid $holder)" >&2
                exit 2
            fi
            reason="pid $holder is not running"
        else
            age="$(path_age "$LOCK_DIR" || true)"
            if [ -z "$age" ] || [ "$age" -lt 60 ]; then
                echo "another live run holds the lock (no pid written yet)" >&2
                exit 2
            fi
            reason="no pid written after ${age} seconds"
        fi
        echo "removing stale lock ($reason)" >&2
        rm -rf "$LOCK_DIR"
        mkdir "$LOCK_DIR" || { echo "could not take the lock $LOCK_DIR" >&2; exit 2; }
    fi
    local pid_tmp
    pid_tmp="$(mktemp "$LOCK_DIR/pid.XXXXXX")"
    echo "$$" > "$pid_tmp"
    mv -f "$pid_tmp" "$LOCK_DIR/pid"
    trap release_lock EXIT
    trap 'exit 130' INT TERM HUP
}

cmd_build() {
    "$DOTNET" build "$(to_native_path "$PROJECT")"
}

# Runs the built tests with one filter. Sets TEST_EXIT and TEST_NO_MATCH.
run_tests() {
    local filter="$1" log
    log="$(mktemp)"
    set +e
    "$DOTNET" test "$(to_native_path "$PROJECT")" --no-build --filter "$filter" --logger "console;verbosity=normal" 2>&1 | tee "$log"
    TEST_EXIT=${PIPESTATUS[0]}
    set -e
    TEST_NO_MATCH=0
    if grep -q "No test matches" "$log"; then
        TEST_NO_MATCH=1
    fi
    rm -f "$log"
}

cmd_offline() {
    cmd_build
    run_tests "FullyQualifiedName~PubnubApi.DocsSnippets.Offline"
    if [ "$TEST_NO_MATCH" = 1 ]; then
        echo "offline: no offline tests matched the filter" >&2
        exit 1
    fi
    exit "$TEST_EXIT"
}

# Regenerates coverage.json. The manifest test writes the file when LIVE_MANIFEST_WRITE is 1.
cmd_manifest() {
    cmd_build
    export LIVE_MANIFEST_WRITE=1
    run_tests "FullyQualifiedName~PubnubApi.DocsSnippets.Offline.ManifestTests"
    unset LIVE_MANIFEST_WRITE
    if [ "$TEST_NO_MATCH" = 1 ]; then
        echo "manifest: no manifest tests matched"
        exit 1
    fi
    exit "$TEST_EXIT"
}

cmd_smoke() {
    acquire_lock
    cmd_build
    run_tests "FullyQualifiedName~PubnubApi.DocsSnippets.Maintenance.RecorderSmokeTests"
    exit "$TEST_EXIT"
}

cmd_run() {
    local group="" filter="" group_filter="" classes cls final_filter
    while [ "$#" -gt 0 ]; do
        case "$1" in
            --filter)
                [ "$#" -ge 2 ] || { echo "--filter needs an expression" >&2; exit 1; }
                filter="$2"
                shift 2
                ;;
            --filter=*)
                filter="${1#--filter=}"
                shift
                ;;
            -*)
                echo "unknown option: $1" >&2
                usage >&2
                exit 1
                ;;
            *)
                [ -z "$group" ] || { echo "only one group can be given" >&2; exit 1; }
                group="$1"
                shift
                ;;
        esac
    done

    unset LIVE_GROUP LIVE_FILTER
    if [ -n "$group" ]; then
        find_python
        classes="$("$PYTHON" -I -c "$GROUP_CLASSES_PY" "$(to_native_path "$GROUPS_FILE")" "$group")" || exit 1
        # Windows Python writes CRLF, and a trailing CR would end up in the filter.
        classes="${classes//$'\r'/}"
        while IFS= read -r cls; do
            [ -n "$cls" ] || continue
            group_filter="${group_filter:+$group_filter|}FullyQualifiedName~$cls"
        done <<< "$classes"
        group_filter="($group_filter)"
        export LIVE_GROUP="$group"
    fi
    if [ -n "$filter" ]; then
        export LIVE_FILTER=1
    fi

    if [ -n "$group" ] && [ -n "$filter" ]; then
        final_filter="$group_filter&($filter)"
    elif [ -n "$group" ]; then
        final_filter="$group_filter"
    elif [ -n "$filter" ]; then
        final_filter="$filter"
    else
        final_filter="FullyQualifiedName~$LIVE_NAMESPACE"
    fi

    acquire_lock
    cmd_build
    run_tests "$final_filter"
    exit "$TEST_EXIT"
}

# Runs one maintenance test class. A missing class means the class is not written yet.
cmd_maintenance() {
    local class="$1" label="$2"
    acquire_lock
    cmd_build
    run_tests "FullyQualifiedName~PubnubApi.DocsSnippets.Maintenance.$class"
    if [ "$TEST_NO_MATCH" = 1 ]; then
        echo "$label: no tests matched the filter for $class" >&2
        exit 1
    fi
    exit "$TEST_EXIT"
}

# Checks the C# embeds of a docs checkout. With --ref, the two docs paths come from that git ref in a temp folder.
DOCS_CHECK_TMP=""
cmd_docs_check() {
    local docs="" ref="" report_only=0 root
    while [ "$#" -gt 0 ]; do
        case "$1" in
            --ref)
                [ "$#" -ge 2 ] || { echo "--ref needs a git ref" >&2; exit 1; }
                ref="$2"
                shift 2
                ;;
            --ref=*)
                ref="${1#--ref=}"
                shift
                ;;
            --report-only)
                report_only=1
                shift
                ;;
            -*)
                echo "unknown option: $1" >&2
                usage >&2
                exit 1
                ;;
            *)
                [ -z "$docs" ] || { echo "only one docs repo can be given" >&2; exit 1; }
                docs="$1"
                shift
                ;;
        esac
    done
    [ -n "$docs" ] || { echo "docs-check needs the docs repo folder" >&2; usage >&2; exit 1; }

    if [ -n "$ref" ]; then
        DOCS_CHECK_TMP="$(mktemp -d)"
        trap 'rm -rf "$DOCS_CHECK_TMP"' EXIT
        git -C "$(to_native_path "$docs")" archive "$ref" docs | tar -x -C "$DOCS_CHECK_TMP"
        root="$DOCS_CHECK_TMP"
    else
        root="$docs"
    fi

    cmd_build
    export DOCS_CHECK_ROOT="$(to_native_path "$root")"
    if [ "$report_only" = 1 ]; then
        export DOCS_CHECK_REPORT_ONLY=1
    else
        export DOCS_CHECK_REPORT_ONLY=0
    fi
    run_tests "FullyQualifiedName~PubnubApi.DocsSnippets.DocsCheck"
    if [ "$TEST_NO_MATCH" = 1 ]; then
        echo "0 docs check tests"
        exit 1
    fi
    exit "$TEST_EXIT"
}

case "${1:-}" in
    build)
        cmd_build
        ;;
    offline)
        cmd_offline
        ;;
    manifest)
        cmd_manifest
        ;;
    smoke)
        cmd_smoke
        ;;
    run)
        shift
        cmd_run "$@"
        ;;
    janitor)
        cmd_maintenance JanitorTests janitor
        ;;
    preflight)
        cmd_maintenance PreflightTests preflight
        ;;
    docs-check)
        shift
        cmd_docs_check "$@"
        ;;
    -h|--help|help)
        usage
        ;;
    *)
        usage >&2
        exit 1
        ;;
esac
