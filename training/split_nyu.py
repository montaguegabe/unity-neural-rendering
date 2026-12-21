"""Curate the fetched NYU frames and split them into training and test sets.

    python split_nyu.py /workspace/data/nyu/all /workspace/data/ds

Drops the blurriest frames (hand-held Kinect footage has a lot of motion blur)
and the darkest ones, then hard-links the rest into <ds>/trainB and
<ds>/testB. Whole scenes go to one side or the other, so the test photos are
of rooms the training never saw.
"""

import argparse
import os
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image


def measure(path):
    gray = np.asarray(Image.open(path).convert("L"), dtype=np.float32)
    laplacian = gray[1:-1, 1:-1] * 4 - gray[:-2, 1:-1] - gray[2:, 1:-1] - gray[1:-1, :-2] - gray[1:-1, 2:]
    return float(laplacian.var()), float(gray.mean())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("frames")
    parser.add_argument("dataset")
    parser.add_argument("--drop_blurriest", type=float, default=0.2, help="fraction of frames to drop for blur")
    parser.add_argument("--drop_darkest", type=float, default=0.03, help="fraction of frames to drop for darkness")
    parser.add_argument("--test_every", type=int, default=12, help="every Nth scene goes to the test set")
    args = parser.parse_args()

    files = sorted(Path(args.frames).glob("*.png"))
    with ProcessPoolExecutor() as pool:
        measures = list(pool.map(measure, files, chunksize=64))
    sharpness = np.array([m[0] for m in measures])
    brightness = np.array([m[1] for m in measures])
    keep = (sharpness > np.quantile(sharpness, args.drop_blurriest)) & (brightness > np.quantile(brightness, args.drop_darkest))
    print(f"{len(files)} frames, keeping {int(keep.sum())}", file=sys.stderr)

    scenes = sorted({f.name.split("__")[0] for f in files})
    test_scenes = set(scenes[:: args.test_every])
    counts = {"trainB": 0, "testB": 0}
    for name in counts:
        (Path(args.dataset) / name).mkdir(parents=True, exist_ok=True)
    for file, kept in zip(files, keep):
        if not kept:
            continue
        side = "testB" if file.name.split("__")[0] in test_scenes else "trainB"
        target = Path(args.dataset) / side / file.name
        if not target.exists():
            os.link(file, target)
        counts[side] += 1
    print(f"{len(scenes)} scenes, {len(test_scenes)} of them test; {counts}")
