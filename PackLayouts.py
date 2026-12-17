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


def place(edges, desired, cells, scale, bands=None, fixed=None):
    """Snap to unique seats, then swap seats to shorten gates within each band."""
    n = len(desired)
    seats = cells * scale
    delta = desired[:, None, :] * scale - seats
    cost = np.sum(delta**2, axis=2)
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
    return tidy(cells, slots, free, edges, cost, scale)


def tidy(cells, slots, free, edges, cost, scale):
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
        return (cross(d, r)**2 < .075 * (d*d).sum(-1)) & (((p-b)*r).sum(-1) < 0)

    for sweep in range(6):
        moved = False
        for i in np.argsort(-edges.sum(1), kind='stable'):
            neighbours = np.flatnonzero(edges[i])
            if not len(neighbours):
                continue
            here = slots[i]
            choices = np.flatnonzero(free & np.isfinite(cost[i]) & (((pts-pts[here])**2).sum(1) <= 6.5))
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
            score = (distance + .16 * (delta.min(2) > .01)).sum(1) + .28 * cost[i, choices] / unit
            # A line touching an unrelated dot can look like an extra gate.
            score += 2.2 * crossing.sum((1, 2)) + (5 if sweep < 4 else 16) * hit
            best = int(score.argmin())
            if score[best] < score[0] - 1e-7:
                slots[i] = choices[best]
                free[here], free[slots[i]] = True, False
                moved = True
        if not moved and sweep >= 4:
            break
    return cells[slots]


def diagram(stars, aspect, geographic=True, wrap=False):
    n = len(stars)
    if n == 1:
        return np.zeros((1, 2))
    # A sparse orthogonal lattice makes chains and junctions easy to follow.
    cols = max(2, round(sqrt(n * aspect * 1.04)))
    rows = max(2, ceil(1.62 * n / cols))
    cells = np.array([(x * 2 / (cols - 1) - 1, y * 2 / (rows - 1) - 1)
                      for y in range(rows) for x in range(cols)])
    if wrap:
        # Tribute follows the north and west edges of Vale. Keep the notch empty.
        cells = np.array([(x / 8 - 1, y / 7 - 1) for y in range(15)
                          for x in range(17) if x < 4 or y < 3])
    edges = graph(stars)
    target = stress(stars, edges)
    if geographic:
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


def rings(stars, hub):
    ly = np.array([dist(s.xyz, hub.xyz) / LY for s in stars])
    bands = np.searchsorted([0., 6., 8.], ly)
    vec = np.array([(s.xyz[0] - hub.xyz[0], hub.xyz[2] - s.xyz[2]) for s in stars], float)
    radius = np.interp(ly, [0., 6., 8., 9.], [0., .68, .90, .97])
    desired = vec * (radius / np.maximum(1., np.hypot(vec[:, 0], vec[:, 1])))[:, None]
    # The four actual 4-H exits form three corridors. Keep the WBR5-R
    # junction between its three incoming gates and reserve a clear central fan.
    fan = {'4-HWWF': (0., 0.), 'YMJG-4': (-.18, 0.), 'DAYP-G': (-.36, 0.),
           '4GYV-Q': (.16, -.22), 'PM-DWE': (.18, 0.), '8TPX-N': (.16, .22),
           'WBR5-R': (.36, 0.), 'TVN-FM': (.53, 0.), 'MC6O-F': (.27, .43)}
    ids = {s.name: i for i, s in enumerate(stars)}
    anchors = np.array(list(fan.values()))
    # Spare seats let routes bypass one another without changing distance bands.
    for size in range(12, 40):
        h = round(size * .81)
        cells = np.array([((x + .5 * (y % 2)) / size, y / h)
                          for x in range(-size, size + 1) for y in range(-h, h + 1)])
        r = np.hypot(cells[:, 0], cells[:, 1])
        gap = (cells[:, None, :] - anchors) * [1.65, 1.]
        keep = (r <= 1.02) & (r > .18) & ((gap**2).sum(2).min(1) >= .135**2)
        cells = np.vstack((anchors, cells[keep]))
        zone = np.searchsorted([0., .68, .90], np.hypot(*cells.T))
        if np.all(np.bincount(zone, minlength=4) >= np.bincount(bands, minlength=4)):
            break
    fixed = {ids[name]: j for j, name in enumerate(fan)}
    return place(graph(stars), desired, cells, [1.65, 1.], (bands, zone), fixed)


def records(stars, pts, prefix=''):
    if len(set(map(tuple, pts.round(7)))) != len(stars) or not np.isfinite(pts).all():
        raise ValueError('duplicate or invalid positions: ' + prefix)
    return [f'{prefix}{s.id}\t{x:.7f}\t{y:.7f}\n' for s, (x, y) in zip(stars, pts)]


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
    for region, aspect in [('静寂谷', 1.24), ('特布特', 1.25), ('对舞之域', .46),
                           ('血脉', .69), ('维纳尔', 1.86), ('特纳', 2.38),
                           ('德克廉', 3.0), ('斐德', .32), ('黑渊', 2.65)]:
        group = regions[region]
        pts = fade(group) if region == '斐德' else diagram(group, aspect, wrap=region=='特布特')
        tactical.extend(records(group, pts, region + '\t'))
    for name, rows in [('Regions.tsv', regional), ('TacticalMaps.tsv', tactical)]:
        (ROOT / name).write_text(''.join(rows), encoding='utf-8', newline='\n')
    print(f'{len(regions)} regions / {len(regional)} systems; {len(tactical)} tactical positions')


if __name__ == '__main__':
    main()
