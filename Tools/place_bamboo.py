#!/usr/bin/env python3
"""Pose les bambous dans decor_layout.json (Nang Tani) -- version 2 : dans le champ de vision du joueur.

Le joueur est assis : il ne voit le decor que depuis deux points (banc du village et tronc de la clairiere).
Les bambous sont donc places a 4-15 m de ces deux points, la ou on les voit vraiment :
  - jamais devant un element de l'histoire (arbre sacre et son fond, bananier de la feuille, trajet de Ram,
    point de la voix, sieges, trajet de l'esprit, temple, chedi) ;
  - ligne de vue degagee : les bananiers qui les masquent depuis les yeux du joueur sont retires ;
    une maison qui masque = emplacement refuse.
Les piles de bambous coupes (basses) sont posees tout pres (3,5-8 m) et l'herbe / les plantes au sol
de leur emprise sont retirees pour qu'elles restent lisibles.

Entrees : decor_layout.json (version SANS bambous de preference), Sol/sol.bytes, Sol/sol_plantes.json
Sortie  : decor_layout.json et sol_plantes.json mis a jour (les anciens bambous sont retires : relancable).
Usage   : python place_bamboo.py <layout_in> <sol.bytes> <sol_plantes_in> <layout_out> <sol_plantes_out> [plan.png]
"""
import json, math, random, struct, sys
import numpy as np

LAYOUT_IN, SOL, PLANTES_IN, LAYOUT_OUT, PLANTES_OUT = sys.argv[1:6]
PLOT = sys.argv[6] if len(sys.argv) > 6 else None

GROVES = ['bamboo_patch_1', 'bamboo_patch_2', 'Bamboo_patch_3']
SOLO = 'Bamboo_solo_1'
PILE = 'Bamboo_stack_1'
BAMBOO_MODELS = set(GROVES + [SOLO, PILE, 'bamboo_patch_4'])
SEED = 20261201

RADIUS = {'bamboo_patch_1': 2.6, 'bamboo_patch_2': 2.6, 'Bamboo_patch_3': 3.0, SOLO: 1.2, PILE: 1.6}
CLEAR = {'bamboo_patch_1': 2.6, 'bamboo_patch_2': 2.8, 'Bamboo_patch_3': 3.0, SOLO: 1.3, PILE: 2.0}

# points de vue : (nom, x, z, groves, solos, piles, distance mini/maxi bosquets, distance maxi piles)
VIEWS = [
    ('village',   0.0, 0.0, 5, 4, 2, 7.0, 15.0, 8.0),
    ('clairiere', 60.0, 0.0, 3, 2, 1, 6.5, 14.0, 7.0),   # brouillard plus epais a la clairiere
]
EYE = 1.15

layout = json.load(open(LAYOUT_IN))
layout['items'] = [i for i in layout['items'] if i['model'] not in BAMBOO_MODELS]
houses = layout['houses']
items = layout['items']
plants_file = json.load(open(PLANTES_IN))
paddy = plants_file['paddy']

# ---------------- relief ----------------
raw = open(SOL, 'rb').read()
cx, cz, cells, ratio = struct.unpack_from('<4i', raw, 4)
x0, z0, step, water = struct.unpack_from('<4f', raw, 20)
nx, nz = cx * cells + 1, cz * cells + 1
H = np.frombuffer(raw, dtype='<f4', count=nx * nz, offset=36 + cx * cz).reshape(nz, nx)

def ground(x, z):
    gx = min(max((x - x0) / step, 0), nx - 1.001); gz = min(max((z - z0) / step, 0), nz - 1.001)
    ix, iz = int(gx), int(gz); u, v = gx - ix, gz - iz
    a, b, c, d = H[iz, ix], H[iz, ix + 1], H[iz + 1, ix], H[iz + 1, ix + 1]
    return float(a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v)

