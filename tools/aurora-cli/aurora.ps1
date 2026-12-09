# Windows client. The existing live-profile transport is preserved.
[CmdletBinding()]
param(
    [Parameter(Position=0,Mandatory)][ValidateSet('profile','effect')][string]$Area,
    [Parameter(Position=1,Mandatory)][ValidateSet('status','list','select','import')][string]$Action,
    [string]$Application = 'desktop',
    [string]$Id,
    [string]$ProfileFile,
    [switch]$NoActivate
)
$ErrorActionPreference = 'Stop'
if ($Area -eq 'effect' -and $Action -ne 'list') { throw 'Only effect list is implemented.' }
if ($Area -eq 'effect') { $verb = 'effects' } else { $verb = $Action }
if ($Action -eq 'select' -and [string]::IsNullOrWhiteSpace($Id)) { throw 'Select requires -Id.' }
if ($Action -eq 'import' -and [string]::IsNullOrWhiteSpace($ProfileFile)) { throw 'Import requires -ProfileFile.' }
if ([string]::IsNullOrWhiteSpace($Application) -or $Application.Length -gt 128) { throw 'Invalid application.' }
$utf8 = New-Object System.Text.UTF8Encoding($false, $true)
$request = @{command=$verb; application=$Application}
if ($verb -eq 'select') { $request.id = $Id }
$json = $request | ConvertTo-Json -Compress
if ($verb -eq 'import') {
    $file = Get-Item -LiteralPath $ProfileFile
    if ($file.PSIsContainer -or $file.Extension -ne '.json' -or $file.Length -gt 4MB) { throw 'Use a JSON file under 4MB.' }
    $payload = [IO.File]::ReadAllText($file.FullName,$utf8)
    # Remove physical newlines only; escaped JSON newlines remain intact.
    $payload = $payload.Replace([string][char]13,'').Replace([string][char]10,'')
    $activate = if ($NoActivate) { 'false' } else { 'true' }
    $json = $json.Substring(0,$json.Length-1) + ',"activate":' + $activate + ',"profile":' + $payload + '}'
}
$bytes = $utf8.GetBytes($json + [char]10)
if ($bytes.Length -gt 4MB) { throw 'Request exceeds 4MB.' }
$pipe = New-Object System.IO.Pipes.NamedPipeClientStream('.', 'Aurora.LiveProfiles.v1', [System.IO.Pipes.PipeDirection]::InOut, [System.IO.Pipes.PipeOptions]::Asynchronous)
try {
    $pipe.Connect(5000)
    if (-not $pipe.WriteAsync($bytes,0,$bytes.Length).Wait(10000)) { throw 'Write timed out.' }
    $reader = New-Object IO.StreamReader($pipe,$utf8)
    try {
        $read = $reader.ReadLineAsync()
        if (-not $read.Wait(35000)) { throw 'No acknowledgement; inspect status before retrying.' }
        if (-not $read.Result) { throw 'Connection closed without acknowledgement.' }
        $result = $read.Result | ConvertFrom-Json
        $read.Result
        if ($result.ok -ne $true) { exit 2 }
    } finally { $reader.Dispose() }
} finally { $pipe.Dispose() }
