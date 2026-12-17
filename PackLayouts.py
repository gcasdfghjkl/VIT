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


def stress(stars, edges):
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
    pts = seed.copy()
    for _ in range(75):
        delta = pts[:, None, :] - pts
        lengths = np.maximum(1e-6, np.hypot(delta[:, :, 0], delta[:, :, 1]))
        pull = weight * hops / lengths
        target = (weight - pull) @ pts + pts * pull.sum(1)[:, None]
        pts = .25 * pts + .75 * (target + .04 * seed) / (weight.sum(1)[:, None] + .04)
    # Rank spreads dense cores over the available rows without changing order.
    return pts.argsort(axis=0, kind='stable').argsort(axis=0, kind='stable') * (2 / (n - 1)) - 1


def place(edges, desired, cells, scale, bands=None):
    """Snap to unique seats, then swap seats to shorten gates within each band."""
    n = len(desired)
    seats = cells * scale
    delta = desired[:, None, :] * scale - seats
    cost = np.sum(delta**2, axis=2)
    if bands is not None:
        cost[bands[0][:, None] != bands[1]] = np.inf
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
    return cells[slots]


def diagram(stars, aspect):
    n = len(stars)
    if n == 1:
        return np.zeros((1, 2))
    # Stagger alternate rows. Reserve more horizontal than vertical room for names.
    cols = max(2, round(sqrt(n * aspect * .72)))
    rows = ceil(n / cols)
    cells = np.array([((x + .36 * (y % 2)) * 2 / (cols - .64) - 1,
                       y * 2 / (rows - 1) - 1 if rows > 1 else 0.)
                      for y in range(rows) for x in range(cols)])
    edges = graph(stars)
    return place(edges, stress(stars, edges), cells, [aspect, 1.])


def rings(stars, hub):
    ly = np.array([dist(s.xyz, hub.xyz) / LY for s in stars])
    bands = np.searchsorted([0., 6., 8.], ly)
    # All three rings use a common lattice, so adjacent bands cannot collide.
    for size in range(9, 40):
        h = round(size * .81)
        cells = np.array([((x + .5 * (y % 2)) / size, y / h)
                          for x in range(-size, size + 1) for y in range(-h, h + 1)])
        r = np.hypot(cells[:, 0], cells[:, 1])
        valid = r <= 1.02
        cells = cells[valid]
        zone = np.searchsorted([0., .68, .90], r[valid])
        if np.all(np.bincount(zone, minlength=4) >= np.bincount(bands, minlength=4)):
            break
    vec = np.array([(s.xyz[0] - hub.xyz[0], hub.xyz[2] - s.xyz[2]) for s in stars], float)
    radius = np.interp(ly, [0., 6., 8., 9.], [0., .68, .90, .97])
    desired = vec * (radius / np.maximum(1., np.hypot(vec[:, 0], vec[:, 1])))[:, None]
    return place(graph(stars), desired, cells, [1.65, 1.], (bands, zone))


def records(stars, pts, prefix=''):
    if len(set(map(tuple, pts.round(7)))) != len(stars) or not np.isfinite(pts).all():
        raise ValueError('duplicate or invalid positions: ' + prefix)
    return [f'{prefix}{s.id}\t{x:.7f}\t{y:.7f}\n' for s, (x, y) in zip(stars, pts)]


def main():
    stars = sorted(universe(), key=lambda s: s.id)
    regions = defaultdict(list)
    for s in stars:
        regions[s.region].append(s)
    regional = []
    for group in regions.values():
        regional.extend(records(group, diagram(group, 1.65)))

    hub = next(s for s in stars if s.name == '4-HWWF')
    core = [s for s in stars if dist(s.xyz, hub.xyz) <= 8 * LY]
    ids = {s.id for s in core} | {g for s in core for g in s.gates}
    full = [s for s in stars if s.id in ids]
    tactical = records(full, rings(full, hub), 'ring\t')
    islands = defaultdict(list)
    for s in full:
        if s != hub and (s.trig or s.region == 'J7HZ-F' or s.security >= 450):
            continue
        islands[{'静寂谷': 'vale', '特布特': 'tribute', '维纳尔': 'tribute',
                 '对舞之域': 'geminate'}.get(s.region, 'fringe')].append(s)
    # Panel aspect ratios correspond to the cards in Projection.cs.
    for key, aspect in [('vale', 1.08), ('tribute', 1.05), ('geminate', .58), ('fringe', .58)]:
        group = islands[key]
        tactical.extend(records(group, diagram(group, aspect), key + '\t'))
    for region, aspect in [('血脉', .56), ('维纳尔', .56), ('特纳', .43),
                           ('德克廉', 1.0), ('斐德', 2.3), ('黑渊', .88)]:
        group = regions[region]
        tactical.extend(records(group, diagram(group, aspect), region + '\t'))
    for name, rows in [('Regions.tsv', regional), ('TacticalMaps.tsv', tactical)]:
        (ROOT / name).write_text(''.join(rows), encoding='utf-8', newline='\n')
    print(f'{len(regions)} regions / {len(regional)} systems; {len(tactical)} tactical positions')


if __name__ == '__main__':
    main()
