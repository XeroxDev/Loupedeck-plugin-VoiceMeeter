<#
.SYNOPSIS
    Builds the plugin, packs it into an .lplug4 with LogiPluginTool and verifies the package.

.DESCRIPTION
    LogiPluginTool ships unsigned DLLs. With Smart App Control on, Windows refuses to load them, so the tool
    can't run on this machine at all. In that case the tool runs inside Windows Sandbox instead, where Smart App
    Control doesn't apply: the host's .NET, the installed tool and the build output are mounted read-only, and
    only the output folder is writable. The sandbox is closed again afterwards.

    Requirements:
    - .NET SDK matching the plugin's target framework
    - LogiPluginTool:  dotnet tool install --global LogiPluginTool
    - For the fallback: Windows Sandbox (Windows Pro/Enterprise), enabled once with
          dism /online /enable-feature /featurename:Containers-DisposableClientVM /all
      and a reboot.

.PARAMETER Sandbox
    Always pack inside Windows Sandbox, even if the tool could run here.

.PARAMETER SkipBuild
    Pack what's already in bin\Release.
#>
param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\src\VoiceMeeterPlugin\VoiceMeeterPlugin.csproj'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts'),
    [switch]$Sandbox,
    [switch]$SkipBuild,
    [int]$SandboxTimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# Files the Logi Plugin Service provides itself. A copy inside the package would be loaded next to the host's
# version (and for SkiaSharp, its native library), which ends in type mismatches or crashes.
$HostProvidedFiles = @('PluginApi.dll', 'SkiaSharp.dll')

function Get-ProjectVersion {
    param([string]$CsprojPath)

    [xml]$projectXml = Get-Content -LiteralPath $CsprojPath
    $versionNode = $projectXml.SelectSingleNode('//Project/PropertyGroup/Version')
    if (-not $versionNode) {
        throw "Could not find <Version> in $CsprojPath"
    }

    return $versionNode.InnerText
}

function Get-DotnetPath {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $default = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $default) {
        return $default
    }

    throw 'dotnet was not found. Install the .NET SDK.'
}

# The folder holding LogiPluginTool.dll inside the global tool store (newest installed version).
function Get-ToolDirectory {
    $store = Join-Path $env:USERPROFILE '.dotnet\tools\.store\logiplugintool'
    $dll = Get-ChildItem -Path $store -Recurse -Filter 'LogiPluginTool.dll' -ErrorAction SilentlyContinue |
        Sort-Object { [version]($_.FullName -replace '^.*\\logiplugintool\\([\d.]+)\\.*$', '$1') } -Descending |
        Select-Object -First 1
    if (-not $dll) {
        throw "LogiPluginTool is not installed. Run: dotnet tool install --global LogiPluginTool"
    }

    return $dll.DirectoryName
}

function Test-ToolRunsLocally {
    param([string]$Tool)

    $output = & $Tool --help 2>&1 | Out-String
    if ($output -match 'Application Control policy|0x800711C7') {
        Write-Host 'LogiPluginTool is blocked by Smart App Control, falling back to Windows Sandbox.'
        return $false
    }

    return $LASTEXITCODE -eq 0
}

function Invoke-ToolLocally {
    param([string]$Tool, [string]$InputDirectory, [string]$PackagePath)

    & $Tool pack $InputDirectory $PackagePath
    if ($LASTEXITCODE -ne 0) {
        throw "LogiPluginTool pack failed with exit code $LASTEXITCODE"
    }

    & $Tool verify $PackagePath
    if ($LASTEXITCODE -ne 0) {
        throw "LogiPluginTool verify failed with exit code $LASTEXITCODE"
    }
}

function Get-RunningSandboxIds {
    $raw = & wsb list --raw 2>$null | Out-String
    try {
        return @(($raw | ConvertFrom-Json).WindowsSandboxEnvironments | Where-Object { $_ } | ForEach-Object { $_.Id })
    }
    catch {
        # No JSON (nothing running, or an older wsb): treat as no sandboxes.
        return @()
    }
}

