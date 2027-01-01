; SPDX-License-Identifier: GPL-3.0-only
; The interactive part of setup is the same WPF wizard as in development.
; Only the starting selection changes. No ZIP or runtime belongs in this stub.
Unicode true
!include "x64.nsh"
!include "LogicLib.nsh"
Name "一式 · 自定义安装"
OutFile "${TARGET}"
Icon "..\src\wand.ico"
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS all
SilentInstall silent
SetCompressor /SOLID /FINAL lzma
SetCompressorDictSize 8
SetCompress auto
SetDatablockOptimize on
CRCCheck force
VIProductVersion "1.0.0.0"
VIAddVersionKey "ProductName" "一式"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "1.0.0.0"
VIAddVersionKey "FileDescription" "一式 · 选择软件与资源位置"
VIAddVersionKey "LegalCopyright" "YiShi contributors · GPL-3.0-only"

!if "${PRESET}" == "App"
    !define ARG "--setup"
!else if "${PRESET}" == "Lite"
    !define ARG "--setup-lite"
!else if "${PRESET}" == "Call"
    !define ARG "--setup-call"
!else if "${PRESET}" == "Full"
    !define ARG "--setup-full"
!else
    !error "Unknown preset"
!endif

Var Stage
Section
    ${IfNot} ${RunningX64}
        MessageBox MB_OK|MB_ICONSTOP "此文件适用于 64 位 Windows。"
        SetErrorLevel 2
        Quit
    ${EndIf}
    InitPluginsDir
    StrCpy $Stage "$PLUGINSDIR\app"
    ClearErrors
    !include "${INSTALL_FILES}"
    IfErrors failed
    ClearErrors
    ExecWait '"$Stage\一式.exe" --verify' $0
    IfErrors failed
    IntCmp $0 0 verified failed failed
    verified:
    ClearErrors
    ExecWait '"$Stage\一式.exe" ${ARG}' $0
    IfErrors failed
    SetErrorLevel $0
    Goto done
    failed:
    MessageBox MB_OK|MB_ICONSTOP "无法验证或打开安装程序，请检查下载是否完整。"
    SetErrorLevel 3
    done:
    SetOutPath "$TEMP"
SectionEnd
