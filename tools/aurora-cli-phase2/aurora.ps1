[CmdletBinding()]
param(
    [Parameter(Position=0,Mandatory)][ValidateSet('profile','effect','application','layer','settings','keys')][string]$Area,
    [Parameter(Position=1,Mandatory)][string]$Action,
    [string]$Application = 'desktop',
    [string]$Id, [string]$ProfileFile, [switch]$NoActivate,
    [ValidateSet('normal','overlay')][string]$Collection = 'normal',
    [int]$Index, [int]$Destination, [string]$ExpectedName, [string]$ExpectedHandler,
    [string]$Name, [bool]$Enabled, [double]$Value, [string]$Handler, [string]$Color, [switch]$ConfirmRemoval, [switch]$Activate, [string[]]$Keys, [string]$Mode
)
$ErrorActionPreference='Stop'
$routes = @{
    'profile status'='status'; 'profile list'='list'; 'profile select'='select'
    'profile import'='import'; 'profile inspect'='inspect'; 'effect list'='effects'
    'application list'='applications'; 'layer list'='layers'; 'layer rename'='layer-rename'
    'layer enable'='layer-enable'; 'layer move'='layer-move'
    'profile export'='profile-export'; 'profile clone'='profile-clone'; 'profile create'='profile-create'; 'profile rename'='profile-rename'
    'application inspect'='application-inspect'; 'application enable'='application-enable'; 'application overlay'='application-overlay'
    'layer duplicate'='layer-duplicate'; 'layer remove'='layer-remove'; 'layer add'='layer-add'; 'layer opacity'='layer-opacity'; 'layer color'='layer-color'
    'keys list'='keys-list'; 'layer keys'='layer-keys'; 'layer exclusions'='layer-exclusions'
    'layer secondary'='layer-secondary'; 'layer render-mode'='layer-render-mode'; 'layer speed'='layer-speed'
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
if ($verb -in @('select','inspect','profile-export','profile-clone','profile-rename','layers','layer-rename','layer-enable','layer-move','layer-add','layer-opacity','layer-color','layer-duplicate','layer-remove','layer-keys','layer-exclusions','layer-secondary','layer-render-mode','layer-speed')) {
    Require @('Id'); $request.id=$Id
}
if ($verb -eq 'import') { Require @('ProfileFile') }
if ($Area -eq 'layer') { $request.collection=$Collection }
if ($verb -in @('layer-rename','layer-enable','layer-move','layer-opacity','layer-color','layer-duplicate','layer-remove','layer-keys','layer-exclusions','layer-secondary','layer-render-mode','layer-speed')) {
    Require @('Index','ExpectedName','ExpectedHandler')
    $request.index=$Index; $request.expectedName=$ExpectedName; $request.expectedHandler=$ExpectedHandler
}
if ($verb -in @('profile-create','profile-rename','profile-clone','layer-duplicate','layer-add','layer-rename','settings-get','settings-set')) { Require @('Name'); $request.name=$Name }
if ($verb -in @('layer-enable','application-enable','application-overlay')) { Require @('Enabled'); $request.enabled=$Enabled }
if ($verb -eq 'layer-move') { Require @('Destination'); $request.destination=$Destination }
if ($verb -in @('settings-set','layer-opacity','layer-speed')) { Require @('Value'); $request.value=$Value }
if ($verb -eq 'layer-add') { Require @('Handler'); $request.handler=$Handler }
if ($verb -in @('layer-color','layer-secondary')) { Require @('Color'); $request.color=$Color }
if ($verb -eq 'layer-remove') {
    if (-not $ConfirmRemoval) { throw 'Use -ConfirmRemoval to remove a layer.' }
    $request.confirm=$true
}
if ($verb -eq 'profile-clone') { $request.activate=[bool]$Activate }
if ($verb -in @('layer-keys','layer-exclusions')) { Require @('Keys'); $request.keys=@($Keys) }
if ($verb -eq 'layer-render-mode') { Require @('Mode'); $request.mode=$Mode }
$json=$request|ConvertTo-Json -Compress -Depth 5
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
