# Kurulum dosyasını üretir: yayin klasörü + PostgreSQL + örnek veri -> tek exe
#   powershell -ExecutionPolicy Bypass -File tools\Kurulum\hazirla.ps1 -Postgres D:\PostgreSQL\17 -OrnekVeri ornek.dump
param([Parameter(Mandatory)][string]$Postgres, [Parameter(Mandatory)][string]$OrnekVeri, [string]$Cikti)
$ErrorActionPreference = 'Stop'
$kok = (Resolve-Path "$PSScriptRoot\..\..").Path; if (!$Cikti) { $Cikti = "$kok\cikti\Stokent-Kurulum.exe" }
New-Item -ItemType Directory -Force (Split-Path $Cikti) | Out-Null
$saplama = [IO.Path]::GetTempFileName() + '.exe'; $paket = [IO.Path]::GetTempFileName()
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize "/out:$saplama" "/win32icon:$kok\src\DepoStokTakip.UI\logo.ico" "/win32manifest:$PSScriptRoot\app.manifest" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll /r:System.Core.dll "$PSScriptRoot\Kurulum.cs"
if ($LASTEXITCODE) { throw 'Kurulum programı derlenemedi' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$akis = [IO.File]::Create($paket); $zip = New-Object IO.Compression.ZipArchive $akis, 'Create'
function Ekle($dosya, $ad) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dosya, $ad.Replace('\', '/'), 'Optimal') }
# Bağlantı bilgisi, günlük ve bu bilgisayara özel ayarlar pakete girmez
Get-ChildItem "$kok\yayin" -Recurse -File | Where-Object { $_.Extension -notin '.pdb', '.log' -and $_.Name -notin 'baglanti.txt', 'veritabani-sunucu.txt' } | ForEach-Object { Ekle $_.FullName ('uygulama\' + $_.FullName.Substring("$kok\yayin\".Length)) }
$arac = 'postgres', 'initdb', 'pg_ctl', 'pg_dump', 'pg_restore', 'createdb'
Get-ChildItem "$Postgres\bin" -File | Where-Object { ($_.Extension -eq '.dll' -and $_.Name -notlike 'wx*' -and $_.Name -ne 'testplug.dll') -or ($_.Extension -eq '.exe' -and $_.BaseName -in $arac) } | ForEach-Object { Ekle $_.FullName "pgsql\bin\$($_.Name)" }
foreach ($d in 'vcruntime140', 'vcruntime140_1', 'msvcp140') { if (!(Test-Path "$Postgres\bin\$d.dll")) { Ekle "$env:windir\System32\$d.dll" "pgsql\bin\$d.dll" } }
foreach ($k in 'lib', 'share') { Get-ChildItem "$Postgres\$k" -Recurse -File | Where-Object { $_.Extension -notin '.lib', '.pdb', '.a' -and $_.FullName -notmatch '\\(pgxs|bitcode|pkgconfig|locale|doc)\\' } | ForEach-Object { Ekle $_.FullName ("pgsql\$k\" + $_.FullName.Substring("$Postgres\$k\".Length)) } }
Ekle "$Postgres\server_license.txt" 'pgsql\server_license.txt'
Ekle (Resolve-Path $OrnekVeri).Path 'ornek-veri.dump'
$zip.Dispose(); $akis.Dispose()
$o = [IO.File]::Create($Cikti); foreach ($d in $saplama, $paket) { $g = [IO.File]::OpenRead($d); $g.CopyTo($o); $g.Dispose() }
$boy = [BitConverter]::GetBytes([long](Get-Item $paket).Length); $o.Write($boy, 0, 8); $im = [Text.Encoding]::ASCII.GetBytes('DSTKUR01'); $o.Write($im, 0, 8); $o.Dispose()
Remove-Item $saplama, $paket
'{0} · {1:N0} MB' -f $Cikti, ((Get-Item $Cikti).Length / 1MB)
