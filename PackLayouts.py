"""Rebuild VIT's offline diagrams from CCP Universe.tsv only (Python 3.10+, NumPy)."""
from collections import defaultdict
from dataclasses import dataclass
from math import ceil, dist, sqrt
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent
LY = 946073047258.08


@dataclass(frozen=True)
class System:
    id: int
    name: str
    region: str
    xy: tuple
    xyz: tuple
    gates: tuple
    security: int
    trig: bool


def universe():
    with (ROOT / 'Universe.tsv').open(encoding='utf-8-sig') as source:
        for row in source:
            f = row.rstrip('\n').split('\t')
            if f[4] and f[5]:
                yield System(int(f[0]), f[1], f[3], (int(f[4]), -int(f[5])),
                             tuple(map(int, f[8:11])), tuple(int(k) for k in f[7].split(',') if k),
                             int(f[6]), f[11] == '500026' or f[3] in ('波赫文', 'Pochven'))


def graph(stars):
    ix = {s.id: i for i, s in enumerate(stars)}
    edges = np.zeros((len(stars), len(stars)))
    for i, s in enumerate(stars):
        for gate in s.gates:
            if gate in ix:
                edges[i, ix[gate]] = edges[ix[gate], i] = 1
    return edges


def stress(stars, edges, ports=None, orientation=0):
    # Relax towards shortest gate-hop distances. Disconnected systems keep
    # a weak geographic anchor rather than inventing a gate between them.
    n = len(stars)
    hops = np.where(edges, 1., np.inf)
    np.fill_diagonal(hops, 0.)
    for k in range(n):
        np.minimum(hops, hops[:, k, None] + hops[k], out=hops)
    weight = 1 / np.maximum(1, hops)**2
    np.fill_diagonal(weight, 0.)
    hops[~np.isfinite(hops)] = 0
    seed = np.array([s.xy for s in stars], dtype=float)
    seed = (seed - seed.mean(0)) / np.maximum(1, seed.std(0))
    seed *= max(1, hops.max() / 4)
    if orientation & 1:
        seed = seed[:, ::-1]
    seed = seed * [-1 if orientation & 2 else 1, -1 if orientation & 4 else 1]
    pts = seed.copy()
    strength = np.full((n, 1), .04)
    for i, point in (ports or {}).items():
        seed[i] = np.array(point) * hops.max() * .46
        strength[i] = 1.5
    for _ in range(75):
        delta = pts[:, None, :] - pts
        lengths = np.maximum(1e-6, np.hypot(delta[:, :, 0], delta[:, :, 1]))
        pull = weight * hops / lengths
        target = (weight - pull) @ pts + pts * pull.sum(1)[:, None]
        pts = .25 * pts + .75 * (target + strength * seed) / (weight.sum(1)[:, None] + strength)
    # Rank spreads dense cores over the available rows without changing order.
    return pts.argsort(axis=0, kind='stable').argsort(axis=0, kind='stable') * (2 / (n - 1)) - 1


def place(edges, desired, cells, scale, bands=None, fixed=None, ports=None):
    """Snap to unique seats, then swap seats to shorten gates within each band."""
    n = len(desired)
    seats = cells * scale
    delta = desired[:, None, :] * scale - seats
    cost = np.sum(delta**2, axis=2)
    for i, point in (ports or {}).items():
        cost[i] += 10 * np.sum((seats - np.array(point) * scale)**2, axis=1)
    if bands is not None:
        cost[bands[0][:, None] != bands[1]] = np.inf
    for i, j in (fixed or {}).items():
        if not np.isfinite(cost[i, j]):
            raise ValueError('route anchor outside its distance band')
        cost[:, j] = cost[i, :] = np.inf
        cost[i, j] = 0
    slots = np.full(n, -1)
    free = np.ones(len(cells), dtype=bool)
    for i in np.argsort(-edges.sum(1), kind='stable'):
        j = np.argmin(np.where(free, cost[i], np.inf))
        if not free[j] or not np.isfinite(cost[i, j]):
            raise ValueError('insufficient seats in distance band')
        slots[i], free[j] = j, False
    # Each row scores moving a system into every seat against its neighbours.
    # Correct double-counting of the shared edge when exchanging two neighbours.
    separation = seats[:, None, :] - seats
    length = np.hypot(separation[:, :, 0], separation[:, :, 1])
    if bands is None:
        # Prefer a single grid step, then a diagonal. Leave empty cells for
        # branches instead of filling a rectangle of unrelated neighbours.
        step = np.array([np.diff(np.unique(axis)).min() for axis in seats.T])
        jumps = np.abs(separation / step)
        span = jumps.max(axis=2)
        length = step.mean() * (.82 * np.hypot(jumps[:,:,0], jumps[:,:,1]) +
                                .33 * (span > 1.01) + .14 * jumps.min(axis=2))
    if edges.max() > 1:
        length += .65 * length**2
    elif ports:
        length += .52 * length**2
    rows = np.arange(n)
    for _ in range(8 * n):
        score = .35 * cost + edges @ length[slots]
        score -= score[rows, slots, None]
        change = score[:, slots]
        change = change + change.T + 2 * edges * length[slots][:, slots]
        i, j = divmod(int(change.argmin()), n)
        empty = np.flatnonzero(free)
        if len(empty):
            moves = score[:, empty]
            if moves.min() < min(-1e-8, change[i, j]):
                a, b = divmod(int(moves.argmin()), len(empty))
                free[slots[a]], free[empty[b]] = True, False
                slots[a] = empty[b]
                continue
        if change[i, j] >= -1e-8:
            break
        slots[i], slots[j] = slots[j], slots[i]
    return tidy(cells, slots, free, edges, cost, scale, bool(ports))


