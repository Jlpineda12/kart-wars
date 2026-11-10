"""
Kart Wars - PEAK pilot clips for the game (Oct 30, 2026).

All 10 rigs share the same rest pose, so one set of actions drives every
pilot. Clips (30 fps):
  Idle   60 f loop  standing, breathing (garage turntable, podium)
  Drive  40 f loop  seated, hands on the wheel; rig origin = seat point
                    (the crotch sits on it), used in the kart
  Wave   48 f       hello wave when the driver is picked in the garage
  Cheer  40 f loop  both arms up (podium winner)
Uses the pose / FK / IK baker in ../peak_anim/peak_anim_lib.py.
"""
import math
import sys
import bpy
from mathutils import Vector

sys.path.insert(0, "/Users/luiispineda/Kart Wars/Blender/peak_anim")
import peak_anim_lib as L  # noqa: E402

SEAT_DROP = 0.17            # rig origin -> crotch height


def idle(f):
    t = 2 * math.pi * f / 60.0
    p = L.Pose()
    p.l("Root", (0, 0, 0.004 * math.sin(2 * t)))
    p.squash("Chest", -0.02 * math.sin(t))
    p.r("Spine", (1.5 * math.sin(t), 0, 0))
    p.r("Head", (-2.0 * math.sin(t + 0.6), 0, 2.5 * math.sin(t * 0.5)))
    p.sym("UpperArm", (0, -18 + 3 * math.sin(t), 0), (0, -18 + 3 * math.sin(t + 0.4), 0))
    p.sym("Forearm", (-8, 0, 0))
    return p


def drive(f):
    t = 2 * math.pi * f / 40.0
    p = L.Pose()
    p.l("Root", (0, 0, -SEAT_DROP + 0.004 * math.sin(2 * t)))
    p.r("Spine", (-6, 0.8 * math.sin(t), 0))
    p.r("Chest", (4, 0, 0))
    p.r("Head", (2 + 1.5 * math.sin(2 * t), 0, 2 * math.sin(t)))
    p.sym("Thigh", (-82, 6, 0))
    p.sym("Shin", (28, 0, 0))
    p.sym("Foot", (-20, 0, 0))
    sway = 0.008 * math.sin(t)
    for side, x in (("L", -1), ("R", 1)):
        wrist = Vector((x * 0.105, -0.25, 0.30 - SEAT_DROP + 0.02 + sway * x))
        pole = Vector((x * 0.32, -0.02, 0.10 - SEAT_DROP + 0.12))
        p.ik.append((side, wrist, pole, Vector((0, -1, 0.25))))
    return p


def wave(f):
    p = idle(f)
    up = L.K(f, [(0, 0.0), (8, 1.0, "b"), (38, 1.0), (48, 0.0, "s")])
    osc = math.sin(2 * math.pi * f / 10.0)
    p.r("UpperArm.R", L.scale3(L.mirror((-10, 120, 0)), up))
    p.r("Forearm.R", L.scale3(L.mirror((0, 20 + 28 * osc, 0)), up))
    p.r("Head", (0, -6 * up, -10 * up))
    p.r("Spine", (0, -4 * up, 0))
    return p


def cheer(f):
    t = 2 * math.pi * f / 40.0
    p = L.Pose()
    hop = abs(math.sin(t))
    p.l("Root", (0, 0, 0.05 * hop))
    p.squash("Pelvis", 0.06 * (1 - hop))
    p.sym("UpperArm", (-10, 105 + 8 * math.sin(2 * t), 0))
    p.sym("Forearm", (0, -25, 0))
    p.r("Head", (-10, 0, 0))
    p.sym("Thigh", (-10 * hop, 0, 0))
    p.sym("Shin", (20 * hop, 0, 0))
    return p


ANKLE = 0.072              # ankle height when the foot is flat on the ground


