"""Convert high-quality Helsinki-NLP OPUS-MT "tc-big" EN<->TR models to CTranslate2 int8.

Output layout (consumed by ftz_offline_engine.py):
    <out>/en_tr_big/{model.bin, config.json, shared_vocabulary.*, source.spm, target.spm, ftz_model.json}
    <out>/tr_en_big/...

Usage:
    python tools/convert_models.py <out_dir>
"""

from __future__ import annotations

import json
import shutil
import sys
from pathlib import Path

import ctranslate2
from huggingface_hub import snapshot_download

MODELS = {
    "en_tr_big": "Helsinki-NLP/opus-mt-tc-big-en-tr",
    "tr_en_big": "Helsinki-NLP/opus-mt-tc-big-tr-en",
}


def convert(name: str, repo: str, out_root: Path) -> None:
    out_dir = out_root / name
    if (out_dir / "model.bin").exists():
        print(f"[skip] {name} already converted")
        return
    print(f"[download] {repo}")
    src_dir = out_root / f"_src_{name}"
    src = Path(snapshot_download(
        repo_id=repo,
        local_dir=str(src_dir),
        allow_patterns=["*.json", "*.spm", "*.bin", "*.txt", "*.model", "*.safetensors"],
    ))
    print(f"[convert] {repo} -> {out_dir}")
    converter = ctranslate2.converters.TransformersConverter(str(src))
    converter.convert(str(out_dir), quantization="int8", force=True)
    for spm in ("source.spm", "target.spm"):
        shutil.copy2(src / spm, out_dir / spm)
    shutil.rmtree(src_dir, ignore_errors=True)
    (out_dir / "ftz_model.json").write_text(
        json.dumps({"format": "marian", "repo": repo, "version": 2}, indent=2), encoding="utf-8"
    )
    print(f"[done] {name}")


def main() -> None:
    out_root = Path(sys.argv[1] if len(sys.argv) > 1 else "models_out").resolve()
    out_root.mkdir(parents=True, exist_ok=True)
    for name, repo in MODELS.items():
        convert(name, repo, out_root)


if __name__ == "__main__":
    main()
