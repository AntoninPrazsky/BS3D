"""Puts every Testbed command line the skills, the tools and the documents write through `Testbed.exe checkargs` (#1458):

    python .claude/skills/verify/check-command-lines.py [--exe <Testbed.exe>] [--log <file>] [--list]

Build the Testbed first (`dotnet build Testbed.sln -c Release`): what is checked is the parser of that build, and the
default is the newer of the Debug and the Release exe. Every line is one start of the exe that opens no window and ends
at once. A line it refuses is printed with where it is written and why: the line is wrong, or the parser is. Exit code 1
when one was refused, 0 when none was. A sweep to run by hand after renaming an argument, changing a range or adding an
example, not a gate.

What is read: the code spans and the fenced blocks of the .md files, a `-GameArgs @(...)` list wherever it is written,
and the argument strings of the scripts that start the Testbed.

What is filled in, so that a line written as a shape is checked too: `<a|b>` is every one of its choices, `<1..22>` both
ends, a name in brackets, `$variable`, `...` and `x,y,z` the example FILL has for that argument. A map that is written
as a placeholder, or that only its reader has, is Full.json. A relative map is looked for from the directories the
documents write from (PLACES), and the line runs in the one that has it.

What is left out, each counted and in the log: a line of another program (it names BS3D.exe or MapEditor.exe, or it
carries an argument the Testbed has not and the Game or the editor has), a code span with other words beside its
arguments (a log line, mostly), and an argument named alone with no value (`arena=`). A lone `name=value` that no program has is listed in the
log as "no program's": most are a log line's or a formula's, but an argument renamed under a document lands there too.
"""
import argparse
import concurrent.futures
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
SOURCES = re.compile(r'^(docs/.*\.md|\.claude/.*\.(md|ps1|py)|Tools/.*\.(ps1|cmd)|\.github/.*\.yml|(CLAUDE|BestPractices|README)\.md)$')
# The journal says what was run on its day, under the arguments of that day
LEFT_OUT = re.compile(r'^docs/agent-notes')
# The directories a document's relative map is written against, in the order they are tried
PLACES = ['', 'Testbed', 'Testbed/Maps', 'Game']
A_MAP = 'Testbed/Maps/Full.json'

# One example a value where the text has a placeholder. A name that is missing here is filled with 1
FILL = {
    'aim': '6:30:20', 'alt': 'ssaa=1;ssaa=2', 'arena': 'all,-cap', 'at': '8:F10', 'balls': 'gem', 'campos': '0,-4,30',
    'camtarget': '0,-8,0', 'clock': '600', 'colourcue': 'motif', 'drop': '3:0:10:0', 'exposure': '1.2', 'fov': '45',
    'fpscap': '400', 'height': '900', 'hold': 'A:10:14', 'rmb': '8:14', 'scene': 'meadow', 'sceneseed': '0',
    'shadowmap': '4096', 'shot': '5,8', 'shotframe': '150,240', 'softness': '3:0.5', 'sunbearing': '180',
    'sunheight': '30', 'switchmap': A_MAP, 'weather': 'clear', 'width': '1600',
}
SCENE_LAYERS = ('volcano', 'aurora', 'cavern', 'meadow', 'mountain', 'forest', 'mars', 'outback')
FILL.update({name: 'all' for name in SCENE_LAYERS})

# Scripts that start whichever program -Exe names, the Testbed too
FOR_EITHER = {'.claude/skills/benchmark/benchmark.ps1'}

# Written wrong on purpose, to say what a wrong one does, or no command line at all
NOT_A_LINE = {('docs/game-shell/command-line-and-run-log.md', 'fpscap=abc'), ('docs/website.md', 'alt=""'),
              ('docs/testbed/capture-and-measurement.md', 'volcano=-plume')}

OTHER_PROGRAM =re.compile(r'BS3D(\.exe)?\b(?!-)|MapEditor|LevelGen|ScoreSim|MusicBake|SemanticSearch|WindingCheck|DocDrift|LatticeProbe|'
                           r'IlDiff|play-latest|\badb\b|\bam start\b|\bgit\b|\bgh\b|\bcurl\b|\bpython\b|sd-cli|Game\.csproj')
