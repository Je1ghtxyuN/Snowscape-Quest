"""Export the workshop props with Blender in background mode. See README.md."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

SOURCE = Path(__file__).resolve().parent
DEST = SOURCE.parents[1] / 'Assets/Snowscape/Props/Editor/Blender'
PROPS = ('SnowyWell', 'SnowyBarrel1', 'SnowyBarrels3')


def pigment(material):
    """Workshop.shader decodes sRGB and uses the raw alpha byte as a finish ID."""
    finish = material.get("finish")
    if not isinstance(finish, int) or not 0 <= finish <= 11:
        raise ValueError(f"Check the finish property on {material.name}")
    def srgb(v):
        return 12.92*v if v <= .0031308 else 1.055*v**(1/2.4) - .055
    return tuple(srgb(v) for v in material.diffuse_color[:3]) + (finish/255,)


def collect():
    graph = bpy.context.evaluated_depsgraph_get()
    points, faces, normals, uvs, colors = [], [], [], [], []
    # After FBX's Y-up conversion and Unity's reflection, Blender X,Y,Z map
    # to local X,Z,Y. Keep mesh coordinates independent of the FBX root.
    turn = Matrix.Diagonal((-1, -1, 1, 1))
    for src in sorted(bpy.context.visible_objects, key=lambda obj: obj.name):
        if src.type != 'MESH':
            continue
        obj = src.evaluated_get(graph)
        mesh = obj.data
        basis = turn @ obj.matrix_world
        inverse = basis.to_3x3().inverted().transposed()
        mirrored = basis.to_3x3().determinant() < 0
        start = len(points)
        points.extend(basis @ v.co for v in mesh.vertices)
        if not mesh.uv_layers.active:
            raise ValueError(f'Missing UVs on {src.name}')
        uv = mesh.uv_layers.active.data
        m = [pigment(slot.material) for slot in obj.material_slots]
        cn = mesh.corner_normals
        mesh.calc_loop_triangles()
        for face in mesh.loop_triangles:
            order = tuple(reversed(face.loops)) if mirrored else face.loops
            ids = [start + mesh.loops[k].vertex_index for k in order]
            a, b, c = (points[j] for j in ids)
            if (b-a).cross(c-a).length_squared < 1e-18:
                continue
            faces.append(ids)
            for k in order:
                normals.append((inverse @ cn[k].vector).normalized())
                uvs.append(uv[k].uv[:])
                colors.append(m[face.material_index])
    return points, faces, normals, uvs, colors


def bake_shade(points, faces, normals, colors):
    # Short-range, cosine-weighted visibility. No light direction or sky is
    # baked. Keep the finish byte intact even in deep crevices.
    tree = BVHTree.FromPolygons(points, faces, all_triangles=True)
    rays = []
    for i in range(32):
        a = i * 2.39996323
        q = (i+.5)/32
        rays.append(Vector((math.cos(a)*math.sqrt(q), math.sin(a)*math.sqrt(q), math.sqrt(1-q))))
    cache = {}
    for i, (normal, color) in enumerate(zip(normals, colors)):
        j = faces[i//3][i%3]
        key = (j, normal.to_tuple(4))
        if key not in cache:
            rotate = normal.to_track_quat('Z', 'Y')
            start = points[j] + normal*.0025
            blocked = 0
            for ray in rays:
                dist = tree.ray_cast(start, rotate @ ray, .36)[3]
                if dist is not None:
                    blocked += (1-dist/.36)**2
            cache[key] = 1 - .48*blocked/len(rays)
        colors[i] = tuple(v*cache[key] for v in color[:3]) + (color[3],)


def export(name, target):
    points, faces, normals, uvs, colors = collect()
    if not faces:
        raise ValueError(f'No mesh in {name}')
    bake_shade(points, faces, normals, colors)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    mesh.polygons.foreach_set('use_smooth', [True]*len(faces))
    mesh.normals_split_custom_set(normals)
    uv = mesh.uv_layers.new(name='UVMap')
    uv.data.foreach_set('uv', [x for t in uvs for x in t])
    tint = mesh.color_attributes.new(name='Color', type='FLOAT_COLOR', domain='CORNER')
    tint.data.foreach_set('color', [x for c in colors for x in c])
    bpy.ops.object.select_all(action='DESELECT')
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    target.parent.mkdir(parents=True, exist_ok=True)
    result = bpy.ops.export_scene.fbx(
        filepath=str(target), use_selection=True, object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', colors_type='LINEAR',
        bake_anim=False, use_mesh_modifiers=False, use_metadata=False)
    if 'FINISHED' not in result:
        raise RuntimeError(f'Export failed for {target}')
    print(f'{name}: {len(faces)} triangles, {target.stat().st_size} bytes')


if __name__ == '__main__':
    names = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else PROPS
    for name in names:
        if name not in PROPS:
            raise ValueError(name)
        bpy.ops.wm.open_mainfile(filepath=str(SOURCE / (name+'.blend')), load_ui=False)
        export(name, DEST / (name+'.fbx'))
