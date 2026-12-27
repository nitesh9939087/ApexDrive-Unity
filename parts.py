# Packs what Unity wrote into gz files of less than 90 MB.
import gzip, os, sys
src, out = sys.argv[1:]
for f in sorted(os.listdir(src)) if os.path.isdir(src) else []:
    b = gzip.compress(open(os.path.join(src, f), 'rb').read(), 6)
    n = 90_000_000
    for i in range(0, len(b), n): open(os.path.join(out, f + '.gz' + (f'.{i // n}' if len(b) > n else '')), 'wb').write(b[i:i + n])
    print(f, len(b))
