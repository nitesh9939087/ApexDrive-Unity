# Lays the models, prefabs, materials and the scene into the Unity project, without the pictures.
import os, re, shutil, sys
src, dst = sys.argv[1:]
for d, ds, fs in os.walk(src):
    if '.git' in ds: ds.remove('.git')
    to = os.path.join(dst, os.path.relpath(d, src)); os.makedirs(to, exist_ok=True)
    for f in fs:
        if re.search(r'\.(png|jpg)(\.meta)?$', f, re.I): continue
        p = os.path.join(d, f)
        if f.endswith('.fbx.meta'):
            t = open(p, encoding='utf8').read(); t = t.replace('isReadable: 0', 'isReadable: 1'); t = re.sub(r'meshCompression: [123]', 'meshCompression: 0', t)
            open(os.path.join(to, f), 'w', encoding='utf8').write(t)
        else: shutil.copyfile(p, os.path.join(to, f))
