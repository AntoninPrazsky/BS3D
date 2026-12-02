"""Powers and roots whose guard against a negative number the shader compiler took away (#1252).

    python Tools/shader-sine-guards.py [part of an effect's name ...]

The compiler takes sin() and cos() to lie within 1 and removes every saturate() and max(.., 0) that only matters past it, while
Direct3D lets a GPU's sine be 0.0008 past it. So pow(saturate(0.5 + 0.5 * sin(x)), 1.8) reads guarded in the source and is not:
a NaN on a card whose sine overshoots, and nothing at all on the card it was written on. The source cannot show it, the compiled
program can: this compiles every entry point of every effect (Prazsky.Shaders' and GamePi's, for Direct3D 11) and walks the
bytecode with the range each register can hold, a sine being +-1.0008. A log, sqrt or rsq whose argument comes out a hair under zero
is printed; a pow is a log there. The cure is a limit above zero, max(.., 1e-6): BS3DLibs/Prazsky.Shaders/Content/Shaders/Finite.fxh.

What it does not see: a value that went through a loop, a texture, a division or a constant buffer has no known range and is never
reported. Windows only (d3dcompiler_47.dll), no packages. Exits 1 when something was found or did not compile.
"""
import ctypes as C
import glob
import io
import os
import re
import sys

#How far past 1 a sine or a cosine may come back (the Direct3D 11.3 functional specification, sincos)
SINE_ERROR = 0.0008
#A lower bound under this is a number that is really negative, or one nothing is known of; the shader means it or guards it
HAIR = 0.05

INF = float('inf')
UNKNOWN = (-INF, INF)
LANES = {'x': 0, 'y': 1, 'z': 2, 'w': 3}
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

compiler = C.WinDLL('d3dcompiler_47.dll')
compiler.D3DCompile.argtypes = [C.c_char_p, C.c_size_t, C.c_char_p, C.c_void_p, C.c_void_p, C.c_char_p, C.c_char_p, C.c_uint, C.c_uint,
                                C.POINTER(C.c_void_p), C.POINTER(C.c_void_p)]
compiler.D3DDisassemble.argtypes = [C.c_char_p, C.c_size_t, C.c_uint, C.c_char_p, C.POINTER(C.c_void_p)]


class Macro(C.Structure):
    _fields_ = [('name', C.c_char_p), ('value', C.c_char_p)]


def blob(pointer):
    if not pointer.value: return b''
    table = C.cast(C.cast(pointer, C.POINTER(C.c_void_p))[0], C.POINTER(C.c_void_p))
    data = C.WINFUNCTYPE(C.c_void_p, C.c_void_p)(table[3])(pointer)
    size = C.WINFUNCTYPE(C.c_size_t, C.c_void_p)(table[4])(pointer)
    return C.string_at(data, size)


def assembly(path, entry, profile):
    """The program's bytecode as text, or None and the compiler's last line. As MGFXC compiles it: its macros, O3, legacy syntax."""
    #A technique may carry its own function's name, which MGFXC never sees: it takes the techniques out first
    text = re.sub(r'^technique\s+\w+\s*\{.*?^\};?', '', io.open(path, encoding='utf-8-sig').read(), flags=re.S | re.M).encode()
    macros = (Macro * 4)((b'MGFX', b'1'), (b'HLSL', b'1'), (b'SM4', b'1'), (None, None))
    code, errors, listing = C.c_void_p(), C.c_void_p(), C.c_void_p()
    failed = compiler.D3DCompile(text, len(text), path.encode(), C.cast(macros, C.c_void_p), C.c_void_p(1), entry.encode(), profile.encode(),
                                 (1 << 12) | (1 << 15), 0, C.byref(code), C.byref(errors))
    if failed: return None, blob(errors).decode(errors='replace').strip().split('\n')[0]

    program = blob(code)
    compiler.D3DDisassemble(program, len(program), 0, b'', C.byref(listing))
    return [l.strip() for l in blob(listing).decode().split('\n') if l.strip('\0 \t\r') and not l.startswith('//')], None


def operands(text):
    parts, depth, part = [], 0, ''
    for c in text:
        depth += (c in '([') - (c in ')]')
        if c == ',' and depth == 0:
            parts.append(part.strip())
            part = ''
        else: part += c
    return parts + [part.strip()]


def times(a, b):
    products = [0.0 if x == 0 or y == 0 else x * y for x in a for y in b]
    return min(products), max(products)


def union(a, b): return min(a[0], b[0]), max(a[1], b[1])