function Invoke-ToolInSandbox {
    param([string]$DotnetPath, [string]$InputDirectory, [string]$PackagePath)

    if (-not (Get-Command wsb -ErrorAction SilentlyContinue)) {
        throw 'Windows Sandbox is not available. Enable it with: dism /online /enable-feature /featurename:Containers-DisposableClientVM /all (then reboot)'
    }

    # Windows Sandbox runs one instance at a time.
    if ((Get-RunningSandboxIds).Count -gt 0) {
        throw 'A Windows Sandbox is already running. Close it and try again.'
    }

    $dotnetRoot = Split-Path -Parent $DotnetPath
    $toolDirectory = Get-ToolDirectory
    $packageName = Split-Path -Leaf $PackagePath
    $work = Join-Path ([IO.Path]::GetTempPath()) "logiplugintool-sandbox-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Force -Path $work | Out-Null

    try {
        # Runs at sandbox logon. done.txt (the exit codes) appears last and in one piece (written, then renamed),
        # so the host knows when to collect the results.
        $runScript = @"
@echo off
set DOTNET_ROOT=C:\dotnet
set DOTNET_CLI_TELEMETRY_OPTOUT=1
set DOTNET_NOLOGO=1
C:\dotnet\dotnet.exe C:\tool\LogiPluginTool.dll pack C:\plugin "C:\work\$packageName" > C:\work\tool.log 2>&1
set PACK=%ERRORLEVEL%
C:\dotnet\dotnet.exe C:\tool\LogiPluginTool.dll verify "C:\work\$packageName" >> C:\work\tool.log 2>&1
set VERIFY=%ERRORLEVEL%
> C:\work\done.tmp echo %PACK% %VERIFY%
move /y C:\work\done.tmp C:\work\done.txt > nul
"@
        Set-Content -LiteralPath (Join-Path $work 'run.cmd') -Value $runScript -Encoding ascii

        $config = @"
<Configuration>
  <Networking>Disable</Networking>
  <MappedFolders>
    <MappedFolder><HostFolder>$dotnetRoot</HostFolder><SandboxFolder>C:\dotnet</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$toolDirectory</HostFolder><SandboxFolder>C:\tool</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$InputDirectory</HostFolder><SandboxFolder>C:\plugin</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$work</HostFolder><SandboxFolder>C:\work</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>
  </MappedFolders>
  <LogonCommand><Command>C:\work\run.cmd</Command></LogonCommand>
</Configuration>
"@
        $wsbFile = Join-Path $work 'pack.wsb'
        Set-Content -LiteralPath $wsbFile -Value $config -Encoding utf8

        Write-Host 'Starting Windows Sandbox (it closes again when packing is done)...'
        Start-Process -FilePath $wsbFile

        $done = Join-Path $work 'done.txt'
        $deadline = (Get-Date).AddSeconds($SandboxTimeoutSeconds)
        while (-not (Test-Path -LiteralPath $done)) {
            if ((Get-Date) -gt $deadline) {
                throw "Windows Sandbox didn't finish within $SandboxTimeoutSeconds s. Log so far: $(Join-Path $work 'tool.log')"
            }

            Start-Sleep -Seconds 2
        }

        Get-Content -LiteralPath (Join-Path $work 'tool.log') | Write-Host
        $exitCodes = (Get-Content -LiteralPath $done -Raw).Trim() -split '\s+'
        if ($exitCodes[0] -ne '0') {
            throw "LogiPluginTool pack failed in Windows Sandbox with exit code $($exitCodes[0])"
        }

        if ($exitCodes[1] -ne '0') {
            throw "LogiPluginTool verify failed in Windows Sandbox with exit code $($exitCodes[1])"
        }

        Copy-Item -LiteralPath (Join-Path $work $packageName) -Destination $PackagePath -Force
    }
    finally {
        foreach ($id in Get-RunningSandboxIds) {
            & wsb stop --id $id | Out-Null
        }

        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# Checks LogiPluginTool doesn't do: the package carries the expected version and none of the host's own DLLs.
function Test-PackageContents {
    param([string]$PackagePath, [string]$ExpectedVersion)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $names = $zip.Entries | ForEach-Object { $_.FullName }

        $hostFiles = $names | Where-Object { $HostProvidedFiles -contains $_ }
        if ($hostFiles) {
            throw "Package contains files the Logi Plugin Service provides itself: $($hostFiles -join ', ')"
        }

        foreach ($required in @('metadata/LoupedeckPackage.yaml', 'metadata/PackageHash.bin')) {
            if ($names -notcontains $required) {
                throw "Package is missing $required"
            }
        }

        $reader = New-Object IO.StreamReader($zip.GetEntry('metadata/LoupedeckPackage.yaml').Open())
        try {
            $yaml = $reader.ReadToEnd()
        }
        finally {
            $reader.Dispose()
        }

        if ($yaml -notmatch "(?m)^version:\s*$([regex]::Escape($ExpectedVersion))\s*$") {
            throw "LoupedeckPackage.yaml in the package doesn't say version $ExpectedVersion"
        }
    }
    finally {
        $zip.Dispose()
    }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectFullPath = (Resolve-Path $ProjectPath).Path
$inputDirectory = Join-Path $repoRoot 'bin\Release'
$version = Get-ProjectVersion -CsprojPath $projectFullPath
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$packagePath = Join-Path (Resolve-Path $OutputDirectory).Path "VoiceMeeterPlugin-$version.lplug4"
$dotnet = Get-DotnetPath
$tool = Join-Path $env:USERPROFILE '.dotnet\tools\logiplugintool.exe'

if (-not (Test-Path -LiteralPath $tool)) {
    throw "LogiPluginTool is not installed. Run: dotnet tool install --global LogiPluginTool"
}

Push-Location $repoRoot
try {
    $env:DOTNET_ROLL_FORWARD = 'LatestMajor'

    if (-not $SkipBuild) {
        & $dotnet build $projectFullPath -c Release -t:Restore,Build
        if ($LASTEXITCODE -ne 0) {
            throw "Build failed with exit code $LASTEXITCODE"
        }
    }

    if (Test-Path -LiteralPath $packagePath) {
        Remove-Item -LiteralPath $packagePath -Force
    }

    if (-not $Sandbox -and (Test-ToolRunsLocally -Tool $tool)) {
        Invoke-ToolLocally -Tool $tool -InputDirectory $inputDirectory -PackagePath $packagePath
    }
    else {
        Invoke-ToolInSandbox -DotnetPath $dotnet -InputDirectory $inputDirectory -PackagePath $packagePath
    }

    Test-PackageContents -PackagePath $packagePath -ExpectedVersion $version
    Write-Host "Package ready: $packagePath"
}
finally {
    Pop-Location
}
