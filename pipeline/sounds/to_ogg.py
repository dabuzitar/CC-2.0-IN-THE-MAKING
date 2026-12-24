"""Run by Blender, which brings a free sound encoder: blender --background --python to_ogg.py -- <in.wav> <out.ogg> [...]"""

import os, sys
import bpy

files = sys.argv[sys.argv.index("--") + 1 :]
for source, target in zip(files[::2], files[1::2]):
    scene = bpy.data.scenes.new("s")
    bpy.context.window.scene = scene
    scene.render.fps = 100
    ed = scene.sequence_editor_create()
    strip = (ed.strips if hasattr(ed, "strips") else ed.sequences).new_sound("s", source, 1, 1)
    scene.frame_start, scene.frame_end = 1, max(1, int(strip.frame_final_end) - 1)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    bpy.ops.sound.mixdown(filepath=target, container="OGG", codec="VORBIS", bitrate=160, format="S16")
    print("OGG", os.path.basename(target), os.path.getsize(target) // 1024, "KB")
