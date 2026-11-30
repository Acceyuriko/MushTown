"""Compare two out dirs of scripts/shot-batch.sh byte for byte.
Usage (repo root): python scripts/shot-compare.py <dir A> <dir B> [<nameA>=<nameB> ...]
  Every name in <dir A>/times.txt or <dir B>/times.txt is compared with the same name in the other dir (a name in only one is MISSING). A pair compares the shot nameA of A with the shot nameB of B.
  A shot is SAME when both exit codes are equal and, if a png was written, its raw RGBA bytes and its file bytes are equal.
  A refused argument list writes no png and exits 1 in both: that is SAME too. Exit code 0 with no png is a lie of the exe: DIFFERENT.
Needs Pillow (pip install pillow). Exit code: 1 when some shot is DIFFERENT or MISSING, else 0."""
import os
import sys
from PIL import Image


def exit_codes(folder):
    with open(os.path.join(folder, "times.txt")) as f:
        return {name: int(code) for name, _, code in (line.split() for line in f)}


a_dir, b_dir = sys.argv[1], sys.argv[2]
ca, cb = exit_codes(a_dir), exit_codes(b_dir)
pairs = [p.split("=") for p in sys.argv[3:]] or [[n, n] for n in sorted(ca.keys() | cb.keys())]
bad = 0
for na, nb in pairs:
    pa, pb = os.path.join(a_dir, na + ".png"), os.path.join(b_dir, nb + ".png")
    label = na if na == nb else f"{na} = {nb}"
    if na not in ca or nb not in cb:
        print(f"MISSING   {label}")
        bad += 1
    elif ca[na] != cb[nb]:
        print(f"DIFFERENT {label} (exit code {ca[na]} and {cb[nb]})")
        bad += 1
    elif not os.path.exists(pa) and not os.path.exists(pb):
        if ca[na] == 0:
            print(f"DIFFERENT {label} (exit code 0 but no png in both)")
            bad += 1
        else:
            print(f"SAME      {label} (no png, exit code {ca[na]} in both)")
    elif os.path.exists(pa) != os.path.exists(pb):
        print(f"DIFFERENT {label} (png only in {'A' if os.path.exists(pa) else 'B'})")
        bad += 1
    else:
        a, b = Image.open(pa).convert("RGBA"), Image.open(pb).convert("RGBA")
        same_pixels = a.size == b.size and a.tobytes() == b.tobytes()
        same_file = open(pa, "rb").read() == open(pb, "rb").read()
        print(("SAME      " if same_pixels and same_file else "DIFFERENT ") + label + ("" if same_pixels else " (pixels differ)") + ("" if same_file else " (file bytes differ)"))
        bad += not (same_pixels and same_file)
print(f"{len(pairs)} shots, {len(pairs) - bad} same, {bad} different")
sys.exit(1 if bad else 0)
