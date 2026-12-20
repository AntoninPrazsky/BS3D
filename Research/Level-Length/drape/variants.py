"""Drape (Tools/LevelGen/Designs/Prototype_Drape.cs, #1389) with parts of its drum gone, to photograph and measure
what the cloth does in each state a player can make.
Usage: variants.py <Drape.json> <out dir> [hz]

Writes one level file a state into <out dir>: the Game plays one with levelfile=, and the rest report reads them
(BS3D_REST_STRETCH=1 with BS3D_SHOT_PUSH_LEVELS=<the files>, docs/formats-and-tools/levelgen-design-lessons.md).
With hz, every state states that spring instead of the level's own.

The layout array is map.b[x][z][level], level 0 the cloth's course; a ball's x and z are its grid place with the odd
courses' half-cell shift, so the middle is 7.5. The wall is three tiers of TIER courses, BLOCKS blocks each, the middle
tier turned half a block, as the design colours them: change the two together."""
import copy, json, math, os, sys

src, out = sys.argv[1], sys.argv[2]
hz = float(sys.argv[3]) if len(sys.argv) > 3 else None
level = json.load(open(src, encoding='utf-8-sig'))
if hz is not None:
    level['softness'] = {'hz': hz, 'damping': level['softness']['damping']}
MID = 7.5
TIER = 3                    # courses a tier; tier 0 is the lowest
BLOCKS = [8, 8, 4]
NAMES = ['lower', 'middle', 'upper']


def part(ball, l):
    """'cloth', 'pole' or (tier, block)"""
    dx, dz = ball['x'] - MID, ball['z'] - MID
    if l == 0:
        return 'cloth'
    if max(abs(dx), abs(dz)) <= 1.1:
        return 'pole'
    tier = (l - 1) // TIER
    blocks = BLOCKS[tier]
    turns = (math.atan2(dz, dx) + math.pi) / math.tau + (0.5 / blocks if tier == 1 else 0.0)
    return (NAMES[tier], int(math.floor(turns * blocks)) % blocks)


def variant(name, gone):
    v = copy.deepcopy(level)
    v['name'] = name
    n = 0
    for plane in v['map']['b']:
        for column in plane:
            for l, ball in enumerate(column):
                if ball is not None and gone(part(ball, l)):
                    column[l] = None
                    n += 1
    json.dump(v, open(os.path.join(out, name + '.json'), 'w', encoding='utf-8'))
    print(name, 'removed', n)


def wall(p, tier=None, blocks=None):
    return isinstance(p, tuple) and (tier is None or p[0] == tier) and (blocks is None or p[1] in blocks)


EIGHT = set(range(8))
FOUR = set(range(4))
# The side the gun starts on is +z: the lower tier's blocks 5 and 6 meet there, the middle tier's 6 is centred on it
variant('DrapeFull', lambda p: False)
variant('DrapeFront', lambda p: wall(p, 'lower', {5, 6}))
variant('DrapeFrontTwo', lambda p: wall(p, 'lower', {5, 6}) or wall(p, 'middle', {6}))
variant('DrapeLower', lambda p: wall(p, 'lower'))
variant('DrapeLowerOne', lambda p: wall(p, 'lower', EIGHT - {2}))
variant('DrapeLowerMiddle', lambda p: wall(p, 'lower') or wall(p, 'middle'))
variant('DrapeBare', lambda p: wall(p))
variant('DrapeNoUpper', lambda p: wall(p, 'upper'))
variant('DrapeUpperOne', lambda p: wall(p, 'upper', FOUR - {0}))
variant('DrapeNoMiddle', lambda p: wall(p, 'middle'))
variant('DrapeNoPoleFront', lambda p: p == 'pole' or wall(p, 'lower', {5, 6}))
variant('DrapeNoPoleLowerOne', lambda p: p == 'pole' or wall(p, 'lower', EIGHT - {2}))
variant('DrapeNoPoleMiddleOne', lambda p: p == 'pole' or wall(p, 'middle', EIGHT - {2}))
variant('DrapeNoPoleUpperOne', lambda p: p == 'pole' or wall(p, 'upper', FOUR - {0}))
variant('DrapeNoPoleUpperTwo', lambda p: p == 'pole' or wall(p, 'upper', FOUR - {0, 2}))
