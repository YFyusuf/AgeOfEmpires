"""Local SQLite FTS5 + BM25 retrieval. No model download or hidden match data."""
import json
import re
import sqlite3
from pathlib import Path

ROOT = Path(__file__).resolve().parent

def build_index():
    records = []
    for file in sorted((ROOT / 'knowledge').glob('*.json')):
        records.extend(json.loads(file.read_text(encoding='utf-8')))
    folder = ROOT / 'index'
    folder.mkdir(exist_ok=True)
    db = sqlite3.connect(folder / 'knowledge.sqlite')
    db.execute('DROP TABLE IF EXISTS chunks')
    db.execute('CREATE VIRTUAL TABLE chunks USING fts5(source_id UNINDEXED, text, origin UNINDEXED, tokenize="unicode61 remove_diacritics 2")')
    for item in records:
        # A short record is one chunk; longer rules have stable numbered chunks.
        text = item['text']
        for start in range(0, len(text), 1200):
            suffix = f':{start // 1200}' if len(text) > 1200 else ''
            db.execute('INSERT INTO chunks VALUES (?,?,?)', (item['source_id'] + suffix, text[start:start+1200], item['origin']))
    db.commit()
    db.close()
    return len(records)

def search(query: str, top_k: int = 4):
    if not isinstance(query, str) or not 1 <= len(query.strip()) <= 300 or type(top_k) is not int or not 1 <= top_k <= 6:
        raise ValueError('query: 1..300 characters, top_k: 1..6')
    words = re.findall(r'\w+', query.casefold())
    aliases = {'nüfus':'population', 'kapasite':'capacity', 'ev':'house', 'asker':'soldier', 'okçu':'archer',
               'odun':'wood', 'taş':'stone', 'altın':'gold', 'yiyecek':'food', 'yükseltme':'upgrade', 'devriye':'patrol',
               'kaynak':'resource', 'kazanma':'victory', 'işçi':'worker', 'maliyet':'cost', 'savunma':'defense'}
    terms = set(words + [english for turkish, english in aliases.items() if turkish in query.casefold()])
    if not terms: return []
    path = ROOT / 'index' / 'knowledge.sqlite'
    if not path.exists(): build_index()
    with sqlite3.connect(path) as db:
        rows = db.execute('SELECT source_id,text,origin,bm25(chunks) FROM chunks WHERE chunks MATCH ? ORDER BY bm25(chunks) LIMIT ?',
                          (' OR '.join('"'+word+'"' for word in sorted(terms)[:40]), top_k)).fetchall()
    return [{'source_id': row[0], 'text': row[1], 'origin': row[2], 'score': -row[3]} for row in rows]