TESTBED = re.compile(r'(?:Testbed\.exe|--project\s+Testbed\\Testbed\.csproj(?:\s+-c\s+\w+)?(?:\s+--)?)["\']?(?=\s|$)(.*)$', re.S)
TOKEN = re.compile(r'(?:[^\s"\'<]|"[^"]*"|\'[^\']*\'|<[^>]*>)+')
NAMED = re.compile(r'^([A-Za-z][A-Za-z0-9]*)=(.*)$', re.S)
LINE_NUMBER = re.compile(r'\n')


def names_of(path, pattern):
    with open(os.path.join(ROOT, path), encoding='utf-8-sig') as f:
        return {name.lower() for name in re.findall(pattern, f.read())}


# The programs' own lists, read off their sources: which program a bare example is written for
TESTBED_NAMES = names_of('Testbed/Diagnostics/TestOptions.Arguments.cs',
                         r'(?:Flag|FlagOrValue|Value|Whole|Number|Switch|Entries|Schedule|Layers<\w+>|new Argument)\("(\w+)"')
TESTBED_FLAGS = names_of('Testbed/Diagnostics/TestOptions.Arguments.cs', r'Flag\("(\w+)"')
OTHER_NAMES = (names_of('Game/LaunchOptions.cs', r'Row\.\w+(?:<\w+>)?\("(\w+)"')
               | names_of('Game/ScriptedPlay.cs', r'StartsWith\("(\w+)=')
               | names_of('MapEditor/Program.cs', r'TryOption\(arg, "(\w+)="')) - TESTBED_NAMES


class Line:
    """A command line as it is written, and where."""

    def __init__(self, path, number, text, certain):
        self.path, self.number, self.text = path, number, ' '.join(text.split())
        self.certain = certain  # a script's own list for the Testbed; a document's line says so by naming Testbed.exe

    @property
    def where(self):
        return f'{self.path}:{self.number}'


def files():
    listed = subprocess.run(['git', '-C', ROOT, 'ls-files'], capture_output=True, text=True, check=True).stdout.split('\n')
    return [path for path in listed if SOURCES.match(path) and not LEFT_OUT.match(path) and path != own_path()]


def own_path():
    return os.path.relpath(os.path.abspath(__file__), ROOT).replace('\\', '/')


def lines_of(path):
    with open(os.path.join(ROOT, path), encoding='utf-8-sig') as f:
        text = f.read()

    def number(at):
        return len(LINE_NUMBER.findall(text, 0, at)) + 1

    # A list handed to screenshot.ps1, in a document or in a script's own header (where every line opens with a #)
    for match in re.finditer(r'-GameArgs\s+@\((.*?)\)', text, re.S):
        before = text[max(0, match.start() - 400):match.start()].split('```')[-1]
        if '-Exe' in before and 'Testbed' not in before.split('-Exe')[-1]:
            continue
        yield Line(path, number(match.start()), ' '.join(re.findall(r"'([^']*)'", match.group(1))), True)

        text = text[:match.start()] + re.sub(r'[^\n]', ' ', match.group()) + text[match.end():]

    if path.endswith('.md'):
        yield from lines_of_document(path, text, number)
    elif (path in FOR_EITHER or 'Testbed.exe' in text) and path.endswith(('.ps1', '.cmd')):
        # A script's argument strings, one by one: an argument is judged by itself, so a list built in pieces is whole
        for match in re.finditer(r'"((?:`"|[^"\n])*)"|\'([^\'\n]*)\'', text):
            string = (match.group(1) or match.group(2) or '').replace('`"', ' ').replace('$($v.fov)', '<fov>')
            start = text.rfind('\n', 0, match.start()) + 1
            if text[start:match.start()].lstrip().startswith('#') or '-GameArgs' in text[start:match.start()]:
                continue
            if any(token.lower() in TESTBED_FLAGS or NAMED.match(token) and NAMED.match(token).group(1).lower() in TESTBED_NAMES
                   for token in string.split()):
                yield Line(path, number(match.start()), string, True)