def tidy(cells, slots, free, edges, cost, scale, tactical=False, joint=False):
    """Move junctions into gaps to avoid crossings and lines through a third dot."""
    pts = cells * scale
    u, v = np.nonzero(np.triu(edges))
    if not len(u):
        return cells[slots]
    unit = sqrt(4 * scale[0] * scale[1] / len(cells))
    pts = pts / unit

    def cross(a, b):
        return a[..., 0] * b[..., 1] - a[..., 1] * b[..., 0]

    def blocks(p, a, b):
        d, r = b - a, p - a
        return (cross(d, r)**2 < (.155 if joint else .115 if tactical else .075) * (d*d).sum(-1)) & (((p-b)*r).sum(-1) < 0)

    for sweep in range(9 if joint else 6):
        moved = False
        for i in np.argsort(-edges.sum(1), kind='stable'):
            neighbours = np.flatnonzero(edges[i])
            if not len(neighbours):
                continue
            here = slots[i]
            choices = np.flatnonzero(free & np.isfinite(cost[i]) & (((pts-pts[here])**2).sum(1) <= (13 if joint else 6.5)))
            if not len(choices):
                continue
            choices = np.r_[here, choices]
            nodes = pts[slots]
            a = pts[choices, None, None, :]
            b = nodes[neighbours][None, :, None, :]
            others = (u != i) & (v != i)
            c, d = nodes[u[others]], nodes[v[others]]
            crossing = ((cross(b-a, c-a)*cross(b-a, d-a) < -1e-8) &
                        (cross(d-c, a-c)*cross(d-c, b-c) < -1e-8))
            hit = blocks(np.delete(nodes, i, axis=0), a, b).sum((1, 2)) + blocks(a[:,0], c, d).sum(1)
            delta = np.abs((a-b)[:,:,0])
            distance = np.hypot(delta[:,:,0], delta[:,:,1])
            # Preserve physical gate weights through the crossing cleanup too.
            if edges.max() > 1:
                distance = (distance + .45 * np.maximum(distance - 1, 0)**2) * edges[i, neighbours]
            elif tactical:
                distance += .22 * np.maximum(distance - 1.5, 0)**2
            score = (distance + .16 * (delta.min(2) > .01)).sum(1) + .28 * cost[i, choices] / unit
            # A line touching an unrelated dot can look like an extra gate.
            score += (3.5 if joint else 2.2) * crossing.sum((1, 2)) + (5 if sweep < 4 else 16) * hit
            best = int(score.argmin())
            if score[best] < score[0] - 1e-7:
                slots[i] = choices[best]
                free[here], free[slots[i]] = True, False
                moved = True
        if not moved and sweep >= 4:
            break
    return cells[slots]


def diagram(stars, aspect):
    n = len(stars)
    if n == 1:
        return np.zeros((1, 2))
    # A sparse orthogonal lattice makes chains and junctions easy to follow.
    cols = max(2, round(sqrt(n * aspect * 1.04)))
    rows = max(2, ceil(1.62 * n / cols))
    cells = np.array([(x * 2 / (cols - 1) - 1, y * 2 / (rows - 1) - 1)
                      for y in range(rows) for x in range(cols)])
    edges = graph(stars)
    target = stress(stars, edges)
    # View from above New Eden. Keep depth in the gate cost, so a
    # vertical gate isn't mistaken for a short one in the X/-Z plane.
    xyz = np.array([s.xyz for s in stars], float) / LY
    plane = xyz[:, [0, 2]] * [1., -1.]
    span = np.maximum(np.ptp(plane, axis=0), 1e-8)
    projected = 2 * (plane - plane.min(0)) / span - 1
    target = .80 * projected + .20 * target
    lengths = np.linalg.norm(xyz[:, None] - xyz, axis=2)
    if edges.any():
        typical = np.median(lengths[edges > 0])
        edges *= np.clip(typical / np.maximum(lengths, .001), .38, 3.)
    return place(edges, target, cells, [aspect, 1.])


# Grid sizes reserve room for a six-character tag. Boundary targets pair
# actual gate exits across neighbouring cards rather than connecting centres.
# The last number selects the rotation/reflection of the CCP seed, not the map.
PANELS = {
    '静寂谷': (12, 15, 1.25, 0), '特布特': (17, 16, 1.28, 5), '对舞之域': (6, 21, .435, 5),
    '血脉': (8, 18, .58, 4), '维纳尔': (14, 10, 2.11, 0), '特纳': (14, 8, 3.14, 1),
    '德克廉': (17, 7, 3.84, 7), '黑渊': (17, 9, 3.04, 0)}
PORTS = {
    '9OO-LH': (-.95, -1), '0J3L-V': (-.45, -1), 'T-ZWA1': (.45, -1), 'Y5J-EU': (1, -1),
    'MSHD-4': (-.45, -.73), 'WH-JCA': (-.1, -.73), 'QFF-O6': (.6, -.73), '2CG-5V': (1, -.73),
    'Taisy': (-.625, .35), 'Otsasai': (-.625, .55), 'Hakonen': (-1, .2),
    'H-5GUI': (1, .1), '9-GBPD': (1, -.65), '1W-0KS': (1, .9),
    'MR4-MY': (-1, .32), 'L-TOFR': (-1, -.55), 'QP0K-B': (-1, .94),
    'CH9L-K': (1, -1), 'ZIU-EP': (1, -.68), 'T-Q2DD': (1, -.43), 'OJ-A8M': (1, -.19),
    'Q1U-IU': (-1, -1), '2-3Q2G': (-1, -.24), 'ZXA-V6': (-1, .58), 'H1-ESN': (-1, 1),
    'UQ9-3C': (1, .9), 'MA-VDX': (1, .29), '9IPC-E': (-1, .78), '92D-OI': (-1, -.4),
    'EOY-BG': (-.24, 1), 'OE-4HB': (.55, 1), 'B3QP-K': (-.24, -1), '42XJ-N': (.55, -1),
    'CCP-US': (-1, 1), '8S28-3': (-1, -.55), 'E-Z2ZX': (-1, -1),
    'U-INPD': (-1, -.15), 'ROIR-Y': (-1, 1)}


def panel(stars, region):
    cols, rows, aspect, orientation = PANELS[region]
    cells = np.array([(x * 2 / (cols - 1) - 1, y * 2 / (rows - 1) - 1)
                      for y in range(rows) for x in range(cols)
                      if region != '特布特' or x < 4 or y < 3])
    edges = graph(stars)
    ports = {i: PORTS[s.name] for i, s in enumerate(stars) if s.name in PORTS}
    target = stress(stars, edges, ports, orientation)
    return cells, place(edges, target, cells, [aspect, 1.], ports=ports)


