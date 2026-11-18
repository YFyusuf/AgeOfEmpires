param([string]$Python = 'python')
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $repoRoot
if (!(Test-Path -LiteralPath 'ai/.venv/Scripts/python.exe')) {
    & $Python -m venv ai/.venv
    & ai/.venv/Scripts/python.exe -m pip install -r ai/requirements.txt
    if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed' }
}
New-Item -ItemType Directory -Force ai/.local | Out-Null
# Do not rotate while a Host is running. Unity reads this private local file.
if (!(Test-Path -LiteralPath 'ai/.local/gateway-token.txt')) {
    $tokenBytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($tokenBytes)
    [IO.File]::WriteAllText((Join-Path $repoRoot 'ai/.local/gateway-token.txt'), [Convert]::ToBase64String($tokenBytes))
}
& ai/.venv/Scripts/python.exe -m ai.rag.build_index
& ai/.venv/Scripts/python.exe -m ai.gateway.server
