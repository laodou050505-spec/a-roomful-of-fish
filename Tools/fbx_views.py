"""看成品：导入 final/lod0.fbx + albedo.png，渲染 俯视 / 头 / 左 / 尾 四张正交图（Blender 里运行）"""
import bpy, sys, math
argv = sys.argv[sys.argv.index('--') + 1:]
out = argv[0]
from mathutils import Vector
for f in argv[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f + '/lod0.fbx')
    img = bpy.data.images.load(f + '/albedo.png')
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            m = bpy.data.materials.new('m'); m.use_nodes = True; n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; m.node_tree.nodes.active = n
            o.data.materials.clear(); o.data.materials.append(m)
            print('DIM', f, [round(x, 3) for x in o.dimensions])
    s = bpy.context.scene; s.render.engine = 'BLENDER_WORKBENCH'; s.display.shading.light = 'STUDIO'; s.display.shading.color_type = 'TEXTURE'; s.render.resolution_x = s.render.resolution_y = 400; s.render.film_transparent = False
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.25
    for k, (loc, rot) in enumerate([((0, 0, 3), (0, 0, 0)), ((0, -3, 0), (90, 0, 0)), ((-3, 0, 0), (90, 0, -90)), ((0, 3, 0), (90, 0, 180))]):
        cam.location = loc; cam.rotation_euler = tuple(math.radians(r) for r in rot); s.render.filepath = f"{out}_{f.split('/')[-2]}_{k}.png"; bpy.ops.render.render(write_still=True)