# Mirror the cards in Projection.cs. Optimise the complete visible gate mesh
# at the render-test size, but store only panel-local coordinates in the TSV.
CARDS = [
    {'静寂谷': (-.62, -.49, 1.07, 1.49), '特布特': (-1, -.97, 1.45, 1.97), '对舞之域': (.48, -.97, .52, 1.97)},
    {'血脉': (-1, -.97, .73, 1.97), '维纳尔': (-.24, -.11, 1.24, 1.11), '特纳': (-.24, -.97, 1.24, .82)},
    {'德克廉': (-.62, -.97, 1.62, .88), '斐德': (-1, -.97, .35, 1.97), '黑渊': (-.62, -.05, 1.62, 1.05)}]


def clear_gates(points, stars, owners, cards):
    """Allow small offsets only at gates that would pass through a third dot."""
    pixels = np.array([681, 404])
    pts = points * pixels
    original = pts.copy()
    u, v = np.nonzero(np.triu(graph(stars)))
    offsets = np.array([(x, y) for x in range(-18, 19, 3) for y in range(-18, 19, 3)])
    def distances(p, a, b):
        d = b - a
        t = np.clip(((p - a) * d).sum(-1) / (d*d).sum(-1), 0, 1)
        return np.linalg.norm(p - a - t[..., None] * d, axis=-1)
    for _ in range(5):
        gaps = distances(pts, pts[u, None], pts[v, None])
        edges, nodes = np.where((gaps < 15) &
                                (u[:, None] != np.arange(len(pts))) & (v[:, None] != np.arange(len(pts))))
        if not len(nodes):
            break
        for i in dict.fromkeys(np.r_[nodes, u[edges], v[edges]]):
            key = owners[i]
            if key == '斐德':
                continue
            lo, hi = cards[key]
            choices = original[i] + offsets
            keep = ((choices >= lo * pixels - 1e-6) & (choices <= hi * pixels + 1e-6)).all(1)
            if key == '特布特':
                keep &= (choices[:, 0] < -.68 * pixels[0]) | (choices[:, 1] < -.56 * pixels[1])
            choices = choices[keep]
            other = (u != i) & (v != i)
            nearby = np.linalg.norm(choices[:, None] - np.delete(pts, i, axis=0), axis=2)
            choices = choices[nearby.min(1) >= 32]
            if not len(choices):
                continue
            gap = distances(choices[:, None], pts[u[other]], pts[v[other]])
            score = np.maximum(15 - gap, 0).sum(1)
            for j in np.r_[u[v == i], v[u == i]]:
                gap = distances(np.delete(pts, [i, j], axis=0), choices[:, None], pts[j])
                score += np.maximum(15 - gap, 0).sum(1)
            score += .012 * np.linalg.norm(choices - original[i], axis=1)
            pts[i] = choices[score.argmin()]
    return pts / pixels


def cluster(regions, cards):
    stars, owners, screen, seats, slots, bounds = [], [], [], [], [], {}
    for region, (left, top, width, height) in cards.items():
        group = regions[region]
        if region == '斐德':
            cells = pts = fade(group)  # fixed three-lane diagram, no vacancies
        else:
            cells, pts = panel(group, region)
        index = {tuple(p): len(screen) + i for i, p in enumerate(cells)}
        slots.extend(index[tuple(p)] for p in pts)
        stars.extend(group)
        owners.extend([region] * len(group))
        seats.extend([region] * len(cells))
        pad = .035 if region == '对舞之域' else min(.065, width * .18)
        lo = np.array([left + pad, top + .135])
        hi = lo + [width - 2 * pad, height - .225]
        bounds[region] = lo, hi
        screen.extend(lo + (1 + cells) * .5 * (hi - lo))
    screen, slots = np.array(screen), np.array(slots)
    free = np.ones(len(screen), dtype=bool)
    free[slots] = False
    cost = np.sum(((screen[slots, None] - screen) * [681 / 404, 1])**2, axis=2)
    cost[np.array(owners)[:, None] != seats] = np.inf
    points = tidy(screen, slots, free, graph(stars), cost, [681 / 404, 1], tactical=True, joint=True)
    points = clear_gates(points, stars, owners, bounds)
    for region, (lo, hi) in bounds.items():
        local = 2 * (points[np.array(owners) == region] - lo) / (hi - lo) - 1
        local[np.abs(local) < 1e-8] = 0
        yield from records(regions[region], local, region + '\t')


