param(
 [Parameter(Mandatory=$true)][string]$CorePath,
 [Parameter(Mandatory=$true)][string]$IconPath,
 [Parameter(Mandatory=$true)][string]$CapsulePath,
 [string]$OutputDirectory
)
$ErrorActionPreference='Stop'
$repository=Split-Path -Parent $PSScriptRoot
$sourceDirectory=Join-Path $repository 'installer/modern'
$recipe=Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $sourceDirectory 'build-inputs.json')|ConvertFrom-Json
$configPath=Join-Path $sourceDirectory 'game.json'
$manifestPath=Join-Path $sourceDirectory 'patched-files.tsv'
$sourcePath=Join-Path $sourceDirectory 'ModernInstaller.cs'
$config=Get-Content -Raw -Encoding UTF8 -LiteralPath $configPath|ConvertFrom-Json
$CorePath=(Resolve-Path -LiteralPath $CorePath).Path
$IconPath=(Resolve-Path -LiteralPath $IconPath).Path
$CapsulePath=(Resolve-Path -LiteralPath $CapsulePath).Path
function HashFile([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
foreach($pair in @(@($CorePath,$recipe.coreSha256),@($IconPath,$recipe.iconSha256),@($CapsulePath,$recipe.capsuleSha256))){
 if((HashFile $pair[0]) -ne $pair[1]){throw ('Build input SHA256 mismatch: '+[IO.Path]::GetFileName($pair[0]))}
}
if($config.coreHash -ne $recipe.coreSha256){throw 'game.json does not identify the expected patch engine'}
$entries=@{};foreach($line in Get-Content -Encoding UTF8 -LiteralPath $manifestPath){if(!$line){continue};$v=$line.Split("`t");if($v.Count -ne 2 -or $v[0] -match '(^|[/\\])\.\.?([/\\]|$)|:' -or $v[0].StartsWith('/') -or $v[0].StartsWith('\') -or $v[1] -notmatch '^[a-f0-9]{64}$' -or $entries.ContainsKey($v[0])){throw 'Invalid output manifest'};$entries[$v[0]]=$v[1]}
if($entries.Count -ne $recipe.outputCount){throw 'Unexpected output manifest count'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $repository 'build/modern'}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
$output=Join-Path $OutputDirectory $recipe.outputName
if(Test-Path -LiteralPath $output){throw 'Output already exists. Use a new OutputDirectory to keep the previous build.'}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if(!(Test-Path -LiteralPath $compiler)){throw '.NET Framework 4.x C# compiler is required on Windows'}
New-Item -ItemType Directory -Path $OutputDirectory -Force|Out-Null
$arguments=@('/nologo','/target:winexe','/platform:x64','/optimize+','/main:ModernInstaller',"/out:$output",'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll',"/win32icon:$IconPath","/resource:$IconPath,InstallerIcon","/resource:$CapsulePath,InstallerLogo","/resource:$CorePath,PatchCore","/resource:$configPath,GameConfig","/resource:$manifestPath,PatchedFiles",$sourcePath)
& $compiler @arguments
if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
$assembly=[Reflection.Assembly]::LoadFile($output)
$resources=@{}
foreach($name in @('InstallerIcon','InstallerLogo','PatchCore','GameConfig','PatchedFiles')){
 $stream=$assembly.GetManifestResourceStream($name);if(!$stream){throw ('Missing embedded resource: '+$name)}
 $sha=[Security.Cryptography.SHA256]::Create();try{$resources[$name]=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose();$stream.Dispose()}
}
if($resources.PatchCore -ne $recipe.coreSha256 -or $resources.InstallerIcon -ne $recipe.iconSha256 -or $resources.InstallerLogo -ne $recipe.capsuleSha256 -or $resources.GameConfig -ne (HashFile $configPath) -or $resources.PatchedFiles -ne (HashFile $manifestPath)){throw 'Embedded resource verification failed'}
$record=[ordered]@{executable=$recipe.outputName;sha256=(HashFile $output);sourceSha256=(HashFile $sourcePath);outputCount=$entries.Count;resources=$resources}
$record|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 -LiteralPath (Join-Path $OutputDirectory 'build-result.json')
Write-Output $output
