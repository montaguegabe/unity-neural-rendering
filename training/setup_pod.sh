#!/bin/sh
# Set up a GPU machine for training: the two training code bases at pinned
# commits, adapted to 9 input channels. Run from the folder that holds this
# script's siblings (buffers_dataset.py, stability.py, patch_repos.py).
#
#   sh setup_pod.sh /workspace
set -e
here="$(cd "$(dirname "$0")" && pwd)"
work="$1"
cd "$work"

[ -d venv ] || python -m venv --system-site-packages venv
# Pins: onnxruntime-gpu 1.22 runs on the image's CUDA 12 libraries (the newest
# release wanted CUDA 13), and clean-fid 0.1.35 calls scipy's sqrtm with an
# argument that newer scipy releases removed.
venv/bin/pip install -q dominate wandb remotezip requests pillow numpy onnx onnxruntime-gpu==1.22.0 clean-fid==0.1.35 scipy==1.15.3

[ -d cyclegan ] || git clone -q https://github.com/junyanz/pytorch-CycleGAN-and-pix2pix cyclegan
git -C cyclegan checkout -q 2a7afba2895d52556dd5dfe07e8555ef657ced6f
[ -d cut ] || git clone -q https://github.com/taesungp/contrastive-unpaired-translation cut
git -C cut checkout -q b3ac297708dfb6f7589d04662277e53c0d579c27

cp "$here/buffers_dataset.py" cyclegan/data/
cp "$here/buffers_dataset.py" cut/data/
cp "$here/stability.py" cut/models/
venv/bin/python "$here/patch_repos.py" cyclegan cut
