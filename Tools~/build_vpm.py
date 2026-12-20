"""Builds what the VRChat Creator Companion installs the exporter from: the package's .zip and the listing.

    python Tools~/build_vpm.py [--listing old.json] [--author-email address] [--output folder, else Release~]

Writes <name>-<version>.zip, for the GitHub release of that version, and index.json, for GitHub Pages. --listing is the
index.json that is online now: its versions are kept, so that people can stay on one. A version that is in it already is
refused when its .zip would be another one: what was released does not change.

The Companion's documentation asks for the author's e-mail address, which becomes public. It is only put in when given.
Nothing is sent anywhere. See Documentation~/development.md.
"""
import argparse
import hashlib
import io
import json
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPOSITORY = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox"
PAGES = "https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json"
LISTING = {
    "name": "VRChat avatar to S&box",
    "id": "com.nicrolixx.listing",
    "url": PAGES,
    "author": "Nicrolixx",
}

# The same files make the same .zip, whenever it is built
DATE = (2020, 1, 1, 0, 0, 0)
LEFT_OUT = {"Tools~", "Tests~", "Release~", "FaceBridge~", "SandboxAddon~", "SandboxBaker~", "__pycache__"}


def files():
    """Every file of the package, the documentation included."""
    for folder, folders, names in os.walk(ROOT):
        folders[:] = sorted(f for f in folders if not f.startswith(".") and f not in LEFT_OUT)
        for name in sorted(names):
            if name.startswith(".") or name.endswith((".unitypackage", ".log", ".zip")):
                continue
            path = os.path.join(folder, name)
            yield os.path.relpath(path, ROOT).replace("\\", "/"), path


def build_zip(manifest):
    raw = io.BytesIO()
    names = set()
    with zipfile.ZipFile(raw, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name, path in files():
            names.add(name)
            data = json.dumps(manifest, indent=2, ensure_ascii=False).encode("utf-8") if name == "package.json" else open(path, "rb").read()
            info = zipfile.ZipInfo(name, DATE)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, data)

    # Unity cannot write a .meta into an installed package: it would leave the file out
    for name in sorted(names):
        hidden = any(part.endswith("~") for part in name.split("/"))
        if not hidden and not name.endswith(".meta") and name + ".meta" not in names:
            sys.exit("No .meta file for %s: open the package once in Unity so it writes one." % name)
    return raw.getvalue()


def main():
    options = argparse.ArgumentParser(description="Builds the VPM .zip and listing.")
    options.add_argument("--listing", help="the index.json that is online now")
    options.add_argument("--author-email", help="published in the listing and the package")
    options.add_argument("--output", default=os.path.join(ROOT, "Release~"))
    options = options.parse_args()

    manifest = json.load(open(os.path.join(ROOT, "package.json"), encoding="utf-8"))
    name, version = manifest["name"], manifest["version"]
    if options.author_email:
        manifest["author"]["email"] = options.author_email
    manifest["url"] = "%s/releases/download/v%s/%s-%s.zip" % (REPOSITORY, version, name, version)
    packed = build_zip(manifest)

    listing = json.load(open(options.listing, encoding="utf-8")) if options.listing else {}
    for key, value in LISTING.items():
        listing.setdefault(key, value)
    versions = listing.setdefault("packages", {}).setdefault(name, {}).setdefault("versions", {})

    entry = dict(manifest, zipSHA256=hashlib.sha256(packed).hexdigest())
    if version in versions and versions[version].get("zipSHA256") != entry["zipSHA256"]:
        sys.exit("Version %s is in the listing with other files: raise the version in package.json." % version)
    versions[version] = entry

    os.makedirs(options.output, exist_ok=True)
    zip_path = os.path.join(options.output, "%s-%s.zip" % (name, version))
    with open(zip_path, "wb") as out:
        out.write(packed)
    with open(os.path.join(options.output, "index.json"), "w", encoding="utf-8", newline="\n") as out:
        json.dump(listing, out, indent=2, ensure_ascii=False)
        out.write("\n")

    print("%s: %d bytes" % (zip_path, len(packed)))
    print("index.json: versions %s" % ", ".join(versions))
    if not options.author_email:
        print("No author e-mail in it (--author-email): the Companion's documentation asks for one.")


if __name__ == "__main__":
    main()
