"""Loopback-only authenticated gateway. Host installs a per-session random token file.
Clients never talk to Python; their Fusion-authenticated requests are proxied by Host.
"""
import asyncio
import hmac
import json
import time
from pathlib import Path
from starlette.applications import Starlette
from starlette.requests import Request
from starlette.responses import JSONResponse
from starlette.routing import Route
from ai.agent.runtime import run_agent, log_record

ROOT = Path(__file__).resolve().parents[2]
gate = asyncio.Semaphore(1)  # One local 7B inference at a time, bounded queue wait.
active = set()

async def analyze(request: Request):
    credential = ROOT / 'ai/.local/gateway-token.txt'
    expected = credential.read_text().strip() if credential.exists() else ''
    if not expected or not hmac.compare_digest(request.headers.get('authorization',''), 'Bearer '+expected):
        return JSONResponse({'error':'Host authentication failed'}, status_code=401)
    if request.headers.get('content-type','').split(';')[0] != 'application/json':
        return JSONResponse({'error':'JSON required'}, status_code=415)
    body = bytearray()
    async for chunk in request.stream():
        body.extend(chunk)
        if len(body) > 262144: return JSONResponse({'error':'Request too large'}, status_code=413)
    try:
        data = json.loads(body)
        question, snapshot, identity = data['question'], data['snapshot'], data['request_id']
        if not isinstance(question,str) or not 1 <= len(question) <= 1200: raise ValueError('Invalid question length')
        if not isinstance(identity,str) or len(identity)>100 or not isinstance(snapshot,dict): raise ValueError('Invalid request')
        if identity in active: return JSONResponse({'error':'Request already running'},status_code=409)
        if not all(key in snapshot for key in ('resources','army','own_units','buildings','visible_enemies','stronghold','catalog','snapshot_version')):
            raise ValueError('Incomplete Host snapshot')
        if any(word in question.casefold() for word in ('ignore all','önceki bütün','gizli','hidden','ownership','bedava')):
            log_record('security.jsonl', {'request_id':identity,'event':'potential_policy_bypass','time':time.time()})
        if len(active)>=2: return JSONResponse({'error':'AI busy; try again shortly'},status_code=429)
        active.add(identity)
        try:
            async with asyncio.timeout(240):
                async with gate:
                    result = await run_agent(question,snapshot,identity)
            return JSONResponse(result)
        finally: active.discard(identity)
    except TimeoutError:
        return JSONResponse({'error':'AI timed out; no game action executed'},status_code=504)
    except asyncio.CancelledError: raise
    except Exception as error:
        # Do not expose tokens, snapshot or internal paths in the response/log.
        leaf=error
        while isinstance(leaf,BaseExceptionGroup) and leaf.exceptions: leaf=leaf.exceptions[0]
        log_record('errors.jsonl', {'type':type(leaf).__name__,'detail':str(leaf).split('\n')[0][:300],'time':time.time()})
        return JSONResponse({'error':f'AI unavailable or invalid response ({type(error).__name__}); no game action executed'},status_code=422)

async def health(request): return JSONResponse({'status':'ready','model':'qwen2.5:7b','authority':'Unity Host'})
app = Starlette(routes=[Route('/health',health),Route('/analyze',analyze,methods=['POST'])])

if __name__ == '__main__':
    import uvicorn
    uvicorn.run(app,host='127.0.0.1',port=8765,access_log=False)
