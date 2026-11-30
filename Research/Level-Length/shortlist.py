"""The 140 against the length target (#1263): what each level of the seven scenes needs, and the bench outside them.

    shortlist.py <Game/Levels> <play table> [<play table> ...]
"""
import glob, io, json, os, re, sys

sys.stdout.reconfigure(encoding='utf-8')
levels_dir, tables = sys.argv[1], sys.argv[2:]

TARGET_LOW, TARGET_HIGH = 36, 80        # groups, from the second chapter on
BALLS_A_GROUP = 6                       # a group a player can read and complete
FRAMED_LEVELS = 18
SEVEN = ['The_Meadow', 'The_Coil', 'The_Tower', 'The_Silhouettes', 'The_Arcade', 'The_Reveal', 'The_Big_Top']
SCENE = {'The_Meadow': 'Meadow', 'The_Coil': 'Desert', 'The_Tower': 'Mountains', 'The_Silhouettes': 'Aurora',
         'The_Arcade': 'Neon City', 'The_Reveal': 'Cavern', 'The_Big_Top': 'Big Top'}

rows = {}
for path in tables:
    for line in io.open(path, encoding='utf-8', errors='replace'):
        t = line.split()
        if len(t) < 19 or not t[0].isdigit() or not t[3].isdigit(): continue
        shots = None if t[9] == '-' else float(t[9])
        rows[int(t[0])] = dict(no=int(t[0]), name=t[1], block=t[2], balls=int(t[3]), col=int(t[4]), grp=int(t[5]), clr=int(t[6]),
                               shots=shots, x=None if t[11] == '-' else float(t[11]), nowhere=int(t[12].rstrip('%')),
                               top=int(t[14].rstrip('%')), swings=float(t[18]), flags=' '.join(t[19:]))

entries = json.load(io.open(os.path.join(levels_dir, 'Levels.json'), encoding='utf-8-sig'))['levels']
for i, e in enumerate(entries, 1):
    r = rows.get(i)
    if r is None: continue
    level = json.load(io.open(os.path.join(levels_dir, e['file']), encoding='utf-8-sig'))
    r['tall'] = level['map']['l'] > FRAMED_LEVELS
    kinds = {c.get('k') for col in level['map']['b'] for cell in col for c in cell if isinstance(c, dict) and c.get('k')}
    r['kinds'] = len(kinds)


def needs(r):
    out = []
    if r['clr'] <= 4: out.append('loses %d of 8' % (8 - r['clr']))
    if r['top'] >= 50: out.append('one shot takes %d %%' % r['top'])
    if r['nowhere'] >= 25: out.append('%d %% dead rounds' % r['nowhere'])
    elif r['x'] is not None and r['x'] >= 2: out.append('deals spread x%.1f' % r['x'])
    if r['grp'] < TARGET_LOW:
        room = r['balls'] // BALLS_A_GROUP
        out.append('groups %d -> %d+' % (r['grp'], TARGET_LOW) + (' (room for %d)' % room if room >= TARGET_LOW else ' (only %d balls: grow it)' % r['balls']))
    elif r['grp'] > TARGET_HIGH: out.append('long: %d groups' % r['grp'])
    return out


def line(r):
    shots = '-' if r['shots'] is None else '%g' % r['shots']
    n = needs(r)
    return '| %d | %s%s | %d | %d | %s | %.1f | %s |' % (r['no'], r['name'], ' (tall)' if r['tall'] else '', r['balls'], r['grp'], shots,
                                                         r['swings'], '; '.join(n) if n else '**in the target**')


head = '| # | Level | Balls | Groups | Shots | Swings | What it needs |\n|---|---|---|---|---|---|---|'
ready = 0
for block in SEVEN:
    own = sorted((r for r in rows.values() if r['block'] == block), key=lambda r: r['no'])
    if block == 'The_Meadow':
        print(f'\n**{SCENE[block]}** ({block.replace("_", " ")}): the tutorial chapter, outside the target. Groups '
              + ', '.join(str(r['grp']) for r in own) + '; shots ' + ', '.join('-' if r['shots'] is None else '%g' % r['shots'] for r in own))
        continue
    fine = sum(1 for r in own if not needs(r))
    ready += fine
    print(f'\n**{SCENE[block]}** ({block.replace("_", " ")}): {fine} of {len(own)} in the target\n\n' + head)
    for r in own: print(line(r))

bench = [r for r in rows.values() if r['block'] not in SEVEN]
print(f'\n{ready} of the 60 levels of chapters two to seven are in the target as they stand.')
good = sorted((r for r in bench if r['clr'] >= 7 and r['top'] < 50 and r['nowhere'] < 25 and r['balls'] // BALLS_A_GROUP >= TARGET_LOW),
              key=lambda r: (-(TARGET_LOW <= r['grp'] <= TARGET_HIGH), -r['swings'], -r['grp']))
print(f'\n**The bench** ({len(good)} of the {len(bench)} levels of the seven chapters outside v1.0 that clear, have no one-shot drop, '
      f'no dead deal and the balls for {TARGET_LOW} groups)\n\n' + head.replace('| Level |', '| Level (chapter) |'))
for r in good:
    print(line(r).replace('| %s' % r['name'], '| %s (%s)' % (r['name'], r['block'].replace('The_', '')), 1))

small = sum(1 for r in rows.values() if r['block'] in SEVEN[1:] and r['balls'] // BALLS_A_GROUP < TARGET_LOW)
print(f'\n{small} of the 60 have fewer than {TARGET_LOW * BALLS_A_GROUP} balls, too few for {TARGET_LOW} groups of {BALLS_A_GROUP}.')
