# The 2019 realtime pipeline

The realtime demo in the paper did not use Unity's inference package, which did not exist yet. This folder documents how it worked and holds what survives of it. Nothing here is needed to run the project today, and none of it has been built since 2019.

## How it worked

1. `Assets/Scripts/Control.cs` on the [`realtime` branch](https://github.com/montaguegabe/unity-neural-rendering/tree/realtime) rendered albedo, depth and normals at 256x256 every frame, read the pixels back to the CPU and passed the three byte arrays to a native plugin.
2. The plugin, `Assets/Plugins/RenderingPlugin.bundle` on that branch, was a modified copy of Unity's [NativeRenderingPlugin](https://github.com/Unity-Technologies/NativeRenderingPlugin) sample. On each render event it called the runner library and copied the result into a Unity texture. Besides the sample's `SetTimeFromUnity`, `SetTextureFromUnity` and `GetRenderEventFunc` it exported `SetInputTexturesFromUnity` and `SetRenderingOn`.
3. The runner, `libunityRunner.so`, was a small C++ library built inside a TensorFlow 1.13.1 source tree. It loaded the SavedModel once (`setup`), ran the generator on the three buffers (`runModel`) and closed the session (`tearDown`). Its source is in [`tf_runner`](tf_runner).

TensorFlow was built from source with CUDA 10.0 and cuDNN 7 for a MacBook Pro with an NVIDIA GeForce GT 750M (2 GB). No current Mac can run that build.

## What survives

| Piece | Status |
| --- | --- |
| Trained network (TensorFlow SavedModel, step 160002) | Survives, but is no longer published: the project now downloads a generator trained in 2026 (see the main README) |
| Runner source (`main.cc`, `unity.h`, `BUILD`) | In [`tf_runner`](tf_runner), with the two edits described below |
| Unity side (`Control.cs`) | On the `realtime` branch |
| Plugin binary | On the `realtime` branch. It links the runner and TensorFlow by absolute paths on the machine it was built on, so it does not load anywhere else |
| Plugin source (the modified `RenderingPlugin.cpp`) | Lost. Only the compiled bundle remains |
| Training code | Never part of this repository. The networks were trained by Matthew Tancik with a CycleGAN whose architecture was modified to take a variable number of input channels |

## The runner source

`tf_runner` is the folder that sat at `tensorflow/examples/unity` in the TensorFlow 1.13.1 tree. `main.cc` appears to have started from TensorFlow's `label_image` example (Apache 2.0). Two things differ from the file as it was found:

- The SavedModel folder was a hard-coded absolute path. It is now read from the environment variable `NEURAL_RENDERING_SAVED_MODEL`.
- The surviving copy had the `session->Run` call commented out and wrote flat gray, which matches the "fake" build used to test the plugin without TensorFlow. The call and the use of its output are restored.

Build notes from 2019:

```
bazel build unity/... -c opt --config=opt --config=nonccl
```

Players were built with Unity 2019.1.0f2 and, going by the notes kept with the builds, started with `-force-low-power-device`, which puts Unity on the integrated GPU, presumably to leave the NVIDIA card's memory to TensorFlow.

## What replaced it

`Assets/Scripts/NeuralRenderer.cs` does the job of the plugin and the runner together: it converts the three render textures to tensors on the GPU, runs a generator in ONNX form with Unity's inference package, and writes the result to a render texture. At first that was the 2019 generator, converted from the SavedModel by [`convert_to_onnx.py`](convert_to_onnx.py); on the two surviving 2019 test inputs the ONNX model matched the TensorFlow model to within 3e-6. It has since been replaced by the generator trained in 2026.
