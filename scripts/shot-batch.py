"""Run a list of --shot commands, several at a time.
Usage (repo root):  python scripts/shot-batch.py [-j N] <list file> <client exe> <out dir>
  list file  one shot per line: "<name> <--shot arguments>" (no quotes; lines that start with # and empty lines are skipped). scripts/shot-suite.txt is the full suite.
  client exe the exe to run, e.g. MushTown.Client/bin/Debug/net10.0-windows/MushTown.Client.exe (an old build for an old-against-new compare)
  out dir    gets <name>.png, <name>.log (the output of the exe), times.txt ("<name> <milliseconds> <exit code>", sorted by name) and summary.txt.
             A png of an earlier run of the same name is deleted first, so a shot that crashes cannot leave an old png behind.
  -j N       how many exes run at the same time. Default: a quarter of the CPU threads, at most 8. The pngs do not depend on it.
FILTER=<regex> runs only the names that match (set it in the environment).
SDL_DIRECTINPUT_ENABLED=0 is set for the exes (the shot does not use game controllers; SDL then skips looking for them, about 0.4 s per shot). It does not change the png.
  To run without it: set SDL_DIRECTINPUT_ENABLED=1 in the environment.
Run the old exe and the new exe into two out dirs, then: python scripts/shot-compare.py <old dir> <new dir>
A shot is always 1366x768, whatever the screen is, so the two runs need not be made on the same display setting.
The pictures are always png (the compare is byte for byte; the client also saves jpg for a .jpg name, but this script does not use it)."""
import os
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

args = sys.argv[1:]
jobs = max(1, min(8, (os.cpu_count() or 4) // 4))
if args[:1] == ["-j"]:
    jobs = int(args[1])
    args = args[2:]
if len(args) != 3:
    sys.exit("usage: python scripts/shot-batch.py [-j N] <list file> <client exe> <out dir>")
list_file, exe, out = args[0], os.path.abspath(args[1]), os.path.abspath(args[2])
os.makedirs(out, exist_ok=True)
env = dict(os.environ)
env.setdefault("SDL_DIRECTINPUT_ENABLED", "0")
name_filter = re.compile(os.environ.get("FILTER", "."))

with open(list_file) as f:
    lines = [line.split() for line in f if line.strip() and not line.lstrip().startswith("#")]
shots = [words for words in lines if name_filter.search(words[0])]


def run_one(words):
    name = words[0]
    png = os.path.join(out, name + ".png")
    if os.path.exists(png):
        os.remove(png)
    t0 = time.monotonic()
    done = subprocess.run([exe, "--shot", png, *words[1:]], env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    with open(os.path.join(out, name + ".log"), "wb") as log:
        log.write(done.stdout)
    return name, round((time.monotonic() - t0) * 1000), done.returncode


wall0 = time.monotonic()
with ThreadPoolExecutor(jobs) as pool:
    rows = sorted(pool.map(run_one, shots))
wall = time.monotonic() - wall0
with open(os.path.join(out, "times.txt"), "w") as f:
    f.writelines(f"{name} {ms} {code}\n" for name, ms, code in rows)
total = sum(ms for _, ms, _ in rows)
bad = sum(1 for _, _, code in rows if code != 0)
summary = f"{len(rows)} shots, {bad} with a non-zero exit code, {jobs} at a time, wall {wall:.1f} s, one shot {total / len(rows) / 1000:.2f} s on average (sum {total / 1000:.1f} s)"
with open(os.path.join(out, "summary.txt"), "w") as f:
    f.write(summary + "\n")
print(summary)
