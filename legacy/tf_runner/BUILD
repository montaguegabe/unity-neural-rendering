package(
    default_visibility = ["//tensorflow:internal"],
)

licenses(["notice"])  # Apache 2.0

exports_files(["LICENSE"])

load("//tensorflow:tensorflow.bzl", "tf_cc_library")



tf_cc_library(
    name = "unityRunner",
    srcs = [
        "main.cc",
        "unity.h"
    ],
    hdrs = [
        "unity.h"
    ],
    linkopts = select({
        "//conditions:default": ["-lm"],
    }),
    deps = select({
        "//conditions:default": [
            "//tensorflow/cc:cc_ops",
            "//tensorflow/core:core_cpu",
            "//tensorflow/core:framework",
            "//tensorflow/core:framework_internal",
            "//tensorflow/core:lib",
            "//tensorflow/core:protos_all_cc",
            "//tensorflow/core:tensorflow",
            "//tensorflow/cc/saved_model:constants",
            "//tensorflow/cc/saved_model:signature_constants",
            "//tensorflow/cc/saved_model:tag_constants",
            "//tensorflow/cc/saved_model:reader",
            "//tensorflow/cc/saved_model:loader",
        ],
    }),
    alwayslink=False,
    linkstatic=False,
    #textual_hdrs = ["unity.h"]
)

