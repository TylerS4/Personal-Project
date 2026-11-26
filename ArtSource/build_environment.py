"""
build_environment.py  -  Pit Stop VR (CSCI 379)
===============================================
Builds the low-poly pit-lane environment pieces in Blender and exports Unity-ready FBX files
into <Unity project>/Assets/Models/Environment/. Same method as build_f1_car.py (shared
palette texture, per-face colours, bevelled edges), but with its own palette "ENV_Palette".

HOW TO RUN
  Blender > Scripting tab > Text > Open... > this file > Run Script.  Re-running overwrites.

PIECES  (all in metres; positions below are where they go in the Unity scene)
  Garage.fbx          one 12 m garage module, open front. Origin = floor, centre of the opening
                      (place at (x, 0, -4) with x = 0, +-12, +-24). Interior runs to local z -8.
                      Side walls are half thickness so neighbouring modules butt together.
  Garage_Closed.fbx   same with the roller door down (closed building beyond x +-30).
  PitWall_4m.fbx      4 m of pit wall + debris fence. Origin = floor, wall centre (z 9.5).
  TimingStand.fbx     team pit-wall stand. Origin = floor centre (0, 0, 8.75). Empty
                      "PitBoard_Screen" = centre of the big lane-facing screen (put the TMP there,
                      facing -Z toward the box).
  Grandstand_10m_A/B  10 m grandstand bay with seated crowd (two seeds so it doesn't repeat).
                      Origin = floor, front-bottom centre (z 27). Rows rise toward +Z.
  Grandstand_10m_Far  same bay, crowd as one coloured block per two seats (for the far bays, |x| >= 35).
  TrackWall_4m.fbx    concrete barrier + debris fence on the far side of the track (z 24).

DETAIL (QUALITY below): "PC" (default since 2026-11-26) bevels the walls, uses 9 fence cables and gives the crowd legs.
"QUEST" is the 2026-11-01 triangle budget: walls not bevelled, 5 cables, spectators torso + head only (legs are hidden
behind the seat backs); far bays use the block crowd either way. See Docs/PERFORMANCE.md.

MATERIALS
  ENV_Palette  everything (palette texture ENV_Palette.png)
  ENV_Team     team-colour panels (fascia, cabinets, stand roof). Swap per garage in Unity.
  ENV_Glow     ceiling light strips (emissive white in Unity).

AXES
  Built directly in Unity coordinates via U(): Unity (x, y, z) = Blender (-x, -z, y).
  With the export settings below, Unity sees exactly the coordinates written here.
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
    OUT_DIR = UNITY_PROJECT / "Assets" / "Models" / "Environment"
    SRC_DIR = UNITY_PROJECT / "ArtSource"
else:
    OUT_DIR = Path.home() / "Desktop" / "Environment_Export"
    SRC_DIR = OUT_DIR / "_source"
    print(f"[ENV] Unity project not found at {UNITY_PROJECT}; exporting to {OUT_DIR}")

PALETTE = [
    ("Concrete",   "B9BCC0"), ("ConcreteDk", "8C9096"), ("Floor",   "D3D6DA"), ("WallPanel", "E6E8EB"),
    ("Steel",      "6B7380"), ("Dark",       "1C1F24"), ("White",   "F4F5F7"), ("Blue",      "1648D0"),
    ("Screen",     "0E1116"), ("Safety",     "F2C230"), ("Red",     "D8312A"), ("SeatGrey",  "4A505A"),
    ("Skin1",      "E3B48E"), ("Skin2",      "B07B52"), ("Skin3",     "6E4A32"), ("Orange",  "EE7F22"),
    ("Green",      "3BA55C"), ("Cyan",       "2BB3C8"), ("Purple",  "7A4FC2"), ("Pink",      "E2669E"),
    ("Navy",       "22346B"), ("Khaki",      "B9A477"), ("Team",    "1648D0"), ("Glow",      "FFFFFF"),
]
SPECIAL = ("Team", "Glow")
CELLS, CELL_PX = 5, 32                  # 5x5 grid of 32px cells -> 160x160 PNG
COLOR_ORDER = [n for n, _ in PALETTE]
SHARP_ANGLE = math.radians(32)
SHIRTS = ["Red", "Blue", "White", "Orange", "Green", "Cyan", "Purple", "Pink", "Navy", "Safety", "Dark", "Khaki"]
SKINS = ["Skin1", "Skin2", "Skin3"]

# Detail level (2026-11-26, PC VR is the main target): "PC" = bevelled pit/track wall modules, 9-cable fence, seated
# spectators with legs (the Unity builder then uses the near bays everywhere). "QUEST" = the 2026-11-01 trim (no bevel,
# 5 cables, torso + head crowd). Grandstand_10m_Far (block crowd) is exported either way; only the Quest build uses it.
QUALITY = "PC"
PC = QUALITY == "PC"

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
        r, g, b = hex_to_rgb(hx)
        c0, r0 = (i % CELLS) * CELL_PX, (i // CELLS) * CELL_PX
        for y in range(r0, r0 + CELL_PX):
            for x in range(c0, c0 + CELL_PX):
                k = (y * size + x) * 4
                px[k:k + 4] = [r, g, b, 1.0]
    img.pixels[:] = px
    img.filepath_raw = str(OUT_DIR / "ENV_Palette.png")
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
# GARAGE
# =============================================================================
GW, GD, GH = 12.0, 8.0, 4.5             # width, depth, interior height


def build_garage(name, closed=False):
    b = MeshBuilder(name)
    hw = GW / 2
    # Floor slab + safety lines
    ubox(b, -hw, hw, -0.1, 0.0, -GD, 0.0, "Floor")
    ubox(b, -hw + 0.1, hw - 0.1, 0.0, 0.004, -0.35, -0.25, "Safety")          # threshold line
    for s in (1, -1):
        ubox(b, s * 5.15 - 0.05, s * 5.15 + 0.05, 0.0, 0.004, -GD + 0.3, -0.35, "Safety")
    # Side walls (half thickness: neighbours supply the other half), wainscot, ribs
    for s in (1, -1):
        xi, xo = s * (hw - 0.1), s * hw
        ubox(b, min(xi, xo), max(xi, xo), 0.0, GH + 0.1, -GD, 0.0, "WallPanel")
        xw = s * (hw - 0.12)
        ubox(b, min(xw, xi), max(xw, xi), 0.0, 1.0, -GD, -0.25, "ConcreteDk")    # wainscot
        for z in (-2.0, -4.0, -6.0):
            ubox(b, min(xw, xi), max(xw, xi), 1.0, GH, z - 0.03, z + 0.03, "Steel")  # ribs
        ubox(b, min(s * (hw - 0.25), xo), max(s * (hw - 0.25), xo), 0.0, GH + 0.1, -0.25, 0.0, "ConcreteDk")  # pilaster
        ubox(b, min(s * (hw - 0.18), xi), max(s * (hw - 0.18), xi), 3.9, 3.98, -GD, -0.3, "Steel")   # cable tray
    # Back wall
    ubox(b, -hw, hw, 0.0, GH + 0.1, -GD - 0.1, -GD, "WallPanel")
    ubox(b, -hw + 0.1, hw - 0.1, 0.0, 1.0, -GD, -GD + 0.02, "ConcreteDk")
    # Ceiling + roof slab, light strips
    ubox(b, -hw, hw, GH, GH + 0.25, -GD - 0.1, 0.0, "ConcreteDk")
    for x in (-3.0, 0.0, 3.0):
        ubox(b, x - 0.18, x + 0.18, GH - 0.08, GH, -GD + 0.8, -1.0, "Steel")
        ubox(b, x - 0.12, x + 0.12, GH - 0.1, GH - 0.08, -GD + 0.9, -1.1, "Glow")
    # Fascia above the opening with team panel and white stripe
    ubox(b, -hw, hw, 3.6, GH + 0.25, 0.0, 0.25, "Dark")
    ubox(b, -4.6, 4.6, 3.78, 4.48, 0.25, 0.27, "Team")
    ubox(b, -hw, hw, 3.52, 3.6, 0.0, 0.27, "White")
    # Roller door: drum inside the fascia + guide rails, or closed door
    ucyl_x(b, 4.05, -0.4, -hw + 0.15, hw - 0.15, 0.24, "Steel", 10)
    for s in (1, -1):
        ubox(b, s * (hw - 0.2) - 0.04, s * (hw - 0.2) + 0.04, 0.0, 3.6, -0.16, -0.08, "Steel")
    if closed:
        ubox(b, -hw + 0.2, hw - 0.2, 0.0, 3.6, -0.14, -0.1, "Steel")
        for k in range(1, 12):
            ubox(b, -hw + 0.2, hw - 0.2, k * 0.3 - 0.015, k * 0.3 + 0.015, -0.1, -0.09, "ConcreteDk")
    else:
        # Team cabinets along the -X wall (behind the tyre wall area), worktop on top
        x0, x1 = -hw + 0.1, -hw + 0.7
        ubox(b, x0, x1, 0.0, 0.95, -GD + 0.2, -4.4, "Team")
        ubox(b, x0, x1 + 0.03, 0.95, 1.0, -GD + 0.2, -4.4, "Dark")
        for z in (-4.95, -5.55, -6.15, -6.75, -7.35):                             # drawer lines
            ubox(b, x1, x1 + 0.01, 0.1, 0.9, z - 0.01, z + 0.01, "Dark")
        # Fire extinguisher on the +X wall near the front
        ucyl_y(b, hw - 0.22, -0.55, 0.35, 0.95, 0.08, "Red", 8)
        ubox(b, hw - 0.12, hw - 0.1, 0.3, 1.05, -0.65, -0.45, "Steel")
    return b


# =============================================================================
# PIT WALL, TIMING STAND, TRACK WALL
# =============================================================================
def fence(b, x0, x1, z, y0, y1, post_xs):
    for px in post_xs:
        ubox(b, px - 0.05, px + 0.05, y0, y1, z - 0.05, z + 0.05, "Steel")
    y = y0 + 0.3
    while y < y1 - 0.05:
        ubox(b, x0, x1, y - 0.008, y + 0.008, z - 0.008, z + 0.008, "Steel")      # cables
        y += 0.32 if PC else 0.6                                                    # 9 cables (PC) / 5 (Quest)
    ubox(b, x0, x1, y1 - 0.04, y1, z - 0.03, z + 0.03, "Steel")                   # top rail


def build_pit_wall():
    b = MeshBuilder("PitWall_4m")
    ubox(b, -2.0, 2.0, 0.0, 1.1, -0.25, 0.25, "Concrete")
    ubox(b, -2.0, 2.0, 1.1, 1.16, -0.3, 0.3, "ConcreteDk")
    ubox(b, -2.0, 2.0, 0.18, 0.32, -0.252, -0.25, "White")                         # lane-side stripe
    ubox(b, -2.0, 2.0, 0.18, 0.32, 0.25, 0.252, "White")
    fence(b, -2.0, 2.0, 0.2, 1.16, 4.2, (0.0,))
    return b


def build_track_wall():
    b = MeshBuilder("TrackWall_4m")
    # Concrete barrier (track side = -Z), sloped face
    uquad_loft(b, [[(x, 0.0, -0.32), (x, 0.25, -0.3), (x, 1.0, -0.12), (x, 1.0, 0.18), (x, 0.0, 0.3)]
                   for x in (-2.0, 2.0)], "Concrete")
    ubox(b, -1.9, 1.9, 0.45, 0.85, -0.235, -0.215, "White")                        # board
    for k in range(4):                                                              # blue chevrons
        x = -1.5 + k * 1.0
        ubox(b, x - 0.25, x + 0.25, 0.55, 0.75, -0.24, -0.236, "Blue")
    fence(b, -2.0, 2.0, 0.1, 1.0, 4.0, (0.0,))
    return b


def build_timing_stand():
    b = MeshBuilder("TimingStand")
    ubox(b, -2.0, 2.0, 0.0, 0.25, -0.45, 0.45, "ConcreteDk")                       # platform
    for x in (-1.95, 1.95):
        for z in (-0.4, 0.4):
            ubox(b, x - 0.04, x + 0.04, 0.25, 2.5, z - 0.04, z + 0.04, "Steel")    # posts
    ubox(b, -2.25, 2.25, 2.5, 2.62, -0.75, 0.6, "Team")                            # roof canopy
    ubox(b, -2.25, 2.25, 2.62, 2.66, -0.75, 0.6, "White")
    # Desk on the track side with monitors facing the track (+Z)
    ubox(b, -1.9, 1.9, 0.25, 1.0, 0.12, 0.42, "Dark")
    ubox(b, -1.95, 1.95, 1.0, 1.04, 0.05, 0.45, "Steel")
    for x in (-1.35, -0.45, 0.45, 1.35):
        ubox(b, x - 0.3, x + 0.3, 1.12, 1.5, 0.3, 0.34, "Dark")
        ubox(b, x - 0.27, x + 0.27, 1.15, 1.47, 0.34, 0.345, "Screen")
        ubox(b, x - 0.03, x + 0.03, 1.04, 1.12, 0.3, 0.33, "Dark")
        ucyl_y(b, x, -0.05, 0.25, 0.8, 0.03, "Steel", 6)                         # stools
        ucyl_y(b, x, -0.05, 0.8, 0.86, 0.19, "Blue", 10)
    # Big screen facing the lane (-Z) for the pit board text
    ubox(b, -0.95, 0.95, 1.35, 2.45, -0.47, -0.42, "Dark")
    ubox(b, -0.88, 0.88, 1.42, 2.38, -0.475, -0.47, "Screen")
    return b


# =============================================================================
# GRANDSTAND
# =============================================================================
ROWS, ROW_D, ROW_H, SEAT_W = 6, 1.0, 0.5, 0.55


def person(b, x, y, z, rng):
    """Seated spectator facing -Z (toward the track). y = seat height."""
    shirt, skin = rng.choice(SHIRTS), rng.choice(SKINS)
    lean = rng.uniform(-0.04, 0.04)
    ubox(b, x - 0.2, x + 0.2, y, y + 0.55, z - 0.12 + lean, z + 0.14 + lean, shirt)          # torso
    ubox(b, x - 0.1, x + 0.1, y + 0.58, y + 0.8, z - 0.1 + lean, z + 0.1 + lean, skin)       # head
    # Quest: no legs (hidden behind the seat back of the row in front, and a third of the crowd's triangles)
    if PC:
        ubox(b, x - 0.18, x + 0.18, y - 0.05, y + 0.1, z - 0.42, z - 0.1, "Navy" if rng.random() < 0.6 else "Khaki")  # legs
    if rng.random() < 0.12:                                                                   # arm up, cheering
        ubox(b, x + 0.18, x + 0.28, y + 0.45, y + 1.05, z - 0.05, z + 0.05, shirt)


def block_crowd(b, x0, y, z, rng):
    """Far-bay crowd: one box per two seats (shirt colour front, skin-coloured top strip)."""
    shirt = rng.choice(SHIRTS)
    ubox(b, x0 + 0.06, x0 + 2 * SEAT_W - 0.06, y, y + 0.55, z - 0.12, z + 0.14, shirt)
    ubox(b, x0 + 0.2, x0 + 2 * SEAT_W - 0.2, y + 0.58, y + 0.78, z - 0.08, z + 0.08, rng.choice(SKINS))


def build_grandstand(name, seed, far=False):
    rng = random.Random(seed)
    b = MeshBuilder(name)
    hw = 5.0
    for i in range(ROWS):
        z0, z1, top = i * ROW_D, (i + 1) * ROW_D, (i + 1) * ROW_H
        ubox(b, -hw, hw, 0.0, top, z0, z1, "Concrete")                       # step
        ubox(b, -hw, hw, top, top + 0.42, z0 + 0.35, z0 + 0.75, "SeatGrey")  # bench seat block
        ubox(b, -hw, hw, top + 0.42, top + 0.8, z0 + 0.75, z0 + 0.82, "Blue")  # seat back band
        n = int(2 * hw / SEAT_W)
        if far:
            for k in range(n // 2):
                if rng.random() < 0.8:
                    block_crowd(b, -hw + 2 * k * SEAT_W, top + 0.42, z0 + 0.58, rng)
            continue
        for k in range(n):
            if rng.random() < 0.72:
                x = -hw + (k + 0.5) * SEAT_W + rng.uniform(-0.05, 0.05)
                person(b, x, top + 0.42, z0 + 0.58, rng)
    back = ROWS * ROW_D
    ubox(b, -hw, hw, 0.0, ROWS * ROW_H + 2.6, back, back + 0.2, "ConcreteDk")   # back wall
    # Sloped roof on posts
    uquad_loft(b, [[(x, 5.6, 0.2), (x, 5.75, 0.2), (x, 6.75, back + 0.3), (x, 6.6, back + 0.3)]
                   for x in (-hw, hw)], "WallPanel")
    for x in (-2.5, 2.5):
        ubox(b, x - 0.1, x + 0.1, ROWS * ROW_H, 6.6, back - 0.15, back + 0.05, "Steel")
        uquad_loft(b, [[(x - 0.05, 6.55, back - 0.1), (x + 0.05, 6.55, back - 0.1),
                        (x + 0.05, 5.65, 0.4), (x - 0.05, 5.65, 0.4)],
                       [(x - 0.05, 6.45, back - 0.1), (x + 0.05, 6.45, back - 0.1),
                        (x + 0.05, 5.58, 0.4), (x - 0.05, 5.58, 0.4)]], "Steel")
    # Front railing
    for x in (-4.5, -1.5, 1.5, 4.5):
        ubox(b, x - 0.025, x + 0.025, 0.0, 1.0, -0.15, -0.1, "Steel")
    ubox(b, -hw, hw, 0.95, 1.0, -0.16, -0.09, "Steel")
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
    print(f"[ENV] exported {filename}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    clear_scene()
    _TMP_MATS.clear()
    pal = make_palette_material(make_palette_image())
    special = {"Team": make_flat_material("ENV_Team", "1648D0", 0.4),
               "Glow": make_flat_material("ENV_Glow", "FFFFFF", 0.2)}

    def fin(builder, bevel=0.006):
        return finalize(builder.build(), bevel, pal, special)

    garage = fin(build_garage("Garage"))
    garage_c = fin(build_garage("Garage_Closed", closed=True))
    wall_bevel = 0.004 if PC else 0.0               # Quest: no bevel on the repeated walls (triangle budget)
    pit_wall = fin(build_pit_wall(), wall_bevel)
    stand = fin(build_timing_stand(), 0.004)
    add_empty_u("PitBoard_Screen", (0.0, 1.9, -0.48), stand)
    track_wall = fin(build_track_wall(), wall_bevel)
    gs_a = fin(build_grandstand("Grandstand_10m_A", 1), 0.0)     # no bevel: keeps the crowd cheap
    gs_b = fin(build_grandstand("Grandstand_10m_B", 2), 0.0)
    gs_far = fin(build_grandstand("Grandstand_10m_Far", 3, far=True), 0.0)

    pieces = [(garage, "Garage.fbx"), (garage_c, "Garage_Closed.fbx"), (pit_wall, "PitWall_4m.fbx"),
              (stand, "TimingStand.fbx"), (track_wall, "TrackWall_4m.fbx"),
              (gs_a, "Grandstand_10m_A.fbx"), (gs_b, "Grandstand_10m_B.fbx"),
              (gs_far, "Grandstand_10m_Far.fbx")]
    for ob, fn in pieces:
        export_fbx(ob, fn)

    # Preview layout in the .blend (matches the Unity layout)
    layout = []
    def place(src, x, z, name):
        o = src.copy()
        o.name = name
        o.location = U((x, 0, z))
        bpy.context.scene.collection.objects.link(o)
        layout.append(o)
    for x in (-24, -12, 12, 24):
        place(garage, x, -4, f"Prev_Garage_{x}")
    for x in (-36, 36):
        place(garage_c, x, -4, f"Prev_GarageClosed_{x}")
    for k in range(-10, 10):
        place(pit_wall, k * 4 + 2, 9.5, f"Prev_PitWall_{k}")
        place(track_wall, k * 4 + 2, 24.0, f"Prev_TrackWall_{k}")
    for k in range(-4, 4):
        place(gs_a if k % 2 else gs_b, k * 10 + 5, 27.0, f"Prev_Grandstand_{k}")
    garage.location = U((0, 0, -4))
    stand.location = U((0, 0, 8.75))
    for ob in (garage_c, pit_wall, track_wall, gs_a, gs_b, gs_far):
        ob.location = U((0, -50, 0))             # originals parked out of the way
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC_DIR / "Environment.blend"), copy=True)
    for ob, fn in pieces:
        print(f"[ENV]   {fn}: {len(ob.data.polygons)} triangles")
    print(f"[ENV] done -> {OUT_DIR}")


if __name__ == "__main__":
    main()
