"""
build_f1_car.py  -  Pit Stop VR (CSCI 379)
==========================================
Builds a modular, low-poly, F1-style car (blue + white livery) AND the pit-stop
props (wheel gun, front/rear jacks, tyre rack, release light) in Blender and
exports Unity-ready FBX files. Every swappable part is its own file with its
pivot at the point where it attaches.

HOW TO RUN
  Blender > Scripting tab > Text > Open... > pick this file > Run Script (the play button)
  (or headless:  blender --background --python build_f1_car.py)
  Re-running is safe: it clears the scene and rebuilds/overwrites everything.

OUTPUT (paths set in CONFIG below)
  <Unity project>/Assets/Models/F1Car/
      F1_Chassis.fbx          body, suspension, hubs, halo + helmet.
                              Empties Hub_FL/FR/RL/RR, Mount_FrontWing, Mount_RearWing
                              = where wheels / wings attach (future XR socket points).
      F1_Wheel_Front.fbx      pivot at wheel centre
      F1_Wheel_Rear.fbx       (rear tyres are wider, like the real thing)
      F1_FrontWing_High.fbx   high-downforce front wing  (pivot = Mount_FrontWing)
      F1_FrontWing_Low.fbx    low-downforce front wing
      F1_RearWing_High.fbx    high-downforce rear wing   (pivot = Mount_RearWing)
      F1_RearWing_Low.fbx     low-downforce rear wing
      F1_FrontWing_Damaged.fbx  broken front wing (same pivot as the others)
      F1_Wheel_Front_Grooved.fbx / F1_Wheel_Rear_Grooved.fbx   rain tyres (inter + wet)
      F1_Palette.png          shared colour palette texture (one material for everything)
  <Unity project>/Assets/Models/PitProps/
      WheelGun.fbx       origin = pistol grip. Empties: Attach_FrontGrip, Nozzle_Tip
      FrontJack.fbx      origin = cradle contact (matches chassis JackPoint_Front).
                         Child "Arm" pivots at the axle: rotate local X ~+15 deg to lift.
                         Empty Handle_Grip on the T-bar.
      RearJack.fbx       same layout, matches JackPoint_Rear
      TireRack.fbx       2 shelves x 4 slots. Empties Slot_Bottom_0..3, Slot_Top_0..3
      TireWall.fbx       garage tyre storage: 5 compound bays (soft, medium, hard, inter, wet),
                         each a front stack + rear stack. Empties Grab_<Compound>_Front/Rear
                         sit on top of each stack (spawn points for grabbable wheels).
      UsedTireCart.fbx   bin cart for removed wheels. Empties UsedSlot_0..3, Handle_Grip.
      ReleaseLight.fbx   overhead traffic light. Lamp_Red_L/R, Lamp_Green_L/R use
                         material "F1_Lamp" so Unity can swap in lit materials.
  <Unity project>/ArtSource/F1Car.blend   editable source (kept OUT of Assets on purpose)

MATERIALS
  Every mesh uses "F1_Palette" (each face's UVs point at one colour cell).
  Wheels also have "F1_TyreCompound" on the sidewall stripe only, so tyre
  compounds later = swap one material (soft red, medium yellow, hard white...).
  Release-light lamps use "F1_Lamp" (swapped for emissive red/green in Unity).

CONVENTIONS
  Metres. Blender is Z-up with the car nose pointing -Y; with the export
  settings below the nose points +Z (forward) in Unity, scale 1 unit = 1 m.
"""

import bpy
import bmesh
import math
import os
from pathlib import Path
from mathutils import Vector

# =============================================================================
# CONFIG
# =============================================================================
# Your Unity project. Change this line if the project lives somewhere else.
UNITY_PROJECT = Path(os.environ.get(
    "F1_UNITY_PROJECT",
    r"C:\Users\tyler\Documents\Unity_Projects\VRPersonalProject_TylerSeitz"))

if UNITY_PROJECT.exists():
    OUT_DIR = UNITY_PROJECT / "Assets" / "Models" / "F1Car"   # Unity auto-imports from here
    PROPS_DIR = UNITY_PROJECT / "Assets" / "Models" / "PitProps"
    SRC_DIR = UNITY_PROJECT / "ArtSource"                      # .blend lives outside Assets
else:
    # Fallback so the script still works if the path above is wrong
    OUT_DIR = Path.home() / "Desktop" / "F1Car_Export"
    SRC_DIR = OUT_DIR / "_source"
    PROPS_DIR = OUT_DIR / "PitProps"
    print(f"[F1] Unity project not found at {UNITY_PROJECT}; exporting to {OUT_DIR}")

# Livery / palette. (name, sRGB hex). Order = cell index in the 4x4 palette PNG.
PALETTE = [
    ("Blue",     "1648D0"),   # main livery
    ("BlueDark", "0B2766"),   # lower body / shading accents
    ("White",    "F2F4F7"),   # accents
    ("Carbon",   "17191D"),   # wings, floor, halo
    ("Grey",     "3A3F47"),   # brakes, mechanical
    ("Silver",   "B4BAC4"),   # rims, nuts
    ("Rubber",   "1E1F22"),   # tyres
    ("Red",      "E3261C"),   # rain light
    ("Visor",    "0A0D11"),   # helmet visor
    ("Band",     "E3261C"),   # tyre compound stripe (gets its own material slot)
    ("Yellow",   "F5C518"),   # safety details: triggers, handle caps
    ("Steel",    "6B7380"),   # pit equipment frames
    ("Lamp",     "2A2D33"),   # release-light lamps (get their own material slot)
    ("Green",    "2DB84C"),   # intermediate compound (signs, stored tyres)
    ("WetBlue",  "1E7BE0"),   # wet compound (signs, stored tyres)
    ("Team",     "1648D0"),   # LOD car body colour (gets its own material: swap per team in Unity)
]
SPECIAL = ("Band", "Lamp", "Team")              # colours that get their own material instead of a palette cell
CELLS, CELL_PX = 4, 32                  # 4x4 grid of 32px cells -> 128x128 PNG
COLOR_ORDER = [n for n, _ in PALETTE]

# Car layout (metres)
WHEEL_R      = 0.36                     # tyre radius (720 mm, like 18" F1 tyres)
FRONT_AXLE_Y = -1.75
REAR_AXLE_Y  = 1.75
FRONT_TRACK  = 0.80                     # wheel centre |x|
REAR_TRACK   = 0.76
FRONT_W      = 0.15                     # half tyre width
REAR_W       = 0.20
MOUNT_FW     = Vector((0.0, -2.66, 0.20))   # front wing attach point (nose underside)
MOUNT_RW     = Vector((0.0, 2.20, 0.38))    # rear wing attach point (crash structure top)

BEVEL_BODY  = 0.008                     # chamfer width - catches light, reads "polished"
BEVEL_WINGS = 0.003
SHARP_ANGLE = math.radians(32)          # creases sharper than this stay crisp


# =============================================================================
# SCENE / MATERIAL HELPERS
# =============================================================================
def clear_scene():
    """Delete everything so re-running the script starts clean."""
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images,
                 bpy.data.cameras, bpy.data.lights):
        for block in list(coll):
            coll.remove(block)


def hex_to_rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def cell_uv(name):
    """UV coordinate of the centre of a colour's palette cell."""
    i = COLOR_ORDER.index(name)
    col, row = i % CELLS, i // CELLS
    return ((col + 0.5) / CELLS, (row + 0.5) / CELLS)


