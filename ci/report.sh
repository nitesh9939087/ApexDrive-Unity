#!/bin/bash
# Sends pictures, films, sounds and logs of a run to the branch ci-out.
rm -rf /tmp/report; cp -r ci-out /tmp/report; cd /tmp/report || exit 0
(cd "$GITHUB_WORKSPACE" && find Assets Packages ProjectSettings -name '*.meta' -o -path 'Assets/*.asset' -o -path 'Assets/ApexDrive/Made/*' -o -name '*.unity' -o -path 'ProjectSettings/*' -o -name packages-lock.json | grep -v '/$' | tar czf /tmp/report/project.tar.gz -T - 2>/dev/null) || true
if ls *.wav > /dev/null 2>&1 || [ -d film ]; then command -v ffmpeg > /dev/null || sudo apt-get install -y -q ffmpeg > /dev/null 2>&1; fi
for f in *.wav; do [ -f "$f" ] && ffmpeg -loglevel error -y -i "$f" -b:a 160k "${f%.wav}.mp3" && rm -f "$f"; done
[ -d film ] && for k in $(ls film | grep jpg | cut -d- -f1 | sort -u); do r=15; [ -f film/$k.fps ] && r=$(cat film/$k.fps); ffmpeg -loglevel error -y -framerate $r -i film/$k-%04d.jpg -pix_fmt yuv420p -crf 24 film-$k.mp4; done; rm -rf film
for f in *.log; do gzip -9 -f "$f"; done
git init -q -b ci-out . && git add -A
git -c user.name=ci -c user.email=ci@users.noreply.github.com commit -q -m "Run $GITHUB_RUN_ID for $GITHUB_SHA"
git push -q -f "https://x-access-token:$TOKEN@github.com/$GITHUB_REPOSITORY" ci-out
