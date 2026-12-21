# /// script
# requires-python = ">=3.10"
# dependencies = ["numpy", "onnxruntime", "pillow"]
# ///
"""Measure how much generators flicker on short camera moves.

    tools/unity.sh RenderCameraMoves -outputPath moves [-house <id>] [-frames 12]
    uv run training/flicker.py --moves moves old=generator_a2b.onnx new=candidate.onnx

Columns, per model and for the albedo buffer as reference:

    change   mean absolute change per pixel between consecutive frames, on
             the 0 to 255 scale
    motion   change divided by the mean edge strength of the same frames. An
             image that only moves changes in proportion to its own edges,
             so this is the apparent motion in pixels, and it is about the
             same for every steady image of the same move, whatever its
             contrast
    excess   motion relative to the albedo's. 1 means the output changes no
             more than the camera move explains; above 1 is flicker

Very slow moves (-turn 0.1 -step 0.003) show flicker best, because almost
nothing should change. --save <dir> keeps the rendered frames.
"""

import argparse
import collections
from pathlib import Path

import numpy as np
import onnxruntime
from PIL import Image

BUFFERS = ("albedo", "depth", "normals")


def load(path):
    return (np.asarray(Image.open(path).convert("RGB"), dtype=np.float32) / 127.5 - 1.0).transpose(2, 0, 1)


def change_and_edges(frames):
    """Mean absolute change between consecutive frames, and their mean edge strength per pixel.

    Frames are C x H x W in [-1, 1]; both results are on the 0 to 255 scale.
    """
    change = np.mean([np.abs(b - a).mean() for a, b in zip(frames, frames[1:])])
    edges = np.mean([np.hypot(f[:, :-1, 1:] - f[:, :-1, :-1], f[:, 1:, :-1] - f[:, :-1, :-1]).mean() for f in frames])
    return float(change * 127.5), float(edges * 127.5)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--moves", required=True, type=Path)
    parser.add_argument("--save", type=Path)
    parser.add_argument("models", nargs="+", help="name=path.onnx")
    args = parser.parse_args()

    moves = collections.defaultdict(list)  # move_<house>_<camera> -> its frame prefixes, in order
    for albedo in sorted(args.moves.glob("move_*_albedo.png")):
        prefix = albedo.name[: -len("_albedo.png")]
        moves[prefix.rsplit("_", 1)[0]].append(prefix)

    results = collections.defaultdict(list)
    for name, path in [("albedo", None)] + [tuple(m.split("=", 1)) for m in args.models]:
        session = path and onnxruntime.InferenceSession(path, providers=onnxruntime.get_available_providers())
        for move, prefixes in moves.items():
            frames = []
            for prefix in prefixes:
                if session is None:
                    frames.append(load(args.moves / f"{prefix}_albedo.png"))
                    continue
                stacked = np.concatenate([load(args.moves / f"{prefix}_{buffer}.png") for buffer in BUFFERS])[None]
                frames.append(session.run(["image"], {"buffers": stacked})[0][0])
                if args.save:
                    (args.save / name).mkdir(parents=True, exist_ok=True)
                    pixels = ((frames[-1].transpose(1, 2, 0) + 1.0) * 127.5).round().clip(0, 255).astype(np.uint8)
                    Image.fromarray(pixels).save(args.save / name / f"{prefix}.png")
            results[name].append(change_and_edges(frames))

    print(f"{len(moves)} moves")
    print(f"{'model':<24}{'change':>8}{'motion':>8}{'excess':>8}")
    reference = None
    for name, values in results.items():
        change, edges = np.mean(values, axis=0)
        reference = reference or change / edges
        print(f"{name:<24}{change:>8.2f}{change / edges:>8.2f}{change / edges / reference:>8.2f}")