def make_palette_image():
    """Create the 128x128 palette PNG (row 0 = bottom of image, matches UVs)."""
    size = CELLS * CELL_PX
    img = bpy.data.images.new("F1_Palette", size, size, alpha=False)
    px = [0.0] * (size * size * 4)
    for i, (_, hx) in enumerate(PALETTE):
        r, g, b = hex_to_rgb(hx)
        c0, r0 = (i % CELLS) * CELL_PX, (i // CELLS) * CELL_PX
        for y in range(r0, r0 + CELL_PX):
            for x in range(c0, c0 + CELL_PX):
                k = (y * size + x) * 4
                px[k:k + 4] = [r, g, b, 1.0]
    img.pixels[:] = px
    img.filepath_raw = str(OUT_DIR / "F1_Palette.png")
    img.file_format = 'PNG'
    img.save()
    return img


def principled(mat):
    """Return the Principled BSDF node of a node-based material."""
    try:
        mat.use_nodes = True          # deprecated (always on) in Blender 5, harmless
    except Exception:
        pass
    return mat.node_tree.nodes.get("Principled BSDF")


def make_palette_material(img):
    mat = bpy.data.materials.new("F1_Palette")
    bsdf = principled(mat)
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = 'Closest'     # crisp colour cells
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45
    return mat


def make_band_material():
    mat = bpy.data.materials.new("F1_TyreCompound")
    bsdf = principled(mat)
    r, g, b = (srgb_to_linear(c) for c in hex_to_rgb(dict(PALETTE)["Band"]))
    bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.6
    return mat


def make_lamp_material():
    mat = bpy.data.materials.new("F1_Lamp")
    bsdf = principled(mat)
    r, g, b = (srgb_to_linear(c) for c in hex_to_rgb(dict(PALETTE)["Lamp"]))
    bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.2
    return mat


def make_team_material():
    mat = bpy.data.materials.new("F1_Team")
    bsdf = principled(mat)
    r, g, b = (srgb_to_linear(c) for c in hex_to_rgb(dict(PALETTE)["Team"]))
    bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.4
    return mat


_TMP_MATS = {}


def color_mat(name):
    """Temporary flat-colour material used while modelling (replaced at finalize)."""
    if name not in _TMP_MATS:
        m = bpy.data.materials.new("tmp_" + name)
        m.diffuse_color = (*hex_to_rgb(dict(PALETTE)[name]), 1.0)
        _TMP_MATS[name] = m
    return _TMP_MATS[name]


# =============================================================================
# MESH BUILDER  (lofts, tubes, lathes -> one Blender mesh with per-face colours)
# =============================================================================
class MeshBuilder:
    def __init__(self, name, origin=(0, 0, 0)):
        self.name = name
        self.origin = Vector(origin)   # object pivot; vertices stored relative to it
        self.verts, self.faces, self.cols = [], [], []
        self._map = {}

    def piece(self):
        """Start a new piece: vertices are only welded within a piece."""
        self._map = {}

    def _v(self, p):
        p = Vector(p) - self.origin
        key = (round(p.x, 5), round(p.y, 5), round(p.z, 5))
        if key not in self._map:
            self._map[key] = len(self.verts)
            self.verts.append(p)
        return self._map[key]

    def face(self, pts, col):
        idx = []
        for p in pts:
            i = self._v(p)
            if not idx or idx[-1] != i:
                idx.append(i)
        if len(idx) > 1 and idx[0] == idx[-1]:
            idx.pop()
        if len(idx) >= 3 and len(set(idx)) == len(idx):
            self.faces.append(idx)
            self.cols.append(col)

    def loft(self, loops, col, caps=None):
        """Skin a list of closed point-loops (all the same length).
        col: colour name, or fn(segment_i, edge_j) -> colour name.
        caps: (start_colour, end_colour); a None entry leaves that end open."""
        self.piece()
        fn = col if callable(col) else (lambda i, j: col)
        n = len(loops[0])
        for i in range(len(loops) - 1):
            a, b = loops[i], loops[i + 1]
            for j in range(n):
                k = (j + 1) % n
                self.face([a[j], a[k], b[k], b[j]], fn(i, j))
        if caps is None:
            caps = (fn(0, 0), fn(len(loops) - 2, 0))
        if caps[0]:
            self.face(list(reversed(loops[0])), caps[0])
        if caps[1]:
            self.face(loops[-1], caps[1])

    def box(self, center, size, col):
        c, (sx, sy, sz) = Vector(center), size
        def ring(y):
            return [c + Vector(v) for v in ((sx/2, y, -sz/2), (sx/2, y, sz/2),
                                            (-sx/2, y, sz/2), (-sx/2, y, -sz/2))]
        self.loft([ring(-sy / 2), ring(sy / 2)], col)

    def plate_x(self, x, thick, poly_yz, col):
        """Flat plate in the YZ plane (endplates, pylons, fins) at lateral position x."""
        l0 = [(x - thick / 2, y, z) for y, z in poly_yz]
        l1 = [(x + thick / 2, y, z) for y, z in poly_yz]
        self.loft([l0, l1], col)

    def tube(self, pts, r, col, sides=6):
        """Round tube along a polyline (halo, suspension arms)."""
        pts = [Vector(p) for p in pts]
        loops = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            n1 = t.cross(up).normalized()
            n2 = t.cross(n1).normalized()
            loops.append([p + r * (math.cos(a) * n1 + math.sin(a) * n2)
                          for a in (2 * math.pi * s / sides for s in range(sides))])
        self.loft(loops, col)

    def lathe_x(self, center, profile, sides, caps=None):
        """Revolve a profile [(x_offset, radius, colour_to_next)] around the X axis."""
        c = Vector(center)
        loops = []
        for x, r, _ in profile:
            loops.append([c + Vector((x, r * math.cos(a), r * math.sin(a)))
                          for a in (2 * math.pi * s / sides for s in range(sides))])
        cols = [col for _, _, col in profile]
        self.loft(loops, lambda i, j: cols[i], caps)

    def lathe_y(self, center, profile, sides, caps=None, phase=0.0):
        """Revolve a profile [(y_offset, radius, colour_to_next)] around the Y axis."""
        c = Vector(center)
        loops = []
        for y, r, _ in profile:
            loops.append([c + Vector((r * math.cos(a), y, r * math.sin(a)))
                          for a in (phase + 2 * math.pi * s / sides for s in range(sides))])
        cols = [col for _, _, col in profile]
        self.loft(loops, lambda i, j: cols[i], caps)

    def lathe_z(self, center, profile, sides, caps=None, phase=0.0):
        """Revolve a profile [(radius, z_offset, colour_to_next)] around the vertical Z axis."""
        c = Vector(center)
        loops = []
        for r, z, _ in profile:
            loops.append([c + Vector((r * math.cos(a), r * math.sin(a), z))
                          for a in (phase + 2 * math.pi * s / sides for s in range(sides))])
        cols = [col for _, _, col in profile]
        self.loft(loops, lambda i, j: cols[i], caps)

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        names = sorted(set(self.cols), key=COLOR_ORDER.index)
        for nm in names:
            me.materials.append(color_mat(nm))
        me.polygons.foreach_set("material_index", [names.index(c) for c in self.cols])
        me.update()
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)   # all normals point outward
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(self.name, me)
        ob.location = self.origin
        bpy.context.scene.collection.objects.link(ob)
        return ob