# Approved 4-H diagram E: rectilinear core, curved outer lanes. Keep positions
# by name so repacking the SDE cannot silently restore the old staggered grid.
RING_E = '''
Otela -0.60944454 0.75206473
Ishisomo 0.47660082 0.84254119
Airmia 0.56898278 0.78312361
Sakkikainen 0.47482596 0.71103116
Friggi 0.56364570 0.64290631
Ihakana 0.49207394 0.56069531
Vahunomi 0.40696589 0.62521577
Otitoh 0.64557954 0.56058189
Otomainen 0.56995784 0.48131493
Vattuolen 0.28170016 0.92610422
Onuse 0.38050864 0.89007706
Soshin 0.18343575 0.83509061
Keikaken 0.38094460 0.76544511
Ukkalen 0.31670540 0.67543592
Akkilen 0.28343094 0.80665476
Silen 0.22288251 0.71192653
Hentogaira 0.12676058 0.73515152
Kiainti -0.02024247 0.85476034
Vasala -0.06824653 0.74287173
Walvalin -0.09050000 0.59500000
Otanuomi -0.27150000 0.47600000
Vouskiaho -0.12225629 0.84621416
Otsela 0.02939953 0.74542046
Uchoshi -0.16524679 0.72746787
Mastakomon -0.59854587 0.44526267
Eruka -0.67582183 0.52372689
Ohkunen -0.36200000 0.47600000
Obe -0.45250000 0.35700000
Wirashoda 0.08192543 0.85106593
Osaa -0.66159983 0.34467617
LZ-6SU 0.09050000 0.35700000
MC6O-F 0.27000000 0.43000000
U54-1L 0.00000000 0.35700000
B-588R 0.09050000 0.47600000
NCGR-Q 0.27150000 0.23800000
G-LOIT 0.18100000 0.47600000
HE-V4V 0.18100000 0.35700000
N-HSK0 -0.36200000 0.23800000
05R-7A -0.45250000 0.23800000
7-UH4Z -0.54300000 0.11900000
5ZO-NZ -0.45250000 0.11900000
FS-RFL -0.36200000 0.35700000
Y0-BVN -0.54300000 0.00000000
X97D-W -0.54300000 0.23800000
0-R5TS 0.00000000 0.47600000
H-UCD1 0.00000000 0.59500000
7-K5EL 0.09050000 0.59500000
H-5GUI 0.54300000 0.35700000
FH-TTC 0.83673616 -0.17577715
FMBR-8 0.66193255 -0.34403678
3HX-DL -0.54300000 -0.23800000
UH-9ZG -0.27150000 -0.23800000
NFM-0V -0.36200000 -0.23800000
YXIB-I -0.18100000 -0.23800000
MY-T2P -0.54300000 -0.35700000
FA-DMO -0.45250000 -0.11900000
GEKJ-9 -0.63350000 -0.11900000
Q-R3GP -0.45250000 -0.23800000
N-5QPW -0.36200000 -0.11900000
XV-8JQ -0.45250000 -0.35700000
WBR5-R 0.36000000 0.00000000
4GYV-Q 0.16000000 -0.22000000
4-HWWF 0.00000000 0.00000000
YMJG-4 -0.18000000 0.00000000
8TPX-N 0.16000000 0.22000000
PM-DWE 0.18000000 0.00000000
K8X-6B -0.09050000 -0.23800000
X445-5 -0.09050000 -0.35700000
KRUN-N -0.27150000 -0.11900000
9OO-LH -0.18100000 -0.35700000
V-OJEN -0.45250000 0.00000000
EIDI-N -0.18100000 -0.11900000
P3EN-E -0.18100000 0.47600000
49-0LI -0.36200000 0.11900000
IPAY-2 0.00000000 0.23800000
DAYP-G -0.36000000 0.00000000
IFJ-EL -0.18100000 0.23800000
47L-J4 -0.27150000 0.23800000
Q-L07F -0.09050000 0.23800000
E-D0VZ -0.18100000 0.35700000
6WW-28 -0.27150000 0.35700000
A8A-JN -0.27150000 0.11900000
S-NJBB -0.18100000 0.11900000
T-GCGL 0.54300000 -0.11900000
0MV-4W 0.45250000 -0.11900000
TVN-FM 0.53000000 0.00000000
V-NL3K 0.54300000 -0.23800000
AZBR-2 0.27150000 -0.23800000
Z-8Q65 0.09050000 -0.35700000
0J3L-V 0.00000000 -0.35700000
H-NOU5 0.18100000 0.59500000
KX-2UI 0.36200000 0.35700000
MO-FIF 0.45250000 0.23800000
97-M96 0.36200000 0.23800000
MA-XAP 0.45250000 0.35700000
C-J7CR 0.36200000 0.47600000
Q-EHMJ 0.63350000 0.11900000
XSQ-TF 0.73877214 -0.10359404
H-1EOH 0.70987717 -0.22932596
IR-DYY 0.79915724 -0.30392878
C-DHON 0.93807940 -0.23881173
F-D49D 0.74450125 -0.42040801
MQ-O27 0.85406377 -0.04000103
H-EY0P 0.96232221 -0.10468985
669-IX 0.36200000 0.11900000
0R-F2F 0.63350000 0.00000000
R-P7KL 0.45250000 0.11900000
2DWM-2 0.54300000 0.11900000
XF-PWO 0.36200000 -0.11900000
1N-FJ8 0.54300000 0.23800000
VI2K-J 0.59895580 -0.44471108
ZLZ-1Z 0.59773954 -0.61133661
6Y-WRK 0.44218799 -0.60082093
RVCZ-C 0.67630122 -0.52310770
5T-KM3 0.52469607 -0.53029241
LS9B-9 0.77227248 -0.58362592
1-GBBP 0.45250000 -0.23800000
C-FP70 0.45250000 -0.35700000
T-ZWA1 0.54300000 -0.35700000
ZA0L-U 0.36200000 -0.35700000
G96R-F 0.27150000 -0.35700000
Y-ZXIO 0.18100000 -0.35700000
B-E3KQ 0.51140759 -0.68519141
Y5J-EU 0.41933243 -0.74510758
O-LR1H 0.61008841 -0.75154250
G5ED-Y 0.51976701 -0.81661879
8-TFDX 0.42520825 -0.86961022
E-OGL4 -0.49158885 -0.56112066
J-GAMP -0.71784795 -0.46445594
M-OEE8 -0.63752786 -0.38739414
V0DF-2 -0.65581616 -0.71198958
FY0W-N -0.73687514 -0.62772528
F-RT6Q -0.28096775 -0.92632668
15W-GC -0.36200000 -0.47600000
N-FK87 -0.18278116 -0.83523413
C2X-M5 -0.36200000 -0.35700000
MSHD-4 -0.27150000 -0.47600000
H-W9TY -0.27150000 -0.35700000
PNDN-V -0.22231886 -0.71210275
D7-ZAC -0.09050000 -0.47600000
SH1-6P -0.18100000 -0.47600000
TRKN-L -0.18100000 -0.59500000
O-0ERG -0.09050000 -0.59500000
WH-JCA 0.00000000 -0.47600000
Q-CAB2 0.00000000 -0.59500000
PBD-0G -0.47423156 -0.71142774
L-1HKR -0.31615876 -0.67569197
9GI-FB -0.38032232 -0.76575449
DBT-GB -0.37979290 -0.89038270
W6VP-Y 0.09050000 -0.47600000
IMK-K1 0.09050000 -0.59500000
NJ4X-S 0.18100000 -0.47600000
F-G7BO 0.27150000 -0.47600000
2CG-5V 0.36200000 -0.47600000
QFF-O6 0.35375653 -0.65678940
3A1P-N 0.02393563 -0.96770403
G9D-XW 0.22755778 -0.94087271
Kino -0.69422316 0.67459484
Vaajaita -0.89618102 0.36590106
Autaris -0.93783486 0.23977027
Jan -0.79885384 0.30472535
Korama -0.77173591 0.58433525
Ylandoki -0.83989022 0.48125713
Aakari -0.74409871 0.42112006
Isseras -0.70964546 0.23004198
Nalvula -0.59720204 0.61186168
Otsasai -0.96221257 0.10569277
Taisy -0.83655475 0.17663848
Hakonen -0.73866410 0.10436165
KF1-DU 0.16581744 -0.72733801
G5J-LH 0.12291576 -0.84611862
Krirald -0.51908753 0.81705088
MR4-MY 0.74554238 0.02612580
SR-KBB 0.72952387 0.15591960
FDZ4-A 0.84961215 0.09583419
2E-ZR5 0.82373843 0.22908515
O1-FTD 0.92077560 0.29865748
Roua 0.96749903 0.03113873
M-MD31 0.95334109 0.16782362
NQ-9IH 0.69241601 0.27762576
KR-V6G 0.77881640 0.35280309
AP9-LV 0.71828387 0.46378150
0-GZX9 0.81010374 0.52986407
4NGK-F 0.63789452 0.38679009
Ala 0.07916010 0.96475783
Konola -0.51082692 0.68562443
Inoue -0.35321891 0.65707869
Isaziwa -0.26061436 0.69899653
Eitu -0.44167973 0.60119466
Horkkisen -0.52422897 0.53075416
Erila -0.41872006 0.74545189
Kausaaja -0.42450205 0.86995518
Oiniken -0.22329270 0.82532743
Kaimon -0.32245790 0.79186230
Ahynada -0.32677864 0.91117491
Aikoro -0.12539184 0.95984420
Alikara -0.22681851 0.94105120
Senda 0.18100883 0.95092576
Urhinichi -0.02318487 0.96772231
'''


