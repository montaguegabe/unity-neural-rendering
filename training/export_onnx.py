"""Export a trained generator to the ONNX file the Unity project loads.

Run it from inside the training checkout the generator was trained with, so
that the network definition is the one that produced the weights:

    cd cyclegan && python ../export_onnx.py cyclegan checkpoints/<name>/latest_net_G_A.pth out.onnx
    cd cut      && python ../export_onnx.py cut      checkpoints/<name>/latest_net_G.pth   out.onnx

Add --antialias for a CUT generator trained with CUT's blurred down- and
upsampling (train.sh's ANTIALIAS=1).

The result has the same interface as the 2019 model:
input "buffers" [1, 9, 256, 256] in [-1, 1], output "image" [1, 3, 256, 256].
"""

import argparse
import functools
import sys

import torch
import torch.nn as nn

sys.path.insert(0, ".")
from models import networks  # noqa: E402  (the checkout in the current directory)


def build(kind, antialias=False):
    norm = functools.partial(nn.InstanceNorm2d, affine=False, track_running_stats=False)
    if kind == "cyclegan":
        return networks.ResnetGenerator(9, 3, 64, norm_layer=norm, use_dropout=False, n_blocks=9)
    return networks.ResnetGenerator(9, 3, 64, norm_layer=norm, use_dropout=False, n_blocks=9, no_antialias=not antialias, no_antialias_up=not antialias, opt=None)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("kind", choices=["cyclegan", "cut"])
    parser.add_argument("weights")
    parser.add_argument("output")
    parser.add_argument("--opset", type=int, default=15)
    parser.add_argument("--antialias", action="store_true")
    args = parser.parse_args()

    generator = build(args.kind, args.antialias)
    state = torch.load(args.weights, map_location="cpu")
    generator.load_state_dict({k.removeprefix("module."): v for k, v in state.items()})
    generator.eval()

    torch.onnx.export(
        generator,
        torch.zeros(1, 9, 256, 256),
        args.output,
        input_names=["buffers"],
        output_names=["image"],
        opset_version=args.opset,
        dynamo=False,
    )
    print(f"wrote {args.output}")
