"""Builds the figure: blender -b --factory-startup --python bau.py -- [--figur Orange|Blau|Gelb|Gruen] [--fein 1.0] [--bilder a,b] [--proben 48] [--clips] [--blend DATEI]"""
import os
import sys
import time

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


def main():
    import wesen
    wesen.choose(option("--figur", "Orange"))
    import figur
    import szene
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    t = time.time()
    import panzer
    F = (panzer if wesen.P.hard else figur).build(float(option("--fein", 1.0)))
    print("BUILD %.0f s, %d faces" % (time.time() - t, sum(len(o.data.polygons) for o in F.objects)), flush=True)
    kit = bpy.data.collections.new("Figur_" + wesen.P.name)
    bpy.context.scene.collection.children.link(kit)
    for o in [F.rig, *F.objects]:
        bpy.context.scene.collection.objects.unlink(o)
        kit.objects.link(o)
    szene.studio()
    if "--clips" in ARGS:
        import bewegung
        bewegung.bake(F, (option("--nur") or "").split(",") if option("--nur") else None, "--pruefung" in ARGS)
    if option("--blend"):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(option("--blend")), compress=True)
    out = option("--out", os.path.join(HERE, "out"))
    if option("--bilder"):
        szene.eevee((720, 960), int(option("--proben", 48)))
        for name in option("--bilder").split(","):
            t = time.time()
            szene.look(*szene.VIEWS[name])
            szene.shot(os.path.join(out, wesen.P.name + "_" + name + ".png"))
            print("SHOT", name, "%.0f s" % (time.time() - t), flush=True)
    if option("--nah"):  # clip:frame:bone:camera x/y/z offset, close up
        szene.eevee((720, 720), 24)
        for part in option("--nah").split(","):
            clip, frame, bone, off = part.split(":")
            F.rig.animation_data.action = bpy.data.actions[clip]
            bpy.context.scene.frame_set(int(frame))
            at = F.rig.pose.bones[bone].tail
            szene.look([at[i] + float(v) for i, v in enumerate(off.split("/"))], at, 70)
            szene.shot(os.path.join(out, "nah_%s_%s_%s.png" % (clip, frame, bone)))
    if option("--bogen"):  # contact sheets: clip:count,...
        szene.eevee((330, 420), 16)
        rig, s = F.rig, bpy.context.scene
        for part in option("--bogen").split(","):
            clip, count = part.split(":")
            rig.animation_data.action = act = bpy.data.actions[clip]
            for i in range(int(count)):
                s.frame_set(round(act.frame_end * i / int(count)))
                szene.look((3.6, 4.6, 1.5), (0, 0, 1.0), 82)
                szene.shot(os.path.join(out, "bogen", "%s_%s_%02d.png" % (wesen.P.name, clip, i)))


main()
