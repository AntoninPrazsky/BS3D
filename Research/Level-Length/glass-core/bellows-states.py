"""The Bellows (Tools/LevelGen/Designs/Prototype_Bellows.cs, #1389) in the states a player can leave it in, to
photograph and to measure what then hangs on the chains and cords (ShotPushTests' rest report, BS3D_REST_STRETCH=1).
Usage: bellows-states.py <level.json> <out dir> [hz]

Writes one level file a state into <out dir>, named <level's name><state>, and prints their paths joined by commas, as
BS3D_SHOT_PUSH_LEVELS takes them. What is then tied to nothing that reaches the glass is taken out too, as the game
drops it. With hz, every state states that spring instead of the level's own. ringshot.py does the same for a stack
drawn by DrawStack, whose glass is a ring."""
import copy, json, os, sys

src, out = sys.argv[1], sys.argv[2]
level = json.load(open(src, encoding='utf-8-sig'))
if len(sys.argv) > 3: level['softness']['hz'] = float(sys.argv[3])
os.makedirs(out, exist_ok=True)

#Half the grid and the layout's deepest course index: a course is counted from the glass, two a plate, two a gap
CENTRE, LAST = 8.5, 13
#The half-width each gap's glass and corners stay inside; a chain hangs further out
RIMS = {1: 3.6, 2: 2.6, 3: 1.6}


def ties(cell):
    x, z, l = cell    #in half cells
    return ([(x + 2, z, l), (x - 2, z, l), (x, z + 2, l), (x, z - 2, l)]
            + [(x + a, z + b, l + d) for a in (-1, 1) for b in (-1, 1) for d in (-1, 1)])


def save(state, gone):
    copied = copy.deepcopy(level)
    copied['name'] += state
    left = {}
    for plane in copied['map']['b']:
        for column in plane:
            for l, ball in enumerate(column):
                if ball is None: continue
                x, z = ball['x'] - CENTRE, ball['z'] - CENTRE
                if gone(ball.get('k') == 2, LAST - l, x, z): column[l] = None
                else: left[round(ball['x'] * 2), round(ball['z'] * 2), l] = column
    held = {c for c in left if c[2] == LAST}
    edge = list(held)
    while edge:
        for n in ties(edge.pop()):
            if n in left and n not in held:
                held.add(n)
                edge.append(n)
    for cell, column in left.items():
        if cell not in held: column[cell[2]] = None
    path = os.path.abspath(os.path.join(out, copied['name'] + '.json')).replace('\\', '/')
    json.dump(copied, open(path, 'w', encoding='utf-8'))
    return path


def chain(k, x, z, gap): return k in (4 * gap - 2, 4 * gap - 1, 4 * gap) and max(abs(x), abs(z)) > RIMS[gap]
def cord(k, x, z): return k in (2, 3) and max(abs(x), abs(z)) < 4
def side(x, z): return (0 if x < 0 else 1) if abs(x) >= abs(z) else 2 if z < 0 else 3


STATES = {
    'Full': lambda g, k, x, z: False,
    'TopPanes': lambda g, k, x, z: g and k < 4,                                             #the top gap's glass gone
    'Panes': lambda g, k, x, z: g,                                                          #every pane gone
    'OneSide': lambda g, k, x, z: g and k < 4 or chain(k, x, z, 1) and side(x, z) != 0,     #chains on one side only
    'Corners': lambda g, k, x, z: g and k < 4 or chain(k, x, z, 1),                         #the four cords only
    'TwoSides': lambda g, k, x, z: g and k < 4 or cord(k, x, z) and not g or chain(k, x, z, 1) and side(x, z) > 1,
    'Low': lambda g, k, x, z: g and k < 8 or chain(k, x, z, 2) and side(x, z) > 1,          #the second gap on two sides
    'TwoCords': lambda g, k, x, z: g and k < 4 or chain(k, x, z, 1) or cord(k, x, z) and x < 0,
}
print(','.join(save(state, gone) for state, gone in STATES.items()))
