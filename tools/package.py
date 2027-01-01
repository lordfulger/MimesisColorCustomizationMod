"""Puts the built mod into release/ as a zip. Pushing that to main publishes it on GitHub's Releases tab.

Before: raise the version in MimesisColors.csproj, src/ModMain.cs and thunderstore/manifest.json, describe it in
CHANGELOG.md, then build and test.
"""
import glob, json, os, re, zipfile

os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
read = lambda path: open(path, encoding="utf-8").read()
DLL = "bin/Release/netstandard2.1/MimesisColorCustomization.dll"

version = json.loads(read("thunderstore/manifest.json"))["version_number"]
assert f"<Version>{version}</Version>" in read("MimesisColors.csproj"), "MimesisColors.csproj has another version"
assert f'"Mimesis Color Customization", "{version}"' in read("src/ModMain.cs"), "src/ModMain.cs has another version"
assert re.search(rf"^## {re.escape(version)}$", read("CHANGELOG.md"), re.M), "CHANGELOG.md does not describe this version"
dll = open(DLL, "rb").read()
assert f"{version}.0".encode("utf-16-le") in dll, "the built mod has another version: build it first"

os.makedirs("release", exist_ok=True)
for old in glob.glob("release/*.zip"):
    os.remove(old)
path = f"release/Lordfulger-Mimesis_Color_Customization-{version}.zip"
with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
    for name in ("README.md", "icon.png", "manifest.json"):
        z.write("thunderstore/" + name, name)
    z.writestr("Mods/MimesisColorCustomization.dll", dll)
print(path)
