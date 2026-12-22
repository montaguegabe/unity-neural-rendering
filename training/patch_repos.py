"""Adapt the CycleGAN and CUT training code to 9 input channels.

    python patch_repos.py <cyclegan checkout> <cut checkout>

Two small edits, applied in place:

1. Both: the training previews assume 1 or 3 channels. Show the first three
   (the albedo) of anything wider.
2. CUT: the patch contrastive loss runs the generator's encoder on the output
   image as well as on the input, which assumes both have the same number of
   channels. The 3 channel output is zero-padded to 9, so it sits in the
   albedo slots with empty depth and normals.
"""

import sys
from pathlib import Path


def replace_once(path, old, new):
    text = path.read_text()
    if new in text:
        return
    if text.count(old) != 1:
        raise SystemExit(f"{path}: expected exactly one occurrence of {old!r}")
    path.write_text(text.replace(old, new))


def patch_preview(repo, clamp):
    replace_once(
        repo / "util" / "util.py",
        f"image_numpy = image_tensor[0]{clamp}.cpu().float().numpy()  # convert it into a numpy array",
        f"image_numpy = image_tensor[0]{clamp}.cpu().float().numpy()  # convert it into a numpy array\n"
        "        if image_numpy.shape[0] > 3:  # buffers: show the albedo\n"
        "            image_numpy = image_numpy[:3]",
    )


def patch_cut_nce(repo):
    replace_once(
        repo / "models" / "cut_model.py",
        "        feat_q = self.netG(tgt, self.nce_layers, encode_only=True)\n",
        "        if tgt.size(1) < src.size(1):  # output has fewer channels than the input\n"
        "            tgt = torch.nn.functional.pad(tgt, (0, 0, 0, 0, 0, src.size(1) - tgt.size(1)))\n"
        "        feat_q = self.netG(tgt, self.nce_layers, encode_only=True)\n",
    )


if __name__ == "__main__":
    cyclegan, cut = Path(sys.argv[1]), Path(sys.argv[2])
    patch_preview(cyclegan, "")
    patch_preview(cut, ".clamp(-1.0, 1.0)")
    patch_cut_nce(cut)
    print("patched")