def finalize(ob, bevel, palette_mat, special_mats):
    """Bevel + triangulate, then bake per-face colours into palette UVs."""
    if bevel > 0:
        m = ob.modifiers.new("Bevel", 'BEVEL')
        m.width = bevel
        m.segments = 1
        m.limit_method = 'ANGLE'
        m.angle_limit = math.radians(35)
        m.use_clamp_overlap = True
    t = ob.modifiers.new("Triangulate", 'TRIANGULATE')
    t.quad_method = 'BEAUTY'
    t.ngon_method = 'BEAUTY'

    # Apply modifiers without needing an active object / UI context
    dg = bpy.context.evaluated_depsgraph_get()
    new_me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    ob.modifiers.clear()
    ob.data = new_me
    new_me.name = old.name
    bpy.data.meshes.remove(old)

    me = ob.data
    names = [m.name[4:] for m in me.materials]          # strip "tmp_"
    uv = me.uv_layers.new(name="UVMap")
    uvs = [0.0] * (len(me.loops) * 2)
    present = [sp for sp in SPECIAL if sp in names]      # special materials this mesh uses
    new_idx = []
    for p in me.polygons:
        nm = names[p.material_index]
        u, v = cell_uv(nm)
        for li in p.loop_indices:
            uvs[2 * li], uvs[2 * li + 1] = u, v
        new_idx.append(1 + present.index(nm) if nm in present else 0)
    uv.data.foreach_set("uv", uvs)

    me.materials.clear()
    me.materials.append(palette_mat)
    for sp in present:
        me.materials.append(special_mats[sp])
    me.polygons.foreach_set("material_index", new_idx)

    me.shade_smooth()
    me.set_sharp_from_angle(angle=SHARP_ANGLE)          # crisp creases, smooth curves
    me.update()
    return ob


# =============================================================================
# CAR PARTS
# =============================================================================
def tub_loop(y, wb, wm, wt, zb, zt, dip=None):
    """Cross-section of nose / monocoque / engine cover.
    Edge 3 (top centre) is the white stripe; 'dip' lowers it to cut the cockpit."""
    h = zt - zb
    top = zt if dip is None else dip
    tw = wt * (0.55 if dip is None else 0.70)
    return [(wb, y, zb), (wm, y, zb + 0.45 * h), (wt, y, zt - 0.10 * h), (tw, y, top),
            (-tw, y, top), (-wt, y, zt - 0.10 * h), (-wm, y, zb + 0.45 * h), (-wb, y, zb)]


#        y      wb    wm    wt    zb    zt    dip
TUB = [(-2.80, .045, .060, .050, .21, .29, None),   # nose tip
       (-2.60, .070, .090, .075, .19, .35, None),
       (-2.20, .100, .130, .100, .17, .44, None),
       (-1.70, .140, .180, .140, .15, .53, None),
       (-1.25, .180, .230, .170, .12, .60, None),   # front bulkhead
       (-0.80, .220, .280, .210, .10, .65, None),
       (-0.46, .250, .330, .240, .09, .68, None),
       (-0.40, .260, .340, .250, .09, .68, .40),    # cockpit opening
       (0.18,  .290, .380, .270, .09, .68, .40),
       (0.24,  .300, .380, .270, .09, .70, None),   # roll hoop / airbox front
       (0.42,  .300, .370, .210, .09, .96, None),   # airbox top
       (0.90,  .290, .340, .170, .10, .82, None),   # engine cover
       (1.45,  .220, .250, .120, .11, .60, None),
       (1.95,  .140, .160, .090, .14, .46, None),
       (2.30,  .085, .090, .060, .18, .40, None)]   # crash structure


def build_tub(b):
    loops = [tub_loop(*s) for s in TUB]
    dips = [s[6] is not None for s in TUB]

    def col(i, j):
        either, both = dips[i] or dips[i + 1], dips[i] and dips[i + 1]
        if j == 3:
            return "Carbon" if either else "White"         # stripe / cockpit floor
        if j in (2, 4) and both:
            return "Carbon"                                # cockpit inner walls
        if j == 7:
            return "Carbon"                                # underside
        if j in (0, 6):
            return "BlueDark"                              # lower sides
        return "Blue"
    b.loft(loops, col, caps=("Blue", "Carbon"))
    # Shark fin on the engine cover
    b.plate_x(0.0, 0.012, [(0.60, 0.90), (1.70, 0.58), (1.75, 0.66), (0.62, 0.975)], "Blue")
    # Rain light on the crash structure
    b.box((0, 2.305, 0.30), (0.10, 0.02, 0.05), "Red")


def sidepod_loop(s, y, xo, zb, zt, xi=0.18):
    r = min(0.06, (xo - xi) / 3, (zt - zb) / 3)
    return [(s * xi, y, zb), (s * (xo - r), y, zb), (s * xo, y, zb + r),
            (s * xo, y, zt - r), (s * (xo - r), y, zt), (s * xi, y, zt)]


#            y     xo    zb    zt
SIDEPOD = [(-0.42, .72, .24, .50),    # raised underside at the front = modern "undercut"
           (-0.32, .76, .19, .54),
           (0.30,  .75, .12, .53),
           (0.85,  .64, .11, .43),
           (1.35,  .45, .11, .31),
           (1.70,  .26, .12, .24)]


def build_sidepods(b):
    for s in (1, -1):
        loops = [sidepod_loop(s, *p) for p in SIDEPOD]

        def col(i, j):
            if j in (0, 1):
                return "Carbon"                       # underside
            if j == 4 and i in (0, 1):
                return "White"                        # white top panel at the front
            if j == 2 and i >= 2:
                return "BlueDark"
            return "Blue"
        b.loft(loops, col, caps=("Carbon", "Blue"))   # dark front cap = radiator inlet
        # Mirror: stalk + housing
        b.tube([(s * 0.25, -0.36, 0.62), (s * 0.35, -0.38, 0.66)], 0.010, "Carbon", 4)
        b.box((s * 0.41, -0.38, 0.665), (0.13, 0.04, 0.06), "Blue")


def build_floor(b):
    stations = [(-1.00, .45), (-0.55, .76), (1.00, .76), (1.33, .50), (2.05, .48)]
    loops = [[(w, y, 0.040), (w, y, 0.065), (-w, y, 0.065), (-w, y, 0.040)] for y, w in stations]
    b.loft(loops, "Carbon")
    # Diffuser ramp + strakes
    ramp = []
    for y, z in ((1.60, 0.065), (2.28, 0.25)):
        ramp.append([(.48, y, z - .015), (.48, y, z), (-.48, y, z), (-.48, y, z - .015)])
    b.loft(ramp, "Carbon")
    for x in (-0.32, -0.12, 0.12, 0.32):
        b.plate_x(x, 0.01, [(1.62, 0.05), (2.28, 0.05), (2.28, 0.25), (1.62, 0.07)], "Carbon")


def build_halo(b):
    side = [(0.27, 0.22, 0.64), (0.265, 0.12, 0.76), (0.25, -0.02, 0.845),
            (0.21, -0.18, 0.878), (0.12, -0.32, 0.893), (0.0, -0.38, 0.897)]
    loop = side + [(-x, y, z) for x, y, z in reversed(side[:-1])]
    b.tube(loop, 0.026, "Carbon", 8)
    b.tube([(0, -0.66, 0.64), (0, -0.52, 0.80), (0, -0.40, 0.89)], 0.022, "Carbon", 6)


def tub_section(y):
    """Interpolated tub cross-section (wb, wm, wt, zb, zt) at position y."""
    if y <= TUB[0][0]:
        return TUB[0][1:6]
    for a, b2 in zip(TUB, TUB[1:]):
        if a[0] <= y <= b2[0]:
            t = (y - a[0]) / (b2[0] - a[0])
            return tuple(a[k] + t * (b2[k] - a[k]) for k in range(1, 6))
    return TUB[-1][1:6]


