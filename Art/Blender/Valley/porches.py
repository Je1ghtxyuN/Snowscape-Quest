"""Bake the lamp spill on snow from the placed windows. Run with Blender -b."""
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / 'Assets/Snowscape/Weather/Porches.png'
bpy.ops.wm.open_mainfile(filepath=str(HERE / 'SnowVillage.blend'), load_ui=False)
scene = bpy.data.scenes['01   Snow Village']
size = 1024
# 0.4 m texels. Mapping is shared with AlpineGround.shader.
bake = np.zeros((size, size), np.float32)


def splat(center, normal, radius, strength):
    x, y = (np.asarray(center)[:2] + [256., 144.]) * 2.5
    margin = int(3 * radius) + 1
    x0, x1 = max(0, int(x)-margin), min(size, int(x)+margin+1)
    y0, y1 = max(0, int(y)-margin), min(size, int(y)+margin+1)
    if x0 >= x1 or y0 >= y1:
        return
    u = (np.arange(x0, x1)[None, :] + .5-x)*.4
    v = (np.arange(y0, y1)[:, None] + .5-y)*.4
    facing = np.clip((u*normal[0] + v*normal[1])*.85 + .73, 0., 1.)
    falloff = np.maximum(0., 1-(u*u+v*v)/radius**2)**2
    bake[y0:y1, x0:x1] += strength * falloff * facing


def apertures(collection):
    for obj in collection.objects:
        if obj.type != 'MESH':
            continue
        m = obj.data
        colors = m.color_attributes['Color'].data
        uv = m.uv_layers.active.data
        for f in m.polygons:
            if colors[f.loop_start].color[3] < .85:
                continue
            pt = obj.matrix_world @ f.center
            normal = obj.matrix_world.to_3x3() @ f.normal
            if pt.z > 3.95 or abs(normal.z) > .2:
                continue
            room = int(uv[f.loop_start].uv.x // 2)
            yield pt, normal, room, f.area


sources = {}
count = 0
for instance in scene.objects:
    if instance.hide_render:
        continue
    key = instance.get('asset', '')
    if key == 'CampFireWinter_0':
        splat(instance.matrix_world.translation, [0., 0.], 6.0, 2.2)
    if not key.startswith('Lodge'):
        continue
    world = instance.matrix_world
    if key not in sources:
        sources[key] = tuple(apertures(instance.instance_collection))
    # Match Larch.shader, including mirrored façades, so dark panes cast no light.
    house = (world.translation.x*.3087+world.translation.y*.1681) % 1
    for center, normal, room, area in sources[key]:
        if ((room+7.276*house)*.618034) % 1 < .245:
            continue
        n = (world.to_3x3() @ normal).normalized()
        splat(world @ center + .28*n, n, 5.2, .78*area)
        count += 1
if not count:
    raise RuntimeError('No window faces found')

# Emit linear single-channel samples, bottom row first in Unity UV space.
def chunk(tag, data):
    return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag+data))

pixels = np.rint(255*(1-np.exp(-bake))).astype('uint8')
rows = b''.join(bytes([0]) + row.tobytes() for row in pixels[::-1])
OUT.write_bytes(bytes.fromhex('89504e470d0a1a0a')
                + chunk(b'IHDR', struct.pack('>IIBBBBB', size, size, 8, 0, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(rows, 9)) + chunk(b'IEND', b''))
print(count, 'emissive faces,', np.count_nonzero(pixels), 'lit texels')
