"""A stack of plates and rings of glass (DrawStack: the Concertina, the Bellows) as it is after shots into its glass,
to photograph and to measure what then hangs on the chains.
Usage: ringshot.py <level.json> <out dir> [hz]

Writes one level file a state into <out dir>, named <level's name><state>. A shot into a ring of glass takes the ring
and, by its colour, what the ring touches in that colour: nothing (white, the hub's), the chains of one colour that
pass it (cyan 5 or magenta 6), or the petals of that colour over and under it (red 1 or yellow 7). What is then tied
to nothing that reaches the glass is taken out too, as the game drops it: a file with a part hanging on nothing is
lost at the line when it starts. With hz, every state states that spring instead of the level's own.

Courses count from the glass: a plate is two, a ring two, and a gap's chains run from the ring's first course to the
lower plate's first. A ball's x and z are its place with the odd courses' half-cell shift, so two balls are tied when
they stand one apart on a course or half a cell each way on neighbouring courses."""
import copy, json, os, sys

src, out = sys.argv[1], sys.argv[2]
hz = float(sys.argv[3]) if len(sys.argv) > 3 else None
level = json.load(open(src, encoding='utf-8-sig'))
if hz is not None:
    level['softness'] = {'hz': hz, 'damping': (level.get('softness') or {}).get('damping', 1.0)}
GLASS = 2
PERIOD = 4                                   # a plate's two courses and a ring's two
top = max(l for plane in level['map']['b'] for column in plane for l, ball in enumerate(column) if ball is not None)
rings = (top + 1 + 2) // PERIOD - 1          # plates less one


def course(l):
    return top - l                           # from the glass


def in_ring(l, n):
    return course(l) in (PERIOD * n - 2, PERIOD * n - 1)          # ring n, from 1


def in_gap(l, n):
    return PERIOD * n - 2 <= course(l) <= PERIOD * n              # ring n's chains


def beside_ring(l, n):
    return course(l) in (PERIOD * n - 3, PERIOD * n)              # the plates' courses that touch ring n


def shot(ball, l, n, colour):
    """Whether a shot of this colour into ring n takes this ball."""
    if ball.get('k') == GLASS:
        return in_ring(l, n)
    if colour in (5, 6):
        return ball.get('t') == colour and in_gap(l, n)
    if colour in (1, 7):
        # The petal is one group through both its courses, so it goes whole
        return ball.get('t') == colour and course(l) in (PERIOD * n - 4, PERIOD * n - 3, PERIOD * n, PERIOD * n + 1)
    return False


def variant(state, shots):
    v = copy.deepcopy(level)
    v['name'] = level['name'] + state
    b = v['map']['b']
    gone = 0
    for plane in b:
        for column in plane:
            for l, ball in enumerate(column):
                if ball is not None and any(shot(ball, l, n, c) for n, c in shots):
                    column[l] = None
                    gone += 1

    # What still reaches the glass, through ties of one ball's length
    cells = {}
    for x, plane in enumerate(b):
        for z, column in enumerate(plane):
            for l, ball in enumerate(column):
                if ball is not None:
                    cells[(round(ball['x'] * 2), round(ball['z'] * 2), l)] = (x, z)
    held = {c for c in cells if c[2] == top}
    edge = list(held)
    while edge:
        x2, z2, l = edge.pop()
        near = [(x2 + 2, z2, l), (x2 - 2, z2, l), (x2, z2 + 2, l), (x2, z2 - 2, l)]
        near += [(x2 + a, z2 + c, l + d) for a in (-1, 1) for c in (-1, 1) for d in (-1, 1)]
        for c in near:
            if c in cells and c not in held:
                held.add(c)
                edge.append(c)
    fell = 0
    for c, (x, z) in cells.items():
        if c not in held:
            b[x][z][c[2]] = None
            fell += 1

    json.dump(v, open(os.path.join(out, v['name'] + '.json'), 'w', encoding='utf-8'))
    print(v['name'], 'shot away', gone, 'fell', fell, 'left', len(held))


every = range(1, rings + 1)
variant('Full', [])
variant('White1', [(1, None)])
variant('Cyan1', [(1, 5)])
variant('Red1', [(1, 1)])
variant('WhiteAll', [(n, None) for n in every])
variant('CyanAll', [(n, 5) for n in every])
variant('RedAll', [(n, 1) for n in every])
variant('Cyan1WhiteRest', [(1, 5)] + [(n, None) for n in every if n > 1])
