"""
build_props.py  -  Pit Stop VR (CSCI 379)
=========================================
Extra garage, pit-lane and track props. Same method and the SAME palette layout as build_environment.py
(material ENV_Palette -> use the existing Assets/Models/Environment/ENV_Palette.png; this script does not
write a palette file). Exports to <Unity project>/Assets/Models/Environment/Props/.
Built in Unity coordinates through U(): what is written here is what Unity sees (metres).

HOW TO RUN   Blender > Scripting > Text > Open... > this file > Run Script.  Re-running overwrites.

MATERIALS    ENV_Palette (shared), ENV_Team (team colour), ENV_Glow (light strips),
             ENV_Lamp (switchable lamps: start lights; swap for a lit material in Unity).

PIECES (origin, facing)
  Garage
    AirBoom.fbx          overhead air-line gantry for OUR box. Origin = floor under the garage opening centre
                         (place at (0, 0, -4), like Garage). Beams reach out over the car at x = +-1.75.
                         Empties HoseAnchor_FL/FR/RL/RR = free ends of the four hanging air lines.
    ToolChest.fbx        roller cabinet. Origin = floor centre, drawers face +Z.
    TelemetryDesk.fbx    engineers' desk, 3 monitors, 2 stools. Origin = floor centre, sitters on the +Z side.
    NoseRack.fbx         rack with two spare nose cones. Origin = floor centre, front = +Z.
    TyreBlanketCart.fbx  trolley with a set of four tyres in heating blankets. Origin = floor centre.
    HelmetShelf.fbx      wall shelf with 3 helmets + tool board. Origin = floor at the wall, sticks out toward +Z.
  Pit lane / track
    StartGantry.fbx      start-light gantry spanning the track. Origin = floor at the pit-wall-side post;
                         spans 14.5 m toward +Z. Lights face -X (toward cars coming along +X).
                         Children StartLight_1..5 (ENV_Lamp), 1 = nearest the pit wall.
    SpeedLimitSign.fbx   "80" pit-lane limit sign on a pole. Origin = pole base, faces -X.
    PitEntrySign.fbx     "PIT" + arrow board on two poles. Origin = centre between the poles, faces -X.
    TyreBarrier_4m.fbx   4 m of stacked-tyre barrier with a conveyor belt face. Origin = floor centre, track side = -Z.
    MarshalPost.fbx      marshal stand with a marshal. Child Flag (origin = hand). Faces the track (-Z).
    CameraTower.fbx      scaffold TV tower with camera + operator. Origin = floor centre, camera looks toward -Z.
    CrowdFlag_A/B/C.fbx  flags on poles for the grandstand. Origin = pole base, cloth along +X.
  Buildings and backdrop
    PitBuildingUpper_A/B.fbx   upper floor, balcony and roof terrace with guests, for the top of each 12 m garage
                         module. Same origin as Garage: place at (x, 0, -4). ENV_Team = balcony banner colour.
    Bridge.fbx           footbridge across lane and track. Origin = floor at the pit building face (x, 0, -4),
                         spans 31.5 m toward +Z, deck 4 m wide. Empties Label_PosX / Label_NegX on the banners.
    Backdrop_Hills.fbx   scenery ring (tree line r 205-235 m, hills to r 540 m). Place at the world origin.
                         Materials ENV_Trees / ENV_HillNear / ENV_HillFar: unlit or simple lit, no shadows,
                         not lightmapped. Camera far clip must reach 600 m.
    TreeCluster.fbx      six trees. Origin = ground centre.
    Skyline.fbx          distant buildings + control tower, about 120 m wide; windows face -Z.
  People (static, facing +Z, origin = floor under the feet / under the stool)
    Crew_Stand / Crew_ArmsCrossed / Crew_HandsOnHips / Crew_Kneel.fbx   helmeted pit crew, suit = ENV_Team.
    Engineer_Seated.fbx  sits on a 0.86 m stool (timing stand, telemetry desk). Engineer_Stand.fbx, Marshal_Stand.fbx.
  Track dressing
    FloodlightTower.fbx  26 m mast, lamps (ENV_Glow) face -Z.
    SponsorBoard_6m.fbx  trackside board, face toward -Z, empty Label for a name (text added in Unity).
    Podium.fbx           steps 1/2/3 + backdrop. Numbers face -X. Empties Stand_P1/P2/P3 (top of each step), Label.
    Trophy.fbx           winner's cup, 0.45 m. Origin = base centre.
"""

import bpy
import bmesh
import math
import os
import random
from pathlib import Path
from mathutils import Vector

UNITY_PROJECT = Path(os.environ.get(
    "F1_UNITY_PROJECT",
    r"C:\Users\tyler\Documents\Unity_Projects\VRPersonalProject_TylerSeitz"))
if UNITY_PROJECT.exists():
    OUT_DIR = UNITY_PROJECT / "Assets" / "Models" / "Environment" / "Props"
    SRC_DIR = UNITY_PROJECT / "ArtSource"
else:
    OUT_DIR = Path.home() / "Desktop" / "EnvironmentProps_Export"
    SRC_DIR = OUT_DIR / "_source"
    print(f"[ENV] Unity project not found at {UNITY_PROJECT}; exporting to {OUT_DIR}")