def body_anchor(s, y, z, max_x):
    """Point just inside the tub surface at (y, z) on side s (+1 / -1)."""
    wb, wm, wt, zb, zt = tub_section(y)
    z = min(max(z, zb + 0.04), zt - 0.06)              # stay below the top, above the floor
    h = zt - zb
    zm, ztop = zb + 0.45 * h, zt - 0.10 * h            # heights of the wm / wt edges (see tub_loop)
    if z <= zm:
        w = wb + (wm - wb) * (z - zb) / (zm - zb)
    else:
        w = wm + (wt - wm) * min(1.0, (z - zm) / (ztop - zm))
    return (s * min(max_x, w - 0.015), y, z)           # 15 mm inside the skin


def build_corner(b, s, axle_y, wheel_x, half_w, attach_x):
    """Hub, brake drum and suspension for one corner (stays on the car)."""
    x_in = wheel_x - half_w                                  # inner face of the tyre
    # Brake drum / duct
    b.lathe_x((s * (x_in - 0.04), axle_y, WHEEL_R), [(-0.035, 0.17, "Grey"), (0.035, 0.17, "Grey")],
              14, caps=("Grey", "Grey"))
    # Axle stub - pokes into the wheel centre; visible when the wheel is off
    stub = [(0.0, 0.045, "Silver"), (half_w * 1.6, 0.045, "Silver")]
    if s < 0:
        stub = [(-half_w * 1.6, 0.045, "Silver"), (0.0, 0.045, "Silver")]
    b.lathe_x((s * x_in, axle_y, WHEEL_R), stub, 8, caps=("Silver", "Silver"))
    # Wishbones + pushrod. Each inner end is placed on the body's real cross-section at
    # that point (the nose / engine cover taper), sunk slightly inside so it never floats.
    up = (s * (x_in - 0.06), axle_y, 0.52)
    lo = (s * (x_in - 0.06), axle_y, 0.20)
    for p in (up, lo):
        for dy in (-0.30, 0.25):
            b.tube([p, body_anchor(s, axle_y + dy, p[2] - 0.02, attach_x)], 0.014, "Carbon", 6)
    b.tube([lo, body_anchor(s, axle_y + 0.05, 0.50, attach_x)], 0.012, "Carbon", 6)


def build_helmet():
    b = MeshBuilder("Driver_Helmet")
    c, R, rings, segs = Vector((0, 0.03, 0.70)), 0.125, 7, 12
    pts = []
    for i in range(rings + 1):
        th = math.pi * i / rings
        pts.append([c + Vector((R * math.sin(th) * math.cos(2 * math.pi * k / segs),
                                1.1 * R * math.sin(th) * math.sin(2 * math.pi * k / segs),
                                R * math.cos(th))) for k in range(segs)])

    def col(i, j):
        a = 2 * math.pi * (j + 0.5) / segs
        if i <= 1:
            return "Blue"                              # crown
        if i == 3 and math.sin(a) < -0.45:
            return "Visor"                             # visor facing forward (-Y)
        return "White"
    b.loft(pts[1:-1], col, caps=("Blue", "White"))
    return b


def build_chassis():
    b = MeshBuilder("F1_Chassis")
    build_tub(b)
    build_sidepods(b)
    build_floor(b)
    build_halo(b)
    for s in (1, -1):
        build_corner(b, s, FRONT_AXLE_Y, FRONT_TRACK, FRONT_W, 0.13)
        build_corner(b, s, REAR_AXLE_Y, REAR_TRACK, REAR_W, 0.12)
    return b


def wheel_profile(W):
    """(axial x, radius, colour of the band to the next point), outer side first."""
    R = WHEEL_R
    outer = [(0.70 * W, 0.070, "Carbon"),   # wheel cover (flat disc)
             (0.70 * W, 0.205, "Silver"),   # rim lip
             (0.86 * W, 0.226, "Silver"),
             (0.93 * W, 0.236, "Rubber"),   # bead
             (1.00 * W, 0.262, "Rubber"),   # sidewall
             (1.00 * W, 0.288, "Band"),     # compound stripe
             (0.985 * W, 0.316, "Rubber"),
             (0.95 * W, 0.340, "Rubber"),
             (0.84 * W, 0.356, "Rubber"),   # shoulder
             (0.55 * W, R, "Rubber")]       # tread
    inner = [(-x, r, None) for x, r, _ in reversed(outer)]
    # colours for the inner half mirror the outer half
    cols = [c for _, _, c in outer]
    inner = [(x, r, c) for (x, r, _), c in zip(inner, list(reversed(cols[:-1])) + ["Carbon"])]
    return outer + inner


def build_wheel(name, W):
    b = MeshBuilder(name)
    b.lathe_x((0, 0, 0), wheel_profile(W), 20, caps=("Carbon", "Carbon"))
    return b


def build_nut(W):
    """Centre-lock wheel nut as its own object (child "Nut" of the wheel).
    Origin = wheel centre, so it spins about local X and backs out along it."""
    b = MeshBuilder("Nut")
    b.lathe_x((0, 0, 0), [(0.70 * W - 0.005, 0.068, "Silver"), (0.70 * W + 0.065, 0.068, "Silver")],
              6, caps=("Silver", "Silver"))
    b.lathe_x((0, 0, 0), [(0.70 * W + 0.065, 0.040, "Grey"), (0.70 * W + 0.068, 0.040, "Grey")],
              6, caps=(None, "Grey"))                     # darker hex face so the spin reads
    return b


TREAD_DEPTH = 0.010


def build_wheel_grooved(name, W):
    """Rain tyre: same wheel, but the tread is cut into chevron blocks
    (circumferential + diagonal grooves, like real inters/wets)."""
    b = MeshBuilder(name)
    # Lower the tread + shoulder so the blocks sit on top of a recessed base
    prof = [(x, r - TREAD_DEPTH if r > 0.348 else r, c) for x, r, c in wheel_profile(W)]
    b.lathe_x((0, 0, 0), prof, 20, caps=("Carbon", "Carbon"))
    N, gap, half = 28, 0.009, 0.80 * W
    rows = [(-half, -0.4 * half - gap / 2), (-0.4 * half + gap / 2, -gap / 2),
            (gap / 2, 0.4 * half - gap / 2), (0.4 * half + gap / 2, half)]
    pitch = 2 * math.pi / N
    span = pitch * 0.80                     # rest of the pitch = diagonal groove
    shear = math.radians(7)                 # chevron: outer edge of block trails the centre
    r_in, r_out = WHEEL_R - TREAD_DEPTH - 0.004, WHEEL_R

    def pt(x, a, r):
        return (x, r * math.cos(a), r * math.sin(a))
    for k in range(N):
        a0 = k * pitch
        for x0, x1 in rows:
            s0, s1 = shear * abs(x0) / half, shear * abs(x1) / half
            quad = [(x0, a0 + s0), (x1, a0 + s1), (x1, a0 + span + s1), (x0, a0 + span + s0)]
            b.loft([[pt(x, a, r_in) for x, a in quad], [pt(x, a, r_out) for x, a in quad]], "Rubber")
    return b


