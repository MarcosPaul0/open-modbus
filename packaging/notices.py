"""Writes the license of OpenModbus and the notices of what a package carries.

usage: notices.py <published folder> <project.assets.json> <runtime identifier>
"""

import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ACCEPTED = {"MIT", "Apache-2.0"}
MIT = (ROOT / "LICENSE").read_text(encoding="utf-8").split("\n\n", 2)[2]
APACHE = "Licensed under the Apache License, Version 2.0: https://www.apache.org/licenses/LICENSE-2.0"
TEXT_FILE = re.compile(r"^(licen[cs]e|third-?party-?notices?)(\.(txt|md))?$", re.IGNORECASE)


def notice(folder):
    nuspec = next(folder.glob("*.nuspec"))
    metadata = {}
    for element in ET.parse(nuspec).getroot().iter():
        metadata.setdefault(element.tag.rsplit("}", 1)[-1], element)
    name, version = metadata["id"].text, metadata["version"].text
    parts = [f"{name} {version}"]
    owner = metadata.get("copyright")
    parts.append((owner if owner is not None else metadata["authors"]).text)

    texts = [f.read_text(encoding="utf-8-sig", errors="replace").strip() for f in sorted(folder.iterdir()) if TEXT_FILE.match(f.name)]
    license_ = metadata.get("license")
    kind = license_.text if license_ is not None and license_.get("type") == "expression" else None
    if kind is not None and kind not in ACCEPTED:
        sys.exit(f"notices: {name} {version} has the license {kind}, which nobody accepted yet")
    if kind is None and not texts:
        sys.exit(f"notices: {name} {version} does not tell its license")
    if kind is not None:
        parts.append(f"License: {kind}")
    if not texts:
        texts = [MIT if kind == "MIT" else APACHE]
    return "\n\n".join(parts + texts)


def main():
    published, assets, rid = Path(sys.argv[1]), json.loads(Path(sys.argv[2]).read_text(encoding="utf-8")), sys.argv[3]
    caches = [Path(folder) for folder in assets["packageFolders"]]
    target = next(libraries for name, libraries in assets["targets"].items() if name.endswith(f"/{rid}"))

    def folder_of(path):
        return next(cache / path for cache in caches if (cache / path).is_dir())

    # What only takes part in the build does not go in the package.
    names = [name for name, library in target.items()
             if library["type"] == "package" and any(
                 not file.endswith("_._") for kind in ("runtime", "native", "resource") for file in library.get(kind, {}))]
    packages = [folder_of(assets["libraries"][name]["path"]) for name in sorted(names)]
    runtime = json.loads(next(published.glob("*.runtimeconfig.json")).read_text(encoding="utf-8"))
    packages += [folder_of(f"{framework['name'].lower()}.runtime.{rid}/{framework['version']}")
                 for framework in runtime["runtimeOptions"]["includedFrameworks"]]

    fonts = ROOT / "src/OpenModbus.Desktop/Components/Ui/Fonts/JetBrainsMono-OFL.txt"
    inter = ROOT / "packaging/Inter-OFL.txt"
    notices = [notice(folder) for folder in packages]
    notices += [f"{name}\n\n{file.read_text(encoding='utf-8').strip()}" for name, file in (("JetBrains Mono", fonts), ("Inter", inter))]

    (published / "LICENSE.txt").write_text((ROOT / "LICENSE").read_text(encoding="utf-8"), encoding="utf-8")
    separator = f"\n\n{'-' * 78}\n\n"
    (published / "THIRD-PARTY-NOTICES.txt").write_text(
        "OpenModbus carries the works below, each under its own license." + separator + separator.join(notices) + "\n", encoding="utf-8")
    print(f"notices of {len(notices)} works")


main()
