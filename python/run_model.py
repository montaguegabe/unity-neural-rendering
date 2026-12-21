# /// script
# requires-python = ">=3.10"
# dependencies = [
#   "numpy",
#   "onnxruntime",
#   "pillow",
# ]
# ///
"""Run the neural renderer on three shader buffer images, without Unity.

    uv run python/run_model.py \
        --albedo samples/albedo.png --depth samples/depth.png \
        --normals samples/normals.png --output render.png

The network file is downloaded on first use to the path given in model.json
(the same file and location the Unity project uses).
"""

import argparse
import hashlib
import json
import urllib.request
from pathlib import Path

import numpy as np
import onnxruntime
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parent.parent
SIZE = 256


def ensure_model() -> Path:
    """Return the path of the network file, downloading it if it is missing."""
    info = json.loads((REPO_ROOT / "model.json").read_text())
    target = REPO_ROOT / info["path"]
    if target.exists():
        return target

    print(f"Downloading {info['url']} ({info['bytes'] // 1_000_000} MB)")
    partial = target.with_name(target.name + ".download")
    target.parent.mkdir(parents=True, exist_ok=True)
    digest = hashlib.sha256()
    with urllib.request.urlopen(info["url"]) as response, partial.open("wb") as out:
        while chunk := response.read(1 << 20):
            out.write(chunk)
            digest.update(chunk)
    if digest.hexdigest() != info["sha256"]:
        partial.unlink()
        raise SystemExit(f"Downloaded file has SHA-256 {digest.hexdigest()}, expected {info['sha256']}.")
    partial.rename(target)
    return target


def load_buffer(path: str) -> np.ndarray:
    """Read an image as float32 CHW in [-1, 1]."""
    image = Image.open(path).convert("RGB")
    if image.size != (SIZE, SIZE):
        image = image.resize((SIZE, SIZE), Image.BILINEAR)
    return (np.asarray(image, dtype=np.float32) / 127.5 - 1.0).transpose(2, 0, 1)


def render(albedo: str, depth: str, normals: str) -> Image.Image:
    buffers = np.concatenate([load_buffer(albedo), load_buffer(depth), load_buffer(normals)])[None]
    session = onnxruntime.InferenceSession(str(ensure_model()))
    (image,) = session.run(["image"], {"buffers": buffers})
    pixels = ((image[0].transpose(1, 2, 0) + 1.0) * 127.5).clip(0, 255).astype(np.uint8)
    return Image.fromarray(pixels)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--albedo", required=True)
    parser.add_argument("--depth", required=True)
    parser.add_argument("--normals", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()
    render(args.albedo, args.depth, args.normals).save(args.output)
    print(f"Wrote {args.output}")