def rings(stars, hub):
    seats = {}
    for line in RING_E.strip().splitlines():
        name, x, y = line.rsplit(' ', 2)
        if name in seats:
            raise ValueError('duplicate ring system: ' + name)
        seats[name] = float(x), float(y)
    if set(seats) != {s.name for s in stars}:
        raise ValueError('4-H membership changed; review RING_E')
    points = np.array([seats[s.name] for s in stars])
    for s, (x, y) in zip(stars, points):
        ly, radius = dist(s.xyz, hub.xyz) / LY, np.hypot(x, y)
        if ((ly == 0) != (radius == 0) or (ly <= 6) != (radius <= .68)
                or (ly <= 8) != (radius <= .90) or ((s.trig or s.security > 0) and y <= 0)):
            raise ValueError('invalid 4-H slot: ' + s.name)
    return points


def records(stars, pts, prefix=''):
    if len(set(map(tuple, pts.round(7)))) != len(stars) or not np.isfinite(pts).all():
        raise ValueError('duplicate or invalid positions: ' + prefix)
    digits = 8 if prefix == 'ring\t' else 7
    return [f'{prefix}{s.id}\t{x:.{digits}f}\t{y:.{digits}f}\n' for s, (x, y) in zip(stars, pts)]


def fade(stars):
    # Three lanes: northern fork, central junctions, southern exit to ROIR-Y.
    lanes = [
        '0-ARFO - WQY-IQ', 'C-OK0R 8W-OSE E9KD-N', 'YKSC-A FIO1-8 -',
        'X36Y-G - I-UUI5', '- 8QMO-E MPPA-A', 'VRH-H7 X5-UME GME-PQ',
        '- L-C3O7 C4C-Z4', 'O-CNPR O1Y-ED K4YZ-Y', 'DW-T2I L-SCBU -',
        'P-33KR - DO6H-Q', '- CR-IFM HHK-VL', '- E-9ORY -', '- - C8-CHY']
    seats = {name: (x-1, y/6-1) for y, row in enumerate(lanes)
             for x, name in enumerate(row.split()) if name != '-'}
    return np.array([seats[s.name] for s in stars])


