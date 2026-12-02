"""Builds one Küstenplanet model package headless (parallel-safe, own manifest file):

    "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup \
        --python build_coast.py -- <Category> <module> [ModelName ...]

Example: ... -- CoastHarbor models_coast_harbor
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import coast_common  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
coast_common.build(args[0], args[1])