def terrain_ok(x, z, r, max_range):
    pts = [(x, z)] + [(x + r * math.cos(a), z + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    hs = [ground(px, pz) for px, pz in pts]
    if min(hs) < water + 0.10: return False
    return max(hs) - min(hs) <= max_range

def terrain_los(ex, ez, bx, bz):
    """le relief ne cache pas le pied du bambou (a 1 m du sol)"""
    e = ground(ex, ez) + EYE; t = ground(bx, bz) + 1.0
    for k in range(1, 20):
        f = k / 20; x, z = ex + (bx - ex) * f, ez + (bz - ez) * f
        if ground(x, z) > e + (t - e) * f: return False
    return True

# ---------------- ce qu'il ne faut jamais masquer ----------------
C = 60.0
def seg(a, b, n, r):
    return [(a[0] + (b[0] - a[0]) * k / (n - 1), a[1] + (b[1] - a[1]) * k / (n - 1), r) for k in range(n)]
STORY = {
    'village': [(0, 7.5, 2.8),                                   # arbre sacre
                (7.0, 5.6, 2.0), (6.55, 5.25, 1.2),              # bananier de la feuille
                (-1.2, 0.1, 0.8), (1.2, 0.1, 0.8),               # Ming, Ram sur le banc
                (-1.0, 5.2, 0.9), (1.4, 5.2, 0.9),               # epilogue
                (13, -8, 1.8),                                   # voix hors champ (on tourne la tete)
                ] + seg((6.2, 4.8), (22, 3.2), 8, 1.0),           # trajet de Ram
    'clairiere': [(C + 0.9, 2.8, 1.0), (C - 1.2, 0.1, 0.8), (C + 0.95, 4.5, 1.0),   # Ram, Ming, offrandes
                  (C - 8.5, 11, 5.5), (C - 17, 2, 3.5)]                          # temple, chedi
                 + seg((C + 6, 16), (C + 1.1, 5.8), 7, 1.2),                        # trajet de l'esprit
}
# emprises physiques a laisser libres (x, z, rayon)
KEEP_OUT = [(0, 0, 3.0), (0, 7.5, 4.0), (7.0, 5.6, 3.0), (22, 3.2, 3.0), (13, -8, 2.5),
            (C, 0, 3.5), (C + 1, 4, 3.0), (C - 8.5, 11, 7.5), (C - 17, 2, 5.0), (-6.3, -1.8, 2.2)]
def in_path(x, z, r):   # chemin du village vers la clairiere
    return -3 - r <= x <= 36 + r and abs(z - 3.2) < 2.2 + r

def physically_free(x, z, r):
    if abs(x) < 4.5 + r and 8 < z < 32: return False   # fond de l'arbre sacre degage
    for kx, kz, kr in KEEP_OUT:
        if math.hypot(x - kx, z - kz) < kr + r: return False
    if in_path(x, z, r): return False
    if paddy[0] - 2 - r < x < paddy[1] + 2 + r and paddy[2] - 2 - r < z < paddy[3] + 2 + r: return False
    for h in houses:
        if math.hypot(x - h['x'], z - h['z']) < 4.2 * h['scale'] + r: return False
    return True

def ang(dx, dz): return math.degrees(math.atan2(dx, dz))   # 0 = +z (regard du joueur), + = a droite
def angdiff(a, b): return abs((a - b + 180) % 360 - 180)

def hides_story(view, ex, ez, x, z, r):
    dB = math.hypot(x - ex, z - ez); aB = ang(x - ex, z - ez); wB = math.degrees(math.asin(min(r / dB, 1)))
    for tx, tz, tr in STORY[view]:
        dT = math.hypot(tx - ex, tz - ez)
        if dT < 0.3 or dB > dT + tr: continue      # bambou derriere la cible : il ne la cache pas
        wT = math.degrees(math.asin(min(tr / dT, 1)))
        if angdiff(aB, ang(tx - ex, tz - ez)) < wB + wT + 3: return True
    return False

# ---------------- occultants ----------------
TREE_R = {'Big-Banana-Tree-1': 2.1, 'medium-banana-tree-1': 1.4, 'Medium-Tree-Trunk-Roots': 0.9,
          'Medium-Banana-Tree-Trunk': 0.45, 'Tree-Stick-Long-Thick': 0.35}
LOW = ('Grass', 'Rock', 'Stick-Small', 'Fallen', 'FireCamp')
def occ_radius(i):
    return TREE_R.get(i['model'], 0.0) * i['scale']

def blockers(ex, ez, x, z, r):
    """arbres (indices) qui coupent les lignes de vue vers le bambou, ou None si une maison le cache"""
    dx, dz = x - ex, z - ez; d = math.hypot(dx, dz); ux, uz = dx / d, dz / d; px, pz = -uz, ux
    rays = []
    for o in (-0.4, 0.0, 0.4):
        tx, tz = x + px * r * o, z + pz * r * o
        rays.append((tx, tz))
    hit = set()
    for (tx, tz) in rays:
        rx, rz = tx - ex, tz - ez; L = math.hypot(rx, rz); rx, rz = rx / L, rz / L
        for h in houses:
            hx, hz = h['x'] - ex, h['z'] - ez; t = hx * rx + hz * rz
            if 0.5 < t < L and abs(hx * rz - hz * rx) < 3.4 * h['scale']: return None
        for k, i in enumerate(items):
            ro = occ_radius(i)
            if ro <= 0: continue
            ix, iz = i['x'] - ex, i['z'] - ez; t = ix * rx + iz * rz
            if 0.3 < t < L - r * 0.6 and abs(ix * rz - iz * rx) < ro: hit.add(k)
    return hit

HARD = ('Rock', 'FireCamp')
def clear_of_hard(x, z, r):
    return all(math.hypot(i['x'] - x, i['z'] - z) >= r * 0.6 + 0.7 for i in items if any(t in i['model'] for t in HARD))

placed = []        # (model, x, z, yaw, scale, view)
to_remove = set()  # indices d'items
def sep_ok(x, z, r, gap=1.2):
    return all(math.hypot(x - p[1], z - p[2]) >= r + RADIUS[p[0]] + gap for p in placed)

rng = random.Random(SEED)

def best_spot(view, ex, ez, model, dmin, dmax, dpref, min_ang_sep, max_remove, slope, near=None, amax=140):
    r = RADIUS[model]; cands = []
    for _ in range(6000):
        a = rng.uniform(-amax, amax); d = rng.uniform(dmin, dmax)
        x, z = ex + d * math.sin(math.radians(a)), ez + d * math.cos(math.radians(a))
        if not physically_free(x, z, r): continue
        if hides_story(view, ex, ez, x, z, r): continue
        if not terrain_ok(x, z, r, slope) or not clear_of_hard(x, z, r) or not sep_ok(x, z, r): continue
        if any(p[5] == view and (p[0] in GROVES) == (model in GROVES) and angdiff(ang(p[1] - ex, p[2] - ez), a) < min_ang_sep for p in placed): continue
        if near is not None and math.hypot(x - near[0], z - near[1]) > near[2]: continue
        if not terrain_los(ex, ez, x, z): continue
        b = blockers(ex, ez, x, z, r)
        if b is None: continue
        b = b - to_remove
        if len(b) > max_remove: continue
        # on prefere : peu d'arbres a retirer, distance proche de dpref, devant plutot que derriere
        score = len(b) * 1.0 + abs(d - dpref) * 0.12 + max(0, abs(a) - 60) * 0.045 + rng.random() * 0.3
        cands.append((score, x, z, b))
    if not cands: return None
    cands.sort(key=lambda c: c[0])
    return cands[0]

report = {}
for view, ex, ez, ng, ns, npl, dmin, dmax, pmax in VIEWS:
    kinds = [GROVES[k % 3] for k in range(ng)]; rng.shuffle(kinds)
    order = [(PILE, 3.5, pmax, 5.0, 25, 2, 0.35, None) for _ in range(npl)]
    if view == 'village':   # la voix hors champ sort d'un bosquet : on tourne la tete et on le decouvre
        order.append(('Bamboo_patch_3', 14, 22, 17.5, 0, 6, 1.0, (16.8, -10.6, 2.5)))
        kinds.remove('Bamboo_patch_3') if 'Bamboo_patch_3' in kinds else kinds.pop()
    order += [(m, dmin, dmax, (dmin + dmax) / 2, 24, 3, 0.9, None) for m in kinds]
    order += [(SOLO, 4.5, dmax - 2, 7.5, 14, 2, 0.6, None) for _ in range(ns)]
    for m, a, b, pref, sep, maxr, slope, near in order:
        res = best_spot(view, ex, ez, m, a, b, pref, sep, maxr, slope, near, 125)
        if res is None:
            res = best_spot(view, ex, ez, m, a, b + 3, pref, sep * 0.6, maxr + 2, slope + 0.2, near, 150)
        if res is None:
            print('  pas de place pour', m, 'a', view); continue
        _, x, z, blk = res
        to_remove |= blk
        placed.append((m, x, z, rng.uniform(0, 360), rng.uniform(0.95, 1.12) if m != PILE else rng.uniform(0.95, 1.08), view))

# ---------------- deblaiement de l'emprise ----------------
def tree_like(m): return m in TREE_R or 'anana' in m or 'Trunk' in m or 'Stick' in m or 'Fallen' in m
for k, i in enumerate(items):
    for m, x, z, *_ in placed:
        dd = math.hypot(i['x'] - x, i['z'] - z)
        if tree_like(i['model']) and dd < CLEAR[m] + 0.8: to_remove.add(k)
        if 'Grass' in i['model'] and m in (PILE, SOLO) and dd < CLEAR[m] + 0.4: to_remove.add(k)

removed = {}
for k in to_remove: removed[items[k]['model']] = removed.get(items[k]['model'], 0) + 1
layout['items'] = [i for k, i in enumerate(items) if k not in to_remove]
for m, x, z, yaw, s, v in placed:
    layout['items'].append({'model': m, 'x': round(x, 3), 'y': 0.0, 'z': round(z, 3), 'yaw': round(yaw, 1), 'scale': round(s, 3),
                            'tilt': 0.0, 'lite': False, 'shadow': False})
json.dump(layout, open(LAYOUT_OUT, 'w'), separators=(',', ':'))

# plantes au sol (cartes) : retirees sous les piles et les bambous seuls
n0 = len(plants_file['plants'])
def plant_keep(p):
    if p['t'] == 4: return True
    for m, x, z, *_ in placed:
        if m in (PILE, SOLO) and math.hypot(p['x'] - x, p['z'] - z) < CLEAR[m]: return False
    return True
plants_file['plants'] = [p for p in plants_file['plants'] if plant_keep(p)]
json.dump(plants_file, open(PLANTES_OUT, 'w'), separators=(',', ':'))

counts = {}
for m, *_ in placed: counts[m] = counts.get(m, 0) + 1
print('poses :', counts)
print('retires :', removed, '| plantes au sol retirees :', n0 - len(plants_file['plants']))
for m, x, z, yaw, s, v in placed:
    ex, ez = (0.0, 0.0) if v == 'village' else (C, 0.0)
    print('  %-9s %-15s x=%6.1f z=%6.1f  dist=%4.1f m  cap=%5.0f deg' % (v, m, x, z, math.hypot(x - ex, z - ez), ang(x - ex, z - ez)))

if PLOT:
    import matplotlib; matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    fig, axs = plt.subplots(1, 2, figsize=(16, 8))
    kept = layout['items']
    for ax, (view, ex, ez, *_), in zip(axs, VIEWS):
        for i in kept:
            ro = occ_radius(i)
            if ro > 0: ax.add_patch(plt.Circle((i['x'], i['z']), ro, color='#3a7d2c', alpha=0.35))
            elif 'Grass' in i['model']: ax.plot(i['x'], i['z'], '.', color='#9c9', ms=3)
            elif 'Rock' in i['model'] or 'Fire' in i['model']: ax.plot(i['x'], i['z'], 's', color='gray', ms=4)
        for k in to_remove:
            i = items[k]; ax.plot(i['x'], i['z'], 'x', color='red', ms=7)
        for h in houses: ax.add_patch(plt.Circle((h['x'], h['z']), 3.4 * h['scale'], color='k', alpha=0.5))
        for tx, tz, tr in STORY[view]: ax.add_patch(plt.Circle((tx, tz), tr, fill=False, ec='orange', lw=1.2))
        sty = {GROVES[0]: '#d4a017', GROVES[1]: '#c0392b', GROVES[2]: '#8e44ad', SOLO: '#000000', PILE: '#ff00ff'}
        for m, x, z, yaw, s, v in placed:
            ax.add_patch(plt.Circle((x, z), RADIUS[m], color=sty[m], alpha=0.8))
            ax.plot([ex, x], [ez, z], color=sty[m], lw=0.6, alpha=0.6)
        ax.plot(ex, ez, 'b^', ms=12)
        ax.set_xlim(ex - 20, ex + 20); ax.set_ylim(ez - 16, ez + 22); ax.set_aspect('equal'); ax.grid(alpha=.3)
        ax.set_title('%s : joueur (triangle bleu) regarde vers le haut (+z)' % view)
    fig.suptitle('Bambous v2 - jaune/rouge/violet = bosquets, noir = solo, rose = pile, x rouge = bananier retire, orange = histoire')
    fig.savefig(PLOT, dpi=75, bbox_inches='tight')
