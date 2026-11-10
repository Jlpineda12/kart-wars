"""
Kart Wars - PEAK pilots: animation core (pose maths, FK, analytic IK, baker).

Conventions (rig faces -Y, Z up, 22 bones shared by the 10 pilots):
  * Rotations are written as Euler degrees about ARMATURE axes, relative to the
    bone's rest orientation (they rotate with the parent, i.e. plain FK).
      +X : pitch  -> spine leans forward, limbs swing BACK, knee (shin) bends
      +Y : roll   -> spine leans to the pilot's LEFT (+X)
      +Z : yaw    -> spine / head / root turn to the pilot's LEFT
  * Limb values are written for the ".L" bone (it sits at -X, the pilot's
    anatomical right) and mirrored automatically for ".R" with (x, -y, -z):
      +Y on an arm = arm goes out / up away from the body.
  * "l" = location offset in armature space (metres), "s" = bone scale.
"""
import math
import bpy
from mathutils import Matrix, Vector, Quaternion, Euler

FPS = 30
BONES = ["Root", "Pelvis", "Spine", "Chest", "Neck", "Head", "Spring_Hat",
         "Spring_Back", "Shoulder.L", "UpperArm.L", "Forearm.L", "Hand.L",
         "Shoulder.R", "UpperArm.R", "Forearm.R", "Hand.R", "Thigh.L",
         "Shin.L", "Foot.L", "Thigh.R", "Shin.R", "Foot.R"]


# --------------------------------------------------------------------------
# small animation helpers
# --------------------------------------------------------------------------
def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


def smooth(t):
    t = clamp(t)
    return t * t * (3 - 2 * t)


def ease_out(t):
    t = clamp(t)
    return 1 - (1 - t) ** 3


def ease_in(t):
    t = clamp(t)
    return t ** 3


def back_out(t, s=1.7):
    t = clamp(t) - 1
    return 1 + t * t * ((s + 1) * t + s)


def elastic_out(t, damp=6.0, freq=2.5):
    t = clamp(t)
    return 1 - math.exp(-damp * t) * math.cos(freq * 2 * math.pi * t)


EASES = {"s": smooth, "o": ease_out, "i": ease_in, "l": lambda t: clamp(t),
         "b": back_out, "e": elastic_out}


def lerp(a, b, t):
    if isinstance(a, (tuple, list)):
        return tuple(x + (y - x) * t for x, y in zip(a, b))
    return a + (b - a) * t


def K(f, pts):
    """Mini key-frame track. pts = [(frame, value[, ease]), ...] (ease of the
    segment that ENDS at that key: s smooth, o out, i in, l linear, b back,
    e elastic)."""
    if f <= pts[0][0]:
        return pts[0][1]
    for i in range(1, len(pts)):
        f1 = pts[i][0]
        if f <= f1:
            f0, v0 = pts[i - 1][0], pts[i - 1][1]
            e = EASES[pts[i][2] if len(pts[i]) > 2 else "s"]
            return lerp(v0, pts[i][1], e((f - f0) / max(1e-6, f1 - f0)))
    return pts[-1][1]


def add(*vs):
    out = [0.0, 0.0, 0.0]
    for v in vs:
        if v is None:
            continue
        for i in range(3):
            out[i] += v[i]
    return tuple(out)


def scale3(v, k):
    return tuple(x * k for x in v)


def mirror(v):
    return (v[0], -v[1], -v[2])


# --------------------------------------------------------------------------
# Pose container
# --------------------------------------------------------------------------
class Pose(dict):
    """bone -> {'r': (x,y,z) deg, 'l': (x,y,z) m, 's': (x,y,z)} ; plus
    optional IK requests in self.ik and shape keys in self.shapes."""

    def __init__(self):
        super().__init__()
        self.ik = []        # (side, wrist_target Vector (rig space), pole Vector, hand_dir or None)
        self.ikleg = []     # (side, ankle_target Vector (rig space), knee pole Vector, foot_dir or None)
        self.shapes = {}    # shape key name -> value

    def r(self, bone, v):
        d = self.setdefault(bone, {})
        d["r"] = add(d.get("r"), v)
        return self

    def l(self, bone, v):
        d = self.setdefault(bone, {})
        d["l"] = add(d.get("l"), v)
        return self

    def s(self, bone, v):
        d = self.setdefault(bone, {})
        old = d.get("s", (1, 1, 1))
        d["s"] = tuple(a * b for a, b in zip(old, v))
        return self

    def sym(self, base, vl, vr=None):
        """Limb rotation in .L convention; .R mirrored. vr (also in .L
        convention) lets the two sides differ (walk cycles)."""
        self.r(base + ".L", vl)
        self.r(base + ".R", mirror(vl if vr is None else vr))
        return self

    def squash(self, bone, amount):
        """Volume preserving squash (+) / stretch (-) along the bone (Y)."""
        sy = 1.0 - amount
        sx = 1.0 / math.sqrt(max(0.2, sy))
        return self.s(bone, (sx, sy, sx))


