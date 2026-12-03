"""
Grounded RAG Engine over CampusConnect Student Handbook, Exam Policy, and Admissions FAQ.
Uses pure-Python TF-IDF + cosine similarity so it runs reliably locally or inside Azure Foundry tools.
"""

from __future__ import annotations

import math
import re
from dataclasses import dataclass
from pathlib import Path


@dataclass(frozen=True)
class DocumentChunk:
    source: str
    heading: str
    content: str


class StudentHandbookRag:
    def __init__(self, docs_dir: str | Path | None = None) -> None:
        if docs_dir is None:
            docs_dir = Path(__file__).resolve().parents[2] / "docs"
        self.docs_dir = Path(docs_dir)
        self.chunks: list[DocumentChunk] = []
        self._idf: dict[str, float] = {}
        self._chunk_tfidf: list[dict[str, float]] = []
        self._load_and_index()

    @staticmethod
    def _tokenize(text: str) -> list[str]:
        return re.findall(r"[a-z0-9%]+", text.lower())

    def _load_and_index(self) -> None:
        allowed_files = {
            "StudentHandbook.md",
            "ExamAndAttendancePolicy.md",
            "AdmissionsFAQ.md",
        }
        for path in sorted(self.docs_dir.glob("*.md")):
            if path.name not in allowed_files:
                continue
            text = path.read_text(encoding="utf-8")
            current_heading = path.stem
            for raw_line in text.splitlines():
                line = raw_line.strip()
                if not line:
                    continue
                if line.startswith("#"):
                    current_heading = line.lstrip("#").strip()
                    continue
                if len(line) < 20:
                    continue
                self.chunks.append(DocumentChunk(source=path.name, heading=current_heading, content=line))

        doc_count = len(self.chunks)
        if doc_count == 0:
            return

        df: dict[str, int] = {}
        tokenized_chunks: list[list[str]] = []
        for chunk in self.chunks:
            tokens = self._tokenize(f"{chunk.heading} {chunk.content}")
            tokenized_chunks.append(tokens)
            for term in set(tokens):
                df[term] = df.get(term, 0) + 1

        self._idf = {
            term: math.log((doc_count + 1) / (freq + 1)) + 1.0
            for term, freq in df.items()
        }

        for tokens in tokenized_chunks:
            tf: dict[str, float] = {}
            total = max(len(tokens), 1)
            for t in tokens:
                tf[t] = tf.get(t, 0.0) + 1.0 / total
            vec = {t: weight * self._idf.get(t, 1.0) for t, weight in tf.items()}
            self._chunk_tfidf.append(vec)

    def retrieve(self, query: str, top_k: int = 3) -> list[tuple[DocumentChunk, float]]:
        q_tokens = self._tokenize(query)
        if not q_tokens or not self.chunks:
            return []

        q_tf: dict[str, float] = {}
        for t in q_tokens:
            q_tf[t] = q_tf.get(t, 0.0) + 1.0 / len(q_tokens)
        q_vec = {t: w * self._idf.get(t, 1.0) for t, w in q_tf.items()}
        q_norm = math.sqrt(sum(v * v for v in q_vec.values())) or 1.0

        scored: list[tuple[DocumentChunk, float]] = []
        for chunk, c_vec in zip(self.chunks, self._chunk_tfidf):
            dot = sum(q_vec[t] * c_vec[t] for t in q_vec if t in c_vec)
            c_norm = math.sqrt(sum(v * v for v in c_vec.values())) or 1.0
            score = dot / (q_norm * c_norm)
            if score > 0:
                scored.append((chunk, round(score, 4)))

        scored.sort(key=lambda item: item[1], reverse=True)
        return scored[:top_k]
