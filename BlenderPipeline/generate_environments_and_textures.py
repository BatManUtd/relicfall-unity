import math
import os
import bpy
from mathutils import Vector

OUT_MODELS = "/home/antigravity/relicfall-unity/Assets/_Project/Models"
OUT_TEXTURES = "/home/antigravity/relicfall-unity/Assets/_Project/Textures/Baked"
OUT_BLEND = "/home/antigravity/relicfall-unity/BlenderPipeline/blend"
OUT_RENDERS = "/home/antigravity/relicfall-unity/BlenderPipeline/renders"

for d in (OUT_MODELS, OUT_TEXTURES, OUT_BLEND, OUT_RENDERS):
    os.makedirs(d, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def smooth_mesh(obj, subdiv=2, bevel=0.0):
    bpy.context.view_layer.objects.active = obj
    if bevel > 0.0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = 3
    if subdiv > 0:
        s = obj.modifiers.new("Subsurf", "SUBSURF")
        s.levels = subdiv
        s.render_levels = subdiv
    for p in obj.data.polygons:
        p.use_smooth = True


def make_sandstone_material():
    mat = bpy.data.materials.new("Mat_Blender_SunkenSandstone")
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tc = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 6.5
    noise.inputs["Detail"].default_value = 10.0
    noise.inputs["Roughness"].default_value = 0.68
    links.new(tc.outputs["Object"], noise.inputs["Vector"])

    vor = nodes.new("ShaderNodeTexVoronoi")
    vor.feature = "DISTANCE_TO_EDGE"
    vor.inputs["Scale"].default_value = 4.2
    links.new(tc.outputs["Object"], vor.inputs["Vector"])

    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.22
    ramp.color_ramp.elements[0].color = (0.36, 0.16, 0.10, 1.0)
    ramp.color_ramp.elements[1].position = 0.78
    ramp.color_ramp.elements[1].color = (0.78, 0.44, 0.25, 1.0)
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])

    ao = nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 8
    ao.inputs["Distance"].default_value = 1.2
    mix_ao = nodes.new("ShaderNodeMix")
    mix_ao.data_type = "RGBA"
    mix_ao.blend_type = "MULTIPLY"
    mix_ao.inputs[0].default_value = 0.55
    links.new(ramp.outputs["Color"], mix_ao.inputs[6])
    links.new(ao.outputs["AO"], mix_ao.inputs[7])
    links.new(mix_ao.outputs[2], bsdf.inputs["Base Color"])

    rmap = nodes.new("ShaderNodeMapRange")
    rmap.inputs["To Min"].default_value = 0.58
    rmap.inputs["To Max"].default_value = 0.92
    links.new(noise.outputs["Fac"], rmap.inputs["Value"])
    links.new(rmap.outputs["Result"], bsdf.inputs["Roughness"])

    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.42
    bump.inputs["Distance"].default_value = 0.08
    links.new(vor.outputs["Distance"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def make_water_caustics_material():
    """
    Mirror Planar Reflection + Procedural Voronoi Water Caustics Shader.
    """
    mat = bpy.data.materials.new("Mat_Blender_PlanarWaterCaustics")
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tc = nodes.new("ShaderNodeTexCoord")
    vor = nodes.new("ShaderNodeTexVoronoi")
    vor.feature = "DISTANCE_TO_EDGE"
    vor.inputs["Scale"].default_value = 8.5
    links.new(tc.outputs["Object"], vor.inputs["Vector"])

    caustic_ramp = nodes.new("ShaderNodeValToRGB")
    caustic_ramp.color_ramp.elements[0].position = 0.0
    caustic_ramp.color_ramp.elements[0].color = (0.35, 0.98, 1.0, 1.0)
    caustic_ramp.color_ramp.elements[1].position = 0.14
    caustic_ramp.color_ramp.elements[1].color = (0.04, 0.22, 0.28, 1.0)
    links.new(vor.outputs["Distance"], caustic_ramp.inputs["Fac"])

    links.new(caustic_ramp.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(caustic_ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 0.75
    bsdf.inputs["Roughness"].default_value = 0.04  # Planar mirror reflection
    bsdf.inputs["Metallic"].default_value = 0.28
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = 1.0
        bsdf.inputs["Coat Roughness"].default_value = 0.02

    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 14.0
    links.new(tc.outputs["Object"], noise.inputs["Vector"])
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.04
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def make_relic_steel_material():
    mat = bpy.data.materials.new("Mat_Blender_WeatheredRelicSteel")
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tc = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 8.0
    noise.inputs["Detail"].default_value = 9.0
    links.new(tc.outputs["Object"], noise.inputs["Vector"])

    cmix = nodes.new("ShaderNodeMix")
    cmix.data_type = "RGBA"
    cmix.inputs[6].default_value = (0.24, 0.30, 0.36, 1.0)
    cmix.inputs[7].default_value = (0.48, 0.32, 0.22, 1.0)
    links.new(noise.outputs["Fac"], cmix.inputs[0])
    links.new(cmix.outputs[2], bsdf.inputs["Base Color"])

    bsdf.inputs["Metallic"].default_value = 0.65
    rmap = nodes.new("ShaderNodeMapRange")
    rmap.inputs["To Min"].default_value = 0.26
    rmap.inputs["To Max"].default_value = 0.62
    links.new(noise.outputs["Fac"], rmap.inputs["Value"])
    links.new(rmap.outputs["Result"], bsdf.inputs["Roughness"])

    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.24
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def make_crystal_sss_material():
    mat = bpy.data.materials.new("Mat_Blender_AetherCrystal")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.24, 0.96, 0.72, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.12
    bsdf.inputs["Emission Color"].default_value = (0.22, 0.96, 0.72, 1.0)
    bsdf.inputs["Emission Strength"].default_value = 7.5
    if "Subsurface Weight" in bsdf.inputs:
        bsdf.inputs["Subsurface Weight"].default_value = 0.85
    return mat


def bake_pbr_texture_pack():
    """
    Bakes seamless 512x512 procedural Albedo, Roughness, Normal & Caustics maps
    directly inside Cycles CPU into Assets/_Project/Textures/Baked/ for Unity URP.
    """
    clear_scene()
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 8

    bpy.ops.mesh.primitive_plane_add(size=4.0, location=(0, 0, 0))
    plane = bpy.context.active_object

    def bake_map(mat, bake_type, filename):
        plane.data.materials.clear()
        plane.data.materials.append(mat)
        img = bpy.data.images.new(filename, width=512, height=512)
        if bake_type in ("NORMAL", "ROUGHNESS"):
            img.colorspace_settings.name = "Non-Color"
        img_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        img_node.image = img
        mat.node_tree.nodes.active = img_node

        bpy.ops.object.select_all(action="DESELECT")
        plane.select_set(True)
        bpy.context.view_layer.objects.active = plane
        bpy.ops.object.bake(type=bake_type, margin=4)

        out_path = os.path.join(OUT_TEXTURES, filename)
        img.filepath_raw = out_path
        img.file_format = "PNG"
        img.save()
        print(f"[Blender Bake] Saved {out_path}")

    sand_mat = make_sandstone_material()
    bake_map(sand_mat, "DIFFUSE", "Sandstone_Albedo.png")
    bake_map(sand_mat, "ROUGHNESS", "Sandstone_Roughness.png")
    bake_map(sand_mat, "NORMAL", "Sandstone_Normal.png")
    bake_map(sand_mat, "AO", "Sandstone_AO.png")

    steel_mat = make_relic_steel_material()
    bake_map(steel_mat, "DIFFUSE", "RelicSteel_Albedo.png")
    bake_map(steel_mat, "ROUGHNESS", "RelicSteel_Roughness.png")
    bake_map(steel_mat, "NORMAL", "RelicSteel_Normal.png")

    water_mat = make_water_caustics_material()
    bake_map(water_mat, "EMIT", "WaterCaustics_Mask.png")


def build_canyon_arena_and_props():
    clear_scene()
    sand_mat = make_sandstone_material()
    steel_mat = make_relic_steel_material()
    water_mat = make_water_caustics_material()
    crystal_mat = make_crystal_sss_material()

    # 1. Sculpted Canyon Basin Terrain with Procedural Noise Displacement
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=64, y_subdivisions=64, size=56.0, location=(0, 0, 0))
    terrain = bpy.context.active_object
    terrain.name = "SunkenCanyons_Terrain"
    for v in terrain.data.vertices:
        r = math.hypot(v.co.x, v.co.y)
        if r < 6.5:
            # Shallow reflective oasis depression for planar reflections & caustics
            v.co.z = -0.32 * (1.0 - (r / 6.5) ** 2)
        elif r > 17.5:
            # Rising terraced canyon cliff walls
            ridge = (r - 17.5) * 0.65
            strata = math.sin(v.co.x * 0.35) * math.cos(v.co.y * 0.35) * 1.4
            v.co.z = ridge + max(0.0, strata)
        else:
            v.co.z = math.sin(v.co.x * 0.4) * math.cos(v.co.y * 0.4) * 0.14
    terrain.data.materials.append(sand_mat)
    smooth_mesh(terrain, subdiv=1)

    # 2. Reflective Oasis Water Plane (Planar Reflection + Voronoi Caustics)
    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=7.2, fill_type="NGON", location=(0, 0, -0.06))
    pool = bpy.context.active_object
    pool.name = "Canyon_ReflectiveOasisWater"
    pool.data.materials.append(water_mat)

    # 3. Collapsed Sculpted Orbital Gantry Archway (Blender Z-up!)
    for side in (-1, 1):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(side * 9.5, 11.5, 6.2))
        leg = bpy.context.active_object
        leg.name = f"OrbitalGantry_Pillar_{side}"
        leg.scale = (2.1, 2.4, 13.5)
        leg.rotation_euler = (math.radians(-12), math.radians(-side * 16), 0)
        leg.data.materials.append(steel_mat)
        smooth_mesh(leg, subdiv=2, bevel=0.14)

    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 12.6, 12.2))
    beam = bpy.context.active_object
    beam.name = "OrbitalGantry_Span"
    beam.scale = (19.5, 2.8, 2.2)
    beam.rotation_euler = (0, math.radians(6), 0)
    beam.data.materials.append(steel_mat)
    smooth_mesh(beam, subdiv=2, bevel=0.18)

    # 4. Sculpted GPU-Instancing Ready Relic Monoliths & Aether Crystals (Blender Z-up!)
    monolith_objs = []
    for i in range(4):
        ang = (i / 4.0) * math.pi * 2.0 + math.pi / 4.0
        mx, my = math.cos(ang) * 11.5, math.sin(ang) * 11.5
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=1.05, depth=4.6, location=(mx, my, 2.2))
        m = bpy.context.active_object
        m.name = f"RelicMonolith_{i}"
        m.rotation_euler = (math.radians(4 if i % 2 == 0 else -4), 0, ang)
        m.data.materials.append(steel_mat)
        smooth_mesh(m, subdiv=1, bevel=0.12)
        monolith_objs.append(m)

        # Glowing Crystal Cluster beside monolith
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.68, location=(mx * 0.76, my * 0.76, 1.05))
        c = bpy.context.active_object
        c.name = f"AetherCrystal_{i}"
        c.scale = (0.65, 0.65, 1.95)
        c.data.materials.append(crystal_mat)
        smooth_mesh(c, subdiv=0, bevel=0.04)

    # Export full arena .glb + standalone GPU-instanced monolith .glb
    arena_glb = os.path.join(OUT_MODELS, "Env_SunkenCanyons_Arena.glb")
    bpy.ops.export_scene.gltf(filepath=arena_glb, export_format="GLB", export_apply=True, export_normals=True, export_tangents=True)
    print(f"[Blender] Exported {arena_glb}")

    bpy.ops.object.select_all(action="DESELECT")
    monolith_objs[0].select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=os.path.join(OUT_MODELS, "Env_RelicMonolith_Instanced.glb"),
        export_format="GLB",
        use_selection=True,
        export_apply=True,
    )

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_BLEND, "SunkenCanyons_Arena.blend"))

    # Import Vance & Forgotten Guardian into the Arena for the Full Cycles Diorama Render!
    bpy.ops.import_scene.gltf(filepath=os.path.join(OUT_MODELS, "Hero_Vance.glb"))
    for o in bpy.context.selected_objects:
        if o.parent is None:
            o.location = (0.0, -5.8, 0.02)
            o.rotation_euler = (0, 0, math.radians(180))

    bpy.ops.import_scene.gltf(filepath=os.path.join(OUT_MODELS, "Boss_ForgottenGuardian.glb"))
    for o in bpy.context.selected_objects:
        if o.parent is None:
            o.location = (0.0, 4.8, 0.0)

    # Soft Golden Sun + Volumetric Atmosphere + Bloom + AgX Filmic Tone Mapping Render
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 20
    scene.cycles.max_bounces = 4
    scene.cycles.volume_bounces = 0
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 576
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("CanyonVolumetricWorld")
    scene.world = world
    world.use_nodes = True
    wn, wl = world.node_tree.nodes, world.node_tree.links
    bg = wn["Background"]
    bg.inputs["Color"].default_value = (0.64, 0.38, 0.24, 1.0)
    bg.inputs["Strength"].default_value = 1.0

    # Compositor Emissive Bloom
    scene.use_nodes = True
    ct = scene.node_tree
    glare = ct.nodes.new("CompositorNodeGlare")
    glare.glare_type = "FOG_GLOW"
    glare.threshold = 1.1
    glare.size = 7
    ct.links.new(ct.nodes["Render Layers"].outputs["Image"], glare.inputs["Image"])
    ct.links.new(glare.outputs["Image"], ct.nodes["Composite"].inputs["Image"])

    # Golden Hour Soft Sun (Z-up)
    bpy.ops.object.light_add(type="SUN", location=(12, 14, 16))
    sun = bpy.context.active_object
    sun.data.energy = 5.2
    sun.data.angle = math.radians(4.0)
    sun.data.color = (1.0, 0.80, 0.54)
    sun.rotation_euler = (math.radians(58), math.radians(-12), math.radians(150))

    bpy.ops.object.camera_add(location=(5.4, -12.6, 3.6))
    cam = bpy.context.active_object
    direction = Vector((0.0, 1.2, 1.9)) - Vector((5.4, -12.6, 3.6))
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 34
    scene.camera = cam

    scene.render.filepath = os.path.join(OUT_RENDERS, "render_world_diorama.png")
    bpy.ops.render.render(write_still=True)
    print("[Blender] Environment, Baked PBR Maps & Diorama Render Completed!")


if __name__ == "__main__":
    bake_pbr_texture_pack()
    build_canyon_arena_and_props()
