"""Re-export the editable snow valley libraries. Run in Blender's background mode."""
from pathlib import Path
import sys
import bpy
import numpy as np

ART = Path(__file__).resolve().parent
ROOT = ART.parents[2]
MODELS = ROOT / 'Assets/Snowscape/Valley/Editor/Models'
FAMILIES = ('Lodges', 'Forest', 'Terrain', 'Market', 'Landmarks')


def _layer(mesh, kind, values):
    if kind == 'Color':
        channel = mesh.color_attributes.new(name='Color', type='FLOAT_COLOR', domain='CORNER')
        channel.data.foreach_set("color", np.ascontiguousarray(values, np.float32).ravel())
    else:
        channel = mesh.uv_layers.new(name="UVMap")
        channel.data.foreach_set("uv", np.ascontiguousarray(values, np.float32).ravel())


def _geometry(name, points, tri, slots):
    m = bpy.data.meshes.new(name)
    m.vertices.add(len(points))
    m.vertices.foreach_set("co", np.ascontiguousarray(points, np.float32).ravel())
    m.loops.add(tri.size)
    m.loops.foreach_set("vertex_index", np.ascontiguousarray(tri, np.int32).ravel())
    m.polygons.add(len(tri))
    m.polygons.foreach_set("loop_start", np.arange(0, tri.size, 3, dtype=np.int32))
    m.polygons.foreach_set("use_smooth", np.ones(len(tri), dtype=bool))
    m.polygons.foreach_set("material_index", np.ascontiguousarray(slots, np.int32))
    m.update(calc_edges=True)
    return m


def _array(items, field, size, dtype=np.float32):
    a = np.empty(len(items)*size, dtype=dtype)
    items.foreach_get(field, a)
    return a.reshape((-1,size))


def _pack(key, objects, graph):
    points, polygons, normals, uvs, colors, slots = [], [], [], [], [], []
    count = 0
    for src in objects:
        obj = src.evaluated_get(graph)
        mesh = obj.data
        if not mesh.polygons:
            continue
        mesh.calc_loop_triangles()
        tri = mesh.loop_triangles
        mat = np.array(obj.matrix_world, dtype=np.float64)[:3,:].copy()
        if key == 'TreasureChest':
            # The original skinned mesh is bound in a frame rolled 180° around X.
            mat[1:3,:] *= -1
        mat[:2,:] *= -1
        basis = mat[:,:3]
        pts = _array(mesh.vertices,'co',3) @ basis.T + mat[:,3]
        vertex = _array(mesh.loops,'vertex_index',1,np.int32).ravel()
        loop = _array(tri,'loops',3,np.int32)
        if np.linalg.det(basis)<0:
            loop=loop[:,[0,2,1]]
        ids = vertex[loop]
        a,b,c = pts[ids].transpose((1,0,2))
        keep = np.linalg.norm(np.cross(b-a,c-a),axis=1)>1.e-10
        if not keep.any():
            continue
        corners = loop[keep].ravel()
        normal = _array(mesh.corner_normals,'vector',3)[corners] @ np.linalg.inv(basis)
        normal /= np.maximum(1.e-10,np.linalg.norm(normal,axis=1,keepdims=True))
        layer = mesh.color_attributes.get('Color')
        if layer is None or mesh.uv_layers.active is None:
            raise ValueError('Need Color and UVMap on ' + src.name)
        color = _array(layer.data,'color',4)[corners if layer.domain=='CORNER' else vertex[corners]]
        uv = _array(mesh.uv_layers.active.data,'uv',2)[corners]
        if not all(np.isfinite(val).all() for val in [pts, normal, color, uv]):
            raise ValueError('Non-finite data on '+src.name)
        slots.append(_array(tri,'material_index',1,np.int32).ravel()[keep])
        points.append(pts)
        polygons.append(ids[keep]+count)
        normals.append(normal)
        uvs.append(uv)
        colors.append(np.clip(color,0,1))
        count += len(pts)
    indices = np.concatenate(slots)
    if key == 'TreasureChest':
        # The preview metals all use the shared workshop atlas in the game.
        indices[:] = 0
    name = 'V_' + key
    mesh = _geometry(name, np.concatenate(points), np.concatenate(polygons), indices)
    _layer(mesh, 'UVMap', np.concatenate(uvs))
    _layer(mesh, 'Color', np.concatenate(colors))
    mesh.normals_split_custom_set(np.concatenate(normals).tolist())
    if indices.max()>0:
        for n in range(indices.max()+1):
            label = 'Surface_%02d'%n
            mesh.materials.append(bpy.data.materials.get(label) or bpy.data.materials.new(label))
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    print(f'{key} : {len(indices)} triangles, {indices.max()+1} surfaces')
    return obj

def export(name):
    groups = {}
    for obj in bpy.context.scene.objects:
        if obj.type=='MESH' and obj.get('asset'):
            groups.setdefault(obj['asset'], []).append(obj)
            obj.hide_set(False)
            obj.hide_viewport = False
    if not groups:
        raise ValueError('No tagged objects in '+name)
    for col in bpy.data.collections:
        col.hide_viewport = False
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    baked = [_pack(k, objects, graph) for k,objects in sorted(groups.items())]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in baked:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = baked[0]
    MODELS.mkdir(exist_ok=True, parents=True)
    result = bpy.ops.export_scene.fbx(
        filepath=str(MODELS/(name+'.fbx')), use_selection=True, object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z',
        axis_up='Y', colors_type='LINEAR', bake_anim=False, use_mesh_modifiers=False,
        use_metadata=False)
    if 'FINISHED' not in result:
        raise RuntimeError('Failed to export '+name)
    for obj in baked:
        m = obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(m)


if __name__ == '__main__':
    selected = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else FAMILIES
    for library in selected:
        if library not in FAMILIES:
            raise ValueError(library)
        bpy.ops.wm.open_mainfile(filepath=str(ART/(library+'.blend')),load_ui=False)
        export(library)