def airfoil_loop(x, le_y, le_z, chord, angle_deg):
    """Thin cambered wing section at span position x. Positive angle = trailing edge up."""
    pts = [(0, 0), (0.04, 0.035), (0.25, 0.05), (0.6, 0.035), (1, 0.006),
           (1, -0.006), (0.6, -0.02), (0.25, -0.03), (0.04, -0.025)]
    a = math.radians(angle_deg)
    return [(x, le_y + chord * (s * math.cos(a) - t * math.sin(a)),
             le_z + chord * (s * math.sin(a) + t * math.cos(a))) for s, t in pts]


def wing_element(b, xs, le_y, le_z, chord, angle, zfun, afun, col):
    loops = [airfoil_loop(x, le_y, le_z + zfun(x), chord, angle + afun(x)) for x in xs]
    b.loft(loops, col)


FW_XS = [-0.95, -0.80, -0.60, -0.36, -0.12, 0.12, 0.36, 0.60, 0.80, 0.95]
FW_HIGH = [  # (le_y, le_z, chord, angle, outboard sweep-up)
    (-2.94, 0.070, 0.32, 3, 0.02),
    (-2.68, 0.105, 0.20, 14, 0.04),
    (-2.53, 0.150, 0.17, 26, 0.06),
    (-2.42, 0.205, 0.14, 38, 0.08)]
FW_LOW = [
    (-2.94, 0.070, 0.32, 2, 0.015),
    (-2.66, 0.100, 0.22, 9, 0.03)]


def build_front_wing(name, elements, damaged=False, b=None):
    """damaged=True: right-side flaps snapped off, main planes bent down, endplate broken.
    b: optional existing builder to add into (used by the LOD car)."""
    b = b or MeshBuilder(name, origin=MOUNT_FW)
    for n, (y, z, c, a, k) in enumerate(elements):
        def zf(x, k=k, n=n):
            z_off = k * (max(0.0, abs(x) - 0.25) / 0.70) ** 2
            if damaged and n < 2:
                z_off -= 0.055 * max(0.0, -x - 0.55) / 0.40         # bent down, dragging
            return z_off
        def af(x, k=k):
            return 60 * k * max(0.0, abs(x) - 0.25) / 0.70     # more angle outboard
        xs = FW_XS
        if damaged and n >= 2:
            xs = [x for x in FW_XS if x >= -0.36]                    # flaps snapped off
        top = n == len(elements) - 1
        wing_element(b, xs, y, z, c, a, zf, af, "Blue" if top else "Carbon")
    for s in (1, -1):
        if damaged and s == -1:
            # jagged stub of the broken endplate
            b.plate_x(-0.956, 0.012, [(-2.97, 0.0), (-2.55, 0.0), (-2.62, 0.13), (-2.74, 0.07),
                                      (-2.83, 0.17), (-2.97, 0.10)], "Blue")
            continue
        b.plate_x(s * 0.956, 0.012,
                  [(-2.97, 0.03), (-2.28, 0.03), (-2.28, 0.40), (-2.45, 0.43), (-2.97, 0.17)], "Blue")
        # pylons up to the nose
        b.plate_x(s * 0.06, 0.014, [(-2.80, 0.075), (-2.56, 0.10), (-2.56, 0.21), (-2.76, 0.225)], "Carbon")
    return b


RW_XS = [-0.50, -0.35, -0.15, 0.0, 0.15, 0.35, 0.50]


def build_rear_wing(name, main, flap, b=None):
    b = b or MeshBuilder(name, origin=MOUNT_RW)

    def spoon(x):                                   # centre dips a little (modern "spoon" wing)
        return -0.025 * (1 - (abs(x) / 0.5) ** 2)

    def none(x):
        return 0.0
    wing_element(b, RW_XS, *main, spoon, none, "Carbon")
    wing_element(b, RW_XS, *flap, spoon, none, "White")                    # DRS flap
    wing_element(b, RW_XS, 2.28, 0.44, 0.14, 14, none, none, "Carbon")     # beam wing
    for s in (1, -1):
        b.plate_x(s * 0.507, 0.014,
                  [(2.05, 0.40), (2.58, 0.40), (2.60, 1.06), (2.32, 1.07), (2.05, 0.86)], "Blue")
    # swan-neck pylon down to the crash structure
    b.plate_x(0.0, 0.016, [(2.12, 0.34), (2.30, 0.34), (2.34, 0.82), (2.20, 0.84)], "Carbon")
    return b



def build_car_lod():
    """One-mesh car for neighbour boxes and track traffic: body in the "Team" material
    (swap per team in Unity), no suspension or helmet detail, simple 12-sided wheels.
    Same origin/orientation as F1_Chassis (nose +Z in Unity)."""
    b = MeshBuilder("F1_Car_LOD")
    build_tub(b)
    build_sidepods(b)
    build_floor(b)
    build_halo(b)
    build_front_wing(None, FW_HIGH, b=b)
    build_rear_wing(None, (2.12, 0.80, 0.31, 9), (2.40, 0.895, 0.20, 38), b=b)
    for x, y, W in ((FRONT_TRACK, FRONT_AXLE_Y, FRONT_W), (-FRONT_TRACK, FRONT_AXLE_Y, FRONT_W),
                    (REAR_TRACK, REAR_AXLE_Y, REAR_W), (-REAR_TRACK, REAR_AXLE_Y, REAR_W)):
        b.lathe_x((x, y, WHEEL_R), [(-W, 0.30, "Rubber"), (-W * 0.9, WHEEL_R, "Rubber"),
                                    (W * 0.9, WHEEL_R, "Rubber"), (W, 0.30, "Rubber")], 12,
                  caps=("Silver", "Silver"))
    b.cols = ["Team" if c == "Blue" else "Carbon" if c in ("BlueDark", "Visor") else c for c in b.cols]
    return b


# =============================================================================
# PIT PROPS
# =============================================================================
JACK_FRONT_POINT = Vector((0.0, -2.82, 0.21))   # under the nose tip (front jack cradle contact)
JACK_REAR_POINT  = Vector((0.0, 2.27, 0.18))    # under the rear crash structure


def build_wheel_gun():
    """Pit wheel gun. Origin = centre of the pistol grip; barrel points -Y (Unity +Z)."""
    b = MeshBuilder("WheelGun")
    zc = 0.11                                       # barrel axis height above grip centre
    # Body (back cap -> blue sleeve -> grey front ring)
    b.lathe_y((0, 0, zc), [(0.17, 0.030, "Grey"), (0.15, 0.052, "Blue"), (-0.05, 0.056, "Grey"),
                           (-0.085, 0.050, "Grey")], 12, caps=("Grey", "Grey"))
    # Hex socket nozzle; dark front cap = the socket opening
    b.lathe_y((0, 0, zc), [(-0.08, 0.044, "Silver"), (-0.20, 0.044, "Silver")], 6,
              caps=("Silver", "Carbon"), phase=math.pi / 6)
    # (status-light ring around the body is a separate child object, see build_gun_status_light)
    # Pistol grip (tilted back ~15 degrees, like a drill)
    def grip_loop(y, z, w=0.034, d=0.048):
        return [(w / 2, y - d / 2, z), (w / 2, y + d / 2, z), (-w / 2, y + d / 2, z), (-w / 2, y - d / 2, z)]
    b.loft([grip_loop(-0.018, -0.075), grip_loop(0.0, 0.0), grip_loop(0.02, 0.075)], "Rubber")
    b.box((0, -0.045, 0.045), (0.012, 0.022, 0.036), "Yellow")           # trigger
    # Front handle for the second hand
    b.loft([[(0.016, -0.066, z), (0.016, -0.034, z), (-0.016, -0.034, z), (-0.016, -0.066, z)]
            for z in (-0.06, 0.07)], "Rubber")
    # Air hose stub
    b.tube([(0, 0.16, zc - 0.03), (0, 0.24, zc - 0.10), (0, 0.27, -0.10), (0, 0.27, -0.30)],
           0.012, "Rubber", 6)
    return b


