"""
Generates the final ECHO MAZE gaunt humanoid creature in Blender 5.x:
- Low-poly (~2,000 tris) organic silhouette: narrow pelvis, pinched waist, hunched ribcage
  with protruding vertebrae ridge, bony clavicles, crooked neck, featureless elongated skull
  with subtle sunken hollows, extremely long dangling arms, splayed 4-finger clawed hands,
  and long spindly legs.
- Full humanoid Armature with clean bone hierarchy & weights.
- 4 exported animations (actions): Idle, Walk, Hunt, Watch.
- Exports Assets/EchoMaze/Models/EchoCreature.fbx at 1 unit = 1 m (Unity Y-up / Z-forward).
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_BLEND = os.path.join(SCRIPT_DIR, "EchoCreature.blend")
OUT_FBX = os.path.join(PROJECT_ROOT, "Assets", "EchoMaze", "Models", "EchoCreature.fbx")
OUT_REPORT = os.path.join(SCRIPT_DIR, "creature_report.txt")

os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)

# Clean scene
bpy.ops.wm.read_factory_settings(use_empty=True)


def add_lofted_tube(bm, rings, cap_start=True, cap_end=True, bone_group_idx=0):
    """Creates a smooth lofted organic tube from list of (center_vec, rx, ry, yaw_or_rot)."""
    dvert_layer = bm.verts.layers.deform.verify()
    ring_verts = []

    for entry in rings:
        center, rx, ry, nsegs = entry[:4]
        verts_here = []
        for i in range(nsegs):
            a = (i / float(nsegs)) * math.pi * 2.0
            vx = math.cos(a) * rx
            vy = math.sin(a) * ry
            p = center + Vector((vx, vy, 0.0))
            v = bm.verts.new(p)
            v[dvert_layer][bone_group_idx] = 1.0
            verts_here.append(v)
        ring_verts.append(verts_here)

    for r in range(len(ring_verts) - 1):
        a_ring = ring_verts[r]
        b_ring = ring_verts[r + 1]
        n = len(a_ring)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a_ring[i], a_ring[j], b_ring[j], b_ring[i]))

    if cap_start:
        bm.faces.new(list(reversed(ring_verts[0])))
    if cap_end:
        bm.faces.new(ring_verts[-1])

    return ring_verts


def add_bone_aligned_limb(bm, p0, p1, r0, r1, mid_bulge=1.0, segs=8, rings=5, bone_group_idx=0):
    """Creates a smooth tapered organic limb tube aligned from p0 to p1."""
    dvert_layer = bm.verts.layers.deform.verify()
    axis = p1 - p0
    length = axis.length
    if length < 1e-5:
        return
    z_dir = axis.normalized()
    ref = Vector((1, 0, 0)) if abs(z_dir.x) < 0.85 else Vector((0, 1, 0))
    x_dir = ref.cross(z_dir).normalized()
    y_dir = z_dir.cross(x_dir).normalized()

    ring_verts = []
    for k in range(rings):
        t = k / float(rings - 1)
        pos = p0.lerp(p1, t)
        # Organic slight taper + bony joint swell at ends
        base_r = r0 * (1.0 - t) + r1 * t
        joint_swell = 1.0 + 0.14 * math.pow(abs(2.0 * t - 1.0), 3.0)
        mid_mod = 1.0 + (mid_bulge - 1.0) * math.sin(t * math.pi)
        r = base_r * joint_swell * mid_mod

        here = []
        for i in range(segs):
            a = (i / float(segs)) * math.pi * 2.0
            offset = (x_dir * math.cos(a) + y_dir * math.sin(a)) * r
            v = bm.verts.new(pos + offset)
            v[dvert_layer][bone_group_idx] = 1.0
            here.append(v)
        ring_verts.append(here)

    for k in range(rings - 1):
        ra = ring_verts[k]
        rb = ring_verts[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((ra[i], ra[j], rb[j], rb[i]))

    bm.faces.new(list(reversed(ring_verts[0])))
    bm.faces.new(ring_verts[-1])


# Define skeleton coordinates in Blender Z-up space (Y forward = -Y in Unity -> Blender forward is -Y)
# Facing -Y so Unity import faces +Z cleanly.
P_HIPS = Vector((0.0, 0.0, 1.24))
P_SPINE_MID = Vector((0.0, -0.02, 1.56))
P_CHEST = Vector((0.0, -0.09, 1.98))
P_NECK_BASE = Vector((0.0, -0.15, 2.08))
P_HEAD_BASE = Vector((0.0, -0.26, 2.26))
P_HEAD_TIP = Vector((0.0, -0.28, 2.60))

# Arms hang past knees!
P_L_SHOULDER = Vector((-0.24, -0.09, 2.00))
P_L_ELBOW = Vector((-0.29, -0.13, 1.44))
P_L_WRIST = Vector((-0.26, -0.18, 0.78))

P_R_SHOULDER = Vector((0.24, -0.09, 2.00))
P_R_ELBOW = Vector((0.29, -0.13, 1.44))
P_R_WRIST = Vector((0.26, -0.18, 0.78))

# Long spindly legs
P_L_HIP = Vector((-0.11, 0.0, 1.18))
P_L_KNEE = Vector((-0.12, -0.03, 0.62))
P_L_ANKLE = Vector((-0.12, 0.02, 0.06))
P_L_TOE = Vector((-0.12, -0.20, 0.02))

P_R_HIP = Vector((0.11, 0.0, 1.18))
P_R_KNEE = Vector((0.12, -0.03, 0.62))
P_R_ANKLE = Vector((0.12, 0.02, 0.06))
P_R_TOE = Vector((0.12, -0.20, 0.02))

# Create Armature
arm_data = bpy.data.armatures.new("EchoCreature_Armature")
arm_obj = bpy.data.objects.new("EchoCreature_Armature", arm_data)
bpy.context.collection.objects.link(arm_obj)
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='EDIT')

eb = arm_data.edit_bones


def make_bone(name, head, tail, parent=None, connected=False):
    b = eb.new(name)
    b.head = head
    b.tail = tail
    if parent:
        b.parent = parent
        b.use_connect = connected
    return b


b_hips = make_bone("Hips", P_HIPS, P_SPINE_MID)
b_spine = make_bone("Spine", P_SPINE_MID, P_CHEST, b_hips, True)
b_neck = make_bone("Neck", P_NECK_BASE, P_HEAD_BASE, b_spine, False)
b_head = make_bone("Head", P_HEAD_BASE, P_HEAD_TIP, b_neck, True)

b_l_upper = make_bone("LeftUpperArm", P_L_SHOULDER, P_L_ELBOW, b_spine)
b_l_lower = make_bone("LeftForearm", P_L_ELBOW, P_L_WRIST, b_l_upper, True)
b_l_hand = make_bone("LeftHand", P_L_WRIST, P_L_WRIST + Vector((0.0, -0.03, -0.26)), b_l_lower, True)

b_r_upper = make_bone("RightUpperArm", P_R_SHOULDER, P_R_ELBOW, b_spine)
b_r_lower = make_bone("RightForearm", P_R_ELBOW, P_R_WRIST, b_r_upper, True)
b_r_hand = make_bone("RightHand", P_R_WRIST, P_R_WRIST + Vector((0.0, -0.03, -0.26)), b_r_lower, True)

b_l_thigh = make_bone("LeftThigh", P_L_HIP, P_L_KNEE, b_hips)
b_l_shin = make_bone("LeftShin", P_L_KNEE, P_L_ANKLE, b_l_thigh, True)
b_l_foot = make_bone("LeftFoot", P_L_ANKLE, P_L_TOE, b_l_shin, True)

b_r_thigh = make_bone("RightThigh", P_R_HIP, P_R_KNEE, b_hips)
b_r_shin = make_bone("RightShin", P_R_KNEE, P_R_ANKLE, b_r_thigh, True)
b_r_foot = make_bone("RightFoot", P_R_ANKLE, P_R_TOE, b_r_shin, True)

bpy.ops.object.mode_set(mode='OBJECT')

# Build low-poly sculpted creature mesh
bone_names = [
    "Hips", "Spine", "Neck", "Head",
    "LeftUpperArm", "LeftForearm", "LeftHand",
    "RightUpperArm", "RightForearm", "RightHand",
    "LeftThigh", "LeftShin", "LeftFoot",
    "RightThigh", "RightShin", "RightFoot"
]
gidx = {n: i for i, n in enumerate(bone_names)}

mesh_data = bpy.data.meshes.new("EchoCreature_Mesh")
mesh_obj = bpy.data.objects.new("EchoCreature", mesh_data)
bpy.context.collection.objects.link(mesh_obj)

for n in bone_names:
    mesh_obj.vertex_groups.new(name=n)

bm = bmesh.new()

# Narrow gaunt pelvis
add_lofted_tube(bm, [
    (Vector((0, 0.0, 1.14)), 0.13, 0.085, 10),
    (Vector((0, 0.0, 1.24)), 0.14, 0.095, 10),
    (Vector((0, -0.01, 1.38)), 0.095, 0.072, 10),
], True, True, gidx["Hips"])

# Hunched narrow waist -> flared bony ribcage -> sloping clavicles
add_lofted_tube(bm, [
    (Vector((0, -0.01, 1.36)), 0.092, 0.070, 10),
    (Vector((0, -0.03, 1.56)), 0.088, 0.074, 10),
    (Vector((0, -0.06, 1.76)), 0.165, 0.105, 10),
    (Vector((0, -0.08, 1.94)), 0.215, 0.118, 10),
    (Vector((0, -0.10, 2.04)), 0.255, 0.098, 10),
    (Vector((0, -0.12, 2.11)), 0.120, 0.068, 10),
], True, True, gidx["Spine"])

# Subtle protruding dorsal vertebrae ridge (looks horrifying in rim echo light!)
for i, z_val in enumerate([1.48, 1.58, 1.69, 1.80, 1.91, 2.01]):
    y_back = 0.055 - i * 0.008
    add_bone_aligned_limb(
        bm,
        Vector((0.0, y_back, z_val - 0.015)),
        Vector((0.0, y_back + 0.042, z_val + 0.022)),
        0.028, 0.012, mid_bulge=0.9, segs=5, rings=3, bone_group_idx=gidx["Spine"]
    )

# Crooked forward-leaning neck
add_bone_aligned_limb(bm, P_NECK_BASE, P_HEAD_BASE, 0.062, 0.048, mid_bulge=0.88, segs=8, rings=4, bone_group_idx=gidx["Neck"])

# Featureless elongated skull with slight sunken hollows (no eyes/mouth — uncanny void silhouette)
dvert_layer = bm.verts.layers.deform.verify()
rings_h, segs_h = 8, 10
h_verts = []
for r in range(rings_h + 1):
    v = r / float(rings_h)
    phi = v * math.pi
    cz = math.cos(phi)
    rad = math.sin(phi)
    jaw_taper = 1.0 if cz >= 0 else max(0.46, 1.0 + cz * 0.54)
    row = []
    for s in range(segs_h):
        a = (s / float(segs_h)) * math.pi * 2.0
        # Slight side hollowing for gaunt skull contour
        side_pinch = 1.0 - 0.14 * abs(math.cos(a)) * (1.0 - abs(cz))
        x = math.cos(a) * rad * 0.105 * jaw_taper * side_pinch
        y = math.sin(a) * rad * 0.135 * jaw_taper
        # Subtle recessed front face flat plane
        if y < -0.04 and -0.35 < cz < 0.45:
            y *= 0.86
        z = cz * 0.195
        vert = bm.verts.new(P_HEAD_BASE + Vector((x, y - 0.02, z + 0.17)))
        vert[dvert_layer][gidx["Head"]] = 1.0
        row.append(vert)
    h_verts.append(row)

for r in range(rings_h):
    for s in range(segs_h):
        sn = (s + 1) % segs_h
        bm.faces.new((h_verts[r][s], h_verts[r][sn], h_verts[r + 1][sn], h_verts[r + 1][s]))

# Arms & splayed 4-finger gaunt claws
def add_hand(wrist, side_sign, group_idx):
    palm_end = wrist + Vector((0.0, -0.02, -0.13))
    add_bone_aligned_limb(bm, wrist, palm_end, 0.036, 0.038, mid_bulge=1.08, segs=6, rings=3, bone_group_idx=group_idx)
    finger_specs = [
        (-0.030, -0.020, 0.18, -0.022),
        (-0.010, -0.026, 0.25, -0.008),
        (0.011, -0.024, 0.24, 0.010),
        (0.030, -0.016, 0.19, 0.025),
    ]
    for ox, oy, flen, spread in finger_specs:
        f0 = palm_end + Vector((ox * side_sign, oy * 0.3, 0.01))
        f_mid = f0 + Vector((spread * side_sign, -0.025, -flen * 0.55))
        f_tip = f_mid + Vector((spread * side_sign * 0.6, -0.045, -flen * 0.45))
        add_bone_aligned_limb(bm, f0, f_mid, 0.011, 0.008, mid_bulge=0.95, segs=5, rings=3, bone_group_idx=group_idx)
        add_bone_aligned_limb(bm, f_mid, f_tip, 0.008, 0.003, mid_bulge=0.9, segs=4, rings=2, bone_group_idx=group_idx)


add_bone_aligned_limb(bm, P_L_SHOULDER, P_L_ELBOW, 0.060, 0.040, mid_bulge=0.86, segs=8, rings=5, bone_group_idx=gidx["LeftUpperArm"])
add_bone_aligned_limb(bm, P_L_ELBOW, P_L_WRIST, 0.042, 0.028, mid_bulge=0.92, segs=7, rings=5, bone_group_idx=gidx["LeftForearm"])
add_hand(P_L_WRIST, 1.0, gidx["LeftHand"])

add_bone_aligned_limb(bm, P_R_SHOULDER, P_R_ELBOW, 0.060, 0.040, mid_bulge=0.86, segs=8, rings=5, bone_group_idx=gidx["RightUpperArm"])
add_bone_aligned_limb(bm, P_R_ELBOW, P_R_WRIST, 0.042, 0.028, mid_bulge=0.92, segs=7, rings=5, bone_group_idx=gidx["RightForearm"])
add_hand(P_R_WRIST, -1.0, gidx["RightHand"])

# Long gaunt legs & narrow feet
add_bone_aligned_limb(bm, P_L_HIP, P_L_KNEE, 0.078, 0.048, mid_bulge=0.90, segs=8, rings=5, bone_group_idx=gidx["LeftThigh"])
add_bone_aligned_limb(bm, P_L_KNEE, P_L_ANKLE, 0.050, 0.030, mid_bulge=0.88, segs=7, rings=5, bone_group_idx=gidx["LeftShin"])
add_bone_aligned_limb(bm, P_L_ANKLE, P_L_TOE, 0.040, 0.024, mid_bulge=1.0, segs=6, rings=3, bone_group_idx=gidx["LeftFoot"])

add_bone_aligned_limb(bm, P_R_HIP, P_R_KNEE, 0.078, 0.048, mid_bulge=0.90, segs=8, rings=5, bone_group_idx=gidx["RightThigh"])
add_bone_aligned_limb(bm, P_R_KNEE, P_R_ANKLE, 0.050, 0.030, mid_bulge=0.88, segs=7, rings=5, bone_group_idx=gidx["RightShin"])
add_bone_aligned_limb(bm, P_R_ANKLE, P_R_TOE, 0.040, 0.024, mid_bulge=1.0, segs=6, rings=3, bone_group_idx=gidx["RightFoot"])

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh_data)
bm.free()

for poly in mesh_data.polygons:
    poly.use_smooth = True

# Pure void-black material
mat = bpy.data.materials.new(name="EchoCreatureVoid")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
if bsdf:
    bsdf.inputs["Base Color"].default_value = (0.008, 0.008, 0.010, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
mesh_data.materials.append(mat)

# Parent mesh to Armature with Armature modifier
mesh_obj.parent = arm_obj
mod = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
mod.object = arm_obj

# Author 4 Actions (Idle, Walk, Hunt, Watch) using pose bone Euler keyframes
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='POSE')
for pb in arm_obj.pose.bones:
    pb.rotation_mode = 'XYZ'


def reset_pose():
    for pb in arm_obj.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)


def key_all(frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        if pb.name == "Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def build_action(name, frame_end, pose_fn):
    act = bpy.data.actions.new(name=name)
    act.use_fake_user = True
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    step = 6
    frames = list(range(1, frame_end + 1, step))
    if frames[-1] != frame_end:
        frames.append(frame_end)
    for f in frames:
        t = (f - 1) / float(max(1, frame_end - 1))
        reset_pose()
        pose_fn(arm_obj.pose.bones, t)
        key_all(f)
    # Push onto NLA track so FBX exports every action cleanly
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 1, act)


def pose_idle(pb, t):
    a = t * math.pi * 2.0
    pb["Hips"].location = (0, 0, math.sin(a) * 0.02)
    pb["Spine"].rotation_euler = (math.radians(8 + math.sin(a) * 2.5), 0, 0)
    pb["Head"].rotation_euler = (math.radians(-8), math.radians(math.sin(a * 0.5) * 6), math.radians(math.sin(a) * 10))
    pb["LeftUpperArm"].rotation_euler = (math.radians(math.sin(a) * 2), 0, math.radians(5))
    pb["RightUpperArm"].rotation_euler = (math.radians(-math.sin(a) * 2), 0, math.radians(-5))


def pose_watch(pb, t):
    a = t * math.pi * 2.0
    pb["Hips"].location = (0, 0, math.sin(a) * 0.01)
    pb["Spine"].rotation_euler = (math.radians(10), 0, 0)
    pb["Head"].rotation_euler = (math.radians(-10), 0, math.radians(18 * math.sin(a * 0.5)))
    pb["LeftUpperArm"].rotation_euler = (math.radians(3), 0, math.radians(6))
    pb["RightUpperArm"].rotation_euler = (math.radians(3), 0, math.radians(-6))


def pose_walk(pb, t):
    a = t * math.pi * 2.0
    s = math.sin(a)
    pb["Hips"].location = (0, 0, abs(s) * 0.045)
    pb["Spine"].rotation_euler = (math.radians(14), math.radians(s * 5), math.radians(math.cos(a) * 3))
    pb["Head"].rotation_euler = (math.radians(-12), math.radians(-s * 4), math.radians(s * 6))
    pb["LeftUpperArm"].rotation_euler = (math.radians(-s * 18 - 6), 0, math.radians(6))
    pb["RightUpperArm"].rotation_euler = (math.radians(s * 18 - 6), 0, math.radians(-6))
    pb["LeftThigh"].rotation_euler = (math.radians(s * 22), 0, 0)
    pb["RightThigh"].rotation_euler = (math.radians(-s * 22), 0, 0)
    pb["LeftShin"].rotation_euler = (math.radians(max(0.0, -s) * 24), 0, 0)
    pb["RightShin"].rotation_euler = (math.radians(max(0.0, s) * 24), 0, 0)


def pose_hunt(pb, t):
    a = t * math.pi * 2.0
    s = math.sin(a)
    pb["Hips"].location = (0, 0, -0.08 + abs(s) * 0.085)
    pb["Spine"].rotation_euler = (math.radians(28), math.radians(s * 7), math.radians(math.cos(a) * 4))
    pb["Head"].rotation_euler = (math.radians(-24), math.radians(-s * 6), math.radians(s * 8))
    pb["LeftUpperArm"].rotation_euler = (math.radians(-46 + s * 28), 0, math.radians(12))
    pb["RightUpperArm"].rotation_euler = (math.radians(-46 - s * 28), 0, math.radians(-12))
    pb["LeftForearm"].rotation_euler = (math.radians(-22), 0, 0)
    pb["RightForearm"].rotation_euler = (math.radians(-22), 0, 0)
    pb["LeftThigh"].rotation_euler = (math.radians(s * 34), 0, 0)
    pb["RightThigh"].rotation_euler = (math.radians(-s * 34), 0, 0)
    pb["LeftShin"].rotation_euler = (math.radians(max(0.0, -s) * 34), 0, 0)
    pb["RightShin"].rotation_euler = (math.radians(max(0.0, s) * 34), 0, 0)


build_action("Idle", 49, pose_idle)
build_action("Watch", 49, pose_watch)
build_action("Walk", 31, pose_walk)
build_action("Hunt", 19, pose_hunt)

arm_obj.animation_data.action = None
reset_pose()
bpy.ops.object.mode_set(mode='OBJECT')

# Compute stats
tri_count = sum(max(0, len(p.vertices) - 2) for p in mesh_data.polygons)
verts_count = len(mesh_data.vertices)

# Save .blend source
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)

# Export FBX (1 unit = 1 m, Unity axis conventions)
bpy.ops.object.select_all(action='DESELECT')
arm_obj.select_set(True)
mesh_obj.select_set(True)
bpy.context.view_layer.objects.active = arm_obj

bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=True,
    global_scale=1.0,
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',
    axis_up='Y',
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_actions=False,
    bake_anim_use_nla_strips=True,
    bake_anim_force_startend_keying=True,
    mesh_smooth_type='FACE',
)

with open(OUT_REPORT, "w") as f:
    f.write(f"OK\nBLENDER={bpy.app.version_string}\nVERTS={verts_count}\nTRIS={tri_count}\nFBX={OUT_FBX}\nSIZE={os.path.getsize(OUT_FBX)}\n")
