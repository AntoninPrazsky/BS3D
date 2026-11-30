"""The causal check of #1274: the same shape, the same palette, recoloured into more groups.

    recolour.py <repo>/Game/Levels <out dir> <File.json> [...]

For each level: <name>-b0.json is the level untouched (the control, played like its variants with no budget and the
glass at rest) and <name>-b<n>.json has every ordinary ball recoloured in bricks: slabs n cells thick along X, cut into
bands n levels deep, each brick running the whole depth of the shape along Z. Four colours, the level's own four (a
level of another count is refused), laid so that no two bricks that touch, corner to corner included, share one: a
brick is a group. Blocks in all three directions would need eight colours for that (a ball touches the level above
across both X and Z at once), and with fewer the same colours run together in staircases. Special balls keep their
colour and kind.
"""
import copy, io, json, math, os, sys

levels_dir, out_dir = sys.argv[1], sys.argv[2]
os.makedirs(out_dir, exist_ok=True)
LEVEL = 1 / math.sqrt(2)

for name in sys.argv[3:]:
    level = json.load(io.open(os.path.join(levels_dir, name), encoding='utf-8-sig'))
    cells = [c for x in level['map']['b'] for z in x for c in z if c]
    palette = sorted({c['t'] for c in cells if 'k' not in c})
    if len(palette) != 4: raise SystemExit(f'{name} has {len(palette)} colours: the brick pattern needs exactly four')
    base_y = min(c['y'] for c in cells)
    stem = name[:-5]
    for block in (0, 6, 4, 3, 2):
        variant = copy.deepcopy(level)
        if block:
            for column in variant['map']['b']:
                for row in column:
                    for c in row:
                        if not c or 'k' in c: continue
                        i = math.floor(c['x'] / block)
                        k = math.floor(round((c['y'] - base_y) / LEVEL) / block)
                        c['t'] = palette[i % 2 + 2 * (k % 2)]
        variant['name'] = f"{level['name']} b{block}"
        path = os.path.join(out_dir, f'{stem}-b{block}.json')
        io.open(path, 'w', encoding='utf-8', newline='\n').write(json.dumps(variant, indent=1))
    print(name, len(cells), 'balls,', len(palette), 'colours')
