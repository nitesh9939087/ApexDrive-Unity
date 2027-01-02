#!/usr/bin/env bash
# The tests of Server/Tests without NuGet: bash Tools/check/tests.sh [-v] [-l] [-1] [part of a name ...]
# "tests.sh Life" runs what has "life" in Class.Method, no name runs everything. -v: what the good ones say too; -l: only the names; -1: one class after the other. Ends with 1 if one fails.
set -u; here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; root="$(cd "$here/../.." && pwd)"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_CLI_UI_LANGUAGE=en MSBUILDDISABLENODEREUSE=1
mkdir -p "$here/obj"; exec 9> "$here/obj/lock-tests"; flock 9
if ! say="$(dotnet msbuild "$here/tests.csproj" -m:1 -v:q -nologo -clp:NoSummary 2>&1 9>&-)"; then bad="$(printf '%s\n' "$say" | grep -E 'error' | sed -E 's/ \[[^][]*proj[^][]*\]$//; s/^[[:space:]]+//' | sed "s|$root/||g" | sort -u)"; printf '%s\n' "${bad:-$say}"; exit 1; fi
# From a copy, so that somebody can compile while this runs. It has to lie in the repository: the tests look for Assets above themselves.
run="$here/bin/run/$$"; mkdir -p "$run"; trap 'rm -rf "${run:?}"' EXIT; cp "$here"/bin/tests/* "$run/"; flock -u 9; exec 9>&-
dotnet "$run/apex-tests.dll" "$@" | sed -u "s|$root/||g"; exit "${PIPESTATUS[0]}"
