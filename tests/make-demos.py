"""Encode synthetic WPF documentation fixtures. Requires Pillow; no user content is read.

First: powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/run-features.ps1 -Demos
Then:  python tests/make-demos.py
"""
from pathlib import Path
from PIL import Image

project = Path(__file__).resolve().parents[1]
source = project / "build" / "demo-frames"
output = project / "docs" / "assets"
output.mkdir(exist_ok=True)

demos = (
    ("rope-interact", False),
    ("pin-and-basket", False),
    ("text-and-ocr", True),
)

for name, per_frame_palette in demos:
    frames = [Image.open(path).convert("RGB") for path in sorted((source / name).glob("*.png"))]
    durations = [int(value) for value in (source / name / "timing.txt").read_text(encoding="utf-8").splitlines() if value.strip()]
    assert frames and len(frames) == len(durations), f"Incomplete frames: {name}"
    if per_frame_palette:
        converted = [frame.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE) for frame in frames]
    else:
        step = max(1, len(frames) // 16)
        sampled = frames[::step]
        if frames[-1] not in sampled:
            sampled.append(frames[-1])
        width, height = frames[0].size
        mosaic = Image.new("RGB", (width, height * len(sampled)))
        for idx, frame in enumerate(sampled):
            mosaic.paste(frame, (0, idx * height))
        palette = mosaic.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
        converted = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
    path = output / f"{name}.gif"
    kwargs = dict(save_all=True, append_images=converted[1:], duration=durations, loop=0, optimize=True)
    if per_frame_palette:
        kwargs["disposal"] = 2
    converted[0].save(path, **kwargs)
    with Image.open(path) as gif:
        assert gif.size == frames[0].size and gif.n_frames > 1
    print(f"{path.name}: {path.stat().st_size:,} bytes")
