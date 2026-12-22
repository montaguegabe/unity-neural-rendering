# Retraining the generator

The first generator of this project was trained in 2019 with CycleGAN. This folder holds what was used to train its replacement on a rented GPU and to tell whether it is better: the data preparation, the adaptations to two public training code bases, the export to the ONNX file Unity loads, and two measurements (how close the output is to photographs, and how much it flickers when the camera moves).

The new generators have the same interface as the 2019 one (input `buffers` [1, 9, 256, 256], output `image` [1, 3, 256, 256], ResNet with 9 blocks), so the Unity project runs them unchanged: put the `.onnx` file in `Assets/Resources/Candidates/` and switch to it in the demo with `M`.

The run picked at the end (`cut_l1_st`, epoch 5) is published as `generator_cut_2026.onnx` and is what the project downloads. The 2019 generator and the other runs are not published. The numbers below are from runs made in December 2026.

## Data

Training is unpaired: one set of Unity buffers and one set of photographs, with no correspondence between them.

- **Buffers (domain A):** the albedo, depth and view-space normals of SUNCG interiors, written by the exporter described in the main README. The runs here used 49,464 views for training and 1,884 views of other houses for testing. SUNCG is no longer distributed, so this side needs your own copy.
- **Photographs (domain B):** RGB frames from the raw NYU Depth V2 recordings of homes. `prepare_nyu.py` fetches every Nth frame with HTTP range requests, without downloading the archives whole, and `split_nyu.py` drops blurred and dark frames and splits the rest by scene. The runs here used 19,666 training photos and 1,453 test photos of scenes the training never saw.

```
<dataset>/trainA/<view>_albedo.png, <view>_depth.png, <view>_normals.png
<dataset>/trainB/*.png
<dataset>/testA/...   <dataset>/testB/...
```

## Training