def build_gun_status_light():
    """Ring of lamp material around the gun body (child "StatusLight"); Unity swaps its material
    for amber / green / orange feedback. Origin = gun grip, same as the gun."""
    b = MeshBuilder("StatusLight")
    b.lathe_y((0, 0, 0.11), [(0.075, 0.059, "Lamp"), (0.050, 0.059, "Lamp")], 12, caps=(None, None))
    return b


def build_jack(name, contact, pivot, handle, wheel_x, wheel_r, saddle_w, lip_x):
    """Lever jack, built in car coordinates.
    Root mesh (frame + wheels): origin = cradle contact point.
    Arm mesh: origin = axle pivot; rotate about local X to lift the cradle."""
    toward_car = 1.0 if contact.y > pivot.y else -1.0
    base = MeshBuilder(name, origin=contact)
    for s in (1, -1):
        wc = (s * wheel_x, pivot.y, wheel_r)
        prof = [(-0.022, wheel_r, "Rubber"), (0.022, wheel_r, "Rubber")]
        base.lathe_x(wc, prof, 12, caps=("Silver", "Silver"))
        base.box((s * 0.055, pivot.y, (wheel_r + pivot.z) / 2 + 0.01),
                 (0.02, 0.06, pivot.z - wheel_r + 0.06), "Steel")             # pivot brackets
    base.tube([(-wheel_x, pivot.y, wheel_r), (wheel_x, pivot.y, wheel_r)], 0.016, "Steel", 6)

    arm = MeshBuilder(name + "_Arm", origin=pivot)
    sy = contact.y - toward_car * 0.04                # riser sits just under the saddle
    arm.tube([tuple(pivot), (0, sy, contact.z - 0.06)], 0.024, "Blue", 6)      # short side
    arm.box((0, sy, contact.z - 0.045), (0.05, 0.05, 0.05), "Steel")          # riser
    arm.box((0, contact.y, contact.z - 0.015), (saddle_w, 0.12, 0.03), "Silver")   # saddle
    for s in (1, -1):
        arm.box((s * lip_x, contact.y, contact.z + 0.01), (0.018, 0.12, 0.08), "Silver")  # side lips
    mid = pivot + (handle - pivot) * 0.55 + Vector((0, 0, 0.06))
    arm.tube([tuple(pivot), tuple(mid), tuple(handle)], 0.024, "Blue", 6)        # long side
    arm.tube([(-0.26, handle.y, handle.z), (0.26, handle.y, handle.z)], 0.019, "Rubber", 6)  # T-bar
    for s in (1, -1):
        arm.box((s * 0.27, handle.y, handle.z), (0.03, 0.045, 0.045), "Yellow")  # end caps
    return base, arm


SLOT_X = (-0.69, -0.23, 0.23, 0.69)
SHELF_TOPS = (0.13, 0.96)


def build_tire_rack():
    """Two-shelf tyre rack on casters. Origin = floor centre. Wheels stand upright, axle along X."""
    b = MeshBuilder("TireRack")
    L, D, H = 2.0, 0.56, 1.78
    for sx in (1, -1):
        for sy in (1, -1):
            b.box((sx * (L / 2 - 0.02), sy * (D / 2 - 0.02), (H + 0.06) / 2), (0.04, 0.04, H - 0.06), "Steel")
            b.lathe_x((sx * (L / 2 - 0.02), sy * (D / 2 - 0.02), 0.04),
                      [(-0.012, 0.04, "Rubber"), (0.012, 0.04, "Rubber")], 8)       # casters
    for top in SHELF_TOPS:
        b.box((0, 0, top - 0.015), (L, D, 0.03), "Carbon")                          # shelf
        for x in (-0.92, -0.46, 0.0, 0.46, 0.92):
            b.box((x, 0, top + 0.03), (0.03, D - 0.06, 0.06), "Steel")                # slot dividers
        for sy in (1, -1):
            b.box((0, sy * 0.13, top + 0.012), (L - 0.06, 0.03, 0.024), "Grey")       # cradle rails
    b.box((0, 0, H - 0.02), (L, D, 0.04), "Steel")                                 # top frame
    for sx in (1, -1):
        b.plate_x(sx * (L / 2 + 0.006), 0.012,
                  [(-D / 2, 0.08), (D / 2, 0.08), (D / 2, H - 0.04), (-D / 2, H - 0.04)], "Blue")  # end panels
        b.plate_x(sx * (L / 2 + 0.014), 0.006,
                  [(-D / 2, 0.80), (D / 2, 0.86), (D / 2, 0.96), (-D / 2, 0.90)], "White")      # stripe
    return b



COMPOUNDS = (("Soft", "Red"), ("Medium", "Yellow"), ("Hard", "White"), ("Inter", "Green"), ("Wet", "WetBlue"))
STACK_HEIGHT = 4                       # tyres per stack
BAY_W = 1.65


def stored_tyre(b, center, W, band):
    """Simplified tyre lying flat (static storage, no hub detail). center = bottom centre."""
    h = 2 * W
    prof = [(0.20, 0.03, "Silver"), (0.20, h - 0.03, "Silver"), (0.236, h - 0.01, "Rubber"),
            (0.262, h, band), (0.288, h, "Rubber"), (0.34, h - 0.005, "Rubber"),
            (0.36, h - 0.06, "Rubber"), (0.36, 0.06, "Rubber"), (0.34, 0.005, "Rubber"),
            (0.288, 0.0, band), (0.262, 0.0, "Rubber"), (0.236, 0.01, "Silver"), (0.20, 0.03, "Silver")]
    b.lathe_z(center, prof, 10, caps=(None, None))


def build_tire_wall():
    """Garage tyre storage. Origin = floor, centre of the wall front. Wall at +Y (back), bays open to -Y."""
    b = MeshBuilder("TireWall")
    n = len(COMPOUNDS)
    total = n * BAY_W
    back_y, depth = 0.55, 1.0
    b.box((0, back_y + 0.03, 1.3), (total + 0.1, 0.06, 2.6), "Blue")                        # back panel
    b.box((0, back_y + 0.005, 2.05), (total + 0.1, 0.012, 0.08), "White")                     # stripe
    b.box((0, back_y - depth / 2 + 0.03, 0.01), (total + 0.1, depth, 0.02), "Grey")          # floor mat
    grabs = {}
    for i, (comp, col) in enumerate(COMPOUNDS):
        cx = (i - (n - 1) / 2) * BAY_W
        # Sign above the bay: dark board + compound-colour panel + colour strip on the floor
        b.box((cx, back_y - 0.01, 2.32), (BAY_W - 0.25, 0.04, 0.42), "Carbon")
        b.box((cx, back_y - 0.035, 2.32), (BAY_W - 0.45, 0.012, 0.26), col)
        b.box((cx, back_y - depth + 0.08, 0.025), (BAY_W - 0.2, 0.08, 0.012), col)
        for side, W, tag in ((-1, FRONT_W, "Front"), (1, REAR_W, "Rear")):
            sx, sy = cx + side * 0.40, 0.0
            z = 0.02
            for _ in range(STACK_HEIGHT):
                stored_tyre(b, (sx, sy, z), W, col)
                z += 2 * W
            grabs[f"Grab_{comp}_{tag}"] = (sx, sy, z + WHEEL_R * 0.0)
    for k in range(n + 1):                                                                      # dividers
        x = (k - n / 2) * BAY_W
        b.box((x, back_y - depth / 2 + 0.05, 1.0), (0.05, depth - 0.1, 2.0), "Steel")
    return b, grabs


