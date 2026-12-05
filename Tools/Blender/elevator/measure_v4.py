"""Planet Harvest · Space Elevator v5: measures the current v4 model (reference for shape and scale).

    blender --background --factory-startup --python Tools/Blender/elevator/measure_v4.py

Imports BlenderExports/SpaceElevator/PlanetHarvest_SpaceElevator_v4.fbx 1:1 into the collection REF_SpaceElevator_v4
and writes the measured values (Unity space, metres) to BlenderExports/SpaceElevator/v5/measure_v4.json.
"""
import json
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import se5_kit as K  # noqa: E402

out = K.import_reference(bpy.context.scene)
data = K.measure_reference(out)
os.makedirs(K.OUT, exist_ok=True)
with open(os.path.join(K.OUT, "measure_v4.json"), "w", encoding="utf-8") as fh:
    json.dump(data, fh, indent=1, ensure_ascii=False)
print("MEASURE", json.dumps(data["summary"], indent=1))
