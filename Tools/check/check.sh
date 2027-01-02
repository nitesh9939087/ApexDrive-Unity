#!/usr/bin/env bash
# Do all scripts compile? Without Unity, in a few seconds: bash Tools/check/check.sh
# Says only what is wrong, and ends with 1 if something is. How it works stands in check.csproj; what it knows of Unity stands in stubs/.
set -u; here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; root="$(cd "$here/../.." && pwd)"; from=$EPOCHREALTIME
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_CLI_UI_LANGUAGE=en MSBUILDDISABLENODEREUSE=1
# Two at once in one and the same folder wait for each other; every worktree has its own obj and bin. The compiler stays alive in the background for a while and must not keep the lock.
mkdir -p "$here/obj"; exec 9> "$here/obj/lock"; flock 9; say="$(dotnet msbuild "$here/check.csproj" -m:1 -v:q -nologo -clp:NoSummary 2>&1 9>&-)"; good=$?; took=$(( (${EPOCHREALTIME/./} - ${from/./}) / 100000 )); took="$((took / 10)).$((took % 10)) s"
if [ $good -eq 0 ]; then echo "no errors, $took" >&2; exit 0; fi
# One line for each error, though the same file is compiled as the APK, as the APK for the emulator and as the editor.
bad="$(printf '%s\n' "$say" | grep -E 'error( [A-Z]+[0-9]+)? ?:' | grep -vE 'error MSB(3073|4181)' | sed -E 's/ \[[^][]*proj[^][]*\]$//; s/^[[:space:]]+//' | sed "s|$root/||g" | sort -u | sort -s -t'(' -k1,1 -k2,2V)"; [ -n "$bad" ] || bad="$say"
printf '%s\n' "$bad"; echo "$(printf '%s\n' "$bad" | grep -c .) errors, $took" >&2; exit 1
