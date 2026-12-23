"""Planet Harvest · clean shapes for every modelling kit (Blender 5.x): the one place where a drawn shape is tidied.

    sources = Sources(re.compile(r"g\\d\\d_\\w+\\.py$"), skip=(Pen,))      # which files are model modules
    with Scratch(part, sources):                                        # part.bm is an empty bmesh inside the block
        ... draw ONE shape into part.bm ...

On leaving the block the shape is welded (WELD), freed of faces without area and, where a closed body came out inside out,
turned the right way round. Only then does it join the part. A shape never welds itself to a neighbour and a bevel never
sees another shape. Every face remembers where it was drawn (int face layer "src" -> Sources), mesh_audit.py reads that.
"""
import os
import sys

import bmesh

WELD = 1e-5                     # points of ONE shape closer than this are one point (metres)


class Sources(dict):
    """Number in the face layer "src" -> (line, text). The line is that of the innermost frame in a model module that is
    not a method of one of the `skip` classes (drawing pens). A helper file is named together with the module line that
    called it: "g_hilfe_lager.py rack/box < g16_silo.py:210"."""

    def __init__(self, modules, helpers=None, skip=()):
        super().__init__()
        self.modules, self.helpers, self.skip, self.known = modules, helpers, skip, {}

    def clear(self):
        super().clear()
        self.known.clear()

    def here(self):
        f, tool, inner = sys._getframe(1), "?", None
        while f:
            file, name = os.path.basename(f.f_code.co_filename), f.f_code.co_name
            if not isinstance(f.f_locals.get("self"), self.skip):
                if self.modules.search(file):
                    break
                if inner is None and self.helpers is not None and self.helpers.search(file):
                    inner = (file, f.f_lineno, f"{name}/{tool}")
            f, tool = f.f_back, name
        if f is None and inner is None:
            return 0
        key = (inner, f and (os.path.basename(f.f_code.co_filename), f.f_lineno))
        if key not in self.known:
            if inner is None:
                line, text, g, entry = f.f_lineno, f"{f.f_code.co_name}/{tool}", f, os.path.basename(f.f_code.co_filename)
                while g:                                # a model spread over several files: name the file that drew it
                    if self.modules.search(os.path.basename(g.f_code.co_filename)):
                        entry = os.path.basename(g.f_code.co_filename)
                    g = g.f_back
                if entry != key[1][0]:
                    text = f"{key[1][0]} {text}"
            else:
                line, text = inner[1], f"{inner[0]} {inner[2]}" + (f" < {key[1][0]}:{key[1][1]}" if f else "")
            self.known[key] = len(self.known) + 1
            self[self.known[key]] = (line, text)
        return self.known[key]

    def line(self, i):
        return self.get(i, (i, "?"))[0]

    def text(self, i):
        return self.get(i, (i, "?"))[1]


def islands(bm):
    """Faces of a bmesh grouped by connected body."""
    root = list(range(len(bm.verts)))
    bm.verts.index_update()

    def find(a):
        while root[a] != a:
            root[a] = root[root[a]]
            a = root[a]
        return a
    for e in bm.edges:
        a, b = find(e.verts[0].index), find(e.verts[1].index)
        if a != b:
            root[a] = b
    out = {}
    for f in bm.faces:
        out.setdefault(find(f.verts[0].index), []).append(f)
    return list(out.values())


def closed(faces):
    return all(len(e.link_faces) == 2 for f in faces for e in f.edges)


def volume(faces):
    return sum(f.verts[0].co.dot(f.verts[i].co.cross(f.verts[i + 1].co)) for f in faces for i in range(1, len(f.verts) - 1)) / 6


def tidy(bm, weld=WELD):
    """Welds one shape, drops faces without area and loose points, turns closed bodies that are inside out."""
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=weld)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=weld)
    dead = [f for f in bm.faces if f.calc_area() < 1e-12]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    for faces in islands(bm):                           # a closed body that came out inside out
        if closed(faces) and volume(faces) < -1e-12:
            bmesh.ops.reverse_faces(bm, faces=faces)


def join(bm, main, source=0):
    """Copies a tidied shape into the mesh of its part and marks its faces with the place that drew them."""
    src = main.faces.layers.int.get("src") or main.faces.layers.int.new("src")
    new = {v: main.verts.new(v.co) for v in bm.verts}
    order = bm.faces.layers.int.get("order")
    for f in sorted(bm.faces, key=lambda f: f[order]) if order else bm.faces:
        try:
            face = main.faces.new([new[v] for v in f.verts])
        except ValueError:
            continue
        face.material_index = f.material_index
        face.smooth = f.smooth
        face[src] = source
        face.normal_update()                            # Part.finish triangulates concave faces along their normal


class Scratch:
    """See the top of the file. Blocks may be nested: the inner shape joins the outer one. keep_order: the faces join in the
    order they were drawn (for modules that colour the faces of a shape by their number afterwards)."""

    def __init__(self, part, sources=None, keep_order=False):
        self.part, self.sources, self.keep_order = part, sources, keep_order

    def __enter__(self):
        self.source = self.sources.here() if self.sources is not None else 0
        self.main, self.part.bm = self.part.bm, bmesh.new()
        return self.part.bm

    def __exit__(self, kind, value, trace):
        bm, self.part.bm = self.part.bm, self.main
        try:
            if kind is None and len(bm.faces):
                if self.keep_order:
                    order = bm.faces.layers.int.new("order")
                    for i, f in enumerate(bm.faces):
                        f[order] = i
                tidy(bm)
                join(bm, self.main, self.source)
        finally:
            bm.free()
        return False
