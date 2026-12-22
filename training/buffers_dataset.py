"""Unpaired dataset of shader buffers (domain A) and photographs (domain B).

A dataset class for the CycleGAN and CUT training code (both use the same
plug-in interface): copy this file into their data/ folder and train with
--dataset_mode buffers --input_nc 9 --output_nc 3.

    <dataroot>/trainA/<view>_albedo.png, <view>_depth.png, <view>_normals.png
    <dataroot>/trainB/*.png

A is the 9 channel stack the Unity project feeds the network: albedo RGB,
depth RGB, view-space normals RGB, each scaled to [-1, 1].
"""

import os
import random

import numpy as np
import torch
import torch.nn.functional as F
from PIL import Image

from data.base_dataset import BaseDataset

BUFFERS = ("albedo", "depth", "normals")
NORMAL_X = 6  # channel that holds the x component of the view-space normal


def load_image(path):
    """Read an image as a float tensor [3, H, W] in [-1, 1]."""
    pixels = np.asarray(Image.open(path).convert("RGB"), dtype=np.float32)
    return torch.from_numpy(pixels).permute(2, 0, 1) / 127.5 - 1.0


def random_crop_and_flip(image, scale_min, size):
    """Random square crop covering at least scale_min of the side, resized
    back to size, then a horizontal flip half of the time.

    Returns the image and whether it was flipped.
    """
    side = image.shape[-1]
    crop = random.randint(int(round(side * scale_min)), side)
    left = random.randint(0, side - crop)
    top = random.randint(0, side - crop)
    image = image[:, top : top + crop, left : left + crop]
    if crop != size:
        image = F.interpolate(image[None], size=(size, size), mode="bilinear", align_corners=False)[0]
    flipped = random.random() < 0.5
    if flipped:
        image = torch.flip(image, dims=[2])
    return image, flipped


class BuffersDataset(BaseDataset):
    @staticmethod
    def modify_commandline_options(parser, is_train):
        parser.add_argument("--scale_min_A", type=float, default=0.7, help="smallest random crop of the buffers, as a fraction of the side")
        parser.add_argument("--scale_min_B", type=float, default=0.85, help="smallest random crop of the photos, as a fraction of the side")
        return parser

    def __init__(self, opt):
        BaseDataset.__init__(self, opt)
        self.dir_A = os.path.join(opt.dataroot, opt.phase + "A")
        self.dir_B = os.path.join(opt.dataroot, opt.phase + "B")
        suffix = "_albedo.png"
        self.A_views = sorted(f[: -len(suffix)] for f in os.listdir(self.dir_A) if f.endswith(suffix))
        self.B_paths = sorted(os.path.join(self.dir_B, f) for f in os.listdir(self.dir_B) if f.endswith(".png"))
        self.size = opt.crop_size
        self.augment = opt.isTrain

    def __getitem__(self, index):
        view = self.A_views[index % len(self.A_views)]
        A = torch.cat([load_image(os.path.join(self.dir_A, f"{view}_{name}.png")) for name in BUFFERS])
        if self.opt.serial_batches:
            B_path = self.B_paths[index % len(self.B_paths)]
        else:
            B_path = random.choice(self.B_paths)
        B = load_image(B_path)

        if self.augment:
            A, flipped = random_crop_and_flip(A, self.opt.scale_min_A, self.size)
            if flipped:
                # A mirrored view has mirrored normals: negate x, except on
                # the background, which is black (-1, -1, -1) and stays black.
                background = (A[NORMAL_X : NORMAL_X + 3] < -0.99).all(dim=0)
                A[NORMAL_X] = torch.where(background, A[NORMAL_X], -A[NORMAL_X])
            B, _ = random_crop_and_flip(B, self.opt.scale_min_B, self.size)

        return {"A": A, "B": B, "A_paths": os.path.join(self.dir_A, view), "B_paths": B_path}

    def __len__(self):
        return max(len(self.A_views), len(self.B_paths))