PALETTE = [
    ("Concrete",   "B9BCC0"), ("ConcreteDk", "8C9096"), ("Floor",   "D3D6DA"), ("WallPanel", "E6E8EB"),
    ("Steel",      "6B7380"), ("Dark",       "1C1F24"), ("White",   "F4F5F7"), ("Blue",      "1648D0"),
    ("Screen",     "0E1116"), ("Safety",     "F2C230"), ("Red",     "D8312A"), ("SeatGrey",  "4A505A"),
    ("Skin1",      "E3B48E"), ("Skin2",      "B07B52"), ("Skin3",     "6E4A32"), ("Orange",  "EE7F22"),
    ("Green",      "3BA55C"), ("Cyan",       "2BB3C8"), ("Purple",  "7A4FC2"), ("Pink",      "E2669E"),
    ("Navy",       "22346B"), ("Khaki",      "B9A477"), ("Team",    "1648D0"), ("Glow",      "FFFFFF"),
    ("Lamp",       "2A2D33"),            # extra cell: switchable lamps (own material ENV_Lamp)
    # Past the 25 cells: backdrop colours. Each is its own flat material, so it needs no palette cell.
    ("HillFar",    "8FA6B2"), ("HillNear",   "6C8F74"), ("Trees",   "355E3B"),
]
SPECIAL = ("Team", "Glow", "Lamp", "HillFar", "HillNear", "Trees")
CELLS, CELL_PX = 5, 32                  # 5x5 grid of 32px cells -> 160x160 PNG
COLOR_ORDER = [n for n, _ in PALETTE]
SHARP_ANGLE = math.radians(32)
SHIRTS = ["Red", "Blue", "White", "Orange", "Green", "Cyan", "Purple", "Pink", "Navy", "Safety", "Dark", "Khaki"]
SKINS = ["Skin1", "Skin2", "Skin3"]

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
    img = bpy.data.images.new("ENV_Palette", size, size, alpha=False)
    px = [0.0] * (size * size * 4)
    for i, (_, hx) in enumerate(PALETTE):
        if i >= CELLS * CELLS:
            break                                   # special-material colours have no cell
        r, g, b = hex_to_rgb(hx)
        c0, r0 = (i % CELLS) * CELL_PX, (i // CELLS) * CELL_PX
        for y in range(r0, r0 + CELL_PX):
            for x in range(c0, c0 + CELL_PX):
                k = (y * size + x) * 4
                px[k:k + 4] = [r, g, b, 1.0]
    img.pixels[:] = px
    img.pack()          # same cells as Assets/Models/Environment/ENV_Palette.png: that file is the one Unity uses
    return img


def principled(mat):
    """Return the Principled BSDF node of a node-based material."""
    try:
        mat.use_nodes = True          # deprecated (always on) in Blender 5, harmless
    except Exception:
        pass
    return mat.node_tree.nodes.get("Principled BSDF")


def make_palette_material(img):
    mat = bpy.data.materials.new("ENV_Palette")
    bsdf = principled(mat)
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = 'Closest'     # crisp colour cells
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45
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



def make_flat_material(name, hexcol, rough=0.5):
    mat = bpy.data.materials.new(name)
    bsdf = principled(mat)
    r, g, b = (srgb_to_linear(c) for c in hex_to_rgb(hexcol))
    bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    return mat


# =============================================================================
# UNITY-SPACE HELPERS
# =============================================================================
def U(p):
    """Unity (x, y, z) -> Blender coordinates."""
    return (-p[0], -p[2], p[1])


def ubox(b, x0, x1, y0, y1, z0, z1, col):
    """Axis-aligned box from Unity min/max extents."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    b.box(U(c), (abs(x1 - x0), abs(z1 - z0), abs(y1 - y0)), col)


def uquad_loft(b, loops_u, col, caps=None):
    b.loft([[U(p) for p in loop] for loop in loops_u], col, caps)


def ucyl_y(b, x, z, y0, y1, r, col, sides=8):
    """Vertical cylinder (Unity Y axis)."""
    b.lathe_z(U((x, 0, z)), [(r, y0, col), (r, y1, col)], sides, caps=(col, col))


def ucyl_x(b, y, z, x0, x1, r, col, sides=10):
    """Cylinder along Unity X (Blender -X)."""
    b.lathe_x(U((0, y, z)), [(-x1, r, col), (-x0, r, col)], sides, caps=(col, col))


def add_empty_u(name, loc_u, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.3
    e.location = U(loc_u)
    bpy.context.scene.collection.objects.link(e)
    e.parent = parent
    return e




# =============================================================================
# EXTRA HELPERS
# =============================================================================
def utube(b, pts_u, r, col, sides=6):
    b.tube([U(p) for p in pts_u], r, col, sides)


def ulathe_y(b, x, z, profile, sides=12):
    """Revolve around a vertical axis at (x, z). profile = [(radius, y, colour_to_next)]."""
    b.lathe_z(U((x, 0, z)), profile, sides, caps=(profile[0][2], profile[-2][2]))


def ulathe_x(b, y, z, profile, sides=12):
    """Revolve around an axis along Unity X at (y, z). profile = [(x, radius, colour_to_next)], x increasing."""
    prof = [(-x, r, c) for x, r, c in reversed(profile)]
    cols = [c for _, _, c in profile]
    prof = [(x, r, cols[len(cols) - 2 - k] if k < len(cols) - 1 else cols[0]) for k, (x, r, _) in enumerate(prof)]
    b.lathe_x(U((0, y, z)), prof, sides, caps=(prof[0][2], prof[-2][2]))


def helmet(b, x, y, z, shell, r=0.13):
    """Crash helmet resting at (x, y, z) = bottom centre, visor toward +Z."""
    prof = [(r * 0.72, 0.0, shell), (r * 0.98, r * 0.45, shell), (r, r * 0.95, shell),
            (r * 0.86, r * 1.5, shell), (r * 0.5, r * 1.88, shell), (r * 0.12, r * 2.0, shell)]
    b.lathe_z(U((x, y, z)), prof, 10, caps=("Dark", shell))
    ubox(b, x - r * 0.72, x + r * 0.72, y + r * 0.85, y + r * 1.35, z + r * 0.62, z + r * 1.0, "Screen")


def standing_person(b, x, z, suit, y0=0.0, hat=None, face=-1):
    """Simple standing figure at (x, y0, z). face = -1 looks toward -Z, +1 toward +Z."""
    ubox(b, x - 0.17, x - 0.02, y0, y0 + 0.82, z - 0.09, z + 0.09, suit)
    ubox(b, x + 0.02, x + 0.17, y0, y0 + 0.82, z - 0.09, z + 0.09, suit)
    ubox(b, x - 0.21, x + 0.21, y0 + 0.82, y0 + 1.42, z - 0.12, z + 0.12, suit)
    ubox(b, x - 0.29, x - 0.21, y0 + 0.86, y0 + 1.40, z - 0.07, z + 0.07, suit)
    ubox(b, x + 0.21, x + 0.29, y0 + 0.86, y0 + 1.40, z - 0.07, z + 0.07, suit)
    ubox(b, x - 0.10, x + 0.10, y0 + 1.46, y0 + 1.70, z - 0.10, z + 0.10, "Skin2")
    if hat:
        ubox(b, x - 0.115, x + 0.115, y0 + 1.63, y0 + 1.74, z - 0.115, z + 0.115, hat)
        ubox(b, x - 0.115, x + 0.115, y0 + 1.63, y0 + 1.66, z + face * 0.115, z + face * 0.2, hat)   # peak


SEG = {"0": "abcdef", "8": "abcdefg", "P": "abefg", "I": "bc", "T": None, "1": "bc", "2": "abged", "3": "abgcd"}


def seg_digit(b, ch, zc, yc, x, w=0.13, h=0.26, t=0.036, col="Dark", d=0.012):
    """7-segment style character on a sign facing -X. zc/yc = centre. Reads correctly from the -X side
    (the viewer's right is -Z), so segment 'left' is +Z."""
    x0, x1 = x - d, x
    L, R = zc + w / 2, zc - w / 2            # viewer's left / right
    if ch == "T":
        ubox(b, x0, x1, yc + h / 2 - t, yc + h / 2, R, L, col)
        ubox(b, x0, x1, yc - h / 2, yc + h / 2, zc - t / 2, zc + t / 2, col)
        return
    segs = {"a": (yc + h / 2 - t, yc + h / 2, R, L), "g": (yc - t / 2, yc + t / 2, R, L),
            "d": (yc - h / 2, yc - h / 2 + t, R, L),
            "f": (yc, yc + h / 2, L - t, L), "e": (yc - h / 2, yc, L - t, L),
            "b": (yc, yc + h / 2, R, R + t), "c": (yc - h / 2, yc, R, R + t)}
    for k in SEG[ch]:
        y0, y1, z0, z1 = segs[k]
        ubox(b, x0, x1, y0, y1, z0, z1, col)


# =============================================================================
# GARAGE PROPS
# =============================================================================
BOOM_X, BOOM_Y = 1.75, 3.30


def build_air_boom():
    b = MeshBuilder("AirBoom")
    anchors = {}
    for s, side in ((1, "F"), (-1, "R")):                     # +X = nose end of our car (front wheels)
        x = s * BOOM_X
        ubox(b, x - 0.2, x + 0.2, 3.70, 4.30, 0.25, 0.31, "Steel")               # wall plate on the fascia
        ubox(b, x - 0.06, x + 0.06, BOOM_Y, BOOM_Y + 0.14, 0.25, 5.15, "Steel")  # beam
        ubox(b, x - 0.075, x + 0.075, BOOM_Y + 0.14, BOOM_Y + 0.17, 0.6, 5.15, "Team")
        ubox(b, x - 0.035, x + 0.035, BOOM_Y - 0.02, BOOM_Y, 2.4, 5.0, "Glow")   # light strip over the box
        utube(b, [(x, 4.25, 0.31), (x, BOOM_Y + 0.14, 3.2)], 0.022, "Steel", 6)  # tie rods
        utube(b, [(x, 4.05, 0.31), (x, BOOM_Y + 0.14, 1.6)], 0.018, "Steel", 6)
        for z, lr in ((3.2, "R"), (4.8, "L")):                # garage-side wheel = car's right, lane side = left
            ubox(b, x - 0.09, x + 0.09, BOOM_Y - 0.12, BOOM_Y, z - 0.09, z + 0.09, "Dark")     # reel housing
            pts, y, k = [], BOOM_Y - 0.12, 0
            while y > 2.42:                                    # coiled hose
                a = k * 1.6
                pts.append((x + 0.045 * math.cos(a), y, z + 0.045 * math.sin(a)))
                y -= 0.05
                k += 1
            pts.append((x, y, z))
            utube(b, pts, 0.011, "Safety", 5)
            ulathe_y(b, x, z, [(0.02, y - 0.07, "Steel"), (0.02, y, "Steel"), (0.012, y, "Steel")], 8)
            anchors[f"HoseAnchor_{side}{lr}"] = (x, y - 0.07, z)
    for z in (2.0, 5.05):
        ubox(b, -BOOM_X, BOOM_X, BOOM_Y + 0.02, BOOM_Y + 0.12, z - 0.05, z + 0.05, "Steel")   # cross beams
    ubox(b, -0.9, 0.9, BOOM_Y - 0.01, BOOM_Y + 0.02, 4.99, 5.11, "Glow")
    return b, anchors


def build_tool_chest():
    b = MeshBuilder("ToolChest")
    W, D, H = 1.1, 0.5, 0.92
    ubox(b, -W / 2, W / 2, 0.12, H, -D / 2, D / 2, "Team")
    ubox(b, -W / 2 - 0.02, W / 2 + 0.02, H, H + 0.035, -D / 2 - 0.02, D / 2 + 0.02, "Dark")     # worktop
    hs = [0.10, 0.10, 0.14, 0.18, 0.22]
    y = H - 0.03
    for h in hs:
        ubox(b, -W / 2 + 0.03, W / 2 - 0.03, y - h, y - 0.012, D / 2, D / 2 + 0.012, "Dark")    # drawer front
        ubox(b, -W / 2 + 0.10, W / 2 - 0.10, y - 0.04, y - 0.025, D / 2 + 0.012, D / 2 + 0.03, "Steel")  # handle
        y -= h
    for sx in (1, -1):
        for sz in (1, -1):
            ulathe_x(b, 0.06, sz * (D / 2 - 0.08), [(sx * (W / 2 - 0.1) - 0.02, 0.06, "Dark"),
                                                    (sx * (W / 2 - 0.1) + 0.02, 0.06, "Dark")], 8)
    ubox(b, -0.3, -0.05, H + 0.035, H + 0.12, -0.12, 0.1, "Red")             # toolbox on top
    ubox(b, -0.22, -0.13, H + 0.12, H + 0.15, -0.03, 0.01, "Dark")
    ubox(b, 0.1, 0.4, H + 0.035, H + 0.06, -0.1, 0.12, "Steel")              # tray
    return b


def build_telemetry_desk():
    b = MeshBuilder("TelemetryDesk")
    W, D, H = 2.0, 0.7, 0.76
    ubox(b, -W / 2, W / 2, H - 0.04, H, -D / 2, D / 2, "Dark")
    for sx in (1, -1):
        ubox(b, sx * (W / 2 - 0.04) - 0.03, sx * (W / 2 - 0.04) + 0.03, 0, H - 0.04, -D / 2 + 0.04, D / 2 - 0.04, "Steel")
    ubox(b, -W / 2, W / 2, 0.25, H + 0.42, -D / 2 - 0.02, -D / 2, "Team")       # back panel
    ubox(b, -W / 2, W / 2, H + 0.42, H + 0.46, -D / 2 - 0.04, -D / 2 + 0.02, "White")
    for x in (-0.64, 0.0, 0.64):
        ubox(b, x - 0.03, x + 0.03, H, H + 0.12, -0.2, -0.16, "Dark")           # monitor stand
        ubox(b, x - 0.29, x + 0.29, H + 0.10, H + 0.46, -0.2, -0.165, "Dark")
        ubox(b, x - 0.27, x + 0.27, H + 0.12, H + 0.44, -0.165, -0.16, "Screen")
        ubox(b, x - 0.2, x + 0.2, H, H + 0.015, 0.02, 0.17, "Steel")            # keyboard
    ubox(b, 0.72, 0.95, H, H + 0.02, 0.1, 0.28, "Steel")                        # laptop
    ubox(b, 0.72, 0.95, H + 0.02, H + 0.17, 0.06, 0.075, "Screen")
    ubox(b, -0.93, -0.80, H, H + 0.11, 0.12, 0.25, "Team")                      # radio box
    for x in (-0.45, 0.45):
        ulathe_y(b, x, 0.62, [(0.22, 0.0, "Steel"), (0.22, 0.03, "Steel"), (0.03, 0.03, "Steel"),
                              (0.03, 0.52, "Dark"), (0.19, 0.52, "Team"), (0.19, 0.58, "Team")], 10)
    return b


def nose_cone(b, x0, y, z, flip=1):
    """Spare nose cone lying along X: tip at x0, 1.15 m long, centred on (y, z)."""
    st = [(0.0, .05, .04), (0.22, .075, .08), (0.62, .10, .135), (1.15, .14, .19)]
    loops = []
    for dx, w, h in st:
        x = x0 + flip * dx
        loops.append([(x, y - h * 0.6, z + w * 0.8), (x, y + h * 0.5, z + w), (x, y + h, z + w * 0.5),
                      (x, y + h, z - w * 0.5), (x, y + h * 0.5, z - w), (x, y - h * 0.6, z - w * 0.8)])
    uquad_loft(b, loops, lambda i, j: "White" if j == 2 else ("Dark" if j == 5 else "Blue"), caps=("Blue", "Dark"))


def build_nose_rack():
    b = MeshBuilder("NoseRack")
    W, D = 1.5, 0.5
    for sx in (1, -1):
        ubox(b, sx * (W / 2) - 0.025, sx * (W / 2) + 0.025, 0, 1.45, -0.025, 0.025, "Steel")
        ubox(b, sx * (W / 2) - 0.025, sx * (W / 2) + 0.025, 0, 0.05, -D / 2, D / 2, "Steel")
        for y in (0.55, 1.10):
            ubox(b, sx * (W / 2 - 0.2) - 0.02, sx * (W / 2 - 0.2) + 0.02, y - 0.04, y, -0.02, 0.26, "Steel")   # arms
            ubox(b, sx * (W / 2 - 0.2) - 0.03, sx * (W / 2 - 0.2) + 0.03, y, y + 0.02, 0.0, 0.26, "Dark")       # pads
    for y in (0.53, 1.08, 1.42):
        ubox(b, -W / 2, W / 2, y - 0.02, y + 0.02, -0.02, 0.02, "Steel")
    nose_cone(b, -0.62, 0.59, 0.13)
    nose_cone(b, 0.62, 1.14, 0.13, flip=-1)
    return b


def build_tyre_blanket_cart():
    b = MeshBuilder("TyreBlanketCart")
    ubox(b, -0.48, 0.48, 0.12, 0.16, -0.48, 0.48, "Steel")
    for sx in (1, -1):
        for sz in (1, -1):
            ulathe_x(b, 0.06, sz * 0.38, [(sx * 0.38 - 0.02, 0.06, "Dark"), (sx * 0.38 + 0.02, 0.06, "Dark")], 8)
    y = 0.16
    for k in range(4):
        ulathe_y(b, 0, 0, [(0.30, y, "Dark"), (0.385, y + 0.05, "Dark"), (0.385, y + 0.13, "Team"),
                           (0.385, y + 0.20, "Dark"), (0.385, y + 0.28, "Dark"), (0.30, y + 0.33, "Dark"),
                           (0.20, y + 0.33, "Dark")], 14)
        ubox(b, -0.06, 0.06, y + 0.10, y + 0.22, 0.385, 0.41, "Safety")          # blanket plug
        y += 0.335
    ubox(b, 0.30, 0.44, 0.16, 0.42, -0.47, -0.33, "Steel")                       # heater controller
    ubox(b, 0.32, 0.42, 0.30, 0.38, -0.33, -0.325, "Screen")
    utube(b, [(-0.44, 0.16, -0.46), (-0.44, 1.0, -0.56), (0.44, 1.0, -0.56), (0.44, 0.16, -0.46)], 0.016, "Steel", 6)
    return b


def build_helmet_shelf():
    b = MeshBuilder("HelmetShelf")
    ubox(b, -0.7, 0.7, 1.55, 1.59, 0.0, 0.32, "Dark")                            # shelf
    for x in (-0.6, 0.6):
        utube(b, [(x, 1.25, 0.01), (x, 1.55, 0.28)], 0.012, "Steel", 4)
    helmet(b, -0.42, 1.59, 0.15, "Blue")
    helmet(b, 0.0, 1.59, 0.15, "White")
    helmet(b, 0.42, 1.59, 0.15, "Team")
    ubox(b, -0.7, 0.7, 0.75, 1.40, 0.0, 0.02, "SeatGrey")                        # tool board
    for x, c, h in ((-0.55, "Steel", 0.4), (-0.42, "Red", 0.3), (-0.3, "Steel", 0.35), (-0.18, "Safety", 0.25),
                    (0.0, "Steel", 0.45), (0.12, "Blue", 0.3), (0.3, "Steel", 0.2), (0.45, "Red", 0.38)):
        ubox(b, x - 0.025, x + 0.025, 1.32 - h, 1.32, 0.02, 0.04, c)
    ubox(b, 0.52, 0.66, 0.85, 1.0, 0.02, 0.1, "Dark")                            # headset
    return b


# =============================================================================
# PIT LANE / TRACK PROPS
# =============================================================================
GANTRY_SPAN = 14.5


def build_start_gantry():
    b = MeshBuilder("StartGantry")
    S = GANTRY_SPAN
    for z in (0.0, S):
        ubox(b, -0.3, 0.3, 0.0, 0.1, z - 0.3, z + 0.3, "ConcreteDk")
        ubox(b, -0.14, 0.14, 0.1, 7.1, z - 0.14, z + 0.14, "Steel")
    for y in (6.3, 7.0):                                                          # truss chords
        for x in (-0.14, 0.14):
            ubox(b, x - 0.04, x + 0.04, y - 0.04, y + 0.04, 0.0, S, "Steel")
    n = 10
    for k in range(n + 1):
        z = S * k / n
        for x in (-0.14, 0.14):
            ubox(b, x - 0.025, x + 0.025, 6.3, 7.0, z - 0.025, z + 0.025, "Steel")
        if k < n:
            z1 = S * (k + 1) / n
            utube(b, [(0.14, 6.3 if k % 2 else 7.0, z), (0.14, 7.0 if k % 2 else 6.3, z1)], 0.02, "Steel", 4)
    ubox(b, -0.2, -0.16, 6.25, 7.05, S / 2 - 3.2, S / 2 + 3.2, "Dark")            # board behind the lights
    ubox(b, -0.21, -0.2, 6.9, 7.0, S / 2 - 3.2, S / 2 + 3.2, "White")
    lamps = {}
    for i in range(5):
        z = S / 2 + (i - 2) * 1.15
        ubox(b, -0.05, 0.05, 6.1, 6.3, z - 0.05, z + 0.05, "Steel")               # hanger
        ubox(b, -0.26, -0.02, 4.95, 6.1, z - 0.36, z + 0.36, "Dark")              # pod
        for y in (5.25, 5.80):
            ubox(b, -0.34, -0.26, y + 0.20, y + 0.23, z - 0.3, z + 0.3, "Dark")   # visor
        m = MeshBuilder(f"StartLight_{i + 1}", origin=U((-0.26, 5.525, z)))
        for y in (5.25, 5.80):
            m.lathe_x(U((0, y, z)), [(0.262, 0.19, "Lamp"), (0.285, 0.19, "Lamp")], 14, caps=("Lamp", "Lamp"))
        lamps[m.name] = m
    return b, lamps


def build_speed_sign():
    b = MeshBuilder("SpeedLimitSign")
    ucyl_y(b, 0, 0, 0.0, 2.75, 0.035, "Steel", 8)
    ubox(b, -0.15, 0.15, 0.0, 0.04, -0.15, 0.15, "ConcreteDk")
    ulathe_x(b, 2.35, 0, [(-0.06, 0.40, "Red"), (-0.035, 0.40, "Red")], 20)       # red ring
    ulathe_x(b, 2.35, 0, [(-0.066, 0.31, "White"), (-0.06, 0.31, "White")], 20)   # white face
    seg_digit(b, "8", 0.10, 2.35, -0.066)
    seg_digit(b, "0", -0.10, 2.35, -0.066)
    return b


def build_pit_entry_sign():
    b = MeshBuilder("PitEntrySign")
    for z in (-0.55, 0.55):
        ucyl_y(b, 0, z, 0.0, 2.9, 0.035, "Steel", 8)
        ubox(b, -0.15, 0.15, 0.0, 0.04, z - 0.15, z + 0.15, "ConcreteDk")
    ubox(b, -0.07, -0.04, 1.9, 2.9, -0.8, 0.8, "Blue")
    ubox(b, -0.075, -0.07, 1.94, 2.86, -0.76, 0.76, "White")
    ubox(b, -0.08, -0.075, 1.98, 2.82, -0.72, 0.72, "Blue")
    for ch, z in (("P", 0.45), ("I", 0.21), ("T", 0.02)):
        seg_digit(b, ch, z, 2.52, -0.08, w=0.16, h=0.36, t=0.05, col="White")
    # arrow pointing to the viewer's right (toward the pit lane side, -Z)
    ubox(b, -0.092, -0.08, 2.47, 2.57, -0.52, -0.16, "White")
    uquad_loft(b, [[(-0.092, 2.36, -0.50), (-0.092, 2.68, -0.50), (-0.092, 2.52, -0.68)],
                   [(-0.08, 2.36, -0.50), (-0.08, 2.68, -0.50), (-0.08, 2.52, -0.68)]], "White")
    ubox(b, -0.08, -0.075, 2.05, 2.2, -0.6, 0.6, "Safety")
    return b


def build_tyre_barrier():
    b = MeshBuilder("TyreBarrier_4m")
    r, h = 0.285, 0.21
    for row, z in enumerate((0.0, 0.5)):
        for k in range(7):
            x = -1.714 + k * 0.5714 + (0.28 if row else 0.0)
            if row and k == 6:
                continue
            for lv in range(3):
                y = lv * h
                b.lathe_z(U((x, 0, z)), [(r * 0.62, y + 0.01, "Dark"), (r, y + 0.03, "Dark"), (r, y + h - 0.03, "Dark"),
                                         (r * 0.62, y + h - 0.01, "Dark")], 8, caps=("Dark", "Dark"))
    ubox(b, -2.0, 2.0, 0.06, 0.60, -0.33, -0.30, "White")                         # conveyor belt face
    for k in range(4):
        ubox(b, -2.0 + k * 1.0, -1.5 + k * 1.0, 0.06, 0.60, -0.335, -0.33, "Red")
    return b


def build_marshal_post():
    b = MeshBuilder("MarshalPost")
    ubox(b, -0.9, 0.9, 0.55, 0.65, -0.8, 0.8, "ConcreteDk")                       # platform
    for x in (-0.82, 0.82):
        for z in (-0.72, 0.72):
            ubox(b, x - 0.04, x + 0.04, 0.0, 2.75, z - 0.04, z + 0.04, "Steel")
    ubox(b, -1.0, 1.0, 2.75, 2.83, -0.9, 0.9, "Orange")                           # roof
    ubox(b, -0.86, 0.86, 0.65, 1.55, -0.78, -0.74, "Orange")                      # front panel
    ubox(b, -0.86, 0.86, 1.0, 1.2, -0.79, -0.78, "White")
    for k in range(2):
        ubox(b, -0.5, 0.5, k * 0.27, (k + 1) * 0.27, 0.8 + (1 - k) * 0.3, 0.8 + (2 - k) * 0.3, "ConcreteDk")   # steps
    standing_person(b, 0.25, -0.2, "Orange", y0=0.65, hat="White")
    utube(b, [(0.56, 2.0, -0.32), (0.56, 2.05, -0.5)], 0.03, "Orange", 5)         # raised arm
    flag = MeshBuilder("Flag", origin=U((0.56, 2.05, -0.5)))
    flag.tube([U((0.56, 1.75, -0.5)), U((0.56, 2.95, -0.5))], 0.013, "White", 5)
    loops = []
    for k in range(5):
        dx = 0.16 * k
        zz = -0.5 + 0.05 * math.sin(k * 1.4)
        loops.append([(0.56 + dx, 2.93, zz + 0.006), (0.56 + dx, 2.93, zz - 0.006),
                      (0.56 + dx, 2.43 + 0.02 * k, zz - 0.006), (0.56 + dx, 2.43 + 0.02 * k, zz + 0.006)])
    flag.loft([[U(p) for p in lp] for lp in loops], "Safety")
    return b, flag


def build_camera_tower():
    b = MeshBuilder("CameraTower")
    H, w = 4.6, 0.8
    corners = [(-w, -w), (w, -w), (w, w), (-w, w)]
    for x, z in corners:
        ucyl_y(b, x, z, 0.0, H + 1.05, 0.03, "Steel", 6)
        ubox(b, x - 0.1, x + 0.1, 0.0, 0.03, z - 0.1, z + 0.1, "Steel")
    for lv in range(3):
        y0, y1 = lv * H / 3, (lv + 1) * H / 3
        for k in range(4):
            (xa, za), (xb, zb) = corners[k], corners[(k + 1) % 4]
            utube(b, [(xa, y1, za), (xb, y1, zb)], 0.022, "Steel", 5)
            utube(b, [(xa, y0, za), (xb, y1, zb)] if (lv + k) % 2 else [(xb, y0, zb), (xa, y1, za)], 0.016, "Steel", 4)
    ubox(b, -w - 0.1, w + 0.1, H, H + 0.06, -w - 0.1, w + 0.1, "ConcreteDk")      # platform
    for k in range(4):
        (xa, za), (xb, zb) = corners[k], corners[(k + 1) % 4]
        utube(b, [(xa, H + 1.05, za), (xb, H + 1.05, zb)], 0.022, "Steel", 5)
        utube(b, [(xa, H + 0.55, za), (xb, H + 0.55, zb)], 0.016, "Steel", 4)
    ubox(b, -w - 0.02, w + 0.02, H + 0.1, H + 1.0, -w - 0.03, -w - 0.01, "Blue")   # front banner
    ubox(b, -w - 0.02, w + 0.02, H + 0.45, H + 0.65, -w - 0.035, -w - 0.03, "White")
    # Camera on a tripod, looking toward -Z
    for dx, dz in ((0.18, 0.12), (-0.18, 0.12), (0.0, -0.2)):
        utube(b, [(0.15 + dx, H + 0.06, -0.3 + dz), (0.15, H + 1.25, -0.3)], 0.014, "Dark", 4)
    ubox(b, 0.03, 0.27, H + 1.25, H + 1.47, -0.52, -0.05, "Dark")
    b.lathe_y(U((0.15, H + 1.36, -0.52)), [(0.0, 0.085, "Dark"), (0.22, 0.10, "Dark")], 10, caps=("Dark", "Screen"))
    ubox(b, 0.10, 0.20, H + 1.47, H + 1.55, -0.2, -0.05, "Steel")
    standing_person(b, 0.15, 0.25, "Navy", y0=H + 0.06, hat="Dark")
    for sx in (-1, 1):
        utube(b, [(sx * w, 0.0, w), (sx * w, H, w)], 0.012, "Steel", 4)
    for k in range(1, 13):                                                         # ladder rungs
        utube(b, [(-0.25, k * 0.36, w + 0.04), (0.25, k * 0.36, w + 0.04)], 0.012, "Steel", 4)
    for x in (-0.25, 0.25):
        utube(b, [(x, 0.0, w + 0.04), (x, H + 0.06, w + 0.04)], 0.014, "Steel", 4)
    return b


def build_crowd_flag(name, kind):
    b = MeshBuilder(name)
    ucyl_y(b, 0, 0, 0.0, 2.6, 0.014, "White", 5)
    cols = {"A": ("Orange", "Dark"), "B": ("Blue", "Blue"), "C": ("White", "Dark")}[kind]   # team-style, not national flags
    n = 6
    for row in range(2):
        y1, y0 = 2.58 - row * 0.36, 2.58 - (row + 1) * 0.36
        loops = []
        for k in range(n + 1):
            x = 0.014 + 0.2 * k
            z = 0.07 * math.sin(k * 1.25) * (k / n) ** 0.5
            sag = 0.04 * (k / n) ** 2
            loops.append([(x, y1 - sag, z + 0.005), (x, y1 - sag, z - 0.005), (x, y0 - sag, z - 0.005), (x, y0 - sag, z + 0.005)])
        if kind == "A":
            fn = lambda i, j, row=row: cols[row]
        elif kind == "B":
            fn = lambda i, j, row=row: "Safety" if i == 2 else "Blue"
        else:
            fn = lambda i, j, row=row: cols[(i + row) % 2]
        uquad_loft(b, loops, fn)
    return b



# =============================================================================
# PIT BUILDING UPPER FLOOR, BRIDGE, BACKDROP
# =============================================================================
def build_pit_building_upper(name, seed):
    """Upper floor + roof terrace that sits on one 12 m garage module.
    Same origin as Garage (floor under the opening centre): place at (x, 0, -4)."""
    rng = random.Random(seed)
    b = MeshBuilder(name)
    hw, y0, y1, y2 = 6.0, 4.75, 4.95, 7.6            # floor slab bottom/top, ceiling
    ubox(b, -hw, hw, y0, y1, -8.1, 1.25, "ConcreteDk")                    # floor slab + balcony
    ubox(b, -hw, hw, y1, y1 + 0.45, -0.05, 0.05, "WallPanel")             # front wall: sill
    ubox(b, -hw, hw, y2 - 0.3, y2, -0.05, 0.05, "Dark")                   # header
    ubox(b, -hw, hw, y1 + 0.45, y2 - 0.3, -0.04, -0.02, "Screen")         # glazing band
    for k in range(7):
        x = -hw + k * 2.0
        ubox(b, x - 0.05, x + 0.05, y1 + 0.45, y2 - 0.3, -0.05, 0.06, "White")   # mullions
    for s in (1, -1):
        ubox(b, min(s * (hw - 0.1), s * hw), max(s * (hw - 0.1), s * hw), y1, y2, -8.1, 0.0, "WallPanel")
    ubox(b, -hw, hw, y1, y2, -8.1, -8.0, "WallPanel")                     # back wall
    ubox(b, -hw, hw, y2, y2 + 0.25, -8.1, 0.6, "ConcreteDk")              # roof slab
    ubox(b, -hw, hw, y2 + 0.25, y2 + 0.31, 0.3, 0.6, "White")
    # Balcony: team banner + rail
    ubox(b, -hw, hw, y1, y1 + 0.55, 1.2, 1.25, "Team")
    ubox(b, -hw, hw, y1 + 0.22, y1 + 0.34, 1.25, 1.26, "White")
    for k in range(7):
        x = -hw + 0.05 + k * 1.983
        ubox(b, x - 0.025, x + 0.025, y1 + 0.55, y1 + 1.1, 1.2, 1.25, "Steel")
    ubox(b, -hw, hw, y1 + 1.06, y1 + 1.1, 1.19, 1.26, "Steel")
    ubox(b, -hw, hw, y1 + 0.8, y1 + 0.83, 1.215, 1.235, "Steel")
    # Roof terrace rail + rooftop kit
    ry = y2 + 0.25
    for k in range(7):
        x = -hw + 0.05 + k * 1.983
        ubox(b, x - 0.025, x + 0.025, ry, ry + 1.1, 0.5, 0.55, "Steel")
    for yy in (0.55, 1.08):
        ubox(b, -hw, hw, ry + yy - 0.02, ry + yy + 0.02, 0.5, 0.55, "Steel")
    ax = rng.uniform(-3.5, 3.5)
    ubox(b, ax - 0.8, ax + 0.8, ry, ry + 0.9, -6.5, -5.0, "Steel")        # air handler
    ubox(b, ax - 0.7, ax + 0.7, ry + 0.9, ry + 0.96, -6.4, -5.1, "Dark")
    dx = rng.uniform(-4.5, 4.5)
    ucyl_y(b, dx, -3.5, ry, ry + 1.6, 0.04, "Steel", 6)                   # antenna mast + dish
    ulathe_y(b, dx, -3.5, [(0.05, ry + 1.6, "White"), (0.45, ry + 1.85, "White"), (0.43, ry + 1.88, "White"),
                           (0.05, ry + 1.66, "White")], 10)
    # People: guests on the balcony, a few on the terrace
    for k in range(rng.randint(3, 5)):
        standing_person(b, rng.uniform(-5.3, 5.3), rng.uniform(0.75, 0.95), rng.choice(SHIRTS), y0=y1, face=1)
    for k in range(rng.randint(2, 4)):
        standing_person(b, rng.uniform(-5.3, 5.3), rng.uniform(0.0, 0.25), rng.choice(SHIRTS), y0=ry, face=1)
    return b


BRIDGE_SPAN = 31.5


def build_bridge():
    """Footbridge from the pit building's balcony level across the lane and track.
    Origin = floor at the pit building face (place at (x, 0, -4)); spans +Z. Deck 4 m wide along X."""
    b = MeshBuilder("Bridge")
    S, yd = BRIDGE_SPAN, 4.95
    ubox(b, -2.0, 2.0, yd, yd + 0.3, 0.2, S, "ConcreteDk")                        # deck
    ubox(b, -2.0, 2.0, yd - 0.5, yd, 0.2, S, "Dark")                              # dark underside box
    for sx in (1, -1):
        x0, x1 = (1.95, 2.05) if sx > 0 else (-2.05, -1.95)
        ubox(b, x0, x1, yd + 0.3, yd + 1.9, 0.2, S, "White")                      # banner side
        xo = 2.05 if sx > 0 else -2.07
        ubox(b, xo, xo + 0.02, yd + 0.45, yd + 0.65, 0.2, S, "Team")              # stripes on the outer face
        ubox(b, xo, xo + 0.02, yd + 1.6, yd + 1.8, 0.2, S, "Team")
    ubox(b, -2.1, 2.1, yd + 1.9, yd + 2.0, 0.2, S, "Steel")                       # top rail / roof edge
    for z in (13.5, 28.3):                                                        # piers: pit wall, behind track wall
        ubox(b, -0.3, 0.3, 0.0, yd - 0.5, z - 0.3, z + 0.3, "Concrete")
        ubox(b, -1.2, 1.2, yd - 0.8, yd - 0.5, z - 0.35, z + 0.35, "Concrete")
    ubox(b, -2.2, 2.2, 0.0, yd + 2.4, S - 0.2, S + 3.0, "ConcreteDk")             # far stair tower
    ubox(b, -2.3, 2.3, yd + 2.4, yd + 2.6, S - 0.3, S + 3.1, "White")
    ubox(b, -0.6, 0.6, 0.0, 2.2, S - 0.22, S - 0.2, "Dark")                       # door
    for k in range(3):
        ubox(b, -2.22, -2.2, 1.2 + k * 2.2, 2.4 + k * 2.2, S + 0.6, S + 2.2, "Screen")   # windows
        ubox(b, 2.2, 2.22, 1.2 + k * 2.2, 2.4 + k * 2.2, S + 0.6, S + 2.2, "Screen")
    return b


def build_backdrop():
    """Far scenery ring centred on the pit box (place at the world origin): tree line, near hills, far hills.
    Three closed ridges, each its own flat material (ENV_Trees / ENV_HillNear / ENV_HillFar)."""
    b = MeshBuilder("Backdrop_Hills")
    rng = random.Random(11)

    def ridge(r_in, r_out, h_lo, h_hi, n, col, rough):
        ph = [rng.uniform(0, 6.28) for _ in range(4)]
        loops = []
        for k in range(n + 1):
            a = 2 * math.pi * (k % n) / n
            t = 0.5 + 0.25 * math.sin(3 * a + ph[0]) + 0.15 * math.sin(7 * a + ph[1]) + 0.10 * math.sin(13 * a + ph[2])
            rr = random.Random(k % n * 7919 + int(r_in))
            h = h_lo + (h_hi - h_lo) * max(0.0, min(1.0, t)) + rr.uniform(-rough, rough)
            rm = (r_in + r_out) / 2 + 12 * math.sin(5 * a + ph[3])
            ca, sa = math.cos(a), math.sin(a)
            loops.append([(r_in * ca, -3.0, r_in * sa), (rm * ca, h, rm * sa), (r_out * ca, -3.0, r_out * sa)])
        uquad_loft(b, loops, col, caps=(None, None))
    ridge(205, 235, 9, 15, 120, "Trees", 1.6)
    ridge(300, 390, 14, 34, 64, "HillNear", 1.0)
    ridge(430, 540, 38, 78, 48, "HillFar", 0.0)
    return b


def tree(b, x, z, h, r):
    ucyl_y(b, x, z, 0.0, h * 0.3, r * 0.12, "Khaki", 5)
    b.lathe_z(U((x, 0, z)), [(r, h * 0.22, "Trees"), (r * 0.55, h * 0.62, "Trees"), (r * 0.75, h * 0.56, "Trees"),
                             (r * 0.12, h, "Trees")], 6, caps=("Trees", "Trees"))


def build_tree_cluster():
    b = MeshBuilder("TreeCluster")
    for x, z, h, r in ((0, 0, 9.5, 2.3), (3.4, 1.2, 7.5, 1.9), (-3.1, 0.9, 8.4, 2.1), (1.6, 3.6, 6.6, 1.7),
                       (-1.8, 3.9, 10.2, 2.4), (5.6, 3.4, 8.0, 2.0)):
        tree(b, x, z, h, r)
    return b


def build_skyline():
    """Distant buildings + a control tower, to stand a few hundred metres away. Origin = ground centre."""
    b = MeshBuilder("Skyline")
    rng = random.Random(5)
    x = -60.0
    while x < 60:
        w, d, h = rng.uniform(10, 22), rng.uniform(10, 18), rng.uniform(14, 46)
        col = rng.choice(["ConcreteDk", "WallPanel", "SeatGrey", "Concrete"])
        ubox(b, x, x + w, 0, h, -d / 2, d / 2, col)
        fl = 4.0
        while fl < h - 2:
            ubox(b, x + 1, x + w - 1, fl, fl + 1.4, -d / 2 - 0.05, -d / 2, "Screen")      # window bands (front = -Z)
            fl += 4.0
        x += w + rng.uniform(2, 9)
    ucyl_y(b, 0, -20, 0, 52, 2.2, "Concrete", 8)                                           # control tower
    ulathe_y(b, 0, -20, [(2.2, 52, "Screen"), (5.0, 54, "Screen"), (5.0, 57, "White"), (3.0, 58.5, "White"),
                         (0.3, 58.5, "White")], 10)
    return b


# =============================================================================
# PEOPLE (static figures)
# =============================================================================
def figure(b, pose, suit="Team", head="helmet", cap=None, x=0.0, z=0.0, y0=0.0):
    """Static figure facing +Z. pose: stand, crossed, hips, kneel, seated (seat top at y0 + 0.86)."""
    def box(x0, x1, ya, yb, z0, z1, col):
        ubox(b, x + x0, x + x1, y0 + ya, y0 + yb, z + z0, z + z1, col)
    if pose == "seated":
        hip = 0.90
        box(-0.17, -0.03, hip - 0.06, hip + 0.08, -0.05, 0.42, suit)       # thighs
        box(0.03, 0.17, hip - 0.06, hip + 0.08, -0.05, 0.42, suit)
        box(-0.17, -0.03, 0.30, hip - 0.06, 0.30, 0.44, suit)              # shins to the foot ring
        box(0.03, 0.17, 0.30, hip - 0.06, 0.30, 0.44, suit)
    elif pose == "kneel":
        hip = 0.52
        box(-0.18, -0.03, 0.0, 0.14, -0.50, 0.02, suit)                    # back leg on the ground
        box(-0.18, -0.03, 0.10, hip, -0.08, 0.08, suit)
        box(0.03, 0.18, 0.0, 0.46, 0.20, 0.34, suit)                       # front shin
        box(0.03, 0.18, 0.36, hip, -0.06, 0.34, suit)                      # front thigh
    else:
        hip = 0.84
        box(-0.18, -0.02, 0.0, hip, -0.09, 0.09, suit)
        box(0.02, 0.18, 0.0, hip, -0.09, 0.09, suit)
        box(-0.19, -0.01, 0.0, 0.08, -0.09, 0.16, "Dark")                  # boots
        box(0.01, 0.19, 0.0, 0.08, -0.09, 0.16, "Dark")
    sh = hip + 0.58
    box(-0.22, 0.22, hip, sh, -0.12, 0.12, suit)                           # torso
    box(-0.22, 0.22, hip + 0.30, hip + 0.38, -0.125, 0.125, "White")       # chest band
    if pose == "crossed":
        box(-0.30, -0.22, sh - 0.30, sh, -0.07, 0.07, suit)
        box(0.22, 0.30, sh - 0.30, sh, -0.07, 0.07, suit)
        box(-0.26, 0.26, sh - 0.36, sh - 0.24, 0.10, 0.22, suit)           # forearms across the chest
    elif pose == "hips":
        box(-0.40, -0.22, sh - 0.14, sh - 0.02, -0.06, 0.06, suit)         # upper arms out
        box(0.22, 0.40, sh - 0.14, sh - 0.02, -0.06, 0.06, suit)
        box(-0.40, -0.30, sh - 0.50, sh - 0.14, -0.06, 0.06, suit)         # forearms down to the hips
        box(0.30, 0.40, sh - 0.50, sh - 0.14, -0.06, 0.06, suit)
    elif pose in ("seated", "kneel"):
        box(-0.30, -0.22, sh - 0.28, sh, -0.07, 0.07, suit)
        box(0.22, 0.30, sh - 0.28, sh, -0.07, 0.07, suit)
        box(-0.30, -0.20, sh - 0.36, sh - 0.24, 0.0, 0.34, suit)           # forearms forward
        box(0.20, 0.30, sh - 0.36, sh - 0.24, 0.0, 0.34, suit)
    else:
        box(-0.30, -0.22, sh - 0.60, sh, -0.07, 0.07, suit)
        box(0.22, 0.30, sh - 0.60, sh, -0.07, 0.07, suit)
    if head == "helmet":
        helmet(b, x, y0 + sh + 0.02, z, "White", r=0.125)
    else:
        box(-0.10, 0.10, sh + 0.04, sh + 0.28, -0.10, 0.10, "Skin2" if head == "skin2" else "Skin1")
        if head == "headset":
            box(-0.125, 0.125, sh + 0.14, sh + 0.24, -0.04, 0.04, "Dark")
            box(-0.11, 0.11, sh + 0.27, sh + 0.30, -0.03, 0.03, "Dark")
            box(0.06, 0.09, sh + 0.08, sh + 0.11, 0.08, 0.16, "Dark")       # mic
        if cap:
            box(-0.115, 0.115, sh + 0.22, sh + 0.32, -0.115, 0.115, cap)
            box(-0.115, 0.115, sh + 0.22, sh + 0.25, 0.115, 0.20, cap)


def build_figure(name, pose, **kw):
    b = MeshBuilder(name)
    figure(b, pose, **kw)
    return b


# =============================================================================
# TRACK DRESSING, PODIUM, TROPHY
# =============================================================================
def build_floodlight():
    b = MeshBuilder("FloodlightTower")
    ubox(b, -0.8, 0.8, 0.0, 0.5, -0.8, 0.8, "ConcreteDk")
    ulathe_y(b, 0, 0, [(0.30, 0.5, "Steel"), (0.13, 26.0, "Steel"), (0.02, 26.0, "Steel")], 8)
    ubox(b, -2.6, 2.6, 25.2, 28.4, -0.12, 0.12, "Steel")                           # head frame
    for r in range(3):
        for c in range(6):
            x, y = -2.15 + c * 0.86, 25.75 + r * 1.05
            ubox(b, x - 0.33, x + 0.33, y - 0.38, y + 0.38, -0.34, -0.12, "Dark")   # lamp housings, facing -Z
            ubox(b, x - 0.28, x + 0.28, y - 0.33, y + 0.33, -0.36, -0.34, "Glow")
    ubox(b, -0.7, 0.7, 24.6, 24.7, -0.5, 0.5, "Steel")                             # service platform
    return b


def build_sponsor_board():
    """6 m trackside board. Origin = floor centre, face toward -Z. Empty Label = centre of the face."""
    b = MeshBuilder("SponsorBoard_6m")
    for x in (-2.6, 0.0, 2.6):
        ubox(b, x - 0.04, x + 0.04, 0.0, 1.25, 0.0, 0.08, "Steel")
        utube(b, [(x, 0.0, 0.55), (x, 0.95, 0.06)], 0.02, "Steel", 4)
    ubox(b, -3.0, 3.0, 0.2, 1.3, -0.03, 0.0, "White")
    ubox(b, -3.0, -2.2, 0.2, 1.3, -0.04, -0.03, "Team")                             # end blocks
    ubox(b, 2.2, 3.0, 0.2, 1.3, -0.04, -0.03, "Team")
    for k in range(3):                                                              # chevrons on the end blocks
        for sx in (-1, 1):
            x0 = sx * (2.36 + k * 0.2)
            uquad_loft(b, [[(x0, 0.35, -0.05), (x0 + sx * 0.12, 0.35, -0.05), (x0 + sx * 0.30, 0.75, -0.05),
                            (x0 + sx * 0.12, 1.15, -0.05), (x0, 1.15, -0.05), (x0 + sx * 0.18, 0.75, -0.05)],
                           [(x0, 0.35, -0.04), (x0 + sx * 0.12, 0.35, -0.04), (x0 + sx * 0.30, 0.75, -0.04),
                            (x0 + sx * 0.12, 1.15, -0.04), (x0, 1.15, -0.04), (x0 + sx * 0.18, 0.75, -0.04)]], "White")
    ubox(b, -3.0, 3.0, 0.2, 0.27, -0.04, -0.03, "Team")
    ubox(b, -3.0, 3.0, 1.23, 1.3, -0.04, -0.03, "Team")
    return b


PODIUM_STEPS = (("1", 0.0, 0.90), ("2", 1.4, 0.65), ("3", -1.4, 0.45))


def build_podium():
    """Winners' podium with a backdrop. Origin = floor centre. The front (numbers) faces -X."""
    b = MeshBuilder("Podium")
    for num, zc, h in PODIUM_STEPS:                                                # viewer's left = +Z -> P2 left
        ubox(b, -0.6, 0.6, 0.0, h, zc - 0.7, zc + 0.7, "White")
        ubox(b, -0.62, -0.6, h - 0.12, h - 0.03, zc - 0.7, zc + 0.7, "Team")
        dh = min(0.30, (h - 0.20) * 0.8)                                            # digit fits under the stripe
        dw, dt = dh * 0.55, dh * 0.17
        seg_digit(b, num, zc + ((dw - dt) / 2 if num == "1" else 0.0), (h - 0.14) / 2 + 0.01, -0.6,
                  w=dw, h=dh, t=dt, col="Dark")
    ubox(b, 0.7, 0.8, 0.0, 3.0, -2.6, 2.6, "Blue")                                  # backdrop wall
    ubox(b, 0.69, 0.7, 2.5, 2.9, -2.6, 2.6, "White")
    for z in (-2.55, 2.55):
        ubox(b, 0.6, 0.9, 0.0, 3.1, z - 0.06, z + 0.06, "Steel")
    ubox(b, -1.6, 0.6, 0.0, 0.04, -2.3, 2.3, "Dark")                                # carpet
    return b


def build_trophy():
    """Winner's cup, 0.45 m tall. Origin = base centre."""
    b = MeshBuilder("Trophy")
    ulathe_y(b, 0, 0, [(0.085, 0.0, "Dark"), (0.085, 0.05, "Dark"), (0.06, 0.06, "Safety"), (0.022, 0.09, "Safety"),
                       (0.018, 0.17, "Safety"), (0.05, 0.20, "Safety"), (0.105, 0.30, "Safety"),
                       (0.125, 0.44, "Safety"), (0.115, 0.44, "Dark"), (0.095, 0.31, "Dark"), (0.02, 0.24, "Dark")], 12)
    for sx in (1, -1):
        utube(b, [(sx * 0.115, 0.40, 0), (sx * 0.19, 0.37, 0), (sx * 0.185, 0.27, 0), (sx * 0.085, 0.25, 0)],
              0.011, "Safety", 5)
    ubox(b, -0.05, 0.05, 0.012, 0.04, -0.088, -0.085, "Steel")                      # plaque
    return b

# =============================================================================
# EXPORT / MAIN
# =============================================================================
def export_fbx(ob, filename):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    for ch in ob.children_recursive:
        ch.select_set(True)
    bpy.context.view_layer.objects.active = ob
    saved = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(
        filepath=str(OUT_DIR / filename), use_selection=True, object_types={'MESH', 'EMPTY'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='OFF',
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    ob.location = saved
    print(f"[PROPS] exported {filename}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    clear_scene()
    _TMP_MATS.clear()
    pal = make_palette_material(make_palette_image())
    special = {"Team": make_flat_material("ENV_Team", "1648D0", 0.4),
               "Glow": make_flat_material("ENV_Glow", "FFFFFF", 0.2),
               "Lamp": make_flat_material("ENV_Lamp", "2A2D33", 0.2),
               "HillFar": make_flat_material("ENV_HillFar", "8FA6B2", 1.0),
               "HillNear": make_flat_material("ENV_HillNear", "6C8F74", 1.0),
               "Trees": make_flat_material("ENV_Trees", "355E3B", 1.0)}

    def fin(builder, bevel=0.004):
        return finalize(builder.build(), bevel, pal, special)

    def child(builder, parent, bevel=0.0):
        ob = fin(builder, bevel)
        world = ob.location.copy()
        ob.parent = parent
        ob.location = world - parent.location
        return ob

    boom_b, anchors = build_air_boom()
    boom = fin(boom_b)
    for nm, p in anchors.items():
        add_empty_u(nm, p, boom)
    gantry_b, lamp_bs = build_start_gantry()
    gantry = fin(gantry_b)
    for lb in lamp_bs.values():
        child(lb, gantry)
    post_b, flag_b = build_marshal_post()
    post = fin(post_b)
    child(flag_b, post)

    pieces = [(boom, (0, 0)), (fin(build_tool_chest()), (8, 0)), (fin(build_telemetry_desk()), (11, 0)),
              (fin(build_nose_rack()), (14.5, 0)), (fin(build_tyre_blanket_cart()), (17, 0)),
              (fin(build_helmet_shelf()), (19.5, 0)), (gantry, (0, 12)), (fin(build_speed_sign()), (4, 9)),
              (fin(build_pit_entry_sign()), (7, 9)), (fin(build_tyre_barrier(), 0.0), (11, 9)), (post, (15, 9)),
              (fin(build_camera_tower()), (19, 9)), (fin(build_crowd_flag("CrowdFlag_A", "A"), 0.0), (22, 9)),
              (fin(build_crowd_flag("CrowdFlag_B", "B"), 0.0), (24, 9)),
              (fin(build_crowd_flag("CrowdFlag_C", "C"), 0.0), (26, 9))]
    board = fin(build_sponsor_board(), 0.0)
    add_empty_u("Label", (0.0, 0.75, -0.035), board)
    bridge = fin(build_bridge(), 0.0)
    add_empty_u("Label_PosX", (2.075, 6.05, BRIDGE_SPAN / 2), bridge)
    add_empty_u("Label_NegX", (-2.075, 6.05, BRIDGE_SPAN / 2), bridge)
    podium = fin(build_podium())
    for num, zc, h in PODIUM_STEPS:
        add_empty_u("Stand_P" + num, (0.0, h, zc), podium)
    add_empty_u("Label", (0.69, 2.7, 0.0), podium)
    pieces += [(fin(build_pit_building_upper("PitBuildingUpper_A", 21), 0.0), (0, -30)),
               (fin(build_pit_building_upper("PitBuildingUpper_B", 22), 0.0), (13, -30)),
               (bridge, (30, -30)), (fin(build_tree_cluster(), 0.0), (40, -30)),
               (fin(build_skyline(), 0.0), (0, -140)), (fin(build_backdrop(), 0.0), (0, 0)),
               (fin(build_figure("Crew_Stand", "stand"), 0.0), (30, 0)),
               (fin(build_figure("Crew_ArmsCrossed", "crossed"), 0.0), (31, 0)),
               (fin(build_figure("Crew_HandsOnHips", "hips"), 0.0), (32, 0)),
               (fin(build_figure("Crew_Kneel", "kneel"), 0.0), (33, 0)),
               (fin(build_figure("Engineer_Seated", "seated", head="headset"), 0.0), (34, 0)),
               (fin(build_figure("Engineer_Stand", "crossed", head="headset", cap="Team"), 0.0), (35, 0)),
               (fin(build_figure("Marshal_Stand", "stand", suit="Orange", head="skin2", cap="White"), 0.0), (36, 0)),
               (fin(build_floodlight(), 0.0), (40, 9)), (board, (30, 9)), (podium, (34, 14)),
               (fin(build_trophy(), 0.002), (36.5, 3))]
    for ob, _ in pieces:
        export_fbx(ob, ob.name + ".fbx")
    for ob, (x, z) in pieces:                       # spread out in the .blend for viewing
        ob.location = U((x, 0, z))
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC_DIR / "EnvironmentProps.blend"), copy=True)
    for ob, _ in pieces:
        n = len(ob.data.polygons) + sum(len(c.data.polygons) for c in ob.children if c.type == 'MESH')
        print(f"[PROPS]   {ob.name}: {n} triangles")
    print(f"[PROPS] done -> {OUT_DIR}")


if __name__ == "__main__":
    main()
