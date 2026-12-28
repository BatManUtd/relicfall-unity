import math
import os
import bpy
from mathutils import Vector

OUT_MODELS = "/home/antigravity/relicfall-unity/Assets/_Project/Models"
OUT_BLEND = "/home/antigravity/relicfall-unity/BlenderPipeline/blend"
OUT_RENDERS = "/home/antigravity/relicfall-unity/BlenderPipeline/renders"

for d in (OUT_MODELS, OUT_BLEND, OUT_RENDERS):
    os.makedirs(d, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth_subdiv(obj, levels=2, bevel_width=0.0):
    bpy.context.view_layer.objects.active = obj
    if bevel_width > 0.0:
        bev = obj.modifiers.new("Bevel", "BEVEL")
        bev.width = bevel_width
        bev.segments = 3
        bev.limit_method = "ANGLE"
    if levels > 0:
        sub = obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = levels
        sub.render_levels = levels
    for poly in obj.data.polygons:
        poly.use_smooth = True


def make_arcane_pbr_material(
    name,
    base_rgba,
    dark_rgba,
    metallic=0.35,
    rough_min=0.28,
    rough_max=0.68,
    bump_strength=0.18,
    sss_weight=0.0,
    sss_radius=(0.8, 0.35, 0.2),
    rim_rgba=(0.25, 0.88, 1.0, 1.0),
    rim_strength=0.22,
    noise_scale=9.0,
):
    """
    Full Blender 4.0 Procedural PBR Material incorporating:
    - Procedural Noise + Voronoi weathering
    - Ambient Occlusion crevice darkening
    - Procedural Roughness Map
    - Procedural Normal/Bump Mapping
    - Subsurface Scattering (SSS)
    - Fresnel Rimlight coat/sheen accent
    """
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Object-space procedural coordinates
    tex_coord = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = noise_scale
    noise.inputs["Detail"].default_value = 8.0
    noise.inputs["Roughness"].default_value = 0.62
    links.new(tex_coord.outputs["Object"], noise.inputs["Vector"])

    voronoi = nodes.new("ShaderNodeTexVoronoi")
    voronoi.inputs["Scale"].default_value = noise_scale * 1.6
    links.new(tex_coord.outputs["Object"], voronoi.inputs["Vector"])

    # Base Albedo Color Mix + Ambient Occlusion crevices
    color_mix = nodes.new("ShaderNodeMix")
    color_mix.data_type = "RGBA"
    color_mix.inputs[6].default_value = base_rgba
    color_mix.inputs[7].default_value = dark_rgba
    links.new(noise.outputs["Fac"], color_mix.inputs[0])

    ao = nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 8
    ao.inputs["Distance"].default_value = 0.45
    links.new(color_mix.outputs[2], ao.inputs["Color"])

    ao_mult = nodes.new("ShaderNodeMix")
    ao_mult.data_type = "RGBA"
    ao_mult.blend_type = "MULTIPLY"
    ao_mult.inputs[0].default_value = 0.55
    links.new(color_mix.outputs[2], ao_mult.inputs[6])
    links.new(ao.outputs["AO"], ao_mult.inputs[7])
    links.new(ao_mult.outputs[2], bsdf.inputs["Base Color"])

    # Procedural Roughness Map
    rough_map = nodes.new("ShaderNodeMapRange")
    rough_map.inputs["From Min"].default_value = 0.25
    rough_map.inputs["From Max"].default_value = 0.78
    rough_map.inputs["To Min"].default_value = rough_min
    rough_map.inputs["To Max"].default_value = rough_max
    links.new(noise.outputs["Fac"], rough_map.inputs["Value"])
    links.new(rough_map.outputs["Result"], bsdf.inputs["Roughness"])

    bsdf.inputs["Metallic"].default_value = metallic

    # Procedural Normal / Bump Mapping
    bump_mix = nodes.new("ShaderNodeMath")
    bump_mix.operation = "MULTIPLY_ADD"
    bump_mix.inputs[1].default_value = 0.7
    links.new(noise.outputs["Fac"], bump_mix.inputs[0])
    links.new(voronoi.outputs["Distance"], bump_mix.inputs[2])

    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = bump_strength
    bump.inputs["Distance"].default_value = 0.025
    links.new(bump_mix.outputs["Value"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    # Subsurface Scattering (skin, desert fabric, crystals)
    if sss_weight > 0.0 and "Subsurface Weight" in bsdf.inputs:
        bsdf.inputs["Subsurface Weight"].default_value = sss_weight
        bsdf.inputs["Subsurface Scale"].default_value = 0.06
        if "Subsurface Radius" in bsdf.inputs:
            bsdf.inputs["Subsurface Radius"].default_value = sss_radius

    # Fresnel Rimlight accent via Emission
    if rim_strength > 0.0:
        lw = nodes.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.28
        rim_ramp = nodes.new("ShaderNodeValToRGB")
        rim_ramp.color_ramp.elements[0].position = 0.58
        rim_ramp.color_ramp.elements[0].color = (0, 0, 0, 1)
        rim_ramp.color_ramp.elements[1].position = 0.92
        rim_ramp.color_ramp.elements[1].color = rim_rgba
        links.new(lw.outputs["Fresnel"], rim_ramp.inputs["Fac"])
        links.new(rim_ramp.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = rim_strength

    return mat


def make_emissive_material(name, rgba, strength=9.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = 0.15
    bsdf.inputs["Emission Color"].default_value = rgba
    bsdf.inputs["Emission Strength"].default_value = strength
    return mat


def assign_mat(obj, mat):
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)


def create_sculpted_hero(spec, offset_x=0.0):
    """
    Procedurally models a smooth, beveled & subdivided stylized AAA Hero character
    with flowing pleated cloak, sculpted armor plates, visor/goggles, and signature weapon.
    """
    col = bpy.data.collections.new(spec["name"])
    bpy.context.scene.collection.children.link(col)
    parent = bpy.data.objects.new(spec["name"], None)
    parent.location = (offset_x, 0.0, 0.0)
    col.objects.link(parent)

    mat_armor = make_arcane_pbr_material(
        f"{spec['name']}_Armor",
        spec["armor_base"],
        spec["armor_dark"],
        metallic=0.58,
        rough_min=0.24,
        rough_max=0.55,
        bump_strength=0.22,
        rim_rgba=spec["energy_rgba"],
        rim_strength=0.42,
    )
    mat_suit = make_arcane_pbr_material(
        f"{spec['name']}_Suit",
        (0.11, 0.13, 0.17, 1.0),
        (0.05, 0.06, 0.09, 1.0),
        metallic=0.12,
        rough_min=0.55,
        rough_max=0.82,
        bump_strength=0.14,
        rim_rgba=(0.8, 0.72, 0.6, 1.0),
        rim_strength=0.15,
    )
    mat_cloak = make_arcane_pbr_material(
        f"{spec['name']}_Cloak",
        spec["cloak_base"],
        spec["cloak_dark"],
        metallic=0.02,
        rough_min=0.72,
        rough_max=0.92,
        bump_strength=0.2,
        sss_weight=0.28,
        sss_radius=(0.9, 0.42, 0.24),
        rim_rgba=(1.0, 0.78, 0.48, 1.0),
        rim_strength=0.28,
    )
    mat_skin = make_arcane_pbr_material(
        f"{spec['name']}_Skin",
        (0.76, 0.54, 0.42, 1.0),
        (0.54, 0.34, 0.26, 1.0),
        metallic=0.0,
        rough_min=0.42,
        rough_max=0.58,
        bump_strength=0.04,
        sss_weight=0.45,
        sss_radius=(1.0, 0.38, 0.22),
        rim_rgba=(1.0, 0.85, 0.65, 1.0),
        rim_strength=0.18,
    )
    mat_energy = make_emissive_material(f"{spec['name']}_Energy", spec["energy_rgba"], strength=10.5)
    mat_accent = make_emissive_material(f"{spec['name']}_Accent", spec["accent_rgba"], strength=7.5)

    def link_part(obj, mat, subdiv=2, bevel=0.0):
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        obj.parent = parent
        assign_mat(obj, mat)
        set_smooth_subdiv(obj, levels=subdiv, bevel_width=bevel)
        return obj

    bulk = spec["bulk"]

    # Sculpted Organic Torso & Ribbed Ceramic Chestplate
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=16, radius=0.32 * bulk, location=(0, 1.32, 0))
    torso = bpy.context.active_object
    torso.scale = (1.12, 1.48, 0.72)
    link_part(torso, mat_suit, subdiv=2)

    bpy.ops.mesh.primitive_cube_add(size=0.56 * bulk, location=(0, 1.42, 0.05))
    chest = bpy.context.active_object
    chest.scale = (1.26, 0.88, 0.78)
    link_part(chest, mat_armor, subdiv=2, bevel=0.045)

    # Glowing Aether Reactor Core embedded in chest
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.095, location=(0, 1.46, 0.25 * bulk))
    core = bpy.context.active_object
    core.scale = (1.0, 1.35, 0.55)
    link_part(core, mat_energy, subdiv=1)

    # Sculpted Belt & Tassets
    bpy.ops.mesh.primitive_torus_add(major_radius=0.29 * bulk, minor_radius=0.075, location=(0, 0.96, 0))
    belt = bpy.context.active_object
    belt.scale = (1.05, 0.78, 1.15)
    link_part(belt, mat_armor, subdiv=2)

    # Smooth Sculpted Head, Jaw, Hair Crown, Hood & Visor Goggles
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=16, radius=0.20, location=(0, 1.98, 0.02))
    head = bpy.context.active_object
    head.scale = (0.92, 1.14, 0.98)
    link_part(head, mat_skin, subdiv=2)

    bpy.ops.mesh.primitive_torus_add(major_radius=0.24, minor_radius=0.095, location=(0, 1.76, 0.0))
    scarf = bpy.context.active_object
    scarf.scale = (1.1, 0.92, 1.2)
    link_part(scarf, mat_cloak, subdiv=2)

    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=14, radius=0.25, location=(0, 2.02, -0.04))
    hood = bpy.context.active_object
    hood.scale = (1.08, 1.12, 1.16)
    link_part(hood, mat_cloak, subdiv=2)

    # Dual Frontier Goggle Lenses
    for sx in (-0.085, 0.085):
        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.062, depth=0.06, location=(sx, 2.11, 0.17))
        rim = bpy.context.active_object
        rim.rotation_euler = (math.radians(78), 0, math.radians(-sx * 80))
        link_part(rim, mat_armor, subdiv=1, bevel=0.01)

        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.046, location=(sx, 2.11, 0.195))
        lens = bpy.context.active_object
        lens.scale = (1.0, 1.0, 0.45)
        link_part(lens, mat_energy, subdiv=1)

    # Flowing Pleated Desert Cloak (smooth wave-displaced mesh)
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=14, y_subdivisions=18, size=1.0, location=(0, 1.12, -0.34))
    cloak = bpy.context.active_object
    cloak.rotation_euler = (math.radians(82), 0, 0)
    cloak.scale = (0.86 * bulk, 1.48, 1.0)
    bpy.context.view_layer.objects.active = cloak
    bpy.ops.object.transform_apply(scale=True)
    for v in cloak.data.vertices:
        t = max(0.0, (0.74 - v.co.y) / 1.48)
        v.co.x *= 0.55 + t * 0.65
        v.co.z += math.sin(v.co.x * 9.0 + t * 3.0) * 0.06 * t - (t * t) * 0.22
    solid = cloak.modifiers.new("Solidify", "SOLIDIFY")
    solid.thickness = 0.025
    link_part(cloak, mat_cloak, subdiv=2)

    # Articulated Sculpted Legs + Armored Greaves + Knee Conduits
    for side in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.14 * bulk, location=(side * 0.19 * bulk, 0.66, 0))
        thigh = bpy.context.active_object
        thigh.scale = (0.95, 2.1, 1.05)
        link_part(thigh, mat_suit, subdiv=2)

        bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.125 * bulk, depth=0.46, location=(side * 0.20 * bulk, 0.29, 0.02))
        greave = bpy.context.active_object
        link_part(greave, mat_armor, subdiv=2, bevel=0.02)

        bpy.ops.mesh.primitive_cube_add(size=0.22, location=(side * 0.20 * bulk, 0.08, 0.07))
        boot = bpy.context.active_object
        boot.scale = (0.85 * bulk, 0.65, 1.45)
        link_part(boot, mat_armor, subdiv=2, bevel=0.025)

        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.055, location=(side * 0.20 * bulk, 0.49, 0.13 * bulk))
        link_part(bpy.context.active_object, mat_energy, subdiv=1)

    # Sculpted Pauldrons, Arms & Bracers
    for side in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=14, radius=0.21 * bulk, location=(side * 0.48 * bulk, 1.62, 0))
        pauldron = bpy.context.active_object
        pauldron.scale = (1.15, 0.85, 1.2)
        pauldron.rotation_euler = (0, side * math.radians(-18), 0)
        link_part(pauldron, mat_armor, subdiv=2)

        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=12, radius=0.11 * bulk, location=(side * 0.52 * bulk, 1.28, 0.04))
        arm = bpy.context.active_object
        arm.scale = (0.9, 2.2, 0.95)
        arm.rotation_euler = (math.radians(-12 if side == 1 else 6), 0, side * math.radians(-8))
        link_part(arm, mat_suit, subdiv=2)

        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.105 * bulk, depth=0.30, location=(side * 0.56 * bulk, 1.06, 0.11))
        bracer = bpy.context.active_object
        bracer.rotation_euler = (math.radians(-15), 0, 0)
        link_part(bracer, mat_armor, subdiv=2, bevel=0.015)

    # Signature Sculpted Hero Weapons
    wpn = spec["weapon"]
    if wpn == "blade":
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.032, depth=0.40, location=(0.58, 0.92, 0.26))
        hilt = bpy.context.active_object
        hilt.rotation_euler = (math.radians(74), 0, math.radians(-12))
        link_part(hilt, mat_armor, subdiv=1)

        bpy.ops.mesh.primitive_cube_add(size=0.18, location=(0.61, 0.98, 0.46))
        guard = bpy.context.active_object
        guard.scale = (1.8, 0.45, 0.5)
        link_part(guard, mat_accent, subdiv=2, bevel=0.02)

        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.14, depth=1.55, location=(0.69, 1.18, 1.22))
        blade = bpy.context.active_object
        blade.rotation_euler = (math.radians(74), math.radians(45), math.radians(-12))
        blade.scale = (0.32, 1.0, 1.0)
        link_part(blade, mat_energy, subdiv=1, bevel=0.01)

    elif wpn == "hammer":
        bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.042, depth=1.85, location=(0.62, 1.15, 0.35))
        shaft = bpy.context.active_object
        shaft.rotation_euler = (math.radians(65), 0, math.radians(-15))
        link_part(shaft, mat_armor, subdiv=1)

        bpy.ops.mesh.primitive_cube_add(size=0.52, location=(0.78, 1.48, 1.05))
        head_blk = bpy.context.active_object
        head_blk.scale = (1.35, 0.95, 0.85)
        head_blk.rotation_euler = (math.radians(65), 0, math.radians(-15))
        link_part(head_blk, mat_armor, subdiv=2, bevel=0.05)

        bpy.ops.mesh.primitive_cube_add(size=0.56, location=(0.78, 1.48, 1.05))
        core_ring = bpy.context.active_object
        core_ring.scale = (1.42, 0.28, 0.45)
        core_ring.rotation_euler = (math.radians(65), 0, math.radians(-15))
        link_part(core_ring, mat_energy, subdiv=1)

    elif wpn == "pistols":
        for side in (-1, 1):
            bpy.ops.mesh.primitive_cube_add(size=0.18, location=(side * 0.58, 1.02, 0.38))
            pistol = bpy.context.active_object
            pistol.scale = (0.45, 0.72, 2.7)
            link_part(pistol, mat_armor, subdiv=2, bevel=0.018)

            bpy.ops.mesh.primitive_cube_add(size=0.12, location=(side * 0.58, 1.08, 0.44))
            rail = bpy.context.active_object
            rail.scale = (0.28, 0.35, 3.6)
            link_part(rail, mat_energy, subdiv=1)

    elif wpn == "staff":
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.035, depth=2.1, location=(0.64, 1.12, 0.25))
        rod = bpy.context.active_object
        rod.rotation_euler = (math.radians(14), 0, math.radians(-10))
        link_part(rod, mat_armor, subdiv=1)

        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.22, location=(0.78, 2.15, 0.52))
        link_part(bpy.context.active_object, mat_energy, subdiv=1)

        bpy.ops.mesh.primitive_torus_add(major_radius=0.34, minor_radius=0.032, location=(0.78, 2.15, 0.52))
        ring = bpy.context.active_object
        ring.rotation_euler = (math.radians(48), math.radians(24), 0)
        link_part(ring, mat_accent, subdiv=2)

    # Stand hero cleanly upright in Blender Z-up (maps local Y-up -> world Z-up, local Z-fwd -> world -Y facing camera)
    parent.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.view_layer.update()

    # Export individual .glb
    bpy.ops.object.select_all(action="DESELECT")
    for obj in col.objects:
        obj.select_set(True)
    glb_path = os.path.join(OUT_MODELS, f"{spec['name']}.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_normals=True,
        export_tangents=True,
    )
    print(f"[Blender] Exported {glb_path}")
    return col


