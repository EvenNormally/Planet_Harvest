"""Materials in the drawing style of the game: flat, saturated colours, soft toon light, cloth, painted metal, glass, pixel display.

Patterns read the attributes "rest" and "restn" (place and normal in the rest pose), so nothing swims when the figure moves.
"panel" is a signed distance to the border of the dark cloth, "fold" the height of the modelled folds."""
import bpy

from wesen import P

DARK = "#4F453F"
CREAM = "#DDBF94"
GLOW = "#38E8F2"  # light bars, the same on every pack


def rgb(h, k=1.0):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) * k for v in c) + (1.0,)


class Nodes:
    """Small shorthand for node trees: every call returns an output socket."""

    def __init__(self, name):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.t = self.mat.node_tree
        self.bsdf = self.t.nodes["Principled BSDF"]

    def node(self, kind, inputs=(), out=0, **props):
        n = self.t.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        for key, v in (inputs.items() if isinstance(inputs, dict) else enumerate(inputs)):
            self.put(n.inputs[key], v)
        return n.outputs[out]

    def put(self, socket, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.t.links.new(v, socket)
        elif v is not None:
            socket.default_value = v

    def math(self, op, a, b=None, c=None, clamp=False):
        return self.node('ShaderNodeMath', [a, b, c], operation=op, use_clamp=clamp)

    def add(self, a, b): return self.math('ADD', a, b)
    def mul(self, a, b): return self.math('MULTIPLY', a, b)

    def step(self, x, a, b, y0=0.0, y1=1.0):
        return self.node('ShaderNodeMapRange', {'Value': x, 'From Min': a, 'From Max': b, 'To Min': y0, 'To Max': y1},
                         interpolation_type='SMOOTHSTEP')

    def mix(self, f, a, b, mode='MIX'):
        n = self.t.nodes.new('ShaderNodeMix')
        n.data_type, n.blend_type = 'RGBA', mode
        for i, v in ((0, f), (6, a), (7, b)):
            self.put(n.inputs[i], v)
        return n.outputs[2]

    def attr(self, name, vector=False):
        return self.node('ShaderNodeAttribute', out=1 if vector else 2, attribute_name=name)

    def split(self, v):
        n = self.t.nodes.new('ShaderNodeSeparateXYZ')
        self.put(n.inputs[0], v)
        return n.outputs

    def noise(self, scale, detail=3.0, rough=0.55, at=None):
        return self.node('ShaderNodeTexNoise', {'Vector': at or self.attr("rest", True), 'Scale': scale, 'Detail': detail,
                                                'Roughness': rough})

    def bump(self, height, distance, strength=1.0, normal=None):
        return self.node('ShaderNodeBump', {'Height': height, 'Distance': distance, 'Strength': strength, 'Normal': normal})

    def weave(self, period):
        """Plain weave, projected from three sides."""
        k = 6.28318 / period
        x, y, z = self.split(self.attr("rest", True))
        nx, ny, nz = self.split(self.attr("restn", True))
        s = [self.math('SINE', self.mul(v, k)) for v in (x, y, z)]
        w = [self.math('POWER', self.math('ABSOLUTE', v), 4) for v in (nx, ny, nz)]
        total = self.add(self.add(w[0], w[1]), self.add(w[2], 1e-4))
        h = self.add(self.add(self.mul(self.mul(s[1], s[2]), w[0]), self.mul(self.mul(s[0], s[2]), w[1])), self.mul(self.mul(s[0], s[1]), w[2]))
        return self.math('DIVIDE', h, total)

    def set(self, **inputs):
        for k, v in inputs.items():
            self.put(self.bsdf.inputs[k.replace("_", " ")], v)
        return self.mat


# ------------------------------------------------------------------ the light of the game
SUN = (0.42, 0.66, 0.62)            # towards the sun, x right, y in front of the figure, z up
SKY, GROUND = (.62, .74, .95, 1), (.60, .47, .38, 1)


def toon(n, base, specular=0.0, smooth=.3, metallic=0.0, normal=None, alpha=None):
    """The stylised light of the game (Art/Shaders/PlanetToon.hlsl) as nodes: soft terminator, violet shadow side, sky and
    ground light, stepped highlight, painted toy metal. Needs EEVEE (Shader to RGB)."""
    t = n.t
    geo = t.nodes.new('ShaderNodeNewGeometry')
    normal = normal or geo.outputs["Normal"]
    dot = lambda a, b: n.node('ShaderNodeVectorMath', [a, b], out=1, operation='DOT_PRODUCT')
    length = sum(v * v for v in SUN) ** .5
    sun = tuple(v / length for v in SUN)
    up = n.split(normal)[2]
    ndl = dot(normal, sun)
    lamp = n.node('ShaderNodeShaderToRGB', [n.node('ShaderNodeBsdfDiffuse', {'Color': (1, 1, 1, 1), 'Normal': normal})])
    lit = n.step(n.split(lamp)[0], 0.0, .30)
    ao = n.node('ShaderNodeAmbientOcclusion', {'Distance': .16, 'Normal': normal}, out=1, samples=12)
    ao = n.step(ao, .15, .95)
    tint = lambda c, by: n.mix(1.0, c, by, 'MULTIPLY')
    grey = lambda v: n.node('ShaderNodeCombineXYZ', [v, v, v])
    shade = tint(base, (.42, .38, .62, 1))
    sunny = tint(base, grey(n.add(.80, n.mul(.30, n.math('MAXIMUM', ndl, 0)))))
    colour = n.mix(n.mul(lit, n.add(.4, n.mul(ao, .6))), shade, sunny)
    colour = tint(colour, grey(n.add(.55, n.mul(ao, .45))))
    ambient = n.mix(n.step(up, -1, 1), GROUND, SKY)
    colour = n.mix(1.0, colour, tint(tint(base, ambient), grey(n.mul(ao, .34))), 'ADD')
    view = geo.outputs["Incoming"]
    if specular:
        half = n.node('ShaderNodeVectorMath', [n.node('ShaderNodeVectorMath', [view, sun], operation='ADD')], operation='NORMALIZE')
        power = 2 ** (3 + smooth * 8)
        spot = n.mul(n.math('POWER', n.math('MAXIMUM', dot(normal, half), 0), power), (power + 2) / 8)
        spot = n.mul(n.step(spot, .08, .6), n.mul(lit, 1.5 * specular))
        facing = n.math('MAXIMUM', dot(normal, view), 0)
        grazing = n.math('POWER', n.math('SUBTRACT', 1.0, facing, clamp=True), 3)
        if metallic:
            # sky above, ground below and a soft horizon between them, mirrored in the paint
            mirror = n.node('ShaderNodeVectorMath', [n.node('ShaderNodeVectorMath', [view], operation='SCALE'), normal], operation='REFLECT')
            t.nodes[-2].inputs[3].default_value = -1.0
            mz = n.split(mirror)[2]
            env = n.mix(n.step(mz, -.05, .22), (.34, .25, .24, 1), (.95, .98, 1.05, 1))
            env = n.mix(n.step(mz, .35, .95), env, (1.35, 1.40, 1.50, 1))
            colour = n.mix(metallic * .55, colour, tint(tint(base, env), grey(n.add(.45, n.mul(ao, .75)))))
        tone = n.mix(metallic, (1, 1, 1, 1), n.mix(.35, base, (1, 1, 1, 1)))
        colour = n.mix(1.0, colour, tint(tone, grey(spot)), 'ADD')
        colour = n.mix(1.0, colour, tint(SKY, grey(n.mul(grazing, .45 * specular))), 'ADD')
    out = n.node('ShaderNodeEmission', {'Color': colour})
    if alpha is not None:
        out = n.node('ShaderNodeMixShader', [alpha, n.node('ShaderNodeBsdfTransparent'), out])
    n.put(t.nodes["Material Output"].inputs[0], out)
    t.nodes.remove(n.bsdf)
    n.mat.diffuse_color = (.8, .8, .8, 1)
    return n.mat


def cloth(name, colour, dark=None):
    """Thick, soft suit cloth: matt, big folds with painted ridges and valleys, panels sewn in with fat stitches."""
    n = Nodes(name)
    base = rgb(colour)
    weave = n.weave(.017)
    normal = None
    groove = stitch = None
    if dark:
        panel = n.attr("panel")
        base = n.mix(n.step(panel, .0012, -.0012), base, rgb(dark))
        groove = n.step(n.math('ABSOLUTE', panel), .001, .0085)
        row = n.step(n.math('ABSOLUTE', n.math('SUBTRACT', panel, .0150)), .0034, .0020)
        stitch = n.mul(row, n.step(n.math('SINE', n.mul(n.attr("run"), 6.28318 / .026)), -.35, -.10))
    fold = n.attr("fold")
    base = n.mix(n.mul(n.step(fold, .0005, .0080), .60), base, n.mix(1.0, base, (*P.light, 1), 'MULTIPLY'))
    base = n.mix(n.mul(n.step(fold, -.0005, -.0085), .75), base, n.mix(1.0, base, (*P.dark, 1), 'MULTIPLY'))
    base = n.mix(n.step(weave, -.5, .5, .10, 0), base, n.mix(1.0, base, (.55, .45, .45, 1), 'MULTIPLY'))
    if dark:
        base = n.mix(n.math('SUBTRACT', 1.0, groove), base, n.mix(1.0, base, (.42, .32, .34, 1), 'MULTIPLY'))
        base = n.mix(stitch, base, rgb(P.stitch))
    normal = n.bump(weave, .0006, .25)
    if dark:
        normal = n.bump(n.add(groove, n.mul(stitch, .5)), .0050, .9, normal)
    return toon(n, base, normal=normal)


def webbing(name, colour):
    n = Nodes(name)
    w = n.weave(.015)
    base = n.mix(n.step(w, -.5, .5, .30, 0), rgb(colour), rgb(colour, .5))
    return toon(n, base, normal=n.bump(w, .0010, .3))


def plain(name, colour, specular=.15, smooth=.35, soft=.25):
    """One clean colour, a little darker towards the lower side like brushed on by hand."""
    n = Nodes(name)
    base = n.mix(n.step(n.noise(5, 1), .40, .65, 0, soft), rgb(colour), n.mix(1.0, rgb(colour), (.80, .72, .74, 1), 'MULTIPLY'))
    return toon(n, base, specular, smooth)


def scratches(n, size, share, width, layer):
    """Drawn scratches: at most one tapering pair of strokes per square of `size` metres, seen from the nearest of three sides.
    Returns the stroke and its shadow, both 0..1."""
    sub = lambda a, b: n.math('SUBTRACT', a, b)
    x, y, z = n.split(n.attr("rest", True))
    nx, ny, nz = [n.math('ABSOLUTE', v) for v in n.split(n.attr("restn", True))]
    side = n.math('GREATER_THAN', nx, n.math('MAXIMUM', ny, nz))
    top = n.mul(n.math('GREATER_THAN', nz, ny), sub(1.0, side))
    pick = lambda a, b, f: n.add(n.mul(a, sub(1.0, f)), n.mul(b, f))
    u, v = pick(x, y, side), pick(z, y, top)
    u, v = n.add(n.math('DIVIDE', u, size), 7.31 * layer + .37), n.add(n.math('DIVIDE', v, size), 3.17 * layer + .11)
    cu, cv = n.math('FLOOR', u), n.math('FLOOR', v)
    key = lambda k: n.node('ShaderNodeCombineXYZ', [cu, cv, n.add(n.add(side, n.mul(top, 2.0)), 10.0 * layer + k)])
    dice = lambda k: n.split(n.node('ShaderNodeTexWhiteNoise', {'Vector': key(k)}, out=1, noise_dimensions='3D'))
    r1, r2, r3 = dice(.5)
    q1, q2, _ = dice(4.5)
    a = sub(sub(u, cu), n.add(.38, n.mul(r1, .24)))
    b = sub(sub(v, cv), n.add(.38, n.mul(r2, .24)))
    turn = n.mul(r3, 3.14)
    c, s = n.math('COSINE', turn), n.math('SINE', turn)
    along, across = n.add(n.mul(a, c), n.mul(b, s)), sub(n.mul(b, c), n.mul(a, s))
    across = n.add(across, n.mul(n.mul(along, along), .35))
    reach = n.add(.12, n.mul(q1, .22))
    there = n.math('LESS_THAN', q2, share)

    def stroke(shift, slide, scale, fat):
        t = n.math('DIVIDE', n.math('ABSOLUTE', sub(along, slide)), n.mul(reach, scale))
        w = n.mul(n.math('MAXIMUM', sub(1.0, n.mul(t, t)), 0), width / size * fat)
        d = n.math('ABSOLUTE', sub(across, shift))
        return n.mul(n.mul(n.step(sub(d, w), .0002 / size, -.0004 / size), n.math('LESS_THAN', t, 1.0)), there)
    gap = 3.4 * width / size
    line = n.math('MAXIMUM', stroke(0, 0, 1.0, 1.0), stroke(gap, .05, .55, .7))
    return line, n.math('MAXIMUM', stroke(-.9 * width / size, 0, 1.0, 1.2), stroke(gap - .7 * width / size, .05, .55, .9))


def worn(name, colour, bare, mark, chips=1.0, amount=1.0, dust=1.0):
    """Matt paint that has been used: faded patches, chipped edges down to `bare`, drawn scratches in `mark`, dirt in the grooves,
    planet dust from the boots upwards. No highlight at all. Reads the attribute "edge" (convex > 0, grooves < 0, metres)."""
    n = Nodes(name)
    base = rgb(colour)
    by = lambda f, c: n.mix(f, base, n.mix(1.0, base, c, 'MULTIPLY'))
    base = by(n.step(n.noise(5, 2), .42, .70, 0, .28), (.78, .72, .74, 1))
    base = n.mix(n.step(n.noise(8.5, 2, at=None), .50, .75, 0, .035), base, rgb("#E8D3B4"))
    edge = n.attr("edge")
    base = by(n.step(edge, -.0003, -.0014, 0, .55), (.40, .32, .32, 1))
    # light rubbed edge, inside it bare chips with a ragged outline
    ragged = n.add(n.mul(edge, 1000.0), n.mul(n.add(n.noise(26, 3, .6), -.5), 5.2 * chips))
    base = n.mix(n.step(ragged, 1.35, 1.75, 0, .28), base, rgb(mark))
    chip = n.mul(n.step(ragged, 2.05, 2.20), n.step(edge, .0004, .0006))
    base = n.mix(chip, base, rgb(bare))
    for size, share, width, layer in ((.170, .34, .00170, 1), (.105, .20, .00120, 2), (.060, .09, .00095, 3)):
        line, shadow = scratches(n, size, share * amount, width, layer)
        base = by(n.mul(shadow, .60), (.42, .34, .36, 1))
        base = n.mix(n.mul(line, .85), base, rgb(mark))
    z = n.split(n.attr("rest", True))[2]
    height = n.add(z, n.mul(n.add(n.noise(9, 3), -.5), .42))
    base = n.mix(n.mul(n.step(height, .40, .02), .27 * dust), base, rgb("#A9835F"))
    return toon(n, base)


def metal(name, colour, smooth=.55, metallic=1.0):
    n = Nodes(name)
    return toon(n, rgb(colour), .75, smooth, metallic)


def lacquer(name, colour):
    """Painted metal shell: mirrored sky, one clean highlight, dark joints between the plates."""
    n = Nodes(name)
    away = n.math('MINIMUM', n.add(n.math('ABSOLUTE', n.attr("seam")), n.attr("seamoff")),
                  n.add(n.math('ABSOLUTE', n.attr("joint")), n.attr("jointoff")))
    line = n.step(away, .0012, .0040)
    base = n.mix(line, rgb(colour, .22), rgb(colour))
    base = n.mix(n.mul(n.step(away, .0085, .0045), n.mul(line, .55)), base, rgb(P.edge))  # bright edge beside the joint
    return toon(n, base, .85, .62, .80, normal=n.bump(line, .0030, 1.0))


def glass(name, tint="#8FD6E6", alpha=.018, streaks=True):
    """Clear glass as in the game (SH_CharacterGlass): almost invisible in front, bright at the edges, one hard highlight and
    two painted reflections."""
    n = Nodes(name)
    geo = n.t.nodes.new('ShaderNodeNewGeometry')
    dot = lambda a, b: n.node('ShaderNodeVectorMath', [a, b], out=1, operation='DOT_PRODUCT')
    facing = n.math('ABSOLUTE', dot(geo.outputs["Normal"], geo.outputs["Incoming"]))
    grazing = n.math('POWER', n.math('SUBTRACT', 1.0, facing, clamp=True), 2.5)
    a = n.add(alpha, n.mul(grazing, .60))
    if streaks:
        x, y, z = n.split(n.attr("rest", True))
        u = n.add(n.mul(x, .87), n.mul(n.add(z, -1.66), -.50))
        broad = n.mul(n.step(u, -.122, -.116), n.step(u, -.074, -.080))
        thin = n.mul(n.step(u, -.060, -.055), n.step(u, -.040, -.045))
        band = n.mul(n.math('MAXIMUM', broad, thin), n.step(z, 1.60, 1.70))
        a = n.add(a, n.mul(band, .34))
    half = n.node('ShaderNodeVectorMath', [n.node('ShaderNodeVectorMath', [geo.outputs["Incoming"], SUN], operation='ADD')], operation='NORMALIZE')
    spot = n.step(n.math('POWER', n.math('MAXIMUM', dot(geo.outputs["Normal"], half), 0), 160), .45, .60)
    a = n.math('MINIMUM', n.add(a, n.mul(spot, .85)), 1.0)
    colour = n.mix(n.step(a, alpha, .5), rgb(tint), (.93, .98, 1, 1))
    out = n.node('ShaderNodeMixShader', [n.mul(a, n.math('SUBTRACT', 1.0, geo.outputs["Backfacing"])), n.node('ShaderNodeBsdfTransparent'),
                                         n.node('ShaderNodeEmission', {'Color': colour})])
    n.put(n.t.nodes["Material Output"].inputs[0], out)
    n.t.nodes.remove(n.bsdf)
    n.mat.surface_render_method = 'BLENDED'
    n.mat.use_backface_culling = True
    n.mat.use_transparent_shadow = True
    return n.mat


def display(name, image):
    n = Nodes(name)
    uv = n.node('ShaderNodeUVMap', uv_map="Gesicht")
    tex = n.t.nodes.new('ShaderNodeTexImage')
    tex.image, tex.interpolation, tex.extension = image, 'Linear', 'CLIP'
    n.t.links.new(uv, tex.inputs[0])
    out = n.node('ShaderNodeEmission', {'Color': n.mix(1.0, rgb("#0C0D10"), tex.outputs[0], 'ADD')})
    n.put(n.t.nodes["Material Output"].inputs[0], out)
    n.t.nodes.remove(n.bsdf)
    return n.mat


def glow(name, colour, strength):
    n = Nodes(name)
    n.put(n.t.nodes["Material Output"].inputs[0], n.node('ShaderNodeEmission', {'Color': rgb(colour), 'Strength': strength}))
    n.t.nodes.remove(n.bsdf)
    return n.mat


def face_image():
    """The face of the reference as soft square pixels with gaps between them."""
    import numpy as np
    cell, w, h = 24, len(P.face[0]), len(P.face)
    px = np.zeros((h * cell, w * cell, 4), dtype=np.float32)
    px[..., 3] = 1
    yy, xx = np.mgrid[0:cell, 0:cell]
    d = np.maximum(np.abs(xx - cell / 2 + 0.5), np.abs(yy - cell / 2 + 0.5))
    dot = np.clip((cell * 0.45 - d) / 1.5, 0, 1)
    c = rgb(P.glow)
    for r, row in enumerate(P.face):
        for k, mark in enumerate(row):
            level = 1.15 if mark == "#" else 0.004
            y = (h - 1 - r) * cell
            for ch in range(3):
                px[y:y + cell, k * cell:(k + 1) * cell, ch] = dot * c[ch] * level
    img = bpy.data.images.new("Gesicht", w * cell, h * cell, float_buffer=True)
    img.colorspace_settings.name = 'Linear Rec.709'
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img
