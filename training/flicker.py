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

Frames that Unity already rendered, with temporal reprojection off and at
several history weights, are scored with --rendered instead:

    tools/unity.sh RenderReprojectedMoves -outputPath rendered [-house <id>] [-weights 0.5,0.8]
    uv run training/flicker.py --rendered rendered

That reads rendered/<model>/<variant>/move_*.png, takes albedo/off as the
reference, and adds two columns:

    sharp    mean edge strength relative to the same model with reprojection
             off. Below 1, the picture lost detail: to blur from resampling
             the history, and to averaging away detail that was flickering
    resid    like excess, but from the change that is left after the frame
             before has been moved to where the camera's motion puts it (the
             frames in warped/). Unlike excess it also works on fast moves,
             where the change from the motion itself swamps the flicker
"""

import argparse
import collections
import os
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


def by_move(folder, suffix):
    """The frame files in a folder that end in suffix, grouped into moves and in frame order."""
    moves = collections.defaultdict(list)  # move_<house>_<camera> -> its frame prefixes, in order
    for path in sorted(folder.glob(f"move_*{suffix}")):
        prefix = path.name[: -len(suffix)]
        moves[prefix.rsplit("_", 1)[0]].append(prefix)
    return moves


def score_models(folder, models, save):
    """Run each model on the buffers in a folder. Returns name -> (change, edges) per move."""
    moves = by_move(folder, "_albedo.png")
    results = collections.defaultdict(list)
    if hasattr(onnxruntime, "preload_dlls"):
        onnxruntime.preload_dlls()  # lets the GPU provider find the CUDA libraries installed with PyTorch
    providers = [p for p in onnxruntime.get_available_providers() if p != "TensorrtExecutionProvider"]
    options = onnxruntime.SessionOptions()
    options.intra_op_num_threads = min(os.cpu_count() or 1, 8)  # a container can show far more cores than it may use
    for name, path in [("albedo", None)] + [tuple(m.split("=", 1)) for m in models]:
        session = path and onnxruntime.InferenceSession(path, options, providers=providers)
        for move, prefixes in moves.items():
            frames = []
            for prefix in prefixes:
                if session is None:
                    frames.append(load(folder / f"{prefix}_albedo.png"))
                    continue
                stacked = np.concatenate([load(folder / f"{prefix}_{buffer}.png") for buffer in BUFFERS])[None]
                frames.append(session.run(["image"], {"buffers": stacked})[0][0])
                if save:
                    (save / name).mkdir(parents=True, exist_ok=True)
                    pixels = ((frames[-1].transpose(1, 2, 0) + 1.0) * 127.5).round().clip(0, 255).astype(np.uint8)
                    Image.fromarray(pixels).save(save / name / f"{prefix}.png")
            results[name].append(change_and_edges(frames))
    return results


def score_rendered(folder):
    """Score the frames in <folder>/<model>/<variant>. Returns "model/variant" -> (change, edges, residual) per move."""
    variants = sorted(path for path in folder.glob("*/*") if path.is_dir())
    variants.sort(key=lambda path: (path.parent.name != "albedo", path.parent.name, path.name != "off"))
    results = collections.defaultdict(list)
    for variant in variants:
        for prefixes in by_move(variant, ".png").values():
            frames = [load(variant / f"{prefix}.png") for prefix in prefixes]
            warped = [load(variant / "warped" / f"{prefix}.png") for prefix in prefixes[1:]]
            residual = np.mean([np.abs(frame - moved).mean() for frame, moved in zip(frames[1:], warped)]) * 127.5
            results[f"{variant.parent.name}/{variant.name}"].append((*change_and_edges(frames), float(residual)))
    return results


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--moves", type=Path, help="buffers written by RenderCameraMoves, to run the models on")
    source.add_argument("--rendered", type=Path, help="frames written by RenderReprojectedMoves")
    parser.add_argument("--save", type=Path)
    parser.add_argument("models", nargs="*", help="name=path.onnx")
    args = parser.parse_args()

    results = score_rendered(args.rendered) if args.rendered else score_models(args.moves, args.models, args.save)
    means = {name: np.mean(values, axis=0) for name, values in results.items()}

    print(f"{len(next(iter(results.values())))} moves")
    print(f"{'model':<36}{'change':>8}{'motion':>8}{'excess':>8}" + (f"{'sharp':>8}{'resid':>8}" if args.rendered else ""))
    reference = next(iter(means.values()))  # the first row, the albedo
    for name, (change, edges, *residual) in means.items():
        row = f"{name:<36}{change:>8.2f}{change / edges:>8.2f}{change / edges / (reference[0] / reference[1]):>8.2f}"
        if args.rendered:
            row += f"{edges / means[name.split('/')[0] + '/off'][1]:>8.2f}{residual[0] / edges / (reference[2] / reference[1]):>8.2f}"
        print(row)
