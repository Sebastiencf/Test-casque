#!/usr/bin/env python3
"""Pose le chedi en ruine (chedi_1.fbx) a la place du chedi greybox de la clairiere.

- aplanit legerement le relief sous le socle du chedi (Sol/sol.bytes) avec un raccord doux ;
- retire du plan (decor_layout.json) l'herbe et les bananiers trop proches du socle.
Usage : python place_chedi.py <layout> <sol.bytes> <layout_out> <sol_out>
La position (CX, CZ, SOL_Y) doit rester identique a NangTaniChediSetup.cs.
"""
import json, math, struct, sys
import numpy as np

LAYOUT, SOL, LAYOUT_OUT, SOL_OUT = sys.argv[1:5]

CX, CZ = 43.0, 2.0     # centre du chedi (monde Unity), meme position que le greybox
SOL_Y = 0.0             # hauteur du sol aplani (= hauteur de pose du chedi)
BLEND = 3.0             # raccord du relief (m)
FOOT = 2.75             # rayon du socle (carre 5.2m + marge) dans lequel on degage le decor

# ---------------- relief ----------------
raw = bytearray(open(SOL, 'rb').read())
cx, cz, cells, ratio = struct.unpack_from('<4i', raw, 4)
x0, z0, step, water = struct.unpack_from('<4f', raw, 20)
nx, nz = cx * cells + 1, cz * cells + 1
off = 36 + cx * cz
H = np.frombuffer(bytes(raw), dtype='<f4', count=nx * nz, offset=off).reshape(nz, nx).copy()
H0 = H.copy()
changed = 0
for iz in range(nz):
    z = z0 + iz * step
    if abs(z - CZ) > 10: continue
    for ix in range(nx):
        x = x0 + ix * step
        if abs(x - CX) > 10: continue
        d = math.hypot(x - CX, z - CZ) - FOOT
        if d >= BLEND: continue
        t = 1 - max(d, 0) / BLEND; w = t * t * (3 - 2 * t)
        H[iz, ix] = H0[iz, ix] * (1 - w) + SOL_Y * w; changed += 1
raw[off:off + nx * nz * 4] = H.astype('<f4').tobytes()
open(SOL_OUT, 'wb').write(bytes(raw))

# ---------------- plan du decor ----------------
layout = json.load(open(LAYOUT))
removed = {}; kept = []
for i in layout['items']:
    d = math.hypot(i['x'] - CX, i['z'] - CZ)
    gone = d < FOOT + 0.4
    if gone: removed[i['model']] = removed.get(i['model'], 0) + 1
    else: kept.append(i)
layout['items'] = kept
json.dump(layout, open(LAYOUT_OUT, 'w'), separators=(',', ':'))

print('relief modifie :', changed, 'points')
print('decor retire :', removed)
