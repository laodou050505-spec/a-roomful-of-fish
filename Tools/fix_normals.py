"""P2 模型修复（11-24：Unity 里逐件近拍发现大面积“破面”，实为法线反了 + 少量小洞）。在 Blender 里运行：
  Blender -b -P Tools/fix_normals.py -- [--double] <名称...>
--double：薄壳模型（守灯铁框、钟楼瓦片、星井）再加一份反向的面 —— 两面都有朝外的法线，光照正确（URP 双面渲染不会翻转背面法线，背面会发灰）。
对 lod0/lod1/lod2.fbx：合并 UV 缝处重复点 → 按连通块统一法线朝外 → 补 ≤12 边的小洞 → 按管线原参数重新导出。
原文件第一次运行时备份为 lodX.orig.fbx（以后都从备份读，可重复运行）。"""
import bpy, bmesh, sys, shutil, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1] / 'ArtSource' / 'ModelsP2'
args = sys.argv[sys.argv.index('--') + 1:]
DOUBLE = '--double' in args
for name in [a for a in args if not a.startswith('--')]:
    for lod in ('lod0', 'lod1', 'lod2'):
        f = ROOT / name / f'{lod}.fbx'; orig = ROOT / name / f'{lod}.orig.fbx'
        if not f.exists():
            continue
        if not orig.exists():
            shutil.copy(f, orig)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(orig))
        flips = filled = 0
        for o in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            bm.faces.ensure_lookup_table()
            before = [fc.normal.copy() for fc in bm.faces]
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            flips += sum(1 for fc, n in zip(bm.faces, before) if fc.normal.dot(n) < 0)
            r = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=12)
            filled += len(r['faces'])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if DOUBLE:
                dup = bmesh.ops.duplicate(bm, geom=list(bm.faces))
                bmesh.ops.reverse_faces(bm, faces=[g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)])
            bm.to_mesh(o.data); bm.free(); o.data.update()
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=str(f), use_selection=True, path_mode='STRIP', embed_textures=False,
                                 mesh_smooth_type='OFF', apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, use_mesh_modifiers=True, add_leaf_bones=False, colors_type='SRGB')
        print(f'FIX {name} {lod} flipped={flips} filledFaces={filled}', flush=True)
