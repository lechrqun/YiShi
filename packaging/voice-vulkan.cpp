// SPDX-License-Identifier: GPL-3.0-only
#include "ggml-backend.h"
#include <cstring>
#include <cstdio>
// GGML backends are linked into this module. Do not discover DLLs in PATH or the CWD.
extern "C" void __wrap_ggml_backend_load_all(void) {}
extern "C" __declspec(dllexport) int yishi_adapter(int i,char *name,char *desc,size_t *available,size_t *total) {
    try {
        if (i<0 || (size_t)i>=ggml_backend_dev_count()) return -1;
        auto dev=ggml_backend_dev_get(i);
        auto id=ggml_backend_dev_name(dev);
        if (!id || std::strncmp(id,"Vulkan",6)!=0) return 0;
        std::snprintf(name,32,"%s",id);
        std::snprintf(desc,256,"%s",ggml_backend_dev_description(dev));
        ggml_backend_dev_memory(dev,available,total);
        return ggml_backend_dev_type(dev)==GGML_BACKEND_DEVICE_TYPE_GPU ? 1:2;
    } catch (...) {return -1;}
}