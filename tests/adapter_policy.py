# SPDX-License-Identifier: GPL-3.0-only
"""Run with the bundled local interpreter, no device or microphone access."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"))
from natural_zh import pick_adapter
gpu=(b"Vulkan0","RTX",1,6900,7900)
igpu=(b"Vulkan1","Integrated",2,9000,9000)
small=(b"Vulkan0","Small",1,1900,2048)
busy=(b"Vulkan0","Busy",1,1580,8100)
other=(b"Vulkan2","Other",1,5200,5800)
assert pick_adapter([], {}) is None
assert pick_adapter([igpu,small], {}) is None
assert pick_adapter([gpu], {"RTX":1250}) is None
assert pick_adapter([busy], {"Busy":5990}) is None
assert pick_adapter([gpu,igpu], {"RTX":3810})==gpu[:2]
assert pick_adapter([igpu,gpu,other], {"RTX":3200})==other[:2]
assert pick_adapter([other], {})==other[:2]
assert pick_adapter([(b"Vulkan8","VRAM 3 GB",1,2770,3030)],{"VRAM 3 GB":2712})[0]==b"Vulkan8"
assert pick_adapter([(b"CPU","wrong",1,6900,7900)],{}) is None
print("9 adapter policy checks passed")
