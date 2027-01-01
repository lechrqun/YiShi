# SPDX-License-Identifier: GPL-3.0-only
# Build from pinned qwentts.cpp source plus existing static Release ggml builds (see GPU.md).
param([Parameter(Mandatory)][string]$Tree,[Parameter(Mandatory)][string]$CPU,
 [Parameter(Mandatory)][string]$Vulkan,[Parameter(Mandatory)][string]$VulkanImport,
 [Parameter(Mandatory)][string]$Build,[string]$Compiler='g++.exe')
$ErrorActionPreference='Stop'
$Tree=(Resolve-Path $Tree).Path
$CPU=(Resolve-Path $CPU).Path
$Vulkan=(Resolve-Path $Vulkan).Path
$VulkanImport=(Resolve-Path $VulkanImport).Path
if(Test-Path -LiteralPath $Build){throw 'Use a new directory'}
[void](New-Item -ItemType Directory -Path $Build)
$Build=(Resolve-Path $Build).Path
Copy-Item -LiteralPath "$Tree\ggml\include","$Tree\src" -Destination $Build -Recurse
Copy-Item -LiteralPath "$PSScriptRoot\voice-vulkan.cpp" -Destination $Build
Copy-Item -LiteralPath $VulkanImport -Destination "$Build\libvulkan-1.dll.a"
# The tensor copies have finished synchronously. Re-open a demand-paged read
# view only for on-demand embedding rows. Metadata is owned by gguf, and no
# pending tensor copies retain pointers beyond wctx_alloc.
$before='    // Speaker encoder tensors are only present in Base checkpoints.'
$insert=@"
    // YiShi, Windows, fixed CustomVoice weights only.
    if (pt->model_type == "custom_voice" || pt->model_type == "customvoice") {
        auto & file = pt->gguf_talker;
        auto fresh = (uint8_t *) MapViewOfFile(file.mh, FILE_MAP_READ, 0, 0, 0);
        if (fresh) {
            if (UnmapViewOfFile(file.mapping)) file.mapping = fresh;
            else UnmapViewOfFile(fresh);
        }
    }
"@
$source="$Build\src\pipeline-tts.cpp"
$s=[IO.File]::ReadAllText($source)
if(!$s.Contains($before)){throw 'unexpected source'}
$kv="pt->talker.head_dim, 4096, pt->max_batch, kv_type"
$point='    s.perf.build_ms = t_build.ms();'
if(!$s.Contains($kv) -or !$s.Contains($point)){throw 'Unexpected context allocation'}
# In-app fixed short chunks use no reference prompt, at most 242 generated frames.
# Keep the original KV type and full prompt. Reject overflow instead of truncating it.
$protect=@"
    if (params->max_new_tokens <= 0 || s.prompt.T_ctx <= 0 ||
        params->max_new_tokens > pt->talker_kv.max_seq_len - s.prompt.T_ctx - 2) {
        e->slots.pop_back();
        return tts_admit_fail(job, QT_STATUS_GENERATE_FAILED);
    }
"@
$s=$s.Replace($kv,'pt->talker.head_dim, 1024, pt->max_batch, kv_type').Replace($point,$protect+"`n"+$point)
[IO.File]::WriteAllText($source,$s.Replace($before,$insert+"`n"+$before))
Push-Location -LiteralPath $Build
try {
 & $Compiler -pipe -c -Iinclude -O3 -DNDEBUG -o voice-vulkan.o voice-vulkan.cpp
 if($LASTEXITCODE){throw 'adapter build'}
 foreach($v in @('cpu','vulkan')){
  $from=if($v -eq 'cpu'){$CPU}else{$Vulkan}
  Copy-Item -LiteralPath "$from\CMakeFiles\qwen.dir\src\qwen.cpp.obj","$from\CMakeFiles\qwen.dir\src\pipeline-codec.cpp.obj","$from\ggml\src\ggml.a","$from\ggml\src\ggml-base.a","$from\ggml\src\ggml-cpu.a" -Destination $Build -Force
  $flags=@('-DGGML_MAX_NAME=128','-DGGML_USE_CPU','-DQWEN_BUILD','-D_FORTIFY_SOURCE=2','-Dqwen_EXPORTS')
  $libs=@('ggml.a','ggml-base.a','ggml-cpu.a')
  if($v -eq 'vulkan'){
    Copy-Item -LiteralPath "$from\ggml\src\ggml-vulkan\ggml-vulkan.a" -Destination $Build
    $flags+='-DGGML_USE_VULKAN'
    $libs+=@('ggml-vulkan.a','libvulkan-1.dll.a')
  }
  & $Compiler -pipe -c -Iinclude -Isrc -O3 -DNDEBUG '-std=gnu++17' -fvisibility=hidden -fno-keep-inline-dllexport @flags -o pipeline-tts.obj src/pipeline-tts.cpp
  if($LASTEXITCODE){throw 'tts build'}
  & $Compiler -O3 -DNDEBUG -shared -static -s -o "yishi-$v.dll" voice-vulkan.o qwen.cpp.obj pipeline-tts.obj pipeline-codec.cpp.obj '-Wl,--wrap,ggml_backend_load_all,--no-insert-timestamp' @libs ggml-base.a -ladvapi32 -lole32 -lshell32
  if($LASTEXITCODE){throw 'link'}
  Get-FileHash "yishi-$v.dll"|ForEach-Object {$_.Hash+' '+$v}
 }
} finally {Pop-Location}