def build_used_tire_cart():
    """Low bin cart for removed wheels (wheels stand upright, axle along X).
    Origin = floor centre. Handle on the -X end."""
    b = MeshBuilder("UsedTireCart")
    L, D, bed, wall = 1.95, 0.90, 0.16, 0.32
    b.box((0, 0, bed - 0.02), (L, D, 0.04), "Steel")                                  # bed
    for sy in (1, -1):
        b.box((0, sy * (D / 2 - 0.015), bed + wall / 2), (L, 0.03, wall), "Blue")     # long walls
        b.box((0, sy * (D / 2 + 0.006), bed + wall * 0.65), (L, 0.012, 0.06), "White")
    for sx in (1, -1):
        b.box((sx * (L / 2 - 0.015), 0, bed + wall / 2), (0.03, D, wall), "Blue")      # end walls
    for x in (-0.46, 0.0, 0.46):
        b.box((x, 0, bed + 0.04), (0.03, D - 0.06, 0.08), "Steel")                     # slot dividers
    for sx in (1, -1):
        for sy in (1, -1):
            b.lathe_x((sx * (L / 2 - 0.12), sy * (D / 2 - 0.12), 0.06),
                      [(-0.02, 0.06, "Rubber"), (0.02, 0.06, "Rubber")], 8)             # casters
    hx = -L / 2 - 0.25
    for sy in (1, -1):
        b.tube([(-L / 2 + 0.02, sy * 0.30, bed + wall - 0.02), (hx, sy * 0.30, 0.95)], 0.016, "Steel", 6)
    b.tube([(hx, -0.32, 0.95), (hx, 0.32, 0.95)], 0.019, "Rubber", 6)                 # push bar
    return b, hx

LAMPS = {"Lamp_Red_L": (-0.12, 2.44), "Lamp_Red_R": (0.12, 2.44),
         "Lamp_Green_L": (-0.12, 2.27), "Lamp_Green_R": (0.12, 2.27)}


def build_release_light():
    """Overhead pit traffic light. Origin = floor point under the lamps.
    Lamps face +Y and -Y (Unity -Z / +Z): the driver and the crew both see them."""
    b = MeshBuilder("ReleaseLight")
    px = 1.55
    b.box((px, 0, 0.015), (0.40, 0.40, 0.03), "Steel")                              # base plate
    b.box((px, 0, 1.31), (0.09, 0.09, 2.56), "Steel")                               # post
    b.box((px / 2 - 0.05, 0, 2.62), (px + 0.4, 0.07, 0.07), "Steel")                 # overhead arm
    b.box((0, 0, 2.53), (0.04, 0.04, 0.12), "Steel")                                 # hanger
    b.box((0, 0, 2.355), (0.46, 0.11, 0.33), "Carbon")                               # housing
    b.box((0, 0, 2.355), (0.48, 0.10, 0.35), "Blue")                                 # frame lip
    for z in (2.44, 2.27):
        for sy in (1, -1):
            b.box((0, sy * 0.075, z + 0.065), (0.40, 0.05, 0.012), "Carbon")          # visors
    lamps = {}
    for name, (x, z) in LAMPS.items():
        m = MeshBuilder(name, origin=(x, 0, z))
        for sy in (1, -1):
            m.lathe_y((x, 0, z), [(sy * 0.050, 0.052, "Lamp"), (sy * 0.062, 0.052, "Lamp")], 12,
                      caps=("Lamp", "Lamp"))
        lamps[name] = m
    return b, lamps