def lines_of_document(path, text, number):
    fences = [(m.start(1), m.end(1)) for m in re.finditer(r'^[ \t]*```[^\n]*\n(.*?)^[ \t]*```', text, re.S | re.M)]
    for start, end in fences:
        block = re.sub(r'[`^\\][ \t]*\n[ \t]*', lambda m: ' ' * len(m.group()), text[start:end])
        at = start
        for row in block.split('\n'):
            written = re.sub(r'(^|\s)#.*$', '', row)
            yield Line(path, number(at), written, False)
            at += len(row) + 1

    outside = text
    for start, end in fences:
        outside = outside[:start] + re.sub(r'[^\n]', ' ', outside[start:end]) + outside[end:]
    outside = outside.replace('```', '   ')
    for match in re.finditer(r'(`+)(.+?)\1', outside, re.S):
        yield Line(path, number(match.start()), match.group(2), False)


def a_map(token):
    return token.endswith('.json') or '<' in token or token.startswith('$')


def expanded(name, value):
    """The values a written one stands for: itself, every choice of `<a|b>`, both ends of `<a..b>`, or FILL's example."""
    example = FILL.get(name.lower(), '1')
    value = value.replace('motif:N', 'motif:1')
    value = value.strip('"\'').rstrip('…').rstrip(';,') if value not in ('', '…') else value
    shape = re.fullmatch(r'<([^<>]*)>', value)
    if shape:
        choices = shape.group(1).split('|')
        ends = re.fullmatch(r'(-?[\d.]+?)(?:\.\.|…)(-?[\d.]+)(?:\|(\w+))?', shape.group(1))
        if ends:
            return [end for end in ends.groups() if end]
        return choices if len(choices) > 1 and all(re.fullmatch(r'[\w.:-]+', c) for c in choices) else [example]
    choices = re.search(r'<([\w.:-]+(?:\|[\w.:-]+)+)>', value) or re.fullmatch(r'([\w.:-]+(?:\|[\w.:-]+)+)', value)
    if choices:
        return [value.replace(choices.group(), choice) for choice in choices.group(1).split('|')]
    if '…' in value or '...' in value or '<' in value or '$' in value or value in ('N', 'n', 'x,y,z', 'W', 'H', 'M'):
        return [example]
    return [value]


def classify(line):
    """What to do with a line: ('check', [argument lists], directory), or a reason to leave it out, or None (no line)."""
    text = line.text
    if (line.path, text) in NOT_A_LINE:
        return ('wrong on purpose, or no line',)
    # `shadow=0;shadow=1` is what an alt= is given, quoted without it
    if re.fullmatch(r'\w+=[^\s;]+(;\w+=[^\s;]+)+', text) and not text.startswith('alt='):
        text = 'alt=' + text
    testbed = TESTBED.search(text)
    if testbed:
        text = re.sub(r'\s-(ArgumentList|RedirectStandardOutput|PassThru)\b.*$', '', testbed.group(1))
        if '-ArgumentList' in testbed.group(1):
            text = testbed.group(1).split('-ArgumentList')[1].split(' -')[0].replace("','", ' ').replace("'", ' ')
        if not text.strip():
            return None
    elif OTHER_PROGRAM.search(text):
        return ('of another program',) if re.search(r'\b\w+=', text) else None

    tokens = [token.strip('"\'') if not NAMED.match(token) else token for token in TOKEN.findall(text)]
    tokens = [token.strip('[]') for token in tokens if token.strip('[]…') and token not in ('and', '+', '/', '...')]
    if not tokens:
        return None

    named = [NAMED.match(token) for token in tokens]
    if not testbed and not line.certain:
        # A bare code span: a command line only where every word of it is an argument, or a map in front of them
        if not any(named):
            return None
        for token, match in zip(tokens, named):
            # A map's name without its .json is a line all the same, and one the Testbed refuses
            if not (match or token.lower() in TESTBED_NAMES | OTHER_NAMES or token.endswith('.json')
                    or os.path.isfile(os.path.join(ROOT, 'Testbed', 'Maps', token + '.json'))):
                ours = any(m and m.group(1).lower() in TESTBED_NAMES and m.group(2) for m in named)
                return ('words beside its arguments',) if ours else None

    names = {match.group(1).lower() if match else token.lower() for token, match in zip(tokens, named)
             if match or not a_map(token)}
    if not testbed and names & OTHER_NAMES:
        return ('of another program',)
    if len(tokens) == 1 and named[0] and not named[0].group(2) and named[0].group(1).lower() in TESTBED_NAMES:
        return ('a name alone',)
    if len(tokens) == 1 and named[0] and not testbed and names - TESTBED_NAMES:
        return ("no program's",)

    directory = ROOT
    choices = []
    for token, match in zip(tokens, named):
        if match:
            choices.append([f'{match.group(1)}={value}' for value in expanded(*match.groups())])
        elif a_map(token):
            relative = token.replace('\\', '/')
            place = next((p for p in PLACES if os.path.isfile(os.path.join(ROOT, p, relative))), None)
            if place is None:
                choices.append([os.path.join(ROOT, A_MAP)])
            else:
                directory = os.path.join(ROOT, place)
                choices.append([token])
        else:
            choices.append([token])

    # One launch a choice of the longest list: the others go round with it, so that every choice is in one
    launches = [[options[i % len(options)] for options in choices] for i in range(max(map(len, choices)))]
    return 'check', launches, directory