def walk(lines):
    """The (line, range) of every log, sqrt and rsq whose argument can be a hair under zero."""
    known, saved, found = {}, [], []

    def read(operand, lane):
        negated = operand.startswith('-')
        operand = operand.lstrip('-')
        absolute = operand.startswith('|')
        operand = operand.strip('|')

        value = UNKNOWN
        if operand.startswith('l('):
            numbers = operand[2:-1].split(',')
            try: value = (float(numbers[lane if len(numbers) > 1 else 0]),) * 2
            except ValueError: pass
        else:
            register = re.match(r'(r\d+)(?:\.([xyzw]+))?$', operand)
            if register:
                swizzle = register.group(2) or 'xyzw'
                value = known.get((register.group(1), LANES[swizzle[min(lane, len(swizzle) - 1)]]), UNKNOWN)

        if absolute: value = (0.0 if value[0] <= 0 <= value[1] else min(abs(value[0]), abs(value[1])), max(abs(value[0]), abs(value[1])))
        return (-value[1], -value[0]) if negated else value

    for line in lines:
        parsed = re.match(r'(\w+)(?:\([^)]*\))*(?:\s+(.*))?$', line)
        if not parsed or parsed.group(1).startswith('dcl'): continue
        op, parts = parsed.group(1), operands(parsed.group(2) or '')

        #Both ways through an if are walked and joined; a loop's registers are given up
        if op.startswith('if_'): saved.append([dict(known), None])
        elif op == 'else': saved[-1][1], known = known, saved[-1][0]
        elif op == 'endif':
            before, other = saved.pop()
            other = before if other is None else other
            known = {k: union(v, other[k]) for k, v in known.items() if k in other}
        elif op in ('loop', 'endloop', 'switch', 'case', 'default', 'endswitch'): known = {}
        if op.startswith('if_') or op in ('else', 'endif', 'loop', 'endloop', 'switch', 'case', 'default', 'endswitch'): continue

        saturated = op.endswith('_sat')
        op = op[:-4] if saturated else op
        written = {}
        for target in parts[:2] if op == 'sincos' else parts[:1]:
            register = re.match(r'(r\d+)\.([xyzw]+)$', target)
            for lane in [LANES[c] for c in register.group(2)] if register else [0]:
                value = UNKNOWN
                if op == 'sincos': value = (-1 - SINE_ERROR, 1 + SINE_ERROR)
                elif op == 'mov': value = read(parts[1], lane)
                elif op == 'movc': value = union(read(parts[2], lane), read(parts[3], lane))
                elif op == 'frc': value = (0.0, 1.0)
                elif op == 'exp': value = (0.0, INF)
                elif op in ('max', 'min'):
                    a, b = read(parts[1], lane), read(parts[2], lane)
                    pick = max if op == 'max' else min
                    value = (pick(a[0], b[0]), pick(a[1], b[1]))
                elif op == 'add':
                    a, b = read(parts[1], lane), read(parts[2], lane)
                    value = (a[0] + b[0], a[1] + b[1])
                elif op in ('mul', 'mad'):
                    value = times(read(parts[1], lane), read(parts[2], lane))
                    #A square is never negative, nor is minus a square positive
                    if parts[1] == parts[2]: value = (max(value[0], 0.0), value[1])
                    elif parts[1].lstrip('-') == parts[2].lstrip('-'): value = (value[0], min(value[1], 0.0))
                    if op == 'mad':
                        c = read(parts[3], lane)
                        value = (value[0] + c[0], value[1] + c[1])
                elif op in ('log', 'sqrt', 'rsq'):
                    argument = read(parts[1], lane)
                    if -HAIR < argument[0] < 0: found.append((line, argument))
                    if op != 'log': value = (0.0, INF)

                if value[0] != value[0] or value[1] != value[1]: value = UNKNOWN
                if saturated: value = (min(max(value[0], 0.0), 1.0), min(max(value[1], 0.0), 1.0))
                if register: written[register.group(1), lane] = value
        known.update(written)

    return found


def entries(path):
    """The entry points of an effect's techniques, and of those its includes declare."""
    text = io.open(path, encoding='utf-8-sig').read()
    for include in re.findall(r'#include "([^"]+)"', text):
        included = os.path.join(os.path.dirname(path), include)
        if os.path.exists(included): text += io.open(included, encoding='utf-8-sig').read()
    text = re.sub(r'//[^\n]*', '', text)

    #A technique a macro writes names its entry point only as the macro's argument, so the pixel shaders are found by name too
    return sorted(set(re.findall(r'(Vertex|Pixel)Shader\s*=\s*compile\s+\w+\s+(\w+)\s*\(', text))
                  | {('Pixel', name) for name in re.findall(r'\b(\w+PS)\s*\(\s*\w+Output\w*\s+input', text)})


def main():
    paths = sorted(glob.glob(ROOT + '/BS3DLibs/Prazsky.Shaders/Content/Shaders/*.fx') + glob.glob(ROOT + '/GamePi/Shaders/*.fx'))
    paths = [p for p in paths if len(sys.argv) < 2 or any(a.lower() in os.path.basename(p).lower() for a in sys.argv[1:])]

    programs = checked = hits = failures = 0
    for path in paths:
        name = os.path.relpath(path, ROOT).replace(os.sep, '/')
        for stage, entry in entries(path):
            lines, error = assembly(path, entry, 'vs_5_0' if stage == 'Vertex' else 'ps_5_0')
            if lines is None:
                failures += 1
                print(f'{name} {entry}: does not compile here: {error}')
                continue
            programs += 1
            checked += sum(1 for line in lines if re.match(r'(log|sqrt|rsq)\b', line))
            for line, (low, high) in walk(lines):
                hits += 1
                print(f'{name} {entry}: "{line}" can read {low:.4f} (to {high:.4f})')

    print(f'{programs} programs, {checked} logarithms and roots: {hits} can read a hair under zero, {failures} programs did not compile')
    return 1 if hits or failures else 0


if __name__ == '__main__':
    sys.exit(main())
