"""Small local C# map for Hijack Highway. Requires Python 3.10+."""
import argparse
import hashlib
import json
import re
import os
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
version = "0.9.130"
home = Path(os.environ.get("LOCALAPPDATA", Path.home())) / "HijackHighwayTools"
env = home / ("graphify-" + version)
cli = env / "Scripts/graphify.exe"
cache = home / hashlib.sha256(str(root).encode()).hexdigest()[:12]
args = argparse.ArgumentParser(description=__doc__)
args.add_argument("topic", nargs="?", help="symbol or short query")
args.add_argument("--raw", action="store_true", help="Use Graphify BFS output")
args.add_argument("--refresh", action="store_true")
args.add_argument("--setup", action="store_true")
args.add_argument("--budget", type=int, default=400)
opt = args.parse_args()
if opt.setup:
    subprocess.run([sys.executable, "-m", "venv", env], check=True)
    subprocess.run([env / "Scripts/python.exe", "-m", "pip", "install",
                    "graphifyy==" + version], check=True)
if not cli.exists():
    sys.exit("Run python Tools/map.py --setup or use rg in Assets/_Project/Scripts.")
os.environ["PYTHONUTF8"] = "1"
cache.mkdir(parents=True, exist_ok=True)
files = {}
digest = hashlib.sha256(version.encode())
for folder in ("Assets/_Project/Scripts", "Tests"):
    for path in sorted((root / folder).rglob("*.cs")):
        rel = path.relative_to(root)
        if {"obj", "bin"} & set(rel.parts) or not path.resolve().is_relative_to(root):
            continue
        files[rel] = path.read_bytes()
        digest.update(rel.as_posix().encode() + b"\0" + hashlib.sha256(files[rel]).digest())
graph = cache / (digest.hexdigest() + ".json")
if not files:
    sys.exit("No C# files found.")
if opt.refresh or not graph.exists():
    with tempfile.TemporaryDirectory(dir=cache) as tmp:
        work = Path(tmp)
        for rel, data in files.items():
            (work / rel).parent.mkdir(parents=True, exist_ok=True)
            (work / rel).write_bytes(data)
        result = subprocess.run([cli, "update", "."], cwd=work, capture_output=True)
        built = work / "graphify-out/graph.json"
        if result.returncode or not built.exists():
            sys.exit((result.stdout + result.stderr).decode("utf8", "replace")[-700:])
        built.replace(graph)
    print(f"Indexed {len(files)} C# files.")
if not opt.topic:
    print(f"Ready: {len(files)} C# files.")
    sys.exit()
budget = max(100, min(1500, opt.budget))
if opt.raw:
    sys.exit(subprocess.call([cli, "query", opt.topic, "--graph", graph,
                              "--budget", str(budget)], cwd=cache))
data = json.loads(graph.read_bytes())
nodes = {n["id"]: n for n in data["nodes"]}
term = opt.topic.casefold().strip().removesuffix("()")
matches = set()
groups = {}
def add(path, label):
    short = path.replace("\\", "/").removeprefix("Assets/_Project/Scripts/")
    groups.setdefault(short, {})[label] = None

# Partial C# declarations can be collapsed into a single type by the parser.
pattern = re.compile(rb"\bpartial\s+(?:class|struct|interface)\s+" +
                     re.escape(term.encode()) + rb"\b", re.I)
for rel, source in files.items():
    found = pattern.search(source)
    if found:
        add(rel.as_posix(), "partial@" + str(source[:found.start()].count(b"\n")+1))
for key, n in nodes.items():
    name = n["label"].casefold().removesuffix("()")
    if name == term or name.endswith("." + term):
        matches.add(key)
        add(n["source_file"], n["label"] + "@" + n.get("source_location", ""))
if not matches and not groups:
    sys.exit("No exact symbol. Try --raw or rg -n in Assets/_Project/Scripts.")
for edge in data["links"]:
    a, b = edge["source"], edge["target"]
    if (a in matches) == (b in matches):
        continue
    other = nodes.get(b if a in matches else a)
    if not other or not other.get("source_file") or other["label"].endswith(".cs"):
        continue
    direction = ">" if a in matches else "<"
    add(other["source_file"], direction + edge["relation"] + " " +
        other["label"].removeprefix(opt.topic + ".") + "@" + other.get("source_location", ""))
remaining = budget * 3
for path, labels in groups.items():
    line = path + " " + ", ".join(list(labels)[:4])
    if len(line) > remaining:
        print("... narrow to a method or raise --budget")
        break
    print(line)
    remaining -= len(line) + 1