def crew_ready(f):
    """Pit crew waiting for the kart: athletic crouch, feet planted (leg IK), wheel gun at the hip,
    bouncing on the knees and glancing up the pit lane."""
    t = 2 * math.pi * f / 30.0
    drop = 0.045 + 0.012 * (0.5 + 0.5 * math.sin(2 * t))
    p = L.Pose()
    p.l("Root", (0, 0, -drop))
    p.r("Spine", (16, 0, 0))
    p.r("Chest", (6, 0, 0))
    glance = L.K(f % 30, [(0, 0.0), (6, 1.0, "s"), (16, 1.0), (24, 0.0, "s"), (30, 0.0)])
    p.r("Head", (-14, 0, 28 * glance))
    for side, x in (("L", -1), ("R", 1)):
        p.ikleg.append((side, Vector((x * 0.115, -0.01, ANKLE)), Vector((x * 0.2, -0.6, 0.2)), None))
    p.ik.append(("R", Vector((0.17, -0.13, 0.30 - drop)), Vector((0.45, 0.15, 0.3)), Vector((0, -1, -0.2))))
    p.ik.append(("L", Vector((-0.12, -0.1, 0.19 - drop * 0.5)), Vector((-0.45, 0.1, 0.35)), None))     # hand on the knee
    return p


def crew_work(f):
    """Wheel gun: down on one knee at the wheel, gun on the nut with both hands; two rattling bursts,
    in between the gun comes off and goes back on (nut off / new wheel on)."""
    n = 24
    f = f % n
    p = L.Pose()
    drop = 0.115
    on = L.K(f, [(0, 1.0), (8, 1.0), (10, 0.0, "s"), (14, 0.0), (16, 1.0, "b"), (24, 1.0)])     # gun on the nut
    burst = 1.0 if (f < 8 or f > 16) else 0.0
    j = burst * 0.007 * math.sin(2 * math.pi * f / 2.0)
    p.l("Root", (0, 0, -drop + 0.004 * burst * math.sin(2 * math.pi * f / 3.0)))
    p.r("Spine", (24 + 6 * on, 0, 3 * j * 100))
    p.r("Chest", (6, 0, 0))
    p.r("Head", (-26, 0, 0))
    # left knee on the ground, right foot planted in front
    p.ikleg.append(("L", Vector((-0.09, 0.075, 0.04)), Vector((-0.09, -0.6, -0.05)), Vector((0, 0.3, -1))))
    p.ikleg.append(("R", Vector((0.1, -0.11, ANKLE)), Vector((0.12, -0.6, 0.35)), None))
    reach = 0.18 + 0.06 * on
    p.ik.append(("R", Vector((0.07 + j, -reach, 0.235 + j)), Vector((0.45, 0.1, 0.3)), Vector((0, -1, 0))))
    p.ik.append(("L", Vector((0.0 + j, -reach + 0.01, 0.255)), Vector((-0.45, 0.1, 0.3)), None))
    return p


def crew_jack(f):
    """Jack man: split stance behind the jack, pumping the lever down with both hands."""
    t = 2 * math.pi * f / 20.0
    pump = 0.5 - 0.5 * math.cos(t)
    p = L.Pose()
    drop = 0.03 + 0.045 * pump
    p.l("Root", (0, 0, -drop))
    p.r("Spine", (14 + 22 * pump, 0, 0))
    p.r("Chest", (4 + 6 * pump, 0, 0))
    p.r("Head", (-14 - 12 * pump, 0, 0))
    p.ikleg.append(("L", Vector((-0.1, -0.08, ANKLE)), Vector((-0.12, -0.6, 0.25)), None))
    p.ikleg.append(("R", Vector((0.1, 0.1, ANKLE)), Vector((0.12, -0.6, 0.2)), None))
    hz = 0.33 - 0.13 * pump
    p.ik.append(("R", Vector((0.035, -0.24, hz)), Vector((0.45, 0.1, 0.25)), Vector((0, -0.3, -1))))
    p.ik.append(("L", Vector((-0.035, -0.24, hz)), Vector((-0.45, 0.1, 0.25)), Vector((0, -0.3, -1))))
    return p


CLIPS = [("Idle", 60, idle, True), ("Drive", 40, drive, True),
         ("Wave", 48, wave, False), ("Cheer", 40, cheer, True),
         ("CrewReady", 30, crew_ready, True), ("CrewWork", 24, crew_work, True),
         ("CrewJack", 20, crew_jack, True)]


def build(rig):
    model = L.RigModel(rig)
    acts = []
    for name, frames, fn, loop in CLIPS:
        acts.append(L.bake_clip(model, name, frames, fn, loop=loop))
    return acts
