"""鱼的近拍（Blender 里运行）：每条一张大图 —— 左：纯贴图色（不打光，看贴图糊不糊 / 脏不脏）；右：素模打光（看形状）；下排：俯视、3/4 头部特写。
  Blender -b -P Tools/fish_close.py -- <输出目录> <final 目录>..."""
import bpy, sys, math, os
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]; out = argv[0]
for f in argv[1:]:
    n = os.path.normpath(f).split('/')[-2]
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f + '/lod0.fbx'); img = bpy.data.images.load(os.path.abspath(f + '/albedo.png'))
    ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    m = bpy.data.materials.new('m'); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; m.node_tree.nodes.active = t; ob.data.materials.clear(); ob.data.materials.append(m)
    s = bpy.context.scene; s.render.engine = 'BLENDER_WORKBENCH'; s.render.resolution_x = 900; s.render.resolution_y = 700; s.display.render_aa = '16'; s.world = bpy.data.worlds.new('w'); s.world.color = (0.42, 0.45, 0.48); s.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'
    def shot(k, loc, tgt, scale, light, col):
        cam.location = loc; d = Vector(tgt) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = scale
        s.display.shading.light = light; s.display.shading.color_type = col; s.render.filepath = f'{out}/{n}_{k}.png'; bpy.ops.render.render(write_still=True)
    shot(0, (3, 0, 0), (0, 0, 0), 1.2, 'FLAT', 'TEXTURE'); shot(1, (3, 0, 0), (0, 0, 0), 1.2, 'STUDIO', 'SINGLE')
    shot(2, (1.6, -2.2, 0.9), (0, -0.2, 0), 0.75, 'FLAT', 'TEXTURE'); shot(3, (1.6, -2.2, 0.9), (0, 0, 0), 1.2, 'STUDIO', 'SINGLE')
