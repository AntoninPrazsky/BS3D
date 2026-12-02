"""What the Concertina is after a first shot into its top glass: the ring gone (white), or the ring and the chains
of one colour that pass it (that colour). Usage: firstshot.py <Concertina.json> <out dir>"""
import copy, json, os, sys
src, out = sys.argv[1], sys.argv[2]
level = json.load(open(src, encoding='utf-8'))
top = max(l for plane in level['map']['b'] for column in plane for l, ball in enumerate(column) if ball is not None)   # the course against the glass
GLASS_LEVELS = (top - 2, top - 3)            # the first ring's two courses
CHAIN_LEVELS = (top - 2, top - 3, top - 4)   # the first gap's chains


def variant(name, chain_type):
    copyOf = copy.deepcopy(level); copyOf['name'] = name; gone = 0; chains = {5: 0, 6: 0}
    for plane in copyOf['map']['b']:
        for column in plane:
            for l, ball in enumerate(column):
                if ball is None: continue
                if l in CHAIN_LEVELS and ball.get('t') in chains and ball.get('k') != 2: chains[ball['t']] += 1
                if (l in GLASS_LEVELS and ball.get('k') == 2) or (l in CHAIN_LEVELS and ball.get('t') == chain_type and ball.get('k') != 2):
                    column[l] = None; gone += 1
    json.dump(copyOf, open(os.path.join(out, name + '.json'), 'w', encoding='utf-8'))
    print(name, 'removed', gone, 'first gap chain balls by colour', chains)


variant('ShotWhite', None)
variant('ShotCyan', 5)