# --------------------------------------------------------------------------
# Rig model: FK in pure python (no depsgraph) + analytic 2-bone IK
# --------------------------------------------------------------------------
class RigModel:
    def __init__(self, rig):
        self.rig = rig
        self.bones = {b.name: b for b in rig.data.bones}
        self.rest = {n: b.matrix_local.copy() for n, b in self.bones.items()}
        self.rest3 = {n: m.to_3x3() for n, m in self.rest.items()}
        self.rel = {}
        for n, b in self.bones.items():
            if b.parent:
                self.rel[n] = self.rest[b.parent.name].inverted() @ self.rest[n]
            else:
                self.rel[n] = self.rest[n].copy()
        self.order = [b.name for b in rig.data.bones]  # parents first
        self.length = {n: b.length for n, b in self.bones.items()}

    # armature-axis euler (deg) -> local basis quaternion
    def arm_quat(self, bone, deg):
        M = self.rest3[bone]
        R = Euler([math.radians(a) for a in deg], 'XYZ').to_matrix()
        return (M.inverted() @ R @ M).to_quaternion()

    def arm_loc(self, bone, v):
        return self.rest3[bone].inverted() @ Vector(v)

    def basis_from_pose(self, pose):
        basis = {}
        for n in self.order:
            d = pose.get(n, {})
            q = self.arm_quat(n, d["r"]) if "r" in d else Quaternion()
            l = self.arm_loc(n, d["l"]) if "l" in d else Vector()
            s = Vector(d.get("s", (1, 1, 1)))
            basis[n] = [l, q, s]
        return basis

    @staticmethod
    def mat(l, q, s):
        return Matrix.Translation(l) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((s[0], s[1], s[2], 1))

    def fk(self, basis):
        pm = {}
        for n in self.order:
            b = self.bones[n]
            m = self.rel[n] @ self.mat(*basis[n])
            pm[n] = (pm[b.parent.name] @ m) if b.parent else m
        return pm

    def set_world_rot(self, basis, pm, bone, new_rot3):
        """Give `bone` a new armature-space orientation (keeps head/scale)."""
        b = self.bones[bone]
        parent_m = pm[b.parent.name] if b.parent else Matrix.Identity(4)
        target = Matrix.Translation(pm[bone].translation) @ new_rot3.to_4x4()
        local = (parent_m @ self.rel[bone]).inverted() @ target
        l, q, _s = local.decompose()
        basis[bone][0] = l
        basis[bone][1] = q.normalized()

    def ik_arm(self, basis, side, wrist, pole, hand_dir=None):
        self.ik_2bone(basis, "UpperArm." + side, "Forearm." + side, "Hand." + side, wrist, pole, hand_dir)

    def ik_leg(self, basis, side, ankle, pole, foot_dir=None):
        """Planted feet: thigh + shin reach the ankle target, the knee points at the pole."""
        self.ik_2bone(basis, "Thigh." + side, "Shin." + side, "Foot." + side, ankle, pole, foot_dir)

    def ik_2bone(self, basis, up, fo, ha, wrist, pole, hand_dir=None):
        pm = self.fk(basis)
        S = pm[up].translation
        a, b = self.length[up], self.length[fo]
        W = Vector(wrist)
        d_vec = W - S
        d = min(d_vec.length, (a + b) * 0.999)
        u = d_vec.normalized()
        P = Vector(pole) - S
        v = (P - u * P.dot(u))
        v = v.normalized() if v.length > 1e-6 else Vector((0, 0, -1))
        cosA = clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1)
        sinA = math.sqrt(1 - cosA * cosA)
        E = S + u * (a * cosA) + v * (a * sinA)
        for bone, target in ((up, E), (fo, S + u * d)):
            pm = self.fk(basis)
            R = pm[bone].to_3x3().normalized()
            yax = R.col[1].normalized()
            want = (target - pm[bone].translation).normalized()
            q = yax.rotation_difference(want)
            self.set_world_rot(basis, pm, bone, q.to_matrix() @ R)
        if hand_dir is not None:
            pm = self.fk(basis)
            R = pm[ha].to_3x3().normalized()
            q = R.col[1].normalized().rotation_difference(Vector(hand_dir).normalized())
            self.set_world_rot(basis, pm, ha, q.to_matrix() @ R)


