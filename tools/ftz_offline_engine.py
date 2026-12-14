"""FTZ_OfflineEngine v4 — Standalone 100% offline EN <-> TR neural translator.

Zero internet, zero quota, zero API key (CPU int8 via CTranslate2).
100% Unicode/Turkish Windows username safe (loads SentencePiece from bytes in RAM
and loads CTranslate2 via SetCurrentDirectoryW + "." relative ASCII path).
"""

from __future__ import annotations

import json
import os
import re
import sys
import traceback
from pathlib import Path

ENGINE_VERSION = 4

try:
    import ctranslate2
    import sentencepiece as spm
    _IMPORT_ERROR = None
except Exception as _imp_exc:
    ctranslate2 = None  # type: ignore[assignment]
    spm = None  # type: ignore[assignment]
    _IMPORT_ERROR = f"{type(_imp_exc).__name__}: {_imp_exc}"

_SENT_SPLIT = re.compile(r"(?<=[.!?])\s+(?=\S)")
_REPEAT_WORDS = re.compile(r"\b(\w+)(?:[\s,]+\1\b){3,}", re.IGNORECASE | re.UNICODE)
_LETTERS = re.compile(r"[^\W\d_]", re.UNICODE)


def _models_roots() -> list[Path]:
    roots = []
    local_app = os.environ.get("LOCALAPPDATA")
    if local_app:
        roots.append(Path(local_app) / "ForeverTranslateZ" / "models")
    roam_app = os.environ.get("APPDATA")
    if roam_app:
        roots.append(Path(roam_app) / "ForeverTranslate" / "models")
    roots.append(Path(sys.executable).resolve().parent / "models")
    return roots


def _threads() -> int:
    cores = os.cpu_count() or 4
    return 4 if cores >= 8 else 2


def _load_spm_unicode_safe(sp_path: Path):
    """Load SentencePiece model via Python Unicode bytes to avoid C++ ANSI path failure on Turkish usernames."""
    proc = spm.SentencePieceProcessor()
    proc.LoadFromSerializedProto(sp_path.read_bytes())
    return proc


def _load_ct2_unicode_safe(model_dir: Path):
    """Load CTranslate2 via SetCurrentDirectoryW + '.' so C++ ifstream never sees non-ASCII path chars."""
    prev_cwd = os.getcwd()
    try:
        os.chdir(model_dir)
        return ctranslate2.Translator(
            ".", device="cpu", compute_type="int8", intra_threads=_threads(), inter_threads=1
        )
    finally:
        try:
            os.chdir(prev_cwd)
        except Exception:
            pass


class MarianPair:
    kind = "big"

    def __init__(self, folder: Path) -> None:
        self.sp_src = _load_spm_unicode_safe(folder / "source.spm")
        self.sp_tgt = _load_spm_unicode_safe(folder / "target.spm")
        self.prefix: list[str] = []
        meta = folder / "ftz_model.json"
        if meta.exists():
            try:
                tok = json.loads(meta.read_text(encoding="utf-8")).get("target_prefix_token")
                if tok:
                    self.prefix = [tok]
            except Exception:
                pass
        self.translator = _load_ct2_unicode_safe(folder)

    def translate(self, sentences: list[str]) -> list[str]:
        batch = [self.prefix + self.sp_src.encode(s, out_type=str) + ["</s>"] for s in sentences]
        max_len = min(256, max(len(b) for b in batch) * 2 + 12)
        results = self.translator.translate_batch(
            batch,
            beam_size=4,
            max_decoding_length=max_len,
            repetition_penalty=1.12,
            no_repeat_ngram_size=0,
        )
        return [self.sp_tgt.decode(r.hypotheses[0]).strip() for r in results]


class ArgosPair:
    kind = "argos"

    def __init__(self, folder: Path) -> None:
        sp_path = folder / "sentencepiece.model"
        if not sp_path.exists():
            sp_path = folder / "bpe.model"
        self.sp = _load_spm_unicode_safe(sp_path)
        self.translator = _load_ct2_unicode_safe(folder / "model")

    def translate(self, sentences: list[str]) -> list[str]:
        batch = [self.sp.encode(s, out_type=str) for s in sentences]
        max_len = min(200, max(len(b) for b in batch) * 2 + 10)
        results = self.translator.translate_batch(
            batch, beam_size=3, max_decoding_length=max_len, repetition_penalty=1.15
        )
        return [self.sp.decode(r.hypotheses[0]).strip() for r in results]


def _load_pair(src: str, tgt: str, errors: list[str]):
    for root in _models_roots():
        big = root / f"{src}_{tgt}_big"
        if (big / "model.bin").exists() and (big / "source.spm").exists():
            try:
                return MarianPair(big), root
            except Exception as exc:
                errors.append(f"{src}_{tgt}_big: {type(exc).__name__}: {exc}")
    for root in _models_roots():
        small = root / f"{src}_{tgt}"
        if (small / "model" / "model.bin").exists():
            try:
                return ArgosPair(small), root
            except Exception as exc:
                errors.append(f"{src}_{tgt}: {type(exc).__name__}: {exc}")
    return None, None


