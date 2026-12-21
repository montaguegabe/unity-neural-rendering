"""Compare generators on held-out views.

    python evaluate.py --buffers ds/testA --photos ds/testB --out eval \
        old=generator_a2b.onnx new=candidate.onnx

For each named ONNX model: renders every view in --buffers, then scores the
renders against the real photos with KID and FID (lower is closer to the
photo distribution). Also writes <out>/sheet.png, a grid of albedo next to
each model's render for a fixed sample of views.

KID and FID only say how photo-like the set of outputs is. They do not check
that a render still shows the room it was given, so look at the sheet too.
"""

import argparse
import json
import random
from pathlib import Path

import numpy as np
import onnxruntime
from cleanfid import fid
from PIL import Image

BUFFERS = ("albedo", "depth", "normals")


def load(path):
    return (np.asarray(Image.open(path).convert("RGB"), dtype=np.float32) / 127.5 - 1.0).transpose(2, 0, 1)


def render_all(model_path, buffers_dir, views, out_dir):
    out_dir.mkdir(parents=True, exist_ok=True)
    session = onnxruntime.InferenceSession(str(model_path), providers=["CUDAExecutionProvider", "CPUExecutionProvider"])
    for view in views:
        stacked = np.concatenate([load(buffers_dir / f"{view}_{name}.png") for name in BUFFERS])[None]
        (image,) = session.run(["image"], {"buffers": stacked})
        pixels = ((image[0].transpose(1, 2, 0) + 1.0) * 127.5).round().clip(0, 255).astype(np.uint8)
        Image.fromarray(pixels).save(out_dir / f"{view}.png")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--buffers", required=True, type=Path)
    parser.add_argument("--photos", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--sheet_views", type=int, default=12)
    parser.add_argument("models", nargs="+", help="name=path.onnx")
    args = parser.parse_args()

    views = sorted(f.name[: -len("_albedo.png")] for f in args.buffers.glob("*_albedo.png"))
    models = dict(m.split("=", 1) for m in args.models)
    scores = {}
    for name, path in models.items():
        renders = args.out / name
        render_all(path, args.buffers, views, renders)
        scores[name] = {
            "kid": float(fid.compute_kid(str(renders), str(args.photos))),
            "fid": float(fid.compute_fid(str(renders), str(args.photos))),
            "views": len(views),
        }
        print(name, scores[name], flush=True)
    (args.out / "scores.json").write_text(json.dumps(scores, indent=2))

    picked = random.Random(0).sample(views, min(args.sheet_views, len(views)))
    columns = 1 + len(models)
    sheet = Image.new("RGB", (columns * 256, len(picked) * 256))
    for row, view in enumerate(picked):
        sheet.paste(Image.open(args.buffers / f"{view}_albedo.png").convert("RGB"), (0, row * 256))
        for column, name in enumerate(models, start=1):
            sheet.paste(Image.open(args.out / name / f"{view}.png"), (column * 256, row * 256))
    sheet.save(args.out / "sheet.png")
    print("columns: albedo,", ", ".join(models))
