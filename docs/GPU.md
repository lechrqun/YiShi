# Windows 听译加速

## 自动复用与听译提速
启动时在本机检查可用的听译运行库。已在一式安装的直接使用。找到本版匹配的两份 DLL 时原位复用，找到匹配的官方 ZIP 时自动校验并解压到资源目录。无需手动导入。如果之前已关闭听译加速，原选择会保留。开启后对新任务生效。
采用 NVIDIA cuBLAS 12.8.4.1 Windows x64。优先查找一式资源、安装来源、同一发行目录下旧版本的「可选运行库」及常见 CUDA 位置。不全盘扫描，不会自动下载、安装驱动或改变系统变量。找不到匹配版本时可在「资源管理 → 听译显卡加速」点「下载安装」，阅读许可后确认。联网下载约 538 MiB，安装时建议留出 1.5 GiB。无需下载时，安装包保持轻量。
通话在停顿时先准备译文，确认说完后再交给发送流程。继续说话会撤销刚才的候选句。条件合适时合并处理多句翻译。朗读倍速、字幕停留设置、人物语音和翻译模型沿用原配置。设置页会显示听译负载策略，线程数按每个新启动的推理进程评估，低配或内存紧张时会更早释放空闲模型。
在兼容的 NVIDIA 独显上，通话双向识别和翻译、电脑声音字幕、影片预译和连续文字翻译会尝试使用显卡。影片增强识别仍需安装「影视增强识别」并启用。开始通话或预译后可看 CPU 或 GPU 状态。显存不足、不兼容、未装库、关闭加速时使用 CPU。短句即译优先减少首次等待，首次载入显卡可能更慢。关闭加速后新开的听译任务使用 CPU，不会删除运行库。
「即译与朗读」可分别设置中英文音色。英文可选快速女声、快速男声和六个人物，人物需英文朗读与人物语音资源。手动英文朗读、听力故事和模拟题可选音色。通话自动发送时单独点「译声」选对方听到的声音。原始导入录音保持原声。

CTranslate2 采用 int8_float32 在显卡推理，CPU 沿用 int8。仅在一式子进程中显式加载经 SHA-256 校验的 cuBLAS 文件，驱动从系统目录读取。运行库版本与文件长度见 src/CudaKit.cs 和 src/translate.py。下载来源为 NVIDIA 官方分发清单 https://developer.download.nvidia.com/compute/cuda/redist/redistrib_12.8.1.json 。使用条款见 https://docs.nvidia.com/cuda/archive/12.8.1/eula/index.html 。

普通识别与增强识别加载前分别要求显存空闲至少 1536 和 2304 MiB，中英和多语翻译分别要求 1024 和 1536 MiB。未取得显存统计时使用 CPU。推理失败会用相同输入在 CPU 重试，预译对齐会重新编码原始声音，避免复用显卡中间结果。即时短句初次启动使用 CPU，连续翻译复用进程。英文选音通话与手动朗读分别保存。

tests/compute_policy.py 使用模拟设备检查回退，tests/ComputeProof.dev.cs 只使用合成音频，覆盖双向通话、增强预译、缺库和联网续传。调试程序需要在独立目录创建 preview.tag，首个参数应是已安装语音和增强模型的 1.0.0 资源目录。第二个参数为 cpu、network、install、compare，后面按需传入官方 ZIP 或已验证的 cuBLAS 文件夹。

# Windows 人物合成加速

使用现有 voice-zh-plus 的两份 GGUF 权重。保持原有 Q4_K_M、Q8_0、采样参数、固定角色与输出采样率。新安装程序附带 CPU/Vulkan 运算代码，语音、模型、词典和皮肤仍走资源管理。未加载人物语音时不初始化显卡。通话仅预热用户主动启用的译声模型。

## 自适应听译测试

Windows 安装包不附带 cuBLAS。通过独立路径或安装来源寻找同一套经过校验的 DLL，不对任意同名组件放行。无独立显卡或内存余量不足时依然使用本地 CPU。CPU 模型关闭 MKL 预打包缓存，见 https://opennmt.net/CTranslate2/performance.html 。低配时限制每个模型线程、禁用 ONNX Runtime 的内存池并减少临时预览，不改变已确认语句的搜索宽度。

