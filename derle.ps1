# PEPI Client'ı derler. Windows'un içindeki C# derleyicisi yeter, başka kurulum gerekmez.
$ErrorActionPreference = 'Stop'
$k = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$cikti = "$k\PEPI Client.exe"

$a = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/utf8output', '/codepage:65001', "/out:$cikti",
  "/win32icon:$k\simge.ico", "/win32manifest:$k\src\app.manifest",
  '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Net.Http.dll',
  '/r:System.Web.Extensions.dll', '/r:Microsoft.CSharp.dll', "/r:$k\lib\Microsoft.Web.WebView2.Core.dll", "/r:$k\lib\Microsoft.Web.WebView2.WinForms.dll")
Get-ChildItem "$k\lib" -Filter *.dll | ForEach-Object { $a += "/resource:$($_.FullName),lib/$($_.Name)" }
Get-ChildItem "$k\ui" -Recurse -File | ForEach-Object { $a += "/resource:$($_.FullName),ui/$($_.FullName.Substring("$k\ui\".Length).Replace('\', '/'))" }
$a += Get-ChildItem "$k\src" -Filter *.cs | ForEach-Object FullName

& $csc $a
if ($LASTEXITCODE) { throw 'Derlenemedi.' }
"Hazır: $cikti ($([math]::Round((Get-Item $cikti).Length / 1MB, 1)) MB)"
