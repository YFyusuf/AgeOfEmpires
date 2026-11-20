@echo off
rem Starts the AI Strategic Commander service (gateway + MCP server) on 127.0.0.1:8770.
rem First run creates the virtual environment. Requires Python 3.11+ and Ollama with qwen2.5:7b.
setlocal
cd /d "%~dp0"

where ollama >nul 2>nul
if errorlevel 1 (
  echo [hata] Ollama bulunamadi. Kurulum: https://ollama.com  ^(sonra: ollama pull qwen2.5:7b^)
  goto :fail
)
ollama list | findstr /c:"qwen2.5:7b" >nul
if errorlevel 1 (
  echo [hata] qwen2.5:7b modeli yok. Calistirin: ollama pull qwen2.5:7b
  goto :fail
)

if not exist ".venv\Scripts\python.exe" (
  echo [kurulum] Sanal ortam olusturuluyor...
  py -3 -m venv .venv || goto :fail
  ".venv\Scripts\python.exe" -m pip install --disable-pip-version-check -e ".[dev]" || goto :fail
)

".venv\Scripts\python.exe" -m commander.rag.build_index || goto :fail
echo [bilgi] Model isitiliyor ve servis baslatiliyor. Kapatmak icin bu pencereyi kapatin.
".venv\Scripts\python.exe" -m commander
goto :eof

:fail
echo AI Commander baslatilamadi.
pause
exit /b 1