def create_colossus_spider_boss():
    """
    Procedurally models the towering Forgotten Guardian Spider-Mech Boss
    with smooth subdivided armored carapace, recessed glowing optical core,
    twin turbine exhausts, and 4 articulated hydraulic spider legs.
    """
    clear_scene()
    col = bpy.data.collections.new("Boss_ForgottenGuardian")
    bpy.context.scene.collection.children.link(col)
    root = bpy.data.objects.new("Boss_ForgottenGuardian", None)
    col.objects.link(root)

    mat_hull = make_arcane_pbr_material(
        "Boss_WeatheredBronze",
        (0.46, 0.37, 0.30, 1.0),
        (0.22, 0.17, 0.14, 1.0),
        metallic=0.62,
        rough_min=0.30,
        rough_max=0.65,
        bump_strength=0.30,
        rim_rgba=(0.24, 0.90, 1.0, 1.0),
        rim_strength=0.45,
        noise_scale=5.5,
    )
    mat_chassis = make_arcane_pbr_material(
        "Boss_DarkTitanium",
        (0.20, 0.23, 0.28, 1.0),
        (0.09, 0.11, 0.14, 1.0),
        metallic=0.72,
        rough_min=0.25,
        rough_max=0.52,
        bump_strength=0.22,
        rim_rgba=(1.0, 0.72, 0.35, 1.0),
        rim_strength=0.28,
    )
    mat_cyan = make_emissive_material("Boss_CyanCore", (0.20, 0.92, 1.0, 1.0), strength=14.0)
    mat_amber = make_emissive_material("Boss_AmberVent", (1.0, 0.56, 0.14, 1.0), strength=9.0)

    def link(obj, mat, subdiv=2, bevel=0.0):
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        obj.parent = root
        assign_mat(obj, mat)
        set_smooth_subdiv(obj, levels=subdiv, bevel_width=bevel)
        return obj

    # Sculpted Curved Armored Carapace Dome
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=1.85, location=(0, 2.65, 0))
    dome = bpy.context.active_object
    dome.scale = (1.28, 0.82, 1.32)
    link(dome, mat_hull, subdiv=2)

    # Lower Reactor Underbelly
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=1.55, depth=0.95, location=(0, 1.85, 0))
    link(bpy.context.active_object, mat_chassis, subdiv=2, bevel=0.06)

    # Armored Brow Plate + Glowing Recessed Optical Lens
    bpy.ops.mesh.primitive_torus_add(major_radius=0.68, minor_radius=0.18, location=(0, 2.55, 2.22))
    eye_ring = bpy.context.active_object
    eye_ring.rotation_euler = (math.radians(90), 0, 0)
    link(eye_ring, mat_chassis, subdiv=2)

    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=16, radius=0.52, location=(0, 2.55, 2.26))
    eye = bpy.context.active_object
    eye.scale = (1.0, 1.0, 0.45)
    link(eye, mat_cyan, subdiv=1)

    # Twin Angled Dorsal Exhaust Turbines
    for sx in (-0.95, 0.95):
        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.34, depth=1.55, location=(sx, 3.85, -0.75))
        vent = bpy.context.active_object
        vent.rotation_euler = (math.radians(-22), math.radians(-sx * 18), 0)
        link(vent, mat_chassis, subdiv=2, bevel=0.03)

        bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.24, depth=0.35, location=(sx * 1.15, 4.45, -1.02))
        glow_tip = bpy.context.active_object
        glow_tip.rotation_euler = (math.radians(-22), math.radians(-sx * 18), 0)
        link(glow_tip, mat_cyan, subdiv=1)

    # 4 Articulated Multi-Segment Hydraulic Spider Legs
    for idx, deg in enumerate((38, 142, -38, -142)):
        rad = math.radians(deg)
        cx, cz = math.cos(rad), math.sin(rad)

        # Shoulder Hip Joint
        bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.52, location=(cx * 1.95, 2.2, cz * 1.95))
        link(bpy.context.active_object, mat_chassis, subdiv=2)

        # Upper Femur Armor Boom
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(cx * 2.95, 2.68, cz * 2.95))
        femur = bpy.context.active_object
        femur.scale = (1.15, 0.34, 0.38)
        femur.rotation_euler = (0, -rad, math.radians(22))
        link(femur, mat_hull, subdiv=2, bevel=0.05)

        # Glowing Knee Actuator Sphere
        bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.44, location=(cx * 3.85, 3.05, cz * 3.85))
        link(bpy.context.active_object, mat_amber if idx % 2 == 0 else mat_cyan, subdiv=1)

        # Tapered Hydraulic Tibia Leg down to Ground
        bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.22, radius2=0.42, depth=3.15, location=(cx * 4.35, 1.52, cz * 4.35))
        tibia = bpy.context.active_object
        tibia.rotation_euler = (0, -rad, math.radians(-14))
        link(tibia, mat_chassis, subdiv=2, bevel=0.03)

    # Stand Boss upright in Blender Z-up
    root.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.view_layer.update()

    # Save .blend and export .glb
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_BLEND, "Boss_ForgottenGuardian.blend"))
    glb_path = os.path.join(OUT_MODELS, "Boss_ForgottenGuardian.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_apply=True,
        export_normals=True,
        export_tangents=True,
    )
    print(f"[Blender] Exported {glb_path}")
    return root


