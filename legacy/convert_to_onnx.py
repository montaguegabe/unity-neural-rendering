# /// script
# requires-python = ">=3.10,<3.12"
# dependencies = [
#   "tensorflow==2.15.*",
#   "tf2onnx==1.16.1",
#   "onnx<1.17",
#   "numpy<2",
# ]
# ///
"""Convert the original TensorFlow 1.13 CycleGAN SavedModel to ONNX.

The SavedModel holds the whole training graph (both generators, both
discriminators, optimizer state). Only the albedo/depth/normals -> photo
generator ("generatorA2B") is needed to render, so this script keeps that
subgraph and nothing else.

The original graph takes a 12-channel NHWC placeholder and immediately slices
off the first 9 channels (the other 3 were the real photo, used in training
only). The export starts after that slice, and uses NCHW so it matches what
Unity's inference package expects:

    input  "buffers": float32 [1, 9, 256, 256], values in [-1, 1]
                      channels: albedo RGB, depth RGB, normals RGB
    output "image":   float32 [1, 3, 256, 256], values in [-1, 1], RGB

Usage:
    uv run legacy/convert_to_onnx.py path/to/saved_model generator_a2b.onnx
"""

import argparse

import tensorflow as tf
import tf2onnx

GRAPH_INPUT = "strided_slice:0"
GRAPH_OUTPUT = "generatorA2B/Tanh:0"


def convert(saved_model_dir: str, output_path: str, opset: int) -> None:
    tf1 = tf.compat.v1
    tf1.disable_eager_execution()
    with tf1.Session(graph=tf1.Graph()) as session:
        tf1.saved_model.loader.load(session, ["serve"], saved_model_dir)
        frozen = tf1.graph_util.convert_variables_to_constants(
            session,
            session.graph.as_graph_def(),
            [GRAPH_OUTPUT.split(":")[0]],
        )

    tf2onnx.convert.from_graph_def(
        frozen,
        input_names=[GRAPH_INPUT],
        output_names=[GRAPH_OUTPUT],
        shape_override={GRAPH_INPUT: [1, 256, 256, 9]},
        inputs_as_nchw=[GRAPH_INPUT],
        outputs_as_nchw=[GRAPH_OUTPUT],
        tensors_to_rename={GRAPH_INPUT: "buffers", GRAPH_OUTPUT: "image"},
        opset=opset,
        output_path=output_path,
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("saved_model_dir")
    parser.add_argument("output_path")
    parser.add_argument("--opset", type=int, default=15)
    args = parser.parse_args()
    convert(args.saved_model_dir, args.output_path, args.opset)
