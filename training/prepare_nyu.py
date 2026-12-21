"""Build the photo side of the training set from the NYU Depth V2 raw data.

The raw data is published as one zip per room type (tens of GB each, mostly
depth and accelerometer dumps). This reads only the RGB frames it needs with
HTTP range requests: every Nth frame of every home scene, center-cropped to a
square and resized to 256x256.

    python prepare_nyu.py --out /workspace/data/nyu/all --target 26000

Output: <out>/<scene>__<frame>.png. Frames already there are skipped, so the
script can be re-run to continue. split_nyu.py then drops blurred and dark
frames and splits the rest into training and test sets.
"""

import argparse
import io
import struct
import threading
import zlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import requests
from PIL import Image
from remotezip import RemoteZip

BASE = "https://horatio.cs.nyu.edu/mit/silberman/nyu_depth_v2/"

# Room types that also occur in SUNCG houses
ARCHIVES = (
    [f"bathrooms_part{i}.zip" for i in range(1, 5)]
    + [f"bedrooms_part{i}.zip" for i in range(1, 8)]
    + [f"dining_rooms_part{i}.zip" for i in range(1, 3)]
    + [f"kitchens_part{i}.zip" for i in range(1, 4)]
    + [f"living_rooms_part{i}.zip" for i in range(1, 5)]
    + ["home_offices.zip", "studies.zip", "playrooms.zip", "basements.zip"]
)

SIZE = 256
local = threading.local()


def session():
    if not hasattr(local, "session"):
        local.session = requests.Session()
    return local.session


def read_member(url, info):
    """Download and decompress one zip member with a single range request."""
    # The local header repeats the name and may carry a different extra field
    # than the central directory, so ask for some slack and parse it.
    start = info.header_offset
    length = 30 + len(info.filename.encode()) + 256 + info.compress_size
    response = session().get(url, headers={"Range": f"bytes={start}-{start + length - 1}"}, timeout=120)
    response.raise_for_status()
    data = response.content
    if data[:4] != b"PK\x03\x04":
        raise ValueError("not a local file header")
    name_length, extra_length = struct.unpack("<HH", data[26:30])
    body = data[30 + name_length + extra_length :][: info.compress_size]
    return zlib.decompress(body, -15) if info.compress_type == 8 else body


def fetch(url, info, out):
    target = out / info.filename.replace("/", "__").replace(".ppm", ".png")
    if target.exists():
        return "present"
    try:
        image = Image.open(io.BytesIO(read_member(url, info))).convert("RGB")
        image.load()
    except Exception as error:  # the raw data has truncated frames
        return type(error).__name__
    width, height = image.size
    side = min(width, height)
    left, top = (width - side) // 2, (height - side) // 2
    image = image.crop((left, top, left + side, top + side)).resize((SIZE, SIZE), Image.LANCZOS)
    partial = target.with_suffix(".part")
    image.save(partial, format="PNG")
    partial.rename(target)
    return "fetched"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--out", required=True)
    parser.add_argument("--target", type=int, default=26000, help="approximate number of frames to fetch")
    parser.add_argument("--threads", type=int, default=32)
    args = parser.parse_args()

    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    # Pass 1: read the directory of every archive
    frames = {}
    for name in ARCHIVES:
        url = BASE + name
        try:
            infos = [i for i in RemoteZip(url).infolist() if i.filename.endswith(".ppm")]
        except Exception as error:
            print(f"skip {name}: {type(error).__name__}", flush=True)
            continue
        frames[url] = sorted(infos, key=lambda i: i.filename)
        print(f"{name}: {len(infos)} frames", flush=True)

    total = sum(len(infos) for infos in frames.values())
    stride = max(1, total // args.target)
    print(f"{total} frames in total, taking every {stride}th", flush=True)

    # Pass 2: fetch every Nth frame of each scene
    with ThreadPoolExecutor(args.threads) as pool:
        for url, infos in frames.items():
            by_scene = {}
            for info in infos:
                by_scene.setdefault(info.filename.split("/")[0], []).append(info)
            picked = [i for scene in by_scene.values() for i in scene[stride // 2 :: stride]]
            results = list(pool.map(lambda i: fetch(url, i, out), picked))
            summary = {r: results.count(r) for r in sorted(set(results))}
            print(f"{url.rsplit('/', 1)[1]}: {summary}", flush=True)
    print("done", flush=True)


if __name__ == "__main__":
    main()