# --------------------------------------------------------------------------
# Baker: clip function -> Action (dense keys, quaternion continuity)
# --------------------------------------------------------------------------
def _fc(cbag, path, idx, group):
    fc = cbag.fcurves.find(path, index=idx)
    if fc is None:
        fc = cbag.fcurves.new(path, index=idx, group_name=group)
    return fc


def bake_clip(model, name, frames, pose_fn, loop=False, mesh=None):
    """pose_fn(frame) -> Pose. frames = number of frames (keys 1..frames+1
    for loops so that last == first)."""
    rig = model.rig
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type='OBJECT', name="PEAK_Rig")
    layer = act.layers.new("Base")
    strip = layer.strips.new(type='KEYFRAME')
    cbag = strip.channelbag(slot, ensure=True)

    n_keys = frames + 1
    data = {b: {"l": [], "q": [], "s": []} for b in model.order}
    shape_data = {}
    prev_q = {}
    for i in range(n_keys):
        f = float(i)
        if loop and i == frames:
            f = 0.0  # exact loop
        pose = pose_fn(f)
        basis = model.basis_from_pose(pose)
        for side, ankle, pole, fdir in pose.ikleg:
            model.ik_leg(basis, side, ankle, pole, fdir)
        for side, wrist, pole, hdir in pose.ik:
            model.ik_arm(basis, side, wrist, pole, hdir)
        for b in model.order:
            l, q, s = basis[b]
            if b in prev_q and prev_q[b].dot(q) < 0:
                q = -q
            prev_q[b] = q
            data[b]["l"].append(l)
            data[b]["q"].append(q)
            data[b]["s"].append(s)
        for k, v in pose.shapes.items():
            shape_data.setdefault(k, [0.0] * n_keys)[i] = v
    # fill shape tracks that started late
    for b in model.order:
        base = 'pose.bones["%s"].' % b
        tracks = (("location", "l", 3), ("rotation_quaternion", "q", 4), ("scale", "s", 3))
        for prop, key, n in tracks:
            vals = data[b][key]
            # skip channels that never move away from rest
            rest = (0, 0, 0) if key == "l" else ((1, 0, 0, 0) if key == "q" else (1, 1, 1))
            if all(max(abs(v[j] - rest[j]) for j in range(n)) < 1e-5 for v in vals) and b not in ("Root",):
                continue
            for j in range(n):
                fc = _fc(cbag, base + prop, j, b)
                fc.keyframe_points.add(n_keys)
                co = []
                for i in range(n_keys):
                    co += [1 + i, vals[i][j]]
                fc.keyframe_points.foreach_set("co", co)
                for kp in fc.keyframe_points:
                    kp.interpolation = 'LINEAR'
                fc.update()
    act["peak_loop"] = bool(loop)
    act["peak_frames"] = frames
    if shape_data:
        act["peak_shapes"] = {k: list(v) for k, v in shape_data.items()}
    act.frame_start = 1
    act.frame_end = 1 + frames
    act.use_frame_range = True
    act.use_cyclic = bool(loop)
    return act


def make_shape_action(name, shape_data, frames):
    """Separate action for the face shape keys (mesh data-block)."""
    if not shape_data:
        return None
    sk_name = name + "__Face"
    act = bpy.data.actions.get(sk_name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(sk_name)
    act.use_fake_user = True
    slot = act.slots.new(id_type='KEY', name="PEAK_Face")
    strip = act.layers.new("Base").strips.new(type='KEYFRAME')
    cbag = strip.channelbag(slot, ensure=True)
    for k, vals in shape_data.items():
        fc = cbag.fcurves.new('key_blocks["%s"].value' % k, index=0, group_name="Face")
        fc.keyframe_points.add(len(vals))
        co = []
        for i, v in enumerate(vals):
            co += [1 + i, v]
        fc.keyframe_points.foreach_set("co", co)
        fc.update()
    act.frame_start = 1
    act.frame_end = 1 + frames
    act.use_frame_range = True
    return act


def assign(rig, act, frame=None):
    rig.animation_data_create()
    rig.animation_data.action = act
    if act.slots:
        rig.animation_data.action_slot = act.slots[0]
    if frame is not None:
        bpy.context.scene.frame_set(frame)