# =============================================================================
# EXPORT
# =============================================================================
def add_empty(name, loc, rot_z_deg, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.25
    e.location = loc
    e.rotation_euler = (0, 0, math.radians(rot_z_deg))
    bpy.context.scene.collection.objects.link(e)
    e.parent = parent
    return e


def add_child_empty(name, world_loc, parent, rot_z_deg=0):
    """Empty at a world position, parented to an unrotated parent."""
    return add_empty(name, Vector(world_loc) - parent.location, rot_z_deg, parent)


def parent_keep(child, parent):
    """Parent an object to an unrotated parent without moving it."""
    world = child.location.copy()
    child.parent = parent
    child.location = world - parent.location


def export_fbx(objects, filename, recenter=None, out_dir=None):
    """Export objects (plus their children) as one FBX, Unity-friendly axes/scale.
    recenter: temporarily move this object to the world origin for export."""
    saved = None
    if recenter is not None:
        saved = recenter.location.copy()
        recenter.location = (0, 0, 0)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
        for ch in ob.children_recursive:
            ch.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=str((out_dir or OUT_DIR) / filename),
        use_selection=True,
        object_types={'MESH', 'EMPTY'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',   # Unity scale 1 = 1 m
        axis_forward='-Z', axis_up='Y',
        bake_space_transform=True,             # no -90 deg X rotation in Unity
        use_mesh_modifiers=True,
        mesh_smooth_type='OFF',                # normals exported as-is (sharp creases kept)
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='STRIP')                     # texture referenced by file name only
    if saved is not None:
        recenter.location = saved
    print(f"[F1] exported {filename}")


# =============================================================================
# MAIN
# =============================================================================
def main():
    for d in (OUT_DIR, PROPS_DIR, SRC_DIR):
        d.mkdir(parents=True, exist_ok=True)
    clear_scene()
    _TMP_MATS.clear()

    palette_mat = make_palette_material(make_palette_image())
    special = {"Band": make_band_material(), "Lamp": make_lamp_material(), "Team": make_team_material()}

    def fin(builder, bevel):
        return finalize(builder.build(), bevel, palette_mat, special)

    # --- Chassis with attach points ---------------------------------------
    chassis = fin(build_chassis(), BEVEL_BODY)
    helmet = fin(build_helmet(), 0.0)
    helmet.parent = chassis
    hubs = {
        "Hub_FL": ((FRONT_TRACK, FRONT_AXLE_Y, WHEEL_R), 0),     # +X = car's left
        "Hub_FR": ((-FRONT_TRACK, FRONT_AXLE_Y, WHEEL_R), 180),  # right side: wheel turned around
        "Hub_RL": ((REAR_TRACK, REAR_AXLE_Y, WHEEL_R), 0),
        "Hub_RR": ((-REAR_TRACK, REAR_AXLE_Y, WHEEL_R), 180),
    }
    for name, (loc, rz) in hubs.items():
        add_empty(name, loc, rz, chassis)
    add_empty("Mount_FrontWing", MOUNT_FW, 0, chassis)
    add_empty("Mount_RearWing", MOUNT_RW, 0, chassis)
    add_empty("JackPoint_Front", JACK_FRONT_POINT, 0, chassis)   # front jack cradle goes here
    add_empty("JackPoint_Rear", JACK_REAR_POINT, 0, chassis)

    # --- Swappable car parts ------------------------------------------------
    wheel_f = fin(build_wheel("F1_Wheel_Front", FRONT_W), 0.0)
    wheel_r = fin(build_wheel("F1_Wheel_Rear", REAR_W), 0.0)
    wheel_fg = fin(build_wheel_grooved("F1_Wheel_Front_Grooved", FRONT_W), 0.0)
    wheel_rg = fin(build_wheel_grooved("F1_Wheel_Rear_Grooved", REAR_W), 0.0)
    for wh, W in ((wheel_f, FRONT_W), (wheel_r, REAR_W), (wheel_fg, FRONT_W), (wheel_rg, REAR_W)):
        nut = fin(build_nut(W), 0.0)
        nut.name = "Nut_" + wh.name           # renamed to plain "Nut" just for its wheel's export
        nut.parent = wh                     # wheels are at the origin here, so no offset needed
    fw_high = fin(build_front_wing("F1_FrontWing_High", FW_HIGH), BEVEL_WINGS)
    fw_low = fin(build_front_wing("F1_FrontWing_Low", FW_LOW), BEVEL_WINGS)
    fw_dmg = fin(build_front_wing("F1_FrontWing_Damaged", FW_HIGH, damaged=True), BEVEL_WINGS)
    rw_high = fin(build_rear_wing("F1_RearWing_High", (2.12, 0.80, 0.31, 9), (2.40, 0.895, 0.20, 38)),
                  BEVEL_WINGS)
    car_lod = fin(build_car_lod(), 0.0)
    rw_low = fin(build_rear_wing("F1_RearWing_Low", (2.14, 0.82, 0.26, 4), (2.37, 0.865, 0.13, 14)),
                 BEVEL_WINGS)

    # --- Pit props --------------------------------------------------------------
    gun = fin(build_wheel_gun(), 0.004)
    parent_keep(fin(build_gun_status_light(), 0.0), gun)
    add_empty("Attach_FrontGrip", (0, -0.05, 0.0), 0, gun)        # second-hand grab point
    add_empty("Nozzle_Tip", (0, -0.20, 0.11), 0, gun)             # touches the wheel nut

    jacks = {}
    for nm, contact, pivot, handle, wx, wr, sw, lx in (
            ("FrontJack", JACK_FRONT_POINT, Vector((0, -3.20, 0.11)), Vector((0, -4.45, 0.92)),
             0.17, 0.07, 0.20, 0.10),
            ("RearJack", JACK_REAR_POINT, Vector((0, 2.70, 0.10)), Vector((0, 3.75, 0.85)),
             0.15, 0.06, 0.14, 0.10)):
        b, a = build_jack(nm, contact, pivot, handle, wx, wr, sw, lx)
        root, arm = fin(b, 0.004), fin(a, 0.004)
        arm.name = "Arm"
        parent_keep(arm, root)
        add_empty("Handle_Grip", handle - pivot, 0, arm)           # where the hands go
        add_empty("Cradle", contact - pivot, 0, arm)               # moves up with the arm
        jacks[nm] = root

    rack = fin(build_tire_rack(), 0.004)
    for row, top in zip(("Bottom", "Top"), SHELF_TOPS):
        for i, x in enumerate(SLOT_X):
            add_empty(f"Slot_{row}_{i}", (x, 0, top + WHEEL_R + 0.005), 0, rack)

    wall_b, grabs = build_tire_wall()
    tire_wall = fin(wall_b, 0.0)            # no bevel: 40 stored tyres would double the triangles
    for nm, loc in grabs.items():
        add_empty(nm, loc, 0, tire_wall)
    cart_b, hx = build_used_tire_cart()
    cart = fin(cart_b, 0.004)
    for i, x in enumerate((-0.69, -0.23, 0.23, 0.69)):
        add_empty(f"UsedSlot_{i}", (x, 0, 0.16 + WHEEL_R + 0.005), 0, cart)
    add_empty("Handle_Grip", (hx, 0, 0.95), 0, cart)

    light_b, lamp_bs = build_release_light()
    light = fin(light_b, 0.004)
    for lb in lamp_bs.values():
        parent_keep(fin(lb, 0.0), light)

    # --- Export (Unity) ---------------------------------------------------------
    export_fbx([chassis], "F1_Chassis.fbx")
    for ob, fn in ((wheel_f, "F1_Wheel_Front"), (wheel_r, "F1_Wheel_Rear"),
                   (wheel_fg, "F1_Wheel_Front_Grooved"), (wheel_rg, "F1_Wheel_Rear_Grooved")):
        nut = next(c for c in ob.children if c.name.startswith("Nut_"))
        nut.name = "Nut"                     # Unity sees "Nut" in every wheel FBX
        export_fbx([ob], fn + ".fbx")
        nut.name = "Nut_" + ob.name
    for ob in (fw_high, fw_low, fw_dmg, rw_high, rw_low):
        export_fbx([ob], ob.name + ".fbx", recenter=ob)
    export_fbx([car_lod], "F1_Car_LOD.fbx")
    car_lod.location = (-6.0, 0.0, 0.0)
    export_fbx([gun], "WheelGun.fbx", out_dir=PROPS_DIR)
    for nm, root in jacks.items():
        export_fbx([root], nm + ".fbx", recenter=root, out_dir=PROPS_DIR)
    export_fbx([rack], "TireRack.fbx", out_dir=PROPS_DIR)
    export_fbx([light], "ReleaseLight.fbx", out_dir=PROPS_DIR)
    export_fbx([tire_wall], "TireWall.fbx", out_dir=PROPS_DIR)
    export_fbx([cart], "UsedTireCart.fbx", out_dir=PROPS_DIR)

    # --- Preview layout in the .blend -------------------------------------------
    for name, (loc, rz) in hubs.items():
        src = wheel_f if "F" in name[-2] else wheel_r
        w = src.copy()                       # linked copy shares the mesh
        w.name = "Preview_" + name.replace("Hub_", "Wheel_")
        w.location = loc
        w.rotation_euler = (0, 0, math.radians(rz))
        bpy.context.scene.collection.objects.link(w)
    for ob, loc in ((wheel_f, (3.0, -1.2, WHEEL_R)), (wheel_r, (3.0, -0.2, WHEEL_R)),
                    (wheel_fg, (3.0, 0.8, WHEEL_R)), (wheel_rg, (3.0, 1.8, WHEEL_R)),
                    (gun, (2.2, -3.2, 0.6)), (rack, (-3.2, 0.0, 0.0)), (light, (0.0, -6.0, 0.0)),
                    (tire_wall, (-1.0, 6.5, 0.0)), (cart, (-3.4, 3.0, 0.0))):
        ob.location = loc
    rack.rotation_euler = (0, 0, math.radians(90))
    fw_low.location = MOUNT_FW + Vector((3.2, 3.3, 0))
    fw_dmg.location = Vector((5.6, -1.0, 0.20))
    rw_low.location = MOUNT_RW + Vector((3.2, -1.8, 0))

    car_tris = (len(chassis.data.polygons) + len(helmet.data.polygons) +
                2 * len(wheel_f.data.polygons) + 2 * len(wheel_r.data.polygons) +
                len(fw_high.data.polygons) + len(rw_high.data.polygons))
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC_DIR / "F1Car.blend"), copy=True)
    print(f"[F1] assembled car: {car_tris} triangles")
    for ob in (car_lod, wheel_fg, wheel_rg, fw_dmg, gun, rack, light, tire_wall, cart):
        n = len(ob.data.polygons) + sum(len(c.data.polygons) for c in ob.children_recursive if c.type == 'MESH')
        print(f"[F1]   {ob.name}: {n} triangles")
    for nm, root in jacks.items():
        n = len(root.data.polygons) + sum(len(c.data.polygons) for c in root.children if c.type == 'MESH')
        print(f"[F1]   {nm}: {n} triangles")
    print(f"[F1] done -> {OUT_DIR}  and  {PROPS_DIR}")


if __name__ == "__main__":
    main()
