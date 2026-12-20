$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src\Program.cs'
$bin  = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$exe  = Join-Path $bin ('csc' + '.exe')
$out  = Join-Path $root ('Auto Save.exe')

if (-not (Test-Path $exe)) { throw ('Compiler not found: ' + $exe) }

$refs = @('System.dll','System.Core.dll','System.Xml.dll','System.Windows.Forms.dll','System.Drawing.dll') | ForEach-Object { '/r:' + $_ }
$cargs = @('/nologo','/target:winexe','/platform:anycpu','/optimize+','/codepage:65001',('/out:' + $out)) + $refs + @($src)

Write-Output ('Building: ' + $out)
& $exe @cargs
if ($LASTEXITCODE -ne 0) { throw ('Build failed, exit code ' + $LASTEXITCODE) }

$file = Get-Item $out
Write-Output ('OK: {0} ({1:N1} KB)' -f $file.FullName, ($file.Length / 1KB))