# Approved diagrams. Keep names rather than Universe.tsv row numbers so the
# same diagram can be packed after an SDE reorder. Columns/rows are zero-based.
VALE_B = '''
. . . . . . . . MA-XAP C-J7CR . . . . . . . Q-TBHW 9P4O-F . . . . . . .
. . . . . . . . MO-FIF . . . . . . LS-JEP 9-GBPD L-TOFR P-E9GN . JE1-36 . LX-ZOJ . Y8R-XZ .
. . . . . . . . KX-2UI 97-M96 8-TFDX BR-6XP A-QRQT WMBZ-U PX5-LR A3-RQ3 . 4D9-66 HJO-84 9-KWXC O2O-2X O-VWPB 4VY-Y1 LU-HQS 04-LQM .
. Y-PZHM . . . 2CG-5V . . . Y5J-EU G5ED-Y UL-4ZW R-RSZZ MGAM-4 Q3-BAY . . TDE4-H 5F-YRA 3USX-F VSJ-PP 6YC-TU 6L78-1 K25-XD . .
. 9SL-K9 X-CFN6 . F-G7BO . Y-ZXIO G96R-F H-NOU5 B-E3KQ O-LR1H . 7G-H7D VORM-W JZV-F4 . F-D49D UER-TH . 6RQ9-A K42-IE U-L4KS 8-KZXQ 3SFU-S RFGW-V .
. . YLS8-J OY-UZ1 NJ4X-S QFF-O6 C-FP70 ZA0L-U G-LOIT 1N-FJ8 2DWM-2 5T-KM3 . . 1VK-6B C-DHON IR-DYY UG-UWZ SV-K8J 39-DGG PYY3-5 D-I9HJ P-6I0B N-HK93 . .
. . DL1C-E 2ISU-Y IMK-K1 . T-ZWA1 1-GBBP B-588R LZ-6SU R-P7KL 0R-F2F 6Y-WRK UNAG-6 E-SCTX S6QX-N H-1EOH . . OEY-OR . Atioth CFYY-J HKYW-T . .
. A-DDGY UMI-KK 0-YMBJ W6VP-Y Q-CAB2 . V-NL3K . HE-V4V XF-PWO 669-IX ZLZ-1Z 7-PO3P H-EY0P . XSQ-TF . . O1-FTD . U6D-9A VJ-NQP . . .
NL6V-7 F-749O AW1-2I TRKN-L O-0ERG WH-JCA 0J3L-V T-GCGL 0MV-4W MC6O-F NCGR-Q LS9B-9 RVCZ-C VI2K-J MQ-O27 Q-EHMJ . . . 2E-ZR5 4NGK-F BND-16 4-CUM5 RLSI-V . .
GKP-YT B-S42H F-RT6Q U-W3WS SH1-6P D7-ZAC Z-8Q65 AZBR-2 TVN-FM 8TPX-N . U54-1L 0-R5TS FMBR-8 FH-TTC H-5GUI . MR4-MY . SR-KBB NQ-9IH AP9-LV IOO-7O BWF-ZZ Oijanen .
. S8-NSQ . 3G-LHB PBD-0G . . . WBR5-R PM-DWE 4-HWWF . . H-UCD1 7-K5EL . IT-YAU . FDZ4-A M-MD31 KR-V6G 0-GZX9 2H-TSE 8MG-J6 Akora .
V7-FB4 GIH-ZG N-FK87 DBT-GB 9GI-FB H-W9TY . . . 4GYV-Q YMJG-4 . . . . . . . Roua QKTR-L V-MZW0 WH-2EZ . . . .
XD-TOV L-VXTK C8VC-S PNDN-V L-1HKR . . X445-5 . KRUN-N DAYP-G V-OJEN 49-0LI N-HSK0 FS-RFL . 1W-0KS E-91FV 54-MF6 Eurgrana B6-52M D0-F4W L-HV5C TZL-WT 4K0N-J .
. K-6SNI W-UQA5 15W-GC C2X-M5 MSHD-4 . 9OO-LH K8X-6B EIDI-N . GEKJ-9 5ZO-NZ 7-UH4Z 05R-7A . . QP0K-B G-73MR AD-5B8 L4X-FH NBPH-N YN3-E3 LR-2XT . .
. . J-GAMP E-OGL4 . . . P3EN-E IPAY-2 UH-9ZG NFM-0V MY-T2P 3HX-DL Y0-BVN X97D-W . . . TJM-JJ UBX-CC . . BE-UUN B-F1MI . .
. . FY0W-N M-OEE8 . Taisy Hakonen Obe Q-L07F YXIB-I E-D0VZ XV-8JQ Q-R3GP FA-DMO N-5QPW . . . . EOA-ZC . . W-3BSU . . .
. . . V0DF-2 MJI3-8 Otsasai . Ohkunen . IFJ-EL 47L-J4 6WW-28 . . . . . . Otosela Akkio Todifrauan . . . . .
. . . . . . . . . S-NJBB A8A-JN . . . . . . . . . . . . . . .
'''


NORTH_C = '''
. . . . . 3-QYVE P-UCRP . . 33CE-7 WV-0R2 . . R-YWID 30-D5G . . KMV-CQ DCJ-ZT O36A-P Z-LO6I 6OYQ-Z . . . .
. . W0X-MG JI-1UQ EN-GTB T-K10W V-LDEJ 7D-PAT C-XNUA 6-AOLS G06-8Y IKTD-P HB-FSO J1-KJP S-KSWL . U1TX-A 1BWK-S NV-3KA . 0M-103 HE5T-A . . . .
. . . MZPH-W ZK-YQ3 . . . L-P3XM W8O-19 SZ6-TA U-O2DA 5-O8B1 KW-1MV NCG-PW 0-UVHJ Z-SR1I S-1LIO RKE-CP . . . . . . .
. . . U5-XW7 M-UC0S V7-MID I1-BE8 ZJ-QOO ZH3-BS 1QH-0K PNS7-J . . . IG-ZAM AR-5SY GW7P-8 Y-YHZQ A-1IJ9 . . . . . . .
. . Q1U-IU JSI-LL SY0W-2 2-3Q2G . ZXA-V6 H1-ESN 3DR-CR RLTG-3 S-EVIQ . EOY-BG . OE-4HB A1RR-M SF-XJS . . . . . . . .
QYZM-W I-7JR4 CH9L-K SVB-RE . ZIU-EP 3-N3OO . OJ-A8M O-JPKH B-GC1T . . B3QP-K G9D-XW 42XJ-N 2IBE-N . . . . . . . . .
BU-IU4 ME-4IU 9-B1DS KJ-QWL 4-BE0M A-G1FM CS-ZGD . . HB7R-F AH-B84 JTAU-5 F-9F6Q GVZ-1W Z3U-GI FHB-QA L-IE41 VG-QW1 YJ3-UT ZD4-G9 . . . . . .
. 3KNA-N 5-P1Y2 KMQ4-V P7Z-R3 I-7RIS . T-Q2DD V8W-QS . PKG4-7 J7YR-1 . . . 0-O2UT Q61Y-F . C2-DDA . Q-7SUI . . . . .
. . J52-BH . . X7R-JW QXQ-BA . . XW-2XP EWN-2U 4-48K1 DCI7-7 RQ9-OZ B-CZXG 65V-RH JURU-T . VG-6CH . PF-QHK XW-6TC . VVD-O6 . .
. . C-LBQS O94U-A . M-HU4V LRWD-B 8-4GQM JRZ-B9 S-B7IT C-HCGU NTV0-1 UQ9-3C 2PLH-3 4-7IL9 MC6-5J QHJ-FW Z0-TJW N0C-UN . . P-VYVL 6ZJ-SC . . .
. . BWI1-9 C-VGYO K-8SQS C-4ZOS NEH-CS X4UV-Z BKG-Q2 Q-FEEJ . KMC-WI VL3I-M . 9IPC-E EIV-1W W3KK-R 6UQ-4U V3X-L8 4RX-EE SS-GED 0-BFTQ . HD-JVQ . .
. . KL3O-J XW-JHT . . CX-1XF . Z-K495 0P9Z-I LXWN-W . . . . S-1ZXZ PZOZ-K LHJ-2G 430-BE AJCJ-1 6NJ8-V BV-1JG OZ-VAE 92K-H2 AA-YRK .
. . . R4O-I6 3-TD6L . . YG-82V . 9F-7PZ C-LP3N 1G-MJE RO90-H . . N-5476 EK2-ET SHJO-J . . Y-4CFK . N6G-H3 A-AFGR 8CIX-S O-TVTD
. . . Q-NJZ4 NLPB-0 3F-JZF 5-0WB9 UB-UQZ XM-4L0 . . WO-AIJ MA-VDX 92D-OI . SE-SHZ WLF-D3 OJ-CT4 H-S5BM . . 9-266Q 3A1P-N D-SKWC SBL5-R 0-XIDJ
. . . PUWL-4 W-4FA9 2B7A-3 . B8O-KJ . . . . . . 4S-PVC H-AJ27 2TH-3F AZ-UWB . P-FSQE H-PA29 1-Y6KI D-8SI1 HBD-CC P-GKF5 .
. . . 1IX-C0 313I-B J9-5MQ 4DTQ-K 5LJ-MD QCWA-Z KV-8SN . . . . E1F-E5 M2-2V1 Y-W1Q3 Y6-HPG KK-L97 N-Q5PW . YP-J33 K3JR-J . E-7U8U .
. . . Y-1918 Q-4DEC D4R-H7 EQI2-2 . 52G-NZ . . . . . . . . . Z-GY5S . . . CSOA-B 6W-HRH 9-8BL8 .
. . . . . . . . 6-O5GY . . . . . . . . . R-KZK7 9-R6GU . . . N5Y-4N MQFX-Q .
'''


