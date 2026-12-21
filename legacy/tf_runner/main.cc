#include <cstdlib>
#include <fstream>
#include <iostream>
#include <utility>
#include <vector>

#include "unity.h"
#include "tensorflow/cc/ops/const_op.h"
#include "tensorflow/cc/ops/image_ops.h"
#include "tensorflow/cc/ops/standard_ops.h"
#include "tensorflow/core/framework/graph.pb.h"
#include "tensorflow/core/framework/tensor.h"
#include "tensorflow/core/framework/types.pb.h"
#include "tensorflow/core/graph/default_device.h"
#include "tensorflow/core/graph/graph_def_builder.h"
#include "tensorflow/core/lib/core/errors.h"
#include "tensorflow/core/lib/core/stringpiece.h"
#include "tensorflow/core/lib/core/threadpool.h"
#include "tensorflow/core/lib/io/path.h"
#include "tensorflow/core/lib/strings/str_util.h"
#include "tensorflow/core/lib/strings/stringprintf.h"
#include "tensorflow/core/platform/env.h"
#include "tensorflow/core/platform/init_main.h"
#include "tensorflow/core/platform/logging.h"
#include "tensorflow/core/platform/types.h"
#include "tensorflow/core/public/session.h"
#include "tensorflow/core/util/command_line_flags.h"
#include "tensorflow/cc/saved_model/constants.h"
#include "tensorflow/cc/saved_model/signature_constants.h"
#include "tensorflow/cc/saved_model/tag_constants.h"
#include "tensorflow/cc/saved_model/loader.h"

// Example low level rendering Unity plugin

#include <assert.h>
#include <math.h>

// These are all common classes it's handy to reference with no namespace.
using tensorflow::Flag;
using tensorflow::Tensor;
using tensorflow::Status;
using tensorflow::string;
using tensorflow::int32;

tensorflow::SavedModelBundle g_bundle;

extern "C" int setup() {

  // We need to call this to set up global state for TensorFlow.
  char  arg0[] = "unity";
  char* argv2[] = { &arg0[0], NULL };
  int   argc2   = (int)(sizeof(argv2) / sizeof(argv2[0])) - 1;
  tensorflow::port::InitMain(argv2[0], &argc2, (char ***)(&argv2));
  
  // Load model
  const tensorflow::RunOptions run_options;
  const std::unordered_set<string> tags = {tensorflow::kSavedModelTagServe};
  // 2026 edit: in 2019 the SavedModel folder was a hard-coded absolute path.
  const char* model_dir = std::getenv("NEURAL_RENDERING_SAVED_MODEL");
  if (model_dir == nullptr) {
    std::cout << "NEURAL_RENDERING_SAVED_MODEL is not set" << std::endl;
    return -1;
  }
  Status load_status = LoadSavedModel(tensorflow::SessionOptions(), run_options, model_dir, tags, &g_bundle);

  if (!load_status.ok()) {
    std::cout << "Fail" << std::endl;
    return -1;
  }

  return 0;
}

static float b2f(unsigned char byte) {
  return static_cast<float>(byte) / 127.5f - 1.0f;
}
static unsigned char f2b(float f) {
  return static_cast<unsigned char>((f + 1.0f) * 127.5f);
}

/* int argc, char* argv[] */
// 256x256x12, 256x256x3
extern "C" int runModel(
  unsigned char* albedoBuffer,
  unsigned char* depthBuffer,
  unsigned char* normalsBuffer,
  unsigned char* outBuffer, int outRowPitch) {

  string input_layer = "real_A_and_B_images:0";
  string output_layer = "generatorA2B/Tanh";

  const int dim = 256;
  const int depth = 12;
  tensorflow::Tensor image_tensor(
    tensorflow::DT_FLOAT, 
    tensorflow::TensorShape({ 1, dim, dim, depth }));
   
  // Import buffer
  auto input_tensor_mapped = image_tensor.tensor<float, 4>();
  unsigned char* albedoSrc = albedoBuffer;
  unsigned char* depthSrc = depthBuffer;
  unsigned char* normalsSrc = normalsBuffer;
  for (int y = 0; y < dim; ++y) {
    unsigned char* albedoPtr = albedoSrc;
    unsigned char* depthPtr = depthSrc;
    unsigned char* normalsPtr = normalsSrc;
    for (int x = 0; x < dim; ++x) {
      // Input is ARGB with 8 bits/channel
      input_tensor_mapped(0, y, x, 0) = b2f(albedoPtr[1]);
      input_tensor_mapped(0, y, x, 1) = b2f(albedoPtr[2]);
      input_tensor_mapped(0, y, x, 2) = b2f(albedoPtr[3]);
      input_tensor_mapped(0, y, x, 3) = b2f(depthPtr[1]);
      input_tensor_mapped(0, y, x, 4) = b2f(depthPtr[2]);
      input_tensor_mapped(0, y, x, 5) = b2f(depthPtr[3]);
      input_tensor_mapped(0, y, x, 6) = b2f(normalsPtr[1]);
      input_tensor_mapped(0, y, x, 7) = b2f(normalsPtr[2]);
      input_tensor_mapped(0, y, x, 8) = b2f(normalsPtr[3]);
      albedoPtr += 4;
      depthPtr += 4;
      normalsPtr += 4;
    }
    albedoSrc += 256 * 4;
    depthSrc += 256 * 4;
    normalsSrc += 256 * 4;
  }

  // Actually run the image through the model.
  // 2026 edit: the surviving copy of this file had the Run call and the use
  // of its output commented out and wrote flat gray instead (it is the source
  // of the "fake" build used to test the plugin without TensorFlow). They are
  // restored here.
  std::vector<Tensor> outputs;
  Status run_status = g_bundle.session->Run({{input_layer, image_tensor}},
                                   {output_layer}, {}, &outputs);
  if (!run_status.ok()) {
    LOG(ERROR) << "Running model failed: " << run_status;
    return -1;
  }

  // Export buffer
  const auto output_tensor_mapped = outputs[0].tensor<float, 4>();
  unsigned char* dst = outBuffer;
  for (int y = 0; y < dim; ++y)
  {
    unsigned char* ptr = dst;
    for (int x = 0; x < dim; ++x)
    {
      for (int c = 0; c < 3; ++c) {
        ptr[0] = f2b(output_tensor_mapped(0, y, x, c));
        ptr += 1;
      }
    }

    // To next image row
    dst += outRowPitch;
  }

  return 0;
}

extern "C" int tearDown() {

  g_bundle.session->Close().IgnoreError();
  return 0;
}

