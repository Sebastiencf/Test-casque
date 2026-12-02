#!/usr/bin/env python3
"""Pose le temple en ruine (Temple_Ruins.fbx) a la clairiere de Nang Tani.

- aplanit le relief sous l'enceinte du temple (Sol/sol.bytes) avec un raccord doux ;
- retire du plan (decor_layout.json) les arbres de l'enceinte, et l'herbe / les rochers sous le batiment et les ruines ;
- retire les plantes au sol (sol_plantes.json) sous le batiment et sous les ruines.
Usage : python place_temple.py <layout> <sol.bytes> <sol_plantes.json> <layout_out> <sol_out> <plantes_out> [plan.png]
La position et l'orientation (CX, CZ, YAW, SOL_Y) doivent rester identiques a NangTaniTempleSetup.cs.
"""
import json, math, struct, sys
import numpy as np

LAYOUT, SOL, PLANTES, LAYOUT_OUT, SOL_OUT, PLANTES_OUT = sys.argv[1:7]
PLOT = sys.argv[7] if len(sys.argv) > 7 else None

CX, CZ, YAW = 46.61, 17.45, 132.5     # centre du temple (monde Unity) et cap : la facade regarde le joueur assis
SOL_Y = 0.15                          # hauteur du sol aplani (= hauteur de pose du temple)
BLEND = 4.0                           # raccord du relief (m)

# Emprises dans le repere du modele Blender (x, y) : batiment, enceinte, et morceaux de ruine (boites).
BUILDING = (-5.2, 5.2, -8.65, 7.5)
PRECINCT = (-8.7, 8.7, -12.0, 10.8)
RUINS = json.load(open(sys.argv[0].replace('place_temple.py', 'temple_shells.json')))

yr = math.radians(YAW)
AX = np.array([math.cos(yr), -math.sin(yr)])     # axe X local Unity (monde x, z)
AZ = np.array([math.sin(yr), math.cos(yr)])      # axe Z local Unity = facade
C = np.array([CX, CZ])
def to_local(x, z):
    """monde -> repere Blender du modele (Unity : x_local = -x_blender, z_local = -y_blender)"""
    d = np.array([x, z]) - C
    return -d.dot(AX), -d.dot(AZ)
def inside(b, box, m=0.0):
    return box[0] - m <= b[0] <= box[1] + m and box[2] - m <= b[1] <= box[3] + m
def box_dist(b, box):
    dx = max(box[0] - b[0], 0, b[0] - box[1]); dy = max(box[2] - b[1], 0, b[1] - box[3])
    return math.hypot(dx, dy)

# ---------------- relief ----------------
raw = bytearray(open(SOL, 'rb').read())
cx, cz, cells, ratio = struct.unpack_from('<4i', raw, 4)
x0, z0, step, water = struct.unpack_from('<4f', raw, 20)
nx, nz = cx * cells + 1, cz * cells + 1
off = 36 + cx * cz
H = np.frombuffer(bytes(raw), dtype='<f4', count=nx * nz, offset=off).reshape(nz, nx).copy()
H0 = H.copy()
zone = (PRECINCT[0] - 0.8, PRECINCT[1] + 0.8, PRECINCT[2] - 0.8, PRECINCT[3] + 0.8)
changed = 0
for iz in range(nz):
    z = z0 + iz * step
    if abs(z - CZ) > 30: continue
    for ix in range(nx):
        x = x0 + ix * step
        if abs(x - CX) > 30: continue
        d = box_dist(to_local(x, z), zone)
        if d >= BLEND: continue
        t = 1 - d / BLEND; w = t * t * (3 - 2 * t)
        H[iz, ix] = H0[iz, ix] * (1 - w) + SOL_Y * w; changed += 1
raw[off:off + nx * nz * 4] = H.astype('<f4').tobytes()
open(SOL_OUT, 'wb').write(bytes(raw))

# ---------------- plan du decor ----------------
layout = json.load(open(LAYOUT))
TREE = ('anana', 'Trunk', 'Stick', 'Fallen')
removed = {}; kept = []
for i in layout['items']:
    b = to_local(i['x'], i['z']); m = i['model']
    if any(t in m for t in TREE): gone = inside(b, PRECINCT, 1.5)
    else: gone = inside(b, BUILDING, 0.4) or any(box_dist(b, r) < 0.45 for r in RUINS)
    if gone: removed[m] = removed.get(m, 0) + 1
    else: kept.append(i)
layout['items'] = kept
json.dump(layout, open(LAYOUT_OUT, 'w'), separators=(',', ':'))

# ---------------- plantes au sol ----------------
plants = json.load(open(PLANTES))
n0 = len(plants['plants'])
def keep_plant(p):
    b = to_local(p['x'], p['z'])
    if p['t'] == 4: return box_dist(b, zone) > BLEND       # plantes d'eau : la mare sous le temple n'existe plus
    if inside(b, BUILDING, 0.3): return False
    return all(box_dist(b, r) > 0.15 for r in RUINS)
plants['plants'] = [p for p in plants['plants'] if keep_plant(p)]
json.dump(plants, open(PLANTES_OUT, 'w'), separators=(',', ':'))

print('relief modifie :', changed, 'points | sol sous le temple avant :',
      round(float(min(H0[iz, ix] for iz in range(nz) for ix in range(nx)
                      if inside(to_local(x0 + ix * step, z0 + iz * step), BUILDING))), 2), '..',
      round(float(max(H0[iz, ix] for iz in range(nz) for ix in range(nx)
                      if inside(to_local(x0 + ix * step, z0 + iz * step), BUILDING))), 2))
print('decor retire :', removed)
print('plantes au sol retirees :', n0 - len(plants['plants']))

if PLOT:
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
    xs = x0 + np.arange(nx) * step; zs = z0 + np.arange(nz) * step
    fig, axs = plt.subplots(1, 2, figsize=(16, 7.5))
    for ax, HH, title in ((axs[0], H0, 'avant'), (axs[1], H, 'apres')):
        mm = ax.contourf(xs, zs, HH, levels=np.arange(-1, 3.01, 0.2), cmap='terrain')
        ax.contour(xs, zs, HH, levels=[water], colors='b')
        for it in (layout['items'] if title == 'apres' else json.load(open(LAYOUT))['items']):
            if 25 < it['x'] < 80 and -15 < it['z'] < 45:
                ax.plot(it['x'], it['z'], '.', color='g' if 'anana' in it['model'] else 'y', ms=3)
        def poly(box):
            pts = [C + AX * (-bx) + AZ * (-by) for bx, by in [(box[0], box[2]), (box[1], box[2]), (box[1], box[3]), (box[0], box[3]), (box[0], box[2])]]
            return np.array(pts)
        for box in [BUILDING, PRECINCT]:
            p = poly(box); ax.plot(p[:, 0], p[:, 1], 'm-')
        for r in RUINS:
            p = poly(r); ax.plot(p[:, 0], p[:, 1], 'r-', lw=0.8)
        st = C + AZ * 8.65
        ax.annotate('facade', st, st + AZ * 3, arrowprops=dict(arrowstyle='<-'))
        for nm, (x, z) in {'joueur': (60, 0), 'Ram': (60.9, 2.8), 'esprit': (66, 16), 'arret': (61.1, 5.8), 'chedi': (43, 2)}.items():
            ax.plot(x, z, 'r^'); ax.text(x + 0.5, z + 0.5, nm, fontsize=8)
        ax.set_xlim(25, 80); ax.set_ylim(-15, 45); ax.set_aspect('equal'); ax.set_title(title); ax.grid(alpha=.3)
    fig.savefig(PLOT, dpi=65, bbox_inches='tight')
