"""Planet Harvest · sound kit: recordings by others. Only CC0, each pinned by address and SHA-256.

    python3 Tools/Audio/fetch_quellen.py                      fetch every pack of quellen.json into Tools/Audio/quellen/
    python3 Tools/Audio/fetch_quellen.py --add <page> <name>  read an OpenGameArt page (the part after /content/), refuse
                                                              anything but CC0, download its files, note them in quellen.json

Tools/Audio/quellen/ is not checked in: the packs stay with their authors, the project ships only what the recipes
made of them. Archives are untrusted: each is unpacked into its own folder, member paths are checked.
"""
import datetime
import hashlib
import html
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.parse
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
LIST = os.path.join(HERE, "quellen.json")
HOME = os.path.join(HERE, "quellen")
AGENT = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15"
AUDIO = (".ogg", ".wav", ".flac", ".mp3", ".aif", ".aiff")


def get(url):
    """Through curl: it uses the certificates of the system (python.org builds on macOS bring none)."""
    done = subprocess.run(["curl", "-sSL", "--fail", "-m", "300", "-A", AGENT, url], capture_output=True)
    if done.returncode != 0:
        raise SystemExit(f"{url}: {done.stderr.decode(errors='replace').strip()}")
    return done.stdout


def load():
    if not os.path.isfile(LIST):
        return {"hinweis": "Fremde Aufnahmen für den Klangbausatz. Nur CC0. Eintragen mit fetch_quellen.py --add.", "pakete": {}}
    with open(LIST, encoding="utf-8") as fh:
        return json.load(fh)


def save(data):
    with open(LIST, "w", encoding="utf-8") as fh:
        json.dump(data, fh, indent=1, ensure_ascii=False)
        fh.write("\n")


def unpack(archive, folder):
    os.makedirs(folder, exist_ok=True)
    lower = archive.lower()
    if lower.endswith(".zip"):
        with zipfile.ZipFile(archive) as pack:
            root = os.path.realpath(folder)
            for member in pack.infolist():
                target = os.path.realpath(os.path.join(folder, member.filename))
                if not target.startswith(root + os.sep) and target != root:
                    raise SystemExit(f"{archive}: member {member.filename} leaves the folder")
            pack.extractall(folder)
    elif lower.endswith((".7z", ".rar", ".tar.gz", ".tgz")):
        subprocess.run(["tar", "-xf", archive, "-C", folder], check=True)
    else:
        shutil.copyfile(archive, os.path.join(folder, os.path.basename(archive)))


def fetch(name, pack):
    folder, store = os.path.join(HOME, name), os.path.join(HOME, "_archive", name)
    stamp = os.path.join(folder, ".sha256")
    wanted = "\n".join(file["sha256"] for file in pack["dateien"])
    if os.path.isfile(stamp) and open(stamp).read() == wanted:
        return
    if os.path.isdir(folder):
        shutil.rmtree(folder)
    os.makedirs(store, exist_ok=True)
    for file in pack["dateien"]:
        local = os.path.join(store, urllib.parse.unquote(file["url"].rsplit("/", 1)[1]))
        if not os.path.isfile(local) or hashlib.sha256(open(local, "rb").read()).hexdigest() != file["sha256"]:
            body = get(file["url"])
            if hashlib.sha256(body).hexdigest() != file["sha256"]:
                raise SystemExit(f"{name}: {file['url']} is not the file that was registered (SHA-256 differs)")
            with open(local, "wb") as fh:
                fh.write(body)
        unpack(local, folder)
    with open(stamp, "w") as fh:
        fh.write(wanted)
    count = sum(1 for _, _, files in os.walk(folder) for f in files if f.lower().endswith(AUDIO))
    print(f"[quellen] {name}: {count} Aufnahmen")


def add(page, name):
    data = load()
    address = "https://opengameart.org/content/" + page
    text = get(address).decode("utf-8", "replace")
    licences = re.findall(r"class='license-name'>([^<]+)<", text)
    if licences != ["CC0"]:
        raise SystemExit(f"{page}: Lizenz {licences or 'nicht gefunden'}, nur CC0 wird angenommen")
    title = re.search(r"<title>([^<|]+)", text)
    author = re.search(r"field-name-author-submitter.*?<a[^>]*>([^<]+)</a>", text, re.S)
    links = sorted(set(re.findall(r"https?://opengameart\.org/sites/default/files/[^\"' ]+\.(?:zip|7z|ogg|wav|flac|mp3)", text)))
    links = [link for link in links if "/audio_preview/" not in link and "/styles/" not in link]
    archives = [link for link in links if link.lower().endswith((".zip", ".7z"))]
    links = archives or links
    if not links:
        raise SystemExit(f"{page}: keine Datei gefunden")
    files = []
    for link in links:
        body = get(link)
        files.append({"url": link, "sha256": hashlib.sha256(body).hexdigest()})
    data["pakete"][name] = {
        "titel": html.unescape(title.group(1)).strip() if title else page,
        "urheber": html.unescape(author.group(1)).strip() if author else "unbekannt",
        "lizenz": "CC0",
        "seite": address,
        "gelesen": datetime.date.today().isoformat(),
        "dateien": files,
    }
    save(data)
    fetch(name, data["pakete"][name])


def main():
    args = sys.argv[1:]
    if args[:1] == ["--add"]:
        add(args[1], args[2])
        return
    for name, pack in load()["pakete"].items():
        fetch(name, pack)


if __name__ == "__main__":
    main()