`setup_pod.sh <work dir>` clones [pytorch-CycleGAN-and-pix2pix](https://github.com/junyanz/pytorch-CycleGAN-and-pix2pix) and [contrastive-unpaired-translation](https://github.com/taesungp/contrastive-unpaired-translation) (CUT) at pinned commits and adapts them: `buffers_dataset.py` reads the 9 channel input, and `patch_repos.py` makes the small changes each code base needs. `train.sh` then runs one training; its header lists the arguments.

```bash
sh setup_pod.sh /workspace
# CUT, NCE weight 1, 3 epochs at full rate and 2 of decay, 25,000 views drawn per epoch
sh train.sh cut /workspace /workspace/data/ds cut_l1 3 2 25000 1
# the same with the stability loss, carried on from epoch 3
STABLE=10 RESUME=3 sh train.sh cut /workspace /workspace/data/ds cut_l1_st 3 2 25000 1
# export one epoch for Unity
cd /workspace/cut && python ../training/export_onnx.py cut ../checkpoints/cut_l1_st/5_net_G.pth generator.onnx
```

Three things turned out to matter:

- **NCE weight.** CUT's default of 10 holds the output so close to the input that the generator only adds texture to the albedo. At 1 it relights the room. Lower still (0.3, 0.1) came out further from the photographs.
- **Antialiased sampling (`ANTIALIAS=1`).** With plain strided convolutions the output has a faint regular grid. CUT's blurred down- and upsampling removes it. Export such a generator with `--antialias`.
- **Stability loss (`STABLE=<weight>`, `stability.py`).** Each training step also runs the generator on a slightly shifted and zoomed copy of the buffers and penalises the difference from the shifted and zoomed output. Nothing in the adversarial loss asks two nearby views to agree, which is where the flicker comes from. This cut flicker and, unexpectedly, also brought the output closer to the photographs.

## Measuring

```bash
python evaluate.py --buffers ds/testA --photos ds/testB --out eval old=old.onnx new=generator.onnx
uv run flicker.py --moves moves old=old.onnx new=generator.onnx
```

- `evaluate.py` renders the held-out views and reports KID and FID against the held-out photographs (lower is closer to photographs) and `edges_kept`, the share of the room's geometric edges still visible in the output. It also writes a sheet of sample views, which is worth more than the numbers.
- `flicker.py` runs the generators over short scripted camera moves (`tools/unity.sh RenderCameraMoves`) and reports how much more the output changes from frame to frame than the camera move explains. 1.00 is a steady picture. Its header explains the columns, and how to score frames that Unity rendered with temporal reprojection.

## Results

1,884 held-out views and 38 camera moves through three held-out houses. "Slow" moves turn 0.1 degrees and walk 3 mm per frame; "normal" moves 1 degree and 3 cm.

| Generator | Run | KID | FID | Edges kept | Flicker, slow | Flicker, normal |
|---|---|---|---|---|---|---|
| Albedo buffer, no generator | | 0.132 | 178 | 0.73 | 1.00 | 1.00 |
| 2019 generator (CycleGAN, 2019 data) | | 0.095 | 142 | 0.72 | 1.49 | 1.13 |
| CycleGAN retrained, epoch 5 | `cyclegan` | 0.073 | 123 | 0.92 | 2.17 | 1.16 |
| CUT, weight 1, epoch 4 | `cut_l1` | 0.065 | 119 | 0.93 | 1.88 | 1.17 |
| CUT, weight 1, epoch 5 | `cut_l1` | 0.076 | 128 | 0.93 | 2.05 | 1.22 |
| CUT antialiased, weight 1, epoch 4 | `cut_aa_l1` | 0.066 | 120 | 0.80 | 1.43 | 1.23 |
| CUT antialiased, weight 0.3, epoch 4 | `cut_aa_l03` | 0.078 | 132 | 0.79 | 1.42 | 1.22 |
| CUT antialiased, weight 0.1, epoch 4 | `cut_aa_l01` | 0.115 | 157 | 0.84 | 0.96 | 1.00 |
| CUT, weight 1, stability loss from epoch 4, epoch 5 | `cut_l1_st` | **0.054** | **108** | 0.93 | 1.23 | 1.06 |
| CUT antialiased, weight 1, stability loss from epoch 3, epoch 4 | `cut_aa_l1_st` | 0.068 | 122 | 0.89 | 1.28 | 1.19 |
| CUT antialiased, weight 1, stability loss throughout, epoch 4 | `cut_aa_st` | 0.057 | 113 | 0.85 | 1.37 | 1.23 |

- Within every run without the stability loss, later epochs came closer to the photographs and flickered more.
- The run that added the stability loss for its last two epochs (`cut_l1_st`) is better than the 2019 generator on every column, and as good as or better than the same run without the loss on every column.
- Every run is a single training with one seed, and the checkpoints of one run differ by as much as some of the runs do from each other, so small differences in this table are not findings.

### Blind comparison

One person compared five of these generators in 30 blind pairs (20 stills, 10 two-second moving clips; names hidden, sides shuffled, every pairing three times). A win counts 1 and "can't tell" a half.

| Generator | Score of 12 |
|---|---|
| CUT, weight 1, stability loss from epoch 4 (`cut_l1_st`, epoch 5) | 9.5 |
| CUT antialiased, stability loss throughout (`cut_aa_st`, epoch 4) | 9.5 |
| CUT, weight 1 (`cut_l1`, epoch 4) | 4.5 |
| 2019 generator | 3.5 |
| CUT antialiased, weight 1 (`cut_aa_l1`, epoch 4) | 3.0 |

In the 18 pairs that set a stability-loss generator against one without, the stability-loss one was chosen 15 times and the other once. The two stability-loss generators met three times and were not told apart.

### With temporal reprojection

The stability loss and the temporal reprojection in the Unity project (main README) add up. Measured on frames rendered by Unity, history weight 0.8, `resid` and `sharp` as in `flicker.py`:

| Generator | Flicker left, slow | Flicker left, normal | Sharpness kept |
|---|---|---|---|
| 2019 generator | 2.01 | 3.11 | 1.00 |
| 2019 generator, reprojected | 0.66 | 1.18 | 0.74 / 0.68 |
| `cut_l1_st`, epoch 5 | 1.41 | 1.95 | 1.00 |
| `cut_l1_st`, epoch 5, reprojected | 0.40 | 0.72 | 0.89 / 0.84 |

Sharpness is given for slow and normal moves. These rows were measured before the loader's floor fix described below. The table in the main README was measured after it, against a steadier albedo, so its numbers for the same generator are somewhat higher (0.50 and 1.00 with reprojection, instead of 0.40 and 0.72).

### A caution about the camera moves

In one of the three houses used for the moves, a hall spans the whole house with the bedrooms inside it, and the overlapping floors flickered in Unity's own buffers on 4 of the 38 moves. The loader has since been fixed to lift the inner room's floor. The flicker columns above were measured before that fix; re-measured on the 34 unaffected slow moves, the five generators of the blind comparison come out within 0.08 of the values in the table and in the same order.

## What was and was not tested

- Tested: every script in this folder ran end to end on rented GPUs for the runs above. Resuming with `RESUME` was checked to load the generator, discriminator and feature network and to continue the learning-rate schedule. An exported stability-loss generator was run in the built Unity demo and compared with onnxruntime on the same buffers (mean difference 0.25, largest 0.5, on the 0 to 255 scale).
- Not tested: the CycleGAN path with the stability loss (it is implemented for CUT only), training on anything but one GPU, and whether the scores hold for another seed.
- The flicker measure was checked against the eye on a handful of moves only. It agrees with the obvious cases.
