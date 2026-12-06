"""FTZ_OfflineEngine — Standalone 100% Offline EN <-> TR Neural Translator.

Zero internet, zero quota, zero API key, zero VRAM (CPU int8 via CTranslate2).
Communicates with ForeverTranslateZ.exe over UTF-8 JSON lines on stdin/stdout.
"""

from __future__ import annotations

import json
import os
from pathlib import Path
import sys

import ctranslate2
import sentencepiece as spm


def _find_models_root() -> Path:
    candidates = []
    local_app = os.environ.get("LOCALAPPDATA")
    if local_app:
        candidates.append(Path(local_app) / "ForeverTranslateZ" / "models")
    roam_app = os.environ.get("APPDATA")
    if roam_app:
        candidates.append(Path(roam_app) / "ForeverTranslate" / "models")
    candidates.append(Path(sys.executable).resolve().parent / "models")

    for c in candidates:
        if (c / "tr_en" / "model" / "model.bin").exists() or (c / "en_tr" / "model" / "model.bin").exists():
            return c
    return candidates[0]


class LocalPair:
    def __init__(self, folder: Path) -> None:
        model_dir = folder / "model"
        sp_path = folder / "sentencepiece.model"
        if not sp_path.exists():
            sp_path = folder / "bpe.model"
        self.sp = spm.SentencePieceProcessor(model_file=str(sp_path))
        self.translator = ctranslate2.Translator(
            str(model_dir),
            device="cpu",
            compute_type="int8",
            intra_threads=2,
        )

    def translate(self, text: str) -> str:
        tokens = self.sp.encode(text, out_type=str)
        results = self.translator.translate_batch([tokens], beam_size=2, max_decoding_length=180)
        return self.sp.decode(results[0].hypotheses[0]).strip()


def main() -> None:
    try:
        sys.stdin.reconfigure(encoding="utf-8", errors="replace")
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass

    root = _find_models_root()
    pairs: dict[tuple[str, str], LocalPair] = {}

    for key, folder_name in [(("tr", "en"), "tr_en"), (("en", "tr"), "en_tr")]:
        folder = root / folder_name
        if (folder / "model" / "model.bin").exists():
            pairs[key] = LocalPair(folder)

    print(json.dumps({"ready": True, "pairs": [f"{a}_{b}" for a, b in pairs], "root": str(root)}), flush=True)

    for raw_line in sys.stdin:
        line = raw_line.strip().lstrip("\ufeff")
        if not line:
            continue
        req_id = None
        try:
            req = json.loads(line)
            req_id = req.get("id")
            src = (req.get("src") or "en").lower()
            tgt = (req.get("tgt") or "tr").lower()
            if src == "auto":
                src = "en" if tgt == "tr" else "tr"
            text = (req.get("text") or "").strip()

            pair = pairs.get((src, tgt))
            if not pair or not text:
                print(json.dumps({"id": req_id, "text": None}), flush=True)
                continue

            translated = pair.translate(text)
            print(json.dumps({"id": req_id, "text": translated}, ensure_ascii=False), flush=True)
        except Exception as exc:
            print(json.dumps({"id": req_id, "error": str(exc)}), flush=True)


if __name__ == "__main__":
    main()
