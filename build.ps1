# Runs the tests, then builds the app as one file that needs no installed .NET: dist\Mmx200Companion.exe.
# May be called from any folder. Stops at the first error.
# Plain ASCII on purpose: Windows PowerShell 5 reads a script without byte order mark as ANSI.

$ErrorActionPreference = 'Stop'

# PowerShell does not stop by itself when a program such as dotnet fails.
dotnet test (Join-Path $PSScriptRoot 'Mmx200Companion.sln')
if ($LASTEXITCODE -ne 0) { throw "The tests failed (dotnet test, exit code $LASTEXITCODE)." }

$dist = Join-Path $PSScriptRoot 'dist'

# Native libraries go into the exe as well, and so do the debug symbols, so that the log can name
# source lines. No trimming: WPF does not support it.
dotnet publish (Join-Path $PSScriptRoot 'src\Mmx200Companion.App') `
    -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=embedded `
    -o $dist
if ($LASTEXITCODE -ne 0) { throw "Publishing failed (dotnet publish, exit code $LASTEXITCODE)." }

$exe = Get-Item (Join-Path $dist 'Mmx200Companion.exe')
'{0} ({1:N1} MB)' -f $exe.FullName, ($exe.Length / 1MB)
