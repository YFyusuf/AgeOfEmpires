"""Text normalisation shared by indexing and querying (Turkish-aware folding)."""
from __future__ import annotations

import re

_TR_FOLD = str.maketrans({"ı": "i", "İ": "i", "ğ": "g", "Ğ": "g", "ş": "s", "Ş": "s", "ç": "c", "Ç": "c",
                          "ö": "o", "Ö": "o", "ü": "u", "Ü": "u", "â": "a", "î": "i", "û": "u"})
# Function words only (standard IR stop-list), never game vocabulary.
STOPWORDS = {
    "the", "and", "for", "what", "how", "does", "can", "with", "are", "is", "do", "my", "of", "to", "in",
    "ne", "nasil", "mi", "mu", "bir", "ve", "ile", "icin", "kac", "var", "nedir", "hangi", "bu", "su", "da", "de",
}


def fold(text: str) -> str:
    return text.translate(_TR_FOLD).lower()


def tokens(text: str) -> list[str]:
    return [t for t in re.findall(r"[a-z0-9]+", fold(text)) if len(t) >= 3 and t not in STOPWORDS]


def fts_query(text: str) -> str | None:
    """OR-query of exact tokens plus a 4-letter prefix (covers TR suffixes and EN plurals)."""
    terms: list[str] = []
    for token in dict.fromkeys(tokens(text)):
        terms.append(f'"{token}"')
        terms.append(f'"{token[:4]}"*' if len(token) >= 5 else f'"{token}"*')
    return " OR ".join(terms) if terms else None
