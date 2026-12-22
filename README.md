# Neural Rendering in Unity

![A walk through the bundled house: the three buffers on top, and below them the output of the 2019 generator and of the 2026 generator with temporal reprojection](peek.gif)

*Top: the three buffers Unity renders. Bottom: what the 2019 generator makes of them, and what the 2026 generator makes of them with temporal reprojection on.*

This project uses a generative network to convert simple shader renderings of interiors (albedo, depth, normals) into photographic-looking renders, in real time, inside Unity. It began as the 2019 class project "Supervision Methods for Neural Rendering" (Preetham Gujjula, Gabe Montague, Matthew Tancik; CS284A, UC Berkeley).

![Albedo, depth and normals of one view of a house, and the network's output](samples/overview.png)

*Left to right: the three buffers Unity renders for one view of the SUNCG house that ships with the project, and what the network makes of them.*

For years this repository had the Unity project but not the trained network or anything that ran it. As of December 2026 both are here: the 2019 network is published on Hugging Face, it runs inside Unity with Unity's own inference package instead of the 2019 native TensorFlow plugin, and a new generator trained in 2026, which is closer to photographs and flickers less, is what the project downloads by default. See [what was and was not tested](#what-was-tested) before relying on it.

## Run it

You need [Unity 6](https://unity.com/releases/unity-6) (6000.2 or newer; the project was last saved with 6000.2.2f1). Nothing else: no Python, no TensorFlow, no native plugin, no dataset download.

1. Clone the repository and open the folder as a project in Unity Hub. The first open takes a few minutes while Unity fetches the `com.unity.ai.inference` package.
2. Unity asks whether to download the trained network (46 MB). Say yes. You can also do this later with **Neural Rendering > Download Model** in the menu bar.
3. Open the scene `Assets/RealtimeDemo.unity` and press Play.

You are standing in the one SUNCG house that ships with the project. The screen shows albedo, depth and normals on three quarters and the network's output on the fourth.

| Key | Action |
| --- | --- |
| W A S D, Q E | Move, down and up |
| Mouse, or arrow keys | Look. Use the arrow keys over remote desktop, where the pointer cannot be captured |
| 1 2 3 | Show albedo, depth or normals only |
| 4 | Show the network output only |
| 5 | Show all four |
| V | Jump to the next camera of the house |
| M | Switch to the next generator, when more than one is present (see `NeuralRenderer.candidatesFolder`) |
| T | Turn temporal reprojection on or off (see [below](#temporal-reprojection)) |
| [ ] | Lower or raise the reprojection's history weight by 0.05 |
| Escape | Quit (in a built player) |

The label on the network output shows whether reprojection is on, and its weight.

**Neural Rendering > Build Realtime Demo** makes a standalone player in `Builds/`.

### Without opening the editor

On macOS with Unity installed through Unity Hub:

```bash
tools/unity.sh RenderSampleFrames   # downloads the network, writes Output/sample_*.png
tools/unity.sh BuildDemo            # builds Builds/RealtimeDemo.app
```

Set `UNITY` to the editor binary on other systems. `RenderSampleFrames` renders the house from each of its 14 cameras and writes each buffer and the network output as a PNG.

### Without Unity

The network can be run on any three buffer images with [uv](https://docs.astral.sh/uv/) (or any Python with `numpy`, `onnxruntime` and `pillow`):

```bash
uv run python/run_model.py --albedo samples/albedo.png --depth samples/depth.png --normals samples/normals.png --output render.png
```

`samples/` holds one set of buffers (camera 2 of the bundled house), and `samples/neural.png` is what Unity produced for it.

## The network

The trained networks live at [huggingface.co/montaguegabe/unity-neural-rendering](https://huggingface.co/montaguegabe/unity-neural-rendering):

- `generator_cut_2026.onnx` is the generator the project uses. Both Unity and `python/run_model.py` download it to `Assets/Resources/generator_cut_2026.onnx` and check its SHA-256. The address and checksum are in [`model.json`](model.json).
- `generator_a2b.onnx` is the 2019 generator. To compare the two in the demo, download it into `Assets/Resources/Candidates/` and switch with `M`.
- `saved_model/` is the original TensorFlow 1.13 SavedModel from 2019, unmodified, with the whole CycleGAN training graph.

Both generators are the standard CycleGAN ResNet generator, taking 9 input channels (albedo, depth, normals) at 256x256, and both were trained without paired data: Unity renders of SUNCG interiors on one side, photographs of indoor scenes from the NYU Depth dataset on the other.

- **The 2019 generator** was trained by Matthew Tancik as a CycleGAN (Zhu et al., 2017) on about 70,000 renders. Its training code was never in this repository.
- **The 2026 generator** was trained with CUT (Park et al., 2020) and a loss that penalises the output for changing when the view shifts slightly. On 1,884 held-out views it is closer to photographs than the 2019 one (KID 0.054 against 0.095), and on 38 scripted camera moves it flickers less (1.23 against 1.49 on slow moves, where 1.00 is a steady picture). The code, the other runs and a blind comparison are in [`training/`](training/README.md).

[`python/convert_to_onnx.py`](python/convert_to_onnx.py) is how the 2019 ONNX file was made from the SavedModel:

```bash
uv run python/convert_to_onnx.py path/to/saved_model generator_a2b.onnx
```

Expect what a class project gives you. The output is 256x256 and loosely plausible, it flickers from frame to frame (less with [temporal reprojection](#temporal-reprojection), which the demo turns on), and the networks only ever saw SUNCG-style interiors.

## Temporal reprojection

The generator invents detail (grain, lighting, texture) that is not tied to surfaces, so its output shimmers when the camera moves, most visibly when it moves slowly. The realtime demo therefore blends every frame with the accumulated output of the frames before it, looked up where each pixel was a frame ago. The house does not move, so that position follows exactly from the pixel's depth and the two camera poses. History is dropped where the pixel was off screen or hidden a frame ago. The code is [`Assets/Scripts/TemporalReprojection.cs`](Assets/Scripts/TemporalReprojection.cs) and the shader of the same name.

It is on by default with a history weight of 0.8: each frame is one part new network output to four parts history. `T` turns it off and on, `[` and `]` change the weight, and the command line argument `-reproject <weight>` sets it at the start (`-reproject 0` for off). With it off, the output is the network's, unchanged.

What it does to the 2019 generator, measured on 38 scripted camera moves of 12 frames in three SUNCG houses, at a slow speed (0.1 degrees and 3 mm a frame) and a normal one (1 degree and 3 cm a frame):

| History weight | Excess, slow | Residual, slow | Residual, normal | Sharpness, slow | Sharpness, normal |
| --- | --- | --- | --- | --- | --- |
| off | 1.47 | 2.01 | 3.11 | 1.00 | 1.00 |
| 0.5 | 1.01 | 1.22 | 1.94 | 0.86 | 0.80 |
| 0.7 | 0.86 | 0.86 | 1.44 | 0.78 | 0.72 |
| 0.8 | 0.78 | 0.66 | 1.18 | 0.74 | 0.68 |
| 0.9 | 0.71 | 0.44 | 0.91 | 0.69 | 0.64 |
| 0.95 | 0.69 | 0.34 | 0.76 | 0.67 | 0.63 |

- *Excess* is the frame-to-frame change relative to the image's own edge strength, and *residual* is the same for the change that is left once the previous frame has been moved to where the camera's motion puts it. Both are relative to the albedo buffer, so 1 means as steady as the scene itself. Excess says little at the normal speed, where the motion itself is most of the change.
- *Sharpness* is the mean edge strength relative to the output without reprojection. Most of what is lost is the detail that flickered, which averages away; that is the price of the steadier picture. The albedo buffer, which has no invented detail, keeps 0.87 of its edge strength through the same blend at 0.8. Resampling the history every frame would blur much more if done naively (0.72 for the albedo with bilinear lookups in a history of the image's own size), which is why the history is kept at three times the resolution and looked up with a Catmull-Rom filter.

The 2026 generator starts steadier and loses less to the blend. At a history weight of 0.8 its residual is 0.40 on slow moves and 0.72 at normal speed (1.41 and 1.95 with reprojection off), and it keeps 0.89 and 0.84 of its sharpness.

To measure it yourself (with other generators in `Assets/Resources/Candidates`, each is measured too):

```bash
tools/unity.sh RenderReprojectedMoves -outputPath rendered -turn 0.1 -step 0.003 -weights 0.5,0.8,0.9
uv run training/flicker.py --rendered rendered
```

## SUNCG

The Unity project loads houses from the SUNCG dataset (Song et al., 2017). SUNCG was taken offline by its authors after a legal dispute and is no longer distributed, so this repository does not depend on having it: one SUNCG house (`0281672d36e80003814a0a775676a0c7`, 6.5 MB with its objects, textures and camera file) ships with the project in `Assets/StreamingAssets/SUNCG`, and everything runs on that house out of the box. `houses.txt` in the project root is only the list of all SUNCG house IDs.

If you have a full SUNCG copy, the project uses it instead. The folder needs `house`, `object`, `room` and `texture` subfolders, plus a `cameras` subfolder with the camera positions generated by the [SUNCG toolbox](https://github.com/shurans/SUNCGtoolbox). Tell the project where it is in one of three ways:

- the command line argument `-suncgPath <folder>` (for built players)
- the environment variable `SUNCG_PATH`
- a file `suncg_path.txt` in the project root with the folder on its first line (the easiest way in the editor; it is ignored by git)

The realtime demo loads the house at the start index of `range.txt`, or the one named by `-house <id>`, and starts at its first camera (or the one given by `-camera <index>`). `-model <name>` picks the generator to start with, and `-reproject <weight>` sets [temporal reprojection](#temporal-reprojection).

## Exporting training data

The exporter writes, for every camera of every house in a range, one PNG per buffer (`depth`, `depthb`, `normals`, `ndotv`, `albedo`, `opengl`). Which buffers are written is set in `Assets/Scripts/Config.cs`.

- Open `Assets/SampleScene.unity` and press Play, or for greater speed make a standalone player with **Neural Rendering > Build Data Exporter** (`tools/unity.sh BuildExporter`) and run it.
- Without a SUNCG copy configured this exports the bundled house, into `Output/` in the project root (from a player: into the application's user data folder, or wherever `-exportPath <folder>` says).
- With a SUNCG copy, `range.txt` holds the start house index on the first line and the end house index on the second (there are about 45,000 houses). `houses.txt` and `range.txt` are read from the SUNCG folder if you copy them there, otherwise from the project root. Images go to the `output` folder inside the SUNCG folder, or to `-exportPath <folder>`.
- After completion a line is added to `completed.txt` (in the SUNCG folder, or next to the images for the bundled house).

At large scale, `bulk.py` runs the standalone exporter one batch of houses at a time, zips each batch and moves the zip to another folder:

```bash
python3 bulk.py --suncg ~/SUNCG --app Builds/SUNCGGen.app --dest /Volumes/Drive
```

## What was tested

Tested in December 2026 on macOS (Apple Silicon) with Unity 6000.2.2f1 and `com.unity.ai.inference` 2.6.1, all from the command line:

- A fresh clone opens and compiles, and the editor downloads and imports the network (checked with the 2019 generator; with the 2026 one the download was checked in an existing checkout).
- `tools/unity.sh RenderSampleFrames` renders the bundled house and runs the network on the GPU. Its output matches `python/run_model.py` on the same buffers to within one 8-bit step, for both generators.
- The 2019 ONNX model matches the original TensorFlow SavedModel to within 3e-6 on the two test inputs that survive from 2019.
- `tools/unity.sh BuildDemo` builds a player. Started headless, the player renders the bundled house through the network, and with `-suncgPath` houses from a SUNCG copy.
- `tools/unity.sh BuildExporter` builds the exporter, which exported all six buffers for the bundled house and for houses from a SUNCG copy. For a house that is also in the 2019 training export, the new images match the 2019 ones except along object edges, where the anti-aliasing differs.
- Temporal reprojection, without a window: `tools/unity.sh RenderReprojectedMoves` played the camera moves through the network and the reprojection, which gave the numbers [above](#temporal-reprojection), and saved frames of the faster moves were looked over for ghosting where surfaces come into view (none found). The player's self test gives the same network output as before, bit for bit, with reprojection off or on, and with a camera that stands still the reprojected image is the network output.
- Training and scoring the 2026 generator: see [`training/README.md`](training/README.md) for what was and was not tested there.
- Overlapping rooms: in a SUNCG house where a hall spans the whole house with bedrooms inside it, the two floors used to flicker against each other. The loader now lifts the inner room's floor by 2 mm, which was checked on that house's camera moves.

Not tested:

- Temporal reprojection in the running demo: the `T`, `[` and `]` keys, the label, how it looks in motion and what it costs in frame rate.
- Most of playing the demo by hand. The built player was started once in a window over a remote desktop session and ran; pointer capture does not work in such a session, which is why the arrow keys also look around. The editor's Play mode, the download dialog and the menu items were never exercised by hand, and the frame rate was not measured.
- Windows and Linux. The depth and N.V shaders carried a stale "exclude from Direct3D 11" line from 2019, which is removed, but nothing was run there.
- Unity versions other than 6000.2.2f1.
- `bulk.py` from start to finish.
- The 2019 TensorFlow runner in `legacy/`, which is kept for the record and has not been built since 2019.

## The 2019 pipeline

In 2019 the network ran through a native Unity plugin that linked a TensorFlow 1.13 build with CUDA. What survives of that, and what was lost, is described in [`legacy/README.md`](legacy/README.md). The `realtime` and `camera_walk` branches are the project as it was then, and [`legacy/peek_2019.gif`](legacy/peek_2019.gif) is the recording of the original demo, with generators trained on three different sets of buffers.

## Credits

SUNCG house file loading adapted from HammadB's [SUNCGViewer](https://github.com/HammadB/SUNCGUnityViewer). OBJ loading by [Dummiesman](https://assetstore.unity.com/packages/tools/modeling/runtime-obj-importer-49547).