def setup_cycles_render(scene, cam_loc, cam_target, samples=24):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 4
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 576
    scene.render.resolution_percentage = 100

    # Filmic / AgX Tone Mapping + High Contrast Color Grading
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.view_settings.exposure = 0.3

    # Compositor Emissive Bloom Glare
    scene.use_nodes = True
    ct = scene.node_tree
    rl = ct.nodes["Render Layers"]
    comp = ct.nodes["Composite"]
    glare = ct.nodes.new("CompositorNodeGlare")
    glare.glare_type = "FOG_GLOW"
    glare.quality = "HIGH"
    glare.threshold = 1.2
    glare.size = 7
    ct.links.new(rl.outputs["Image"], glare.inputs["Image"])
    ct.links.new(glare.outputs["Image"], comp.inputs["Image"])

    # Atmospheric Sky World
    world = bpy.data.worlds.new("RelicfallWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.16, 0.20, 0.28, 1.0)
    bg.inputs["Strength"].default_value = 0.85

    # Soft Directional Golden Sunlight + Cool Cyan Rim Light (Z-up)
    bpy.ops.object.light_add(type="SUN", location=(8, -10, 12))
    sun = bpy.context.active_object
    sun.data.energy = 4.8
    sun.data.angle = math.radians(3.5)
    sun.data.color = (1.0, 0.84, 0.62)
    sun.rotation_euler = (math.radians(52), math.radians(14), math.radians(32))

    bpy.ops.object.light_add(type="AREA", location=(-6, 7, 5))
    rim = bpy.context.active_object
    rim.data.energy = 850.0
    rim.data.size = 6.0
    rim.data.color = (0.28, 0.90, 1.0)
    rim.rotation_euler = (math.radians(115), 0, math.radians(-145))

    # Reflective Wet Canyon Studio Floor at Z = 0
    bpy.ops.mesh.primitive_plane_add(size=42, location=(0, 0, 0))
    floor = bpy.context.active_object
    fmat = make_arcane_pbr_material(
        "StudioFloor",
        (0.32, 0.20, 0.16, 1.0),
        (0.14, 0.10, 0.11, 1.0),
        metallic=0.18,
        rough_min=0.14,
        rough_max=0.42,
        bump_strength=0.10,
        rim_strength=0.0,
        noise_scale=3.5,
    )
    assign_mat(floor, fmat)

    # Camera (Blender Z-up)
    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    direction = Vector(cam_target) - Vector(cam_loc)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 40
    scene.camera = cam


def main():
    # 1. Generate all 4 Sculpted Heroes & Render Standing Lineup Showcase
    clear_scene()
    hero_specs = [
        {
            "name": "Hero_Vance",
            "armor_base": (0.48, 0.53, 0.60, 1.0),
            "armor_dark": (0.22, 0.25, 0.30, 1.0),
            "cloak_base": (0.62, 0.24, 0.16, 1.0),
            "cloak_dark": (0.34, 0.12, 0.09, 1.0),
            "energy_rgba": (0.20, 0.90, 1.0, 1.0),
            "accent_rgba": (1.0, 0.68, 0.16, 1.0),
            "bulk": 1.0,
            "weapon": "blade",
        },
        {
            "name": "Hero_Kael",
            "armor_base": (0.34, 0.38, 0.44, 1.0),
            "armor_dark": (0.16, 0.18, 0.22, 1.0),
            "cloak_base": (0.24, 0.28, 0.35, 1.0),
            "cloak_dark": (0.12, 0.14, 0.18, 1.0),
            "energy_rgba": (1.0, 0.62, 0.14, 1.0),
            "accent_rgba": (1.0, 0.38, 0.16, 1.0),
            "bulk": 1.24,
            "weapon": "hammer",
        },
        {
            "name": "Hero_Nyx",
            "armor_base": (0.24, 0.22, 0.36, 1.0),
            "armor_dark": (0.10, 0.09, 0.18, 1.0),
            "cloak_base": (0.18, 0.14, 0.30, 1.0),
            "cloak_dark": (0.08, 0.06, 0.16, 1.0),
            "energy_rgba": (0.76, 0.38, 1.0, 1.0),
            "accent_rgba": (0.20, 0.90, 1.0, 1.0),
            "bulk": 0.92,
            "weapon": "pistols",
        },
        {
            "name": "Hero_Orin",
            "armor_base": (0.22, 0.38, 0.38, 1.0),
            "armor_dark": (0.10, 0.18, 0.20, 1.0),
            "cloak_base": (0.14, 0.30, 0.30, 1.0),
            "cloak_dark": (0.07, 0.15, 0.16, 1.0),
            "energy_rgba": (0.24, 0.96, 0.66, 1.0),
            "accent_rgba": (0.20, 0.90, 1.0, 1.0),
            "bulk": 0.98,
            "weapon": "staff",
        },
    ]

    offsets = [-3.0, -1.0, 1.0, 3.0]
    for spec, ox in zip(hero_specs, offsets):
        create_sculpted_hero(spec, offset_x=ox)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_BLEND, "Heroes_Master.blend"))
    setup_cycles_render(bpy.context.scene, cam_loc=(0.0, -7.8, 1.95), cam_target=(0.0, 0.0, 1.15), samples=24)
    bpy.context.scene.render.filepath = os.path.join(OUT_RENDERS, "render_heroes_lineup.png")
    bpy.ops.render.render(write_still=True)

    # 2. Generate Sculpted Colossus Boss & Render Standing Showcase
    create_colossus_spider_boss()
    setup_cycles_render(bpy.context.scene, cam_loc=(5.6, -9.2, 3.6), cam_target=(0.0, 0.0, 2.2), samples=24)
    bpy.context.scene.render.filepath = os.path.join(OUT_RENDERS, "render_boss_colossus.png")
    bpy.ops.render.render(write_still=True)
    print("[Blender] Hero & Boss Pipeline Completed Successfully!")


if __name__ == "__main__":
    main()
