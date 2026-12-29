#!/bin/bash
# Signs a finished APK with the release key of Apex Drive: ci/sign.sh IN.apk OUT.apk
#
# The key belongs to the owner of this repository. It is made once, by this script itself, on the machine of GitHub, together with a long
# password that nobody ever types. Both lie in a DRAFT release called "signing-key", which only people who may write to this repository can
# see: never publish it, never delete it. Without this key no new APK installs over an older one. Nothing of it goes into a log, into the
# cache or into an artifact: the build in Unity knows only the test key, and the APK is signed anew here.
set -euo pipefail
in=$1 out=$2 tag=signing-key repo=$GITHUB_REPOSITORY; dir=$(mktemp -d "$RUNNER_TEMP/key.XXXXXX"); tools=$(ls -d "$ANDROID_HOME"/build-tools/*/ | sort -V | tail -1); export KEY_PASS

# The oldest draft with both files, as "id-of-keystore id-of-password". A trouble with the network ends the script here: it must not look like "no key yet".
key() { gh api "repos/$repo/releases?per_page=100" --jq "[.[] | select(.draft and .tag_name == \"$tag\")] | sort_by(.created_at, .id) | map([(.assets[] | select(.name == \"release.keystore\") | .id), (.assets[] | select(.name == \"password.txt\") | .id)]) | map(select(length == 2)) | .[0] // [] | join(\" \")"; }

have=$(key)
if [ -z "$have" ]; then
  echo "There is no release key yet: making it"
  KEY_PASS=$(openssl rand -hex 24); echo "::add-mask::$KEY_PASS"; printf %s "$KEY_PASS" > "$dir/password.txt"
  keytool -genkeypair -keystore "$dir/release.keystore" -storetype PKCS12 -storepass:env KEY_PASS -keypass:env KEY_PASS -alias apex -keyalg RSA -keysize 4096 -sigalg SHA256withRSA -validity 18250 -dname "CN=Apex Drive" 2> /dev/null
  id=$(gh api -X POST "repos/$repo/releases" -f tag_name=$tag -F draft=true -f name="SIGNING KEY. Keep this a draft: never publish or delete it" -f body="The release key of Apex Drive and its password, made by ci/sign.sh. Only people who may write to this repository see a draft. Keep a copy of both files in a safe place: without them no new APK installs over an older one, and whoever has them can sign in the name of this game." --jq .id)
  for f in release.keystore password.txt; do curl -sSf -o /dev/null -X POST -H "Authorization: Bearer $GH_TOKEN" -H "Content-Type: application/octet-stream" --data-binary "@$dir/$f" "https://uploads.github.com/repos/$repo/releases/$id/assets?name=$f"; done
  sleep 3; have=$(key); [ -n "$have" ] || { echo "The new key was not kept"; exit 1; }
fi
read -r store word <<< "$have"
gh api -H "Accept: application/octet-stream" "repos/$repo/releases/assets/$store" > "$dir/k.keystore"; KEY_PASS=$(gh api -H "Accept: application/octet-stream" "repos/$repo/releases/assets/$word"); echo "::add-mask::$KEY_PASS"

"$tools/zipalign" -P 16 -f 4 "$in" "$dir/even.apk"
"$tools/apksigner" sign --ks "$dir/k.keystore" --ks-key-alias apex --ks-pass env:KEY_PASS --key-pass env:KEY_PASS --out "$out" "$dir/even.apk"
"$tools/zipalign" -c -P 16 4 "$out"; print=$("$tools/apksigner" verify --print-certs "$out" | grep -m1 "SHA-256 digest" | grep -o "[0-9a-f]\{64\}"); echo "Signed. SHA-256 of the certificate: $print"; mkdir -p ci-out; echo "$print" > ci-out/release-key.sha256
# The same key as ever? Another one would lock everybody out of the next update.
known=$(dirname "$0")/release-key.sha256; if [ -s "$known" ] && [ "$(tr -d ' \n' < "$known")" != "$print" ]; then echo "This is ANOTHER key than the one in $known"; exit 1; fi
