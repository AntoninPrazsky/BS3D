"""Write a copy of a level without its glass balls (kind 2), or without the glass of the first N tiers from the top."""
import json, sys
src, dst = sys.argv[1], sys.argv[2]
level = json.load(open(src, encoding='utf-8'))
cells = level['map']['b']
gone = 0
for plane in cells:
    for column in plane:
        for l, ball in enumerate(column):
            if ball is not None and ball.get('k') == 2:
                column[l] = None; gone += 1
level['name'] = 'ConcertinaOut'
json.dump(level, open(dst, 'w', encoding='utf-8'))
print('removed', gone)
