"""Built-in hard-gate asset validator (Notion PRD Principle #3).

Every generated asset is checked BEFORE export is considered valid:
- Grounding: world min Z (Blender up) sits within tolerance of 0.0 m.
- Scale bounds: total height stays within [min_height, max_height] declared by the preset.
- Required anchors/joints: every required named child object exists.
- Materials: no mesh is missing a material slot.
- Triangle budget: total triangles stay <= max_tris.
"""
import bpy
from mathutils import Vector


class ValidationError(RuntimeError):
    pass


def _world_bounds(root):
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    meshes = 0
    tris = 0
    missing_mats = []

    for obj in [root, *root.children_recursive]:
        if obj.type != "MESH":
            continue
        meshes += 1
        if not obj.data.materials or obj.data.materials[0] is None:
            missing_mats.append(obj.name)
        ev_obj = obj.evaluated_get(deps)
        ev_mesh = ev_obj.to_mesh()
        ev_mesh.calc_loop_triangles()
        tris += len(ev_mesh.loop_triangles)
        for v in ev_mesh.vertices:
            wp = ev_obj.matrix_world @ v.co
            mins.x = min(mins.x, wp.x)
            mins.y = min(mins.y, wp.y)
            mins.z = min(mins.z, wp.z)
            maxs.x = max(maxs.x, wp.x)
            maxs.y = max(maxs.y, wp.y)
            maxs.z = max(maxs.z, wp.z)
        ev_obj.to_mesh_clear()

    return mins, maxs, meshes, tris, missing_mats


def validate_asset(root, contract):
    """Validate built asset against its JSON contract. Raises ValidationError on failure."""
    mins, maxs, meshes, tris, missing_mats = _world_bounds(root)
    errors = []

    if meshes == 0:
        errors.append("Asset contains 0 mesh objects.")

    if missing_mats:
        errors.append(f"Meshes missing material: {', '.join(missing_mats)}")

    size = maxs - mins
    height = size.z
    ground_tol = float(contract.get("ground_tolerance_m", 0.03))
    if abs(mins.z) > ground_tol:
        errors.append(f"Grounding violation: min Z = {mins.z:.4f} m (expected within ±{ground_tol} m of 0).")

    min_h = contract.get("min_height_m")
    max_h = contract.get("max_height_m")
    if min_h is not None and height < min_h:
        errors.append(f"Height too small: {height:.3f} m < min_height_m ({min_h} m).")
    if max_h is not None and height > max_h:
        errors.append(f"Height too large: {height:.3f} m > max_height_m ({max_h} m).")

    max_tris = contract.get("max_tris")
    if max_tris is not None and tris > max_tris:
        errors.append(f"Triangle budget exceeded: {tris} > max_tris ({max_tris}).")

    child_names = {c.name for c in root.children_recursive}
    for req in contract.get("required_nodes", []):
        if req not in child_names:
            errors.append(f"Missing required node/anchor: '{req}'.")

    report = {
        "root": root.name,
        "meshes": meshes,
        "tris": tris,
        "size_m": [round(size.x, 3), round(size.y, 3), round(size.z, 3)],
        "min_z_m": round(mins.z, 4),
        "passed": len(errors) == 0,
        "errors": errors,
    }
    if errors:
        raise ValidationError("\n  - ".join(["Asset validation failed:"] + errors))
    return report
