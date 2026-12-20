$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
  $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
  if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
  & $csc /nologo /target:winexe /platform:anycpu /optimize+ /out:CYD-Media-Converter.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Program.cs Converter.cs
  if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
} finally { Pop-Location }
