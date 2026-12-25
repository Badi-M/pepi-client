# Önce Arena Game.exe'yi, sonra onu içinde taşıyan PEPI Client.exe'yi derler.
# Windows'un içindeki C# derleyicisi yeter, başka kurulum gerekmez.
$ErrorActionPreference = 'Stop'
$k = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$ortak = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/utf8output', '/codepage:65001', "/win32manifest:$k\src\app.manifest",
  '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Net.Http.dll', '/r:System.Xml.dll', '/r:System.Xml.Linq.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
  '/r:System.Web.Extensions.dll', '/r:Microsoft.CSharp.dll', "/r:$k\lib\Microsoft.Web.WebView2.Core.dll", "/r:$k\lib\Microsoft.Web.WebView2.WinForms.dll")
Get-ChildItem "$k\lib" -Filter *.dll | ForEach-Object { $ortak += "/resource:$($_.FullName),lib/$($_.Name)" }
$kod = Get-ChildItem "$k\src" -Filter *.cs | ForEach-Object FullName

& $csc $ortak '/define:ARENA' "/win32icon:$k\arena.ico" "/out:$k\Arena Game.exe" $kod
if ($LASTEXITCODE) { throw 'Arena Game derlenemedi.' }

$ui = Get-ChildItem "$k\ui" -Recurse -File | ForEach-Object { "/resource:$($_.FullName),ui/$($_.FullName.Substring("$k\ui\".Length).Replace('\', '/'))" }
& $csc $ortak $ui "/resource:$k\Arena Game.exe,exe/Arena Game.exe" "/win32icon:$k\simge.ico" "/out:$k\PEPI Client.exe" $kod
if ($LASTEXITCODE) { throw 'PEPI Client derlenemedi.' }

Get-ChildItem "$k\*.exe" | ForEach-Object { "Hazır: $($_.Name) ($([math]::Round($_.Length / 1MB, 1)) MB)" }
