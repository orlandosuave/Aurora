[CmdletBinding()]
param(
    [Parameter(Position=0,Mandatory)][ValidateSet('profile','effect','application','layer','settings')][string]$Area,
    [Parameter(Position=1,Mandatory)][string]$Action,
    [string]$Application = 'desktop',
    [string]$Id, [string]$ProfileFile, [switch]$NoActivate,
    [ValidateSet('normal','overlay')][string]$Collection = 'normal',
    [int]$Index, [int]$Destination, [string]$ExpectedName, [string]$ExpectedHandler,
    [string]$Name, [bool]$Enabled, [double]$Value
)
$ErrorActionPreference='Stop'
$routes = @{
    'profile status'='status'; 'profile list'='list'; 'profile select'='select'
    'profile import'='import'; 'profile inspect'='inspect'; 'effect list'='effects'
    'application list'='applications'; 'layer list'='layers'; 'layer rename'='layer-rename'
    'layer enable'='layer-enable'; 'layer move'='layer-move'
    'settings list'='settings-list'; 'settings get'='settings-get'; 'settings set'='settings-set'
}
$verb=$routes["$Area $Action"]
if (-not $verb) { throw 'Unsupported command.' }
$utf8 = New-Object System.Text.UTF8Encoding($false,$true)
$request=@{command=$verb;application=$Application}
$bound = $PSBoundParameters
function Require([string[]]$Keys) {
    foreach ($key in $Keys) { if (-not $script:bound.ContainsKey($key)) { throw "Missing -$key." } }
}
if ($verb -in @('select','inspect','layers','layer-rename','layer-enable','layer-move')) {
    Require @('Id'); $request.id=$Id
}
if ($verb -eq 'import') { Require @('ProfileFile') }
if ($Area -eq 'layer') { $request.collection=$Collection }
if ($verb -in @('layer-rename','layer-enable','layer-move')) {
    Require @('Index','ExpectedName','ExpectedHandler')
    $request.index=$Index; $request.expectedName=$ExpectedName; $request.expectedHandler=$ExpectedHandler
}
if ($verb -in @('layer-rename','settings-get','settings-set')) { Require @('Name'); $request.name=$Name }
if ($verb -eq 'layer-enable') { Require @('Enabled'); $request.enabled=$Enabled }
if ($verb -eq 'layer-move') { Require @('Destination'); $request.destination=$Destination }
if ($verb -eq 'settings-set') { Require @('Value'); $request.value=$Value }
$json=$request|ConvertTo-Json -Compress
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
