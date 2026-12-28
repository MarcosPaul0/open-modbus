"""PLAT-12: the zip holds a 64-bit Windows program together with the .NET runtime it needs."""
import json
import struct
import sys
import zipfile

ROOT = "platform-prototype-win-x64/"

with zipfile.ZipFile(sys.argv[1]) as package:
    assert package.testzip() is None, "the zip is corrupt"
    names = set(package.namelist())
    for needed in ("PlatformPrototype.exe", "PlatformPrototype.dll", "hostfxr.dll", "coreclr.dll", "libSkiaSharp.dll", "LEIA-ME.txt"):
        assert ROOT + needed in names, f"{needed} is missing"

    exe = package.read(ROOT + "PlatformPrototype.exe")
    header = struct.unpack_from("<I", exe, 0x3C)[0]
    assert exe[header:header + 4] == b"PE\0\0", "not a Windows program"
    assert struct.unpack_from("<H", exe, header + 4)[0] == 0x8664, "not x64"

    options = json.loads(package.read(ROOT + "PlatformPrototype.runtimeconfig.json"))["runtimeOptions"]
    assert "includedFrameworks" in options and "framework" not in options, "needs .NET installed"

print("PLAT-12 the zip is a self-contained Windows x64 program")
