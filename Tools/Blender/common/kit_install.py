"""Planet Harvest · from a checked build to the project files. Plain Python 3, no Blender needed.

A build writes DIR/<Name>.fbx, DIR/blend/<Name>.blend and DIR/manifest/<Name>.json; stamp() then notes in the manifest what
was checked: "contract" and "audit" ("ok" or what is wrong) and the checksum of the FBX. install() copies only a build with
both marks "ok" and an unchanged FBX. The .meta files in the project are never touched, so GUIDs and references stay.
"""
import hashlib
import json
import os
import shutil

PROJECT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))


def sha256(path):
    with open(path, "rb") as fh:
        return hashlib.sha256(fh.read()).hexdigest()


def stamp(manifest, fbx, problems, audit):
    """problems = contract violations; audit = report of mesh_audit.run or None (not audited)."""
    with open(manifest, encoding="utf-8") as fh:
        entry = json.load(fh)
    entry["contract"] = "violated" if problems else "ok"
    entry["audit"] = "missing" if audit is None else f"{audit['defects']} open findings" if audit["defects"] else "ok"
    entry["sha256"] = sha256(fbx)
    with open(manifest, "w", encoding="utf-8") as fh:
        json.dump(entry, fh, indent=1, ensure_ascii=False)
        fh.write("\n")


def install(tag, module, folder, manifests, blends, stale=(), project=PROJECT):
    """Copies the build of `module` in `folder` into the project; manifests, blends = target folders, stale = other manifest
    folders the importer reads (a second copy there would hide or contradict the new one, it is removed).
    Returns an error text or None."""
    listed = os.path.join(folder, "manifest")
    for file in sorted(os.listdir(listed)) if os.path.isdir(listed) else ():
        if not file.endswith(".json"):
            continue
        with open(os.path.join(listed, file), encoding="utf-8") as fh:
            entry = json.load(fh)
        if entry.get("module") != module:
            continue
        name = entry["name"]
        fbx, blend = os.path.join(folder, name + ".fbx"), os.path.join(folder, "blend", name + ".blend")
        if entry.get("contract") != "ok":
            return f"{name}: did not pass the contract"
        if entry.get("audit") != "ok":
            return f"{name}: audit {entry.get('audit', 'missing')}, fix the findings (or document them in AUDIT_ALLOW) and build it again"
        for path in (fbx, blend):
            if not os.path.isfile(path):
                return f"{path} is missing"
        if sha256(fbx) != entry.get("sha256"):
            return f"{fbx} is not the file that was checked, build it again"
        target = os.path.join(project, *entry["fbx"].split("/"))
        if not os.path.isdir(os.path.dirname(target)):
            return f"{os.path.dirname(target)} does not exist (CATEGORY of the module?)"
        shutil.copyfile(fbx, target)
        for home, source in ((manifests, os.path.join(listed, file)), (blends, blend)):
            os.makedirs(home, exist_ok=True)
            shutil.copyfile(source, os.path.join(home, os.path.basename(source)))
        print(f"[{tag}] installed {target}" + ("" if os.path.isfile(target + ".meta") else "  (new file: open Unity once so that it gets its .meta)"))
        print(f"[{tag}] manifest {os.path.join(manifests, file)}")
        for other in stale:
            old = os.path.join(other, file)
            if os.path.isfile(old) and os.path.normpath(other) != os.path.normpath(manifests):
                os.remove(old)
                print(f"[{tag}] removed the outdated copy {old}")
        return None
    return f"{module}: no manifest in {listed}, build it with --out first"