在独立目录运行 ProbeM.dev.cs 覆盖有库、无库、ZIP、升级沿用和用户主动关闭。ComputeProof.dev.cs 的 compare 模式生成模拟通话样本。用本地解释器运行 tests/stream_timing.py，依次传入引擎脚本目录和样本目录。按 96 毫秒一包模拟送入，记录首条预览、最终确认和进程内存。tests/pause_checks.py 检查短暂停顿、后续语音、断开重置及重复提交。测试不依赖真实通话或麦克风。

## 构建运行库
使用以下版本的源码，解压到同一工作树。项目的构建脚本从独立构建目录读取原始目标文件，生成库时只修改临时副本。保留上游 MIT 声明以及 MinGW-w64 运行时条款，见 notices/VOICE.md。

- [qwentts.cpp](https://github.com/ServeurpersoCom/qwentts.cpp/tree/f7e9ad57e01b2fb6a3f55785d683e09a19cc0153)
- [ggml](https://github.com/ServeurpersoCom/ggml/tree/9b044a1dabb929ba14444fab3fdff5ddebe067ee) 对应源码位于 qwentts.cpp 的 ggml 子目录

Windows x64 使用 MinGW-w64 GCC 16.1、Ninja、CMake 和 Vulkan SDK（包含 glslc 和 libvulkan-1.dll.a）。分别在 cpu 和 vk 构建目录执行 Release 构建。CPU 设 GGML_VULKAN=OFF，vk 设 GGML_VULKAN=ON。

```text
-G Ninja -DCMAKE_BUILD_TYPE=Release -DGGML_NATIVE=OFF -DGGML_AVX=ON -DGGML_AVX2=ON -DGGML_FMA=ON -DGGML_F16C=ON -DGGML_OPENMP=OFF -DGGML_CPU_REPACK=ON -DBUILD_SHARED_LIBS=OFF -DGGML_BUILD_TESTS=OFF -DGGML_BUILD_EXAMPLES=OFF -DGGML_CCACHE=OFF -DQWEN_SHARED=ON
cmake --build cpu --target qwen
cmake --build vk --target qwen
```

在 PowerShell 7 中使用本项目的 packaging/build-voice-backends.ps1，将 Tree 指向上游源码，CPU 和 Vulkan 分别指向两个构建目录，VulkanImport 指向 SDK 导入库，Build 指向一个全新临时目录，Compiler 为 g++.exe。将生成的两个 yishi-*.dll 放入 packaging/runtime。若工具链版本导致产物摘要不同，应先核查源码与构建，再更新 src/natural_zh.py 中对应的 BACKENDS 摘要。生产构建检查两个文件的摘要。使用现成安装包无须安装任何编译工具。

## 运行策略
只从应用目录按固定摘要加载私有库，Vulkan 加载器来自系统。启动合成前检测 AVX2 等 CPU 能力，已有固定示范可单独复用。仅选择报告为独立 GPU 且有显存余量的适配器，驱动支持 NVML 时再核对可用显存。没有满足要求的设备时回到 CPU。极低内存时仅允许原有录制示范，无法安全加载时提示用户，不换角色。

Windows 内存限制和空闲时间在 src/CharacterPool.cs 中。声线使用一个独立子进程和串行请求，翻译与识别不共用此锁。GPU 初始化失败时可用 CPU 重试相同请求。所有应用界面共用一次模型加载，设置中可关闭加速或释放空闲模型。运行库装载完成后，重新建立只读按需文件视图，避免已复制的权重文件页常驻。固定人物语音只允许短段、无参考音频、单批次，最多 242 个生成帧。缓存容量 1024 位，分配前核对实际提示长度和完整生成预算，越界时拒绝该段。缓存精度与声学模型均不变。

## 检查
使用独立输出目录、preview.tag 和资源路径运行 YiShi.VoiceProofJ 与 YiShi.BackendProof。后者会临时重命名**测试副本**内的 Vulkan 运行库进行回退测试，禁止在已安装目录中运行。测试只用固定文字和内存音频，不接入真实通话。
