# Compile-checks all project scripts (including files Unity has not added to its csproj yet)
# without launching Unity. Uses gitignored copies of the generated csproj files.
# Usage:  powershell -ExecutionPolicy Bypass -File tools/compile_check.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $runtime = Get-Content 'Assembly-CSharp.csproj' -Raw
    $runtime = $runtime.Replace('</Project>', '<ItemGroup><Compile Include="Assets\Scripts\**\*.cs" Exclude="@(Compile)" /></ItemGroup></Project>')
    Set-Content 'zz_check_runtime.csproj' $runtime -Encoding utf8

    $editor = Get-Content 'Assembly-CSharp-Editor.csproj' -Raw
    $editor = $editor.Replace('Include="Assembly-CSharp.csproj"', 'Include="zz_check_runtime.csproj"')
    $editor = $editor.Replace('</Project>', '<ItemGroup><Compile Include="Assets\Editor\**\*.cs" Exclude="@(Compile)" /></ItemGroup></Project>')
    Set-Content 'zz_check_editor.csproj' $editor -Encoding utf8

    dotnet build 'zz_check_editor.csproj' -nologo -v:q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { Write-Host 'COMPILE FAILED'; exit 1 }
    Write-Host 'COMPILE OK'
}
finally { Pop-Location }

