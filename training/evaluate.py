"""Compare generators on held-out views.

    python evaluate.py --buffers ds/testA --photos ds/testB --out eval \
        old=generator_a2b.onnx new=candidate.onnx

For each named ONNX model: renders every view in --buffers, then scores the
renders. Also writes <out>/sheet.png, a grid of albedo and normals next to each
model's render for a fixed sample of views. The untouched albedo is scored too, as the
"did nothing" baseline.

    kid, fid     distance between the set of renders and the real photos
                 (lower is closer to the photo distribution)
    edges_kept   share of the scene's geometric edges (steps in depth or
                 normals) that are still an edge in the render (higher is
                 more faithful to the room)

KID and FID say nothing about whether a render still shows the room it was
given, and edges_kept nothing about whether it looks like a photo. Read them
together, and look at the sheet.
"""

import argparse
import json
import multiprocessing
import os
import random
import shutil
from pathlib import Path

import numpy as np
import torch  # imported before onnxruntime: it loads the CUDA libraries the GPU provider needs
import onnxruntime
from cleanfid import fid
from PIL import Image

BUFFERS = ("albedo", "depth", "normals")
GEOMETRY_STEP = 0.3  # of the [-1, 1] range, between neighbouring pixels of depth or normals
RENDER_STEP = 0.1


def load(path):
    return (np.asarray(Image.open(path).convert("RGB"), dtype=np.float32) / 127.5 - 1.0).transpose(2, 0, 1)


def render_all(model_path, buffers_dir, views, out_dir):
    out_dir.mkdir(parents=True, exist_ok=True)
    views = [view for view in views if not (out_dir / f"{view}.png").exists()]  # carry on after an interrupted run
    if not views:
        return
    if hasattr(onnxruntime, "preload_dlls"):
        onnxruntime.preload_dlls()
    session = onnxruntime.InferenceSession(str(model_path), providers=["CUDAExecutionProvider", "CPUExecutionProvider"])
    for view in views:
        stacked = np.concatenate([load(buffers_dir / f"{view}_{name}.png") for name in BUFFERS])[None]
        (image,) = session.run(["image"], {"buffers": stacked})
        pixels = ((image[0].transpose(1, 2, 0) + 1.0) * 127.5).round().clip(0, 255).astype(np.uint8)
        Image.fromarray(pixels).save(out_dir / f"{view}.png")


def gradient(image):
    """Largest step to the right or lower neighbour over all channels of a C x H x W image."""
    right = np.abs(image[:, :-1, 1:] - image[:, :-1, :-1])
    down = np.abs(image[:, 1:, :-1] - image[:, :-1, :-1])
    return np.maximum(right, down).max(axis=0)


def edges_kept(buffers_dir, renders_dir, views):
    kept = total = 0
    for view in views:
        geometry = np.concatenate([load(buffers_dir / f"{view}_depth.png"), load(buffers_dir / f"{view}_normals.png")])
        edge = gradient(geometry) > GEOMETRY_STEP
        steps = np.pad(gradient(load(renders_dir / f"{view}.png")), 1)
        height, width = edge.shape
        # An edge counts as kept when the render has a step on it or on a neighbouring pixel.
        near = np.max([steps[y : y + height, x : x + width] for y in range(3) for x in range(3)], axis=0)
        kept += int((near[edge] > RENDER_STEP).sum())
        total += int(edge.sum())
    return kept / total


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--buffers", required=True, type=Path)
    parser.add_argument("--photos", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--sheet_views", type=int, default=12)
    parser.add_argument("--max_views", type=int, default=0, help="score a random sample of this many views (0 = all)")
    parser.add_argument("models", nargs="+", help="name=path.onnx")
    args = parser.parse_args()

    views = sorted(f.name[: -len("_albedo.png")] for f in args.buffers.glob("*_albedo.png"))
    if args.max_views and args.max_views < len(views):
        views = sorted(random.Random(0).sample(views, args.max_views))
    models = dict(m.split("=", 1) for m in args.models)
    for name, path in models.items():
        render_all(path, args.buffers, views, args.out / name)
    (args.out / "albedo").mkdir(parents=True, exist_ok=True)
    for view in views:
        shutil.copyfile(args.buffers / f"{view}_albedo.png", args.out / "albedo" / f"{view}.png")

    picked = random.Random(0).sample(views, min(args.sheet_views, len(views)))
    shown = ("albedo", "normals")  # normals show the shapes that flat albedo hides
    sheet = Image.new("RGB", ((len(shown) + len(models)) * 256, len(picked) * 256))
    for row, view in enumerate(picked):
        for column, name in enumerate(shown):
            sheet.paste(Image.open(args.buffers / f"{view}_{name}.png").convert("RGB"), (column * 256, row * 256))
        for column, name in enumerate(models, start=len(shown)):
            sheet.paste(Image.open(args.out / name / f"{view}.png"), (column * 256, row * 256))
    sheet.save(args.out / "sheet.png")
    print("columns:", ", ".join([*shown, *models]))

    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    extractor = fid.build_feature_extractor("clean", device)

    def features(folder):
        return fid.get_folder_features(str(folder), extractor, num_workers=4, batch_size=64, device=device, mode="clean")

    names = ["albedo", *models]
    # The edge check is plain per-view image work, the slowest part with many models: one process per model.
    with multiprocessing.get_context("spawn").Pool(min(len(names), os.cpu_count() or 1, 8)) as pool:
        kept = pool.starmap(edges_kept, [(args.buffers, args.out / name, views) for name in names])

    photo_features = features(args.photos)
    scores = {}
    for name, edges in zip(names, kept):
        render_features = features(args.out / name)
        scores[name] = {
            "kid": fid.kernel_distance(photo_features, render_features),
            "fid": float(fid.fid_from_feats(render_features, photo_features)),
            "edges_kept": edges,
            "views": len(views),
        }
        print(name, scores[name], flush=True)
    (args.out / "scores.json").write_text(json.dumps(scores, indent=2))