def ask(exe, arguments, directory):
    run = subprocess.run([exe, 'checkargs'] + arguments, cwd=directory, capture_output=True, encoding='utf-8', errors='replace',
                         timeout=60)
    said = [row for row in run.stdout.splitlines() if row.startswith('[args] ')]
    return run.returncode, said


def newest_exe():
    built = [os.path.join(ROOT, 'Testbed', 'bin', *folder, 'net10.0-windows', 'Testbed.exe') for folder in (['Release'], [])]
    built = [path for path in built if os.path.isfile(path)]
    return max(built, key=lambda path: os.path.getmtime(path[:-4] + '.dll')) if built else None


def main():
    parser = argparse.ArgumentParser(description='Checks every Testbed command line the repository writes')
    parser.add_argument('--exe', default=newest_exe())
    parser.add_argument('--log', help='every line, what it was checked as and the answer')
    parser.add_argument('--list', action='store_true', help='print every line checked, not only the refused')
    options = parser.parse_args()
    if not options.exe or not os.path.isfile(options.exe):
        sys.exit('No Testbed.exe: dotnet build Testbed.sln -c Release')

    # Each line runs from a directory of its own, which a relative path would be looked for in
    options.exe = os.path.abspath(options.exe)
    log = [f'exe: {options.exe}']
    checked, left_out = [], {}
    read = files()
    for path in read:
        for line in lines_of(path):
            verdict = classify(line)
            if verdict is None:
                continue
            if verdict[0] == 'check':
                checked.append((line, verdict[1], verdict[2]))
            else:
                left_out.setdefault(verdict[0], []).append(line)

    launches = {}
    for line, lists, directory in checked:
        for arguments in lists:
            launches.setdefault((directory, tuple(arguments)), None)
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        for key, answer in zip(launches, pool.map(lambda key: ask(options.exe, list(key[1]), key[0]), launches)):
            launches[key] = answer

    refused = 0
    for line, lists, directory in checked:
        faults = []
        for arguments in lists:
            code, said = launches[(directory, tuple(arguments))]
            log.append(f'{"ok     " if code == 0 else "REFUSED"} {line.where}: {" ".join(arguments)}')
            if code != 0:
                faults += [row for row in said if ' Refused ' in row] or [f'exit code {code}: {" ".join(said)}']
        if options.list or faults:
            print(f'{line.where}: {line.text}')
        for fault in dict.fromkeys(faults):
            print(f'    {fault}')
            log.append(f'        {fault}')
        refused += bool(faults)

    for reason, lines in sorted(left_out.items()):
        log += [f'left out ({reason}) {line.where}: {line.text}' for line in lines]
    where = len({line.path for line, _, _ in checked})
    summary = [f'{len(checked)} Testbed line(s) in {where} of the {len(read)} files read, {len(launches)} different launch(es): '
               f'{refused} line(s) refused']
    summary += [f'left out, {reason}: {len(lines)}' for reason, lines in sorted(left_out.items())]
    print('\n'.join(summary))
    if options.log:
        with open(options.log, 'w', encoding='utf-8', newline='\n') as f:
            f.write('\n'.join(summary + log) + '\n')
    return 1 if refused else 0


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main())
