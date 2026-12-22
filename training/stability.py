"""Frame-to-frame stability loss for the CUT generator.

A generator that invents detail (grain, lighting, texture) flickers when the
camera moves, because the detail is not tied to what is in the view. This
loss ties it down without needing video: move the input buffers a few pixels,
as a small camera move would, and ask for the output to move the same way.

    loss = | G(move(buffers)) - move(G(buffers)) |

The move is a random shift of a few pixels with a slight zoom, resampled with
nearest neighbour on both sides. Nearest neighbour keeps the buffers as sharp
as rendered ones and makes the two sides exact pixel-for-pixel counterparts,
so the loss does not reward blur.

setup_pod.sh copies this file into the CUT checkout's models/ folder and
patch_repos.py adds the --lambda_stable option that turns it on.
"""

import random

import torch
import torch.nn.functional as F

MAX_SHIFT = 3.0  # pixels, each axis
MAX_ZOOM = 0.03  # fraction of the image size
MARGIN = 16  # pixels left out at each edge, where the generator's padding differs between the two sides


def stability_loss(generator, buffers, image):
    """Mean absolute difference between the output for moved buffers and the moved output."""
    count, _, height, width = buffers.shape
    zoom = 1.0 + random.uniform(-MAX_ZOOM, MAX_ZOOM)
    shift_x = random.uniform(-MAX_SHIFT, MAX_SHIFT)
    shift_y = random.uniform(-MAX_SHIFT, MAX_SHIFT)
    motion = buffers.new_tensor([[zoom, 0.0, 2.0 * shift_x / width], [0.0, zoom, 2.0 * shift_y / height]])
    still = buffers.new_tensor([[1.0, 0.0, 0.0], [0.0, 1.0, 0.0]])
    size = (count, 1, height, width)
    source = F.affine_grid(motion.expand(count, 2, 3), size, align_corners=False)
    target = F.affine_grid(still.expand(count, 2, 3), size, align_corners=False)

    def move(tensor):
        return F.grid_sample(tensor, source, mode="nearest", padding_mode="border", align_corners=False)

    limit = buffers.new_tensor([1.0 - 2.0 * MARGIN / width, 1.0 - 2.0 * MARGIN / height])
    keep = ((source.abs() < limit).all(dim=-1) & (target.abs() < limit).all(dim=-1))[:, None].float()
    difference = (generator(move(buffers)) - move(image)).abs() * keep
    return difference.sum() / (keep.sum() * image.size(1)).clamp(min=1.0)
