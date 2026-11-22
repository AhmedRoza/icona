#include <stddef.h>
#include "webp/decode.h"
__declspec(dllexport) int FI_WebPInfo(const unsigned char* data, size_t size, int* w, int* h) { return WebPGetInfo(data,size,w,h); }
__declspec(dllexport) int FI_WebPDecode(const unsigned char* data, size_t size, unsigned char* output, size_t output_size, int stride) { return WebPDecodeBGRAInto(data,size,output,output_size,stride) != NULL; }
