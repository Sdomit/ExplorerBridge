param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Version = "",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "ExplorerBridge\ExplorerBridge.csproj"
$publishScript = Join-Path $root "publish-explorerbridge.ps1"
$publishDir = Join-Path $root "artifacts\ExplorerBridge-$Configuration-$Runtime"
$installerDir = Join-Path $root "artifacts\installer"
$intermediateDir = Join-Path $installerDir "obj"
$wxsPath = Join-Path $installerDir "ExplorerBridge.Generated.wxs"
$toolDir = Join-Path $root ".tools"
$wixPath = Join-Path $toolDir "wix.exe"
$wixVersion = "6.0.2"
$upgradeCode = "989934B9-160C-4F45-B757-94B92AD4FE8B"

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$projectXml = Get-Content -Path $project
    $Version = $projectXml.Project.PropertyGroup.Version | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    throw "Could not determine ExplorerBridge version from $project."
}

if (-not (Test-Path $wixPath)) {
    New-Item -ItemType Directory -Path $toolDir -Force | Out-Null
    & dotnet tool install wix --tool-path $toolDir --version $wixVersion
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

if (-not $SkipPublish.IsPresent) {
    & $publishScript -Configuration $Configuration -Runtime $Runtime -SelfContained
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

$appExe = Join-Path $publishDir "ExplorerBridge.exe"
if (-not (Test-Path $appExe)) {
    throw "Published ExplorerBridge.exe was not found at $appExe. Run publish-explorerbridge.ps1 first or omit -SkipPublish."
}

New-Item -ItemType Directory -Path $installerDir -Force | Out-Null
New-Item -ItemType Directory -Path $intermediateDir -Force | Out-Null

$sourceRoot = (Resolve-Path $publishDir).Path
$iconPath = (Resolve-Path (Join-Path $root "ExplorerBridge\Assets\pendrive.ico")).Path
$outputPath = Join-Path $root "artifacts\ExplorerBridge-v$Version-$Runtime-setup.msi"
$checksumPath = "$outputPath.sha256"

function Escape-XmlAttribute {
    param([string]$Value)
    return [System.Security.SecurityElement]::Escape($Value)
}

function Get-RelativePath {
    param(
        [string]$BasePath,
        [string]$Path
    )

    return [System.IO.Path]::GetRelativePath($BasePath, $Path)
}

$files = Get-ChildItem -Path $sourceRoot -Recurse -File | Sort-Object FullName
$directoryIds = @{}
$componentsByDirectory = @{}
$componentRefs = New-Object System.Collections.Generic.List[string]
$index = 0

foreach ($file in $files) {
    $relativePath = Get-RelativePath -BasePath $sourceRoot -Path $file.FullName
    $relativeDirectory = Split-Path -Path $relativePath -Parent
    if ($relativeDirectory -eq ".") {
        $relativeDirectory = ""
    }

    if (-not $componentsByDirectory.ContainsKey($relativeDirectory)) {
        $componentsByDirectory[$relativeDirectory] = New-Object System.Collections.Generic.List[string]
    }

    $fileId = if ($file.Name -eq "ExplorerBridge.exe") { "ExplorerBridgeExe" } else { "File_$index" }
    $componentId = if ($file.Name -eq "ExplorerBridge.exe") { "ExplorerBridgeExeComponent" } else { "Component_$index" }
    $source = Escape-XmlAttribute -Value $file.FullName

    $componentsByDirectory[$relativeDirectory].Add("        <Component Id=""$componentId"" Guid=""*""><File Id=""$fileId"" Source=""$source"" KeyPath=""yes"" /></Component>")
    $componentRefs.Add("      <ComponentRef Id=""$componentId"" />")
    $index++
}

$directories = Get-ChildItem -Path $sourceRoot -Recurse -Directory | Sort-Object FullName
$directoryIndex = 0
foreach ($directory in $directories) {
    $relativeDirectory = Get-RelativePath -BasePath $sourceRoot -Path $directory.FullName
    $directoryIds[$relativeDirectory] = "Directory_$directoryIndex"
    $directoryIndex++
}

function Write-DirectoryNode {
    param(
        [string]$RelativeDirectory,
        [int]$IndentLevel
    )

    $indent = " " * $IndentLevel
    $childIndent = " " * ($IndentLevel + 2)
    $content = New-Object System.Collections.Generic.List[string]

    if ($componentsByDirectory.ContainsKey($RelativeDirectory)) {
        foreach ($component in $componentsByDirectory[$RelativeDirectory]) {
            $content.Add($component)
        }
    }

    $children = @()
    foreach ($entry in $directoryIds.GetEnumerator()) {
        $parent = Split-Path -Path $entry.Key -Parent
        if ($parent -eq ".") {
            $parent = ""
        }

        if ($parent -eq $RelativeDirectory) {
            $children += $entry.Key
        }
    }

    foreach ($child in ($children | Sort-Object)) {
        $childId = $directoryIds[$child]
        $childName = Escape-XmlAttribute -Value (Split-Path -Path $child -Leaf)
        $content.Add("$childIndent<Directory Id=""$childId"" Name=""$childName"">")
        $childNode = Write-DirectoryNode -RelativeDirectory $child -IndentLevel ($IndentLevel + 4)
        foreach ($line in $childNode) {
            $content.Add($line)
        }
        $content.Add("$childIndent</Directory>")
    }

    return $content
}

$installFolderContent = Write-DirectoryNode -RelativeDirectory "" -IndentLevel 8
$componentRefXml = $componentRefs -join [Environment]::NewLine
$installFolderXml = $installFolderContent -join [Environment]::NewLine
$iconPathXml = Escape-XmlAttribute -Value $iconPath
$versionXml = Escape-XmlAttribute -Value $Version

$wxs = @"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
  <Package Name="ExplorerBridge" Manufacturer="Sdomit" Version="$versionXml" UpgradeCode="$upgradeCode" Scope="perMachine">
    <SummaryInformation Description="ExplorerBridge Installer" Manufacturer="Sdomit" />
    <MajorUpgrade DowngradeErrorMessage="A newer version of ExplorerBridge is already installed." />
    <MediaTemplate EmbedCab="yes" CompressionLevel="high" />
    <Icon Id="ExplorerBridgeIcon.ico" SourceFile="$iconPathXml" />
    <Property Id="ARPPRODUCTICON" Value="ExplorerBridgeIcon.ico" />

    <StandardDirectory Id="ProgramFiles64Folder">
      <Directory Id="INSTALLFOLDER" Name="ExplorerBridge">
$installFolderXml
      </Directory>
    </StandardDirectory>

    <StandardDirectory Id="ProgramMenuFolder">
      <Directory Id="ExplorerBridgeProgramMenuFolder" Name="ExplorerBridge">
        <Component Id="StartMenuShortcutComponent" Guid="*">
          <Shortcut Id="StartMenuShortcut" Name="ExplorerBridge" Description="Launch ExplorerBridge" Target="[INSTALLFOLDER]ExplorerBridge.exe" WorkingDirectory="INSTALLFOLDER" Icon="ExplorerBridgeIcon.ico" />
          <RemoveFolder Id="ExplorerBridgeProgramMenuFolder" On="uninstall" />
          <RegistryValue Root="HKCU" Key="Software\Sdomit\ExplorerBridge" Name="StartMenuShortcut" Type="integer" Value="1" KeyPath="yes" />
        </Component>
      </Directory>
    </StandardDirectory>

    <StandardDirectory Id="DesktopFolder">
      <Component Id="DesktopShortcutComponent" Guid="*">
        <Shortcut Id="DesktopShortcut" Name="ExplorerBridge" Description="Launch ExplorerBridge" Target="[INSTALLFOLDER]ExplorerBridge.exe" WorkingDirectory="INSTALLFOLDER" Icon="ExplorerBridgeIcon.ico" />
        <RegistryValue Root="HKCU" Key="Software\Sdomit\ExplorerBridge" Name="DesktopShortcut" Type="integer" Value="1" KeyPath="yes" />
      </Component>
    </StandardDirectory>

    <Feature Id="MainFeature" Title="ExplorerBridge" Level="1">
$componentRefXml
      <ComponentRef Id="StartMenuShortcutComponent" />
      <ComponentRef Id="DesktopShortcutComponent" />
    </Feature>
  </Package>
</Wix>
"@

Set-Content -Path $wxsPath -Value $wxs -Encoding UTF8

if (Test-Path $outputPath) {
    Remove-Item -LiteralPath $outputPath -Force
}

& $wixPath build $wxsPath -arch x64 -out $outputPath -intermediatefolder $intermediateDir -pdbtype none -nologo
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Get-FileHash $outputPath -Algorithm SHA256 |
    ForEach-Object { "$($_.Hash)  $(Split-Path -Path $outputPath -Leaf)" } |
    Set-Content -Path $checksumPath

Write-Host ""
Write-Host "Done. Installer written to:"
Write-Host $outputPath
Write-Host "Checksum written to:"
Write-Host $checksumPath