def _mostly_upper(text: str) -> bool:
    letters = [c for c in text if c.isalpha()]
    if len(letters) < 6:
        return False
    upper = sum(1 for c in letters if c.isupper())
    return upper / len(letters) > 0.7


def _clean_output(src: str, out: str) -> str:
    out = out.replace("\u2047", "").replace("<unk>", "").strip()
    out = _REPEAT_WORDS.sub(lambda m: " ".join([m.group(1)] * 3), out)
    out = re.sub(r"\s{2,}", " ", out).strip()
    if not out:
        return src
    if len(out) > max(40, len(src) * 3):
        return src
    return out


class Engine:
    def __init__(self) -> None:
        self.pairs: dict[tuple[str, str], object] = {}
        self.load_errors: list[str] = []
        self.root = None
        for key in (("tr", "en"), ("en", "tr")):
            pair, root = _load_pair(*key, self.load_errors)
            if pair is not None:
                self.pairs[key] = pair
                self.root = self.root or root

    def translate_many(self, src: str, tgt: str, texts: list[str]) -> list[str | None]:
        pair = self.pairs.get((src, tgt))
        if pair is None:
            return [None] * len(texts)

        flat: list[str] = []
        owners: list[tuple[int, bool]] = []
        for idx, raw in enumerate(texts):
            text = (raw or "").strip()
            if not text or not _LETTERS.search(text):
                continue
            upper = _mostly_upper(text)
            work = text.lower() if upper else text
            for sent in _SENT_SPLIT.split(work):
                sent = sent.strip()
                if sent:
                    flat.append(sent)
                    owners.append((idx, upper))

        outputs: list[list[str]] = [[] for _ in texts]
        if flat:
            translated = pair.translate(flat)
            for (idx, _upper), src_sent, out in zip(owners, flat, translated):
                outputs[idx].append(_clean_output(src_sent, out))

        result: list[str | None] = []
        for idx, raw in enumerate(texts):
            if outputs[idx]:
                joined = " ".join(outputs[idx]).strip()
                if owners and any(o[0] == idx and o[1] for o in owners):
                    joined = joined[:1].upper() + joined[1:]
                result.append(joined)
            else:
                result.append(raw)
        return result


def main() -> None:
    try:
        sys.stdin.reconfigure(encoding="utf-8", errors="replace")
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass

    if _IMPORT_ERROR is not None:
        msg = json.dumps({"ready": False, "engine": ENGINE_VERSION, "error": _IMPORT_ERROR}, ensure_ascii=False)
        print(msg, flush=True)
        sys.stderr.write(_IMPORT_ERROR + "\n")
        sys.stderr.flush()
        return

    try:
        engine = Engine()
    except Exception as exc:
        err_str = f"{type(exc).__name__}: {exc}"
        print(json.dumps({"ready": False, "engine": ENGINE_VERSION, "error": err_str}, ensure_ascii=False), flush=True)
        traceback.print_exc(file=sys.stderr)
        sys.stderr.flush()
        return

    kinds = {f"{a}_{b}": getattr(p, "kind", "?") for (a, b), p in engine.pairs.items()}
    ready_payload = {
        "ready": len(kinds) > 0,
        "engine": ENGINE_VERSION,
        "pairs": kinds,
        "root": str(engine.root) if engine.root else None,
        "errors": engine.load_errors,
    }
    print(json.dumps(ready_payload, ensure_ascii=False), flush=True)
    if not kinds:
        return

    for raw_line in sys.stdin:
        line = raw_line.strip().lstrip("\ufeff")
        if not line:
            continue
        req_id = None
        try:
            req = json.loads(line)
            req_id = req.get("id")
            if req.get("ping"):
                print(json.dumps({"id": req_id, "pong": True, "engine": ENGINE_VERSION, "pairs": kinds}, ensure_ascii=False), flush=True)
                continue
            src = (req.get("src") or "en").lower()
            tgt = (req.get("tgt") or "tr").lower()
            if src == "auto":
                src = "en" if tgt == "tr" else "tr"
            if "texts" in req:
                outs = engine.translate_many(src, tgt, list(req.get("texts") or []))
                print(json.dumps({"id": req_id, "texts": outs}, ensure_ascii=False), flush=True)
            else:
                outs = engine.translate_many(src, tgt, [req.get("text") or ""])
                print(json.dumps({"id": req_id, "text": outs[0]}, ensure_ascii=False), flush=True)
        except Exception as exc:
            print(json.dumps({"id": req_id, "error": str(exc)}, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
