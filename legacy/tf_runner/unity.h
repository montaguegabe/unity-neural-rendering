extern "C" int setup();

extern "C" int runModel(
  unsigned char* albedoBuffer,
  unsigned char* depthBuffer,
  unsigned char* normalsBuffer,
  unsigned char* outBuffer, int outRowPitch);

extern "C" int tearDown();
