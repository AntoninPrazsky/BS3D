# How near two neighbouring letters' balloon skins come while the waves pass, from the meshes Blender renders
# (#1293). A kern is set on the letters at rest; a swelling letter grows towards its neighbour, so whether the
# pair still clears is a question for the swollen frames.
#
#   blender --background --factory-startup --python build_logo.py -- --aspect 16:9 --backdrop 1 --blend out\anim.blend
#   blender --background out\anim.blend --python check_kerning.py -- 62 160
#   blender --background out\anim.blend --python check_kerning.py -- 62 160 1 "SHOOTER 5 T" "SHOOTER 6 E"
#
# After --: the first and the last frame, the step (1), and the two letters by their objects' names, the left
# one first (the second O and the T of SHOOTER, the one pair KERNING draws together). It prints, frame by
# frame, the least distance between the two skins and where it is, and ends with an error when a face of one
# crosses a face of the other on any frame. The distance is between vertices, so it is true to about a face's
# size (0.004 of a cap height). Only the halves that face each other are looked at, which is what makes a
# frame take seconds and not minutes; that half is cut at each letter's own middle, so the two letters have to
# be named in the order they stand.
import sys

import bpy
import numpy
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

SKIN = "BS3D Balloon"

arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(arguments) < 2:
    raise SystemExit("[kerning] check_kerning.py -- <first frame> <last frame> [step] [left letter] [right letter]")
first, last = int(arguments[0]), int(arguments[1])
step = int(arguments[2]) if len(arguments) > 2 else 1
names = (arguments[3] if len(arguments) > 3 else "SHOOTER 4 O", arguments[4] if len(arguments) > 4 else "SHOOTER 5 T")
for name in names:
    if name not in bpy.data.objects:
        raise SystemExit("[kerning] The scene has no letter called %s" % name)
left, right = (bpy.data.objects[name] for name in names)
scene = bpy.context.scene


def facing_half(item, depsgraph, towards_right):
    """The half of a letter's skin that faces its neighbour: its points in the scene's space, and its faces."""
    shown = item.evaluated_get(depsgraph)
    mesh = shown.to_mesh()
    skins = [index for index, material in enumerate(mesh.materials) if material and material.name == SKIN]
    points = numpy.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", points)
    world = numpy.array(shown.matrix_world)
    points = points.reshape(-1, 3) @ world[:3, :3].T + world[:3, 3]
    corners_of = numpy.empty(len(mesh.polygons), dtype=numpy.int32)
    mesh.polygons.foreach_get("loop_total", corners_of)
    if not (corners_of == 4).all():
        raise SystemExit("[kerning] %s has faces that are not quads" % item.name)
    corners = numpy.empty(len(mesh.loops), dtype=numpy.int32)
    mesh.loops.foreach_get("vertex_index", corners)
    faces = corners.reshape(-1, 4)
    material = numpy.empty(len(mesh.polygons), dtype=numpy.int32)
    mesh.polygons.foreach_get("material_index", material)
    shown.to_mesh_clear()

    middle = world[0, 3]
    on_side = points[:, 0] > middle if towards_right else points[:, 0] < middle
    faces = faces[numpy.isin(material, skins) & on_side[faces].all(axis=1)]
    if not len(faces):
        raise SystemExit("[kerning] %s has no skin of the material %s" % (item.name, SKIN))
    used = numpy.unique(faces)
    place = numpy.full(len(points), -1, dtype=numpy.int64)
    place[used] = numpy.arange(len(used))
    return points[used], place[faces]


print("[kerning] %s and %s, frames %d to %d" % (names[0], names[1], first, last))
nearest, crossed = None, []
for frame in range(first, last + 1, step):
    scene.frame_set(frame)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    points_left, faces_left = facing_half(left, depsgraph, True)
    points_right, faces_right = facing_half(right, depsgraph, False)
    tree = KDTree(len(points_left))
    for index, point in enumerate(points_left):
        tree.insert(point, index)
    tree.balance()
    apart, where = min((tree.find(point)[2], at) for at, point in enumerate(points_right))
    crossing = len(BVHTree.FromPolygons(points_left.tolist(), faces_left.tolist())
                   .overlap(BVHTree.FromPolygons(points_right.tolist(), faces_right.tolist())))
    spot = points_right[where]
    print("[kerning] frame %3d: %.4f apart, at (%.2f, %.2f, %.2f) on the %s%s"
          % (frame, apart, spot[0], spot[1], spot[2], names[1], ", %d FACES CROSS" % crossing if crossing else ""))
    if nearest is None or apart < nearest[0]:
        nearest = (apart, frame)
    if crossing:
        crossed.append(frame)
print("[kerning] nearest: %.4f at frame %d" % nearest)
if crossed:
    raise SystemExit("[kerning] The two letters run into each other on %d frames, the first of them %d"
                     % (len(crossed), crossed[0]))
