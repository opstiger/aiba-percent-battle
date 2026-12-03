"""Calibrated PBR material factory respecting physical albedo & roughness discipline.

Non-metals avoid pure black (<30 sRGB) and clipped white (>235 sRGB) so assets
behave cleanly under AgX tone mapping and HDRI lighting in Three.js and Unity.
"""
import bpy
from .primitives import hex_to_linear

MATERIAL_LIBRARY = {
    "steel_dark":       {"color": "#2E343C", "roughness": 0.44, "metallic": 0.72},
    "steel_brushed":    {"color": "#B8C0C8", "roughness": 0.32, "metallic": 0.80},
    "painted_navy":     {"color": "#243B64", "roughness": 0.42, "metallic": 0.24},
    "painted_gold":     {"color": "#DFAC3A", "roughness": 0.34, "metallic": 0.55},
    "painted_crimson":  {"color": "#B82830", "roughness": 0.45, "metallic": 0.18},
    "wood_cedar":       {"color": "#8E6240", "roughness": 0.76, "metallic": 0.02},
    "wood_weathered":   {"color": "#7E786E", "roughness": 0.84, "metallic": 0.02},
    "wood_warm_oak":    {"color": "#A47248", "roughness": 0.72, "metallic": 0.02},
    "leather_dark":     {"color": "#262A32", "roughness": 0.48, "metallic": 0.06},
    "rubber_caster":    {"color": "#22252A", "roughness": 0.78, "metallic": 0.04},
    "lunar_titanium":   {"color": "#AEB6C0", "roughness": 0.38, "metallic": 0.68},
    "hazard_amber":     {"color": "#E2A62C", "roughness": 0.46, "metallic": 0.14},
    "kapton_gold":      {"color": "#F8D65A", "roughness": 0.18, "metallic": 0.88},
    "kapton_silver":    {"color": "#DDE3EA", "roughness": 0.18, "metallic": 0.90},
    "rope_hemp":        {"color": "#B69B72", "roughness": 0.88, "metallic": 0.0},
}


def make_material(name, spec, use_vcol=False):
    """Create a Blender Principled BSDF material from a library key or dict."""
    if isinstance(spec, str):
        if spec in MATERIAL_LIBRARY:
            cfg = MATERIAL_LIBRARY[spec]
        else:
            cfg = {"color": spec, "roughness": 0.55, "metallic": 0.08}
    else:
        cfg = spec

    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = float(cfg.get("roughness", 0.55))
    bsdf.inputs["Metallic"].default_value = float(cfg.get("metallic", 0.05))

    if use_vcol:
        vcol = nt.nodes.new("ShaderNodeVertexColor")
        vcol.layer_name = "Col"
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = hex_to_linear(cfg.get("color", "#888888"))

    emissive = cfg.get("emissive")
    emissive_strength = float(cfg.get("emissive_strength", 0.0))
    if emissive and emissive_strength > 0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = hex_to_linear(emissive)
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat
