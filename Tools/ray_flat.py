# 11-28：鳐的 P2 模型是“竖着站”的（头朝上、翼展竖直），导入后一直侧着身子游、扇翼也扇错了轴。投影之后、出 LOD 之前转平。用法：Blender -b -P Tools/ray_flat.py -- <in.glb> <out.glb>
# 把鳐从“竖着站”（头 +Z、背 +X、翼展沿 Y）转成和其他鱼一致的躺平姿势（头 -Y、背 +Z、翼展沿 X）：new = (-y, -z, x)
import bpy, sys
from mathutils import Matrix
argv = sys.argv[sys.argv.index('--')+1:]; src, dst = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
R = Matrix(((0, -1, 0, 0), (0, 0, -1, 0), (1, 0, 0, 0), (0, 0, 0, 1)))
for o in [x for x in bpy.context.scene.objects if x.type == 'MESH']:
    o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    o.data.transform(R); o.data.update()
    vs = [v.co for v in o.data.vertices]; print('RAYROT', o.name, 'x', round(max(v.x for v in vs) - min(v.x for v in vs), 3), 'y', round(max(v.y for v in vs) - min(v.y for v in vs), 3), 'z', round(max(v.z for v in vs) - min(v.z for v in vs), 3))
for o in bpy.context.scene.objects: o.select_set(o.type == 'MESH')
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True)