VALE_REGION = '''
. . . Q-R3GP . . . . . . . . . . . . . . . . .
XV-8JQ MY-T2P 3HX-DL FA-DMO . . . AZBR-2 . Z-8Q65 . G96R-F Y-ZXIO . . . . . . . .
. GEKJ-9 NFM-0V N-5QPW . . . . 0MV-4W 0J3L-V . ZA0L-U C-FP70 . . . G5ED-Y BR-6XP . . .
. . UH-9ZG YXIB-I . . . TVN-FM T-GCGL . V-NL3K 1-GBBP T-ZWA1 . O-LR1H Y5J-EU 8-TFDX UL-4ZW A-QRQT . .
. . . . . . 4GYV-Q WBR5-R 8TPX-N . . . . . B-E3KQ . . . . . .
5ZO-NZ X97D-W . 9OO-LH X445-5 . . 4-HWWF . PM-DWE . 1N-FJ8 . . . . R-RSZZ VORM-W WMBZ-U PX5-LR .
7-UH4Z FS-RFL 05R-7A K8X-6B KRUN-N YMJG-4 . . . . XF-PWO 2DWM-2 0R-F2F 5T-KM3 . . 7G-H7D MGAM-4 Q3-BAY A3-RQ3 .
. . . EIDI-N DAYP-G P3EN-E . . MC6O-F . R-P7KL 669-IX . 6Y-WRK . . . . JZV-F4 9-GBPD LS-JEP
Y0-BVN N-HSK0 . IPAY-2 V-OJEN . . . HE-V4V NCGR-Q 97-M96 MA-XAP C-J7CR ZLZ-1Z . . . . . . .
. . . . 49-0LI 0-R5TS . U54-1L LZ-6SU H-NOU5 KX-2UI MO-FIF VI2K-J RVCZ-C . . . . . . .
. . . Q-L07F . . H-UCD1 . B-588R G-LOIT . . FMBR-8 LS9B-9 7-PO3P UNAG-6 1VK-6B . . . .
. . . . . . . 7-K5EL . . . . FH-TTC MQ-O27 . H-EY0P E-SCTX S6QX-N . . .
. S-NJBB IFJ-EL E-D0VZ . . . . . . H-5GUI . . . . IT-YAU 1W-0KS . . . .
. A8A-JN 47L-J4 . . . . . . . Q-EHMJ H-1EOH IR-DYY F-D49D . . . . . . .
. . 6WW-28 . . . . . . . . XSQ-TF C-DHON . . . . . . . .
'''


