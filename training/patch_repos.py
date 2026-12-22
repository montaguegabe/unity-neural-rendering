"""Adapt the CycleGAN and CUT training code to 9 input channels.

    python patch_repos.py <cyclegan checkout> <cut checkout>

Three small edits, applied in place:

1. Both: the training previews assume 1 or 3 channels. Show the first three
   (the albedo) of anything wider.
2. CUT: the patch contrastive loss runs the generator's encoder on the output
   image as well as on the input, which assumes both have the same number of
   channels. The 3 channel output is zero-padded to 9, so it sits in the
   albedo slots with empty depth and normals.
3. CUT: a --lambda_stable option that adds the frame-to-frame stability loss
   from stability.py (which setup_pod.sh copies into models/) to the
   generator's loss. It is off at the default of 0.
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


def patch_cut_stability(repo):
    model = repo / "models" / "cut_model.py"
    replace_once(model, "from .base_model import BaseModel\n", "from .base_model import BaseModel\nfrom .stability import stability_loss\n")
    replace_once(
        model,
        "        parser.add_argument('--lambda_GAN'",
        "        parser.add_argument('--lambda_stable', type=float, default=0.0, help='weight for the frame-to-frame stability loss (stability.py)')\n"
        "        parser.add_argument('--lambda_GAN'",
    )
    replace_once(
        model,
        "        self.loss_names = ['G_GAN', 'D_real', 'D_fake', 'G', 'NCE']\n",
        "        self.loss_names = ['G_GAN', 'D_real', 'D_fake', 'G', 'NCE']\n"
        "        if opt.lambda_stable > 0.0:\n"
        "            self.loss_names += ['stable']\n",
    )
    replace_once(
        model,
        "        self.loss_G = self.loss_G_GAN + loss_NCE_both\n",
        "        self.loss_G = self.loss_G_GAN + loss_NCE_both\n"
        "        if self.opt.lambda_stable > 0.0:\n"
        "            self.loss_stable = stability_loss(self.netG, self.real_A, self.fake_B) * self.opt.lambda_stable\n"
        "            self.loss_G = self.loss_G + self.loss_stable\n",
    )


if __name__ == "__main__":
    cyclegan, cut = Path(sys.argv[1]), Path(sys.argv[2])
    patch_preview(cyclegan, "")
    patch_preview(cut, ".clamp(-1.0, 1.0)")
    patch_cut_nce(cut)
    patch_cut_stability(cut)
    print("patched")