WEST_A = '''
. FO8M-2 4U90-Z AD-CBT . 33RB-O . . S-DN5M . ZZZR-5 . 85-B52 . . . . N2IS-B 5S-KXA . . .
QPO-WI R8S-1K T-945F N-TFXK 3OAT-Q X-Z4DA . NC-N3F JU-OWQ . MXX5-9 E-FIC0 YZ-UKA . O-2RNZ 3JN9-Q . . 43B-O1 VPLL-N GY5-26 .
. 94-H3F CU9-T0 DKUK-G . C7Y-7Z II-5O9 2O9G-D . RO0-AF ZOYW-O 3QE-9Q . . AGG-NR OWXT-5 . 3T7-M8 WUZ-WM 4N-BUI . XCBK-X
. XCF-8N FMB-JP . . VFK-IV I30-3A . . 5W3-DG . . . . LEK-N5 0V0R-R . MZ1E-P J1AU-9 UEJX-G . .
. K5F-Z2 0P-F3K TXME-A 2-KF56 2R-CRW . . LT-DRO 7T6P-C . E3UY-6 . . . . . . X3-PBC A4L-A2 CZDJ-1 9CK-KZ
. . . . YA0-XJ . CCP-US . 8S28-3 . . . . . . . . . U-TJ7Y . UJY-HE RG9-7U
. . . . CR-IFM HHK-VL DO6H-Q . A8I-C5 C-H9X7 ION-FG BDV3-T 12YA-2 5-9WNU EL8-4Q JC-YX8 . . . . . .
. 8QMO-E X5-UME . E-9ORY P-33KR K4YZ-Y U-INPD DK-FXK M-76XI O-BY0Y 2D-0SO D7T-C0 . KI-TL0 N-H32Y . . M-YCD4 . . .
I-UUI5 MPPA-A GME-PQ C4C-Z4 L-C3O7 . . . ZJET-E R-LW2I KQK1-2 X47L-Q UR-E6D 8S-0E1 XI-VUF WW-KGD . XQ-PXU Q-5211 R-2R0G . .
. . . X36Y-G O1Y-ED DW-T2I C8-CHY . . 4-ABS8 . DP-1YE 2-6TGQ 5ZXX-K PFU-LH . . CR-AQH 93PI-4 G-M4I8 . .
E9KD-N FIO1-8 YKSC-A . . L-SCBU O-CNPR ROIR-Y . J-CIJV B8EN-S 3V8-LJ R6XN-9 JE-D5U OE-9UF . . . EWOK-K EC-P8R . .
WQY-IQ 8W-OSE C-OK0R . . VRH-H7 . . 7X-VKB G95-VZ X-7OMU F-NMX6 . L-TS8S . . O-N8XZ MI6O-6 . TFA0-U DT-TCD .
. . 0-ARFO . . . . E-Z2ZX P-2TTL B-9C24 CXN1-Z KLY-C0 . 7RM-N0 GA-P6C . ZKYV-W FWA-4V RZC-16 MQ-NPY Y2-6EA .
. . . . . . . RORZ-H O-A6YN OGV-AS UI-8ZE CL6-ZG RD-G2R UC3H-Y KDV-DE S-MDYI . . . RQH-MY D2-HOS .
. . . . . . . KU5R-W H1-J33 Y-C3EQ 7D-0SQ . . MT9Q-S 6GWE-A J-OK0C . . . . HPS5-C .
'''


def grid_points(source, width, height):
    rows = [row.split() for row in source.strip().splitlines()]
    if len(rows) != height or any(len(row) != width for row in rows):
        raise ValueError(f'expected a {width} x {height} diagram')
    points = {}
    for y, row in enumerate(rows):
        for x, name in enumerate(row):
            if name == '.':
                continue
            if name in points:
                raise ValueError('duplicate system: ' + name)
            points[name] = (x, y)
    return points


def fixed_cluster(regions, source, keys):
    points = grid_points(source, 26, 18)
    for key in keys:
        group = regions[key]
        positions = np.array([points.pop(s.name) for s in group])
        for x, y in positions:
            panel = ('特布特' if x < 6 else '静寂谷' if x < 17 else '对舞之域') if source == VALE_B else (
                '特纳' if y < 5 else '血脉' if x < 13 else '维纳尔')
            if panel != key:
                raise ValueError('wrong panel for ' + key)
        yield from records(group, positions, key + '\t')
    if points:
        raise ValueError('unknown systems: ' + ', '.join(points))


def pack_west(stars):
    west = {s.name: s for s in stars if s.region in ('黑渊', '德克廉', '斐德')}
    grid = [row.split() for row in WEST_A.strip().splitlines()]
    if len(grid) != 15 or any(len(row) != 22 for row in grid):
        raise ValueError('expected a 22 x 15 west diagram')
    rows = []
    for y, row in enumerate(grid):
        for x, name in enumerate(row):
            if name == '.':
                continue
            star = west.pop(name)
            if star.region != ('德克廉' if y < 6 else '斐德' if x < 7 else '黑渊'):
                raise ValueError('wrong panel for ' + name)
            rows.append(f'{star.id}\t{x}\t{y}\n')
    if west:
        raise ValueError('unplaced western systems: ' + ', '.join(west))
    path = ROOT / 'WestA.tsv'
    data = ''.join(sorted(rows))
    if not path.exists() or path.read_text(encoding='utf-8') != data:
        path.write_text(data, encoding='utf-8', newline='\n')


def main():
    stars = sorted(universe(), key=lambda s: s.id)
    pack_west(stars)
    regions = defaultdict(list)
    for s in stars:
        regions[s.region].append(s)
    regional = []
    for key, group in regions.items():
        if key == '静寂谷':
            points = grid_points(VALE_REGION, 21, 15)
            positions = np.array([points.pop(s.name) for s in group]) / [10., 7.] - 1
            if points:
                raise ValueError('unknown Vale systems: ' + ', '.join(points))
        else:
            positions = diagram(group, 1.65)
        regional.extend(records(group, positions))

    hub = next(s for s in stars if s.name == '4-HWWF')
    core = [s for s in stars if dist(s.xyz, hub.xyz) <= 8 * LY]
    ids = {s.id for s in core} | {g for s in core for g in s.gates}
    full = [s for s in stars if s.id in ids]
    tactical = records(full, rings(full, hub), 'ring\t')
    # Panel aspect ratios correspond to the cards in Projection.cs.
    # Assign low-sec neighbours to their closest gate, not a separate panel.
    by_id = {s.id: s for s in stars}
    frontier = sum((regions[k] for k in ('静寂谷', '特布特', '对舞之域')), [])
    owner = {s.id: s.region for s in frontier}
    for _ in range(2):
        following = []
        for s in frontier:
            for key in s.gates:
                other = by_id.get(key)
                if other and key not in owner and 0 < other.security < 450 and not other.trig:
                    owner[key] = owner[s.id]
                    regions[owner[key]].append(other)
                    following.append(other)
        frontier = following
    tactical.extend(fixed_cluster(regions, VALE_B, ('静寂谷', '特布特', '对舞之域')))
    tactical.extend(fixed_cluster(regions, NORTH_C, ('血脉', '维纳尔', '特纳')))
    tactical.extend(cluster(regions, CARDS[2]))
    for name, rows in [('Regions.tsv', regional), ('TacticalMaps.tsv', tactical)]:
        path = ROOT / name
        if not path.exists() or path.read_text(encoding='utf-8') != ''.join(rows):
            path.write_text(''.join(rows), encoding='utf-8', newline='\n')
    print(f'{len(regions)} regions / {len(regional)} systems; {len(tactical)} tactical positions')


if __name__ == '__main__':
    main()
