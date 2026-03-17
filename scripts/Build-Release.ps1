Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$projectDir = Join-Path $root "ScreenCapper"
$projectFile = Join-Path $projectDir "ScreenCapper.csproj"
$assetsDir = Join-Path $projectDir "Assets"
$pngIconPath = Join-Path $assetsDir "ScreenCapperIcon.png"
$icoIconPath = Join-Path $assetsDir "ScreenCapper.ico"
$releaseDir = Join-Path $root "release"
$publishDir = Join-Path $releaseDir "publish\win-x64"
$appDir = Join-Path $releaseDir "app\ScreenCapper-win-x64"
$installerDir = Join-Path $releaseDir "installer"
$installerSource = Join-Path $root "Installer\Product.wxs"
$generatedInstallerSource = Join-Path $root "Installer\GeneratedFiles.wxs"
$licensePath = Join-Path $root "Installer\License.rtf"
$readmeTemplate = Join-Path $root "Installer\Release.README.md"
$readmeOutput = Join-Path $releaseDir "README.md"

& (Join-Path $root "scripts\New-IcoFromPng.ps1") -PngPath $pngIconPath -IcoPath $icoIconPath

[xml]$projectXml = Get-Content $projectFile
$propertyGroup = $projectXml.Project.PropertyGroup | Select-Object -First 1
$productName = [string]$propertyGroup.Product
$companyName = [string]$propertyGroup.Company
$productVersion = [string]$propertyGroup.Version
$description = [string]$propertyGroup.Description

function Convert-ToWixId {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Value,
        [string]$Prefix
    )

    $sanitized = $Value -replace '[^A-Za-z0-9_]', '_'
    if ([string]::IsNullOrWhiteSpace($sanitized)) {
        $sanitized = "Item"
    }

    if ($sanitized[0] -match '[0-9]') {
        $sanitized = "_$sanitized"
    }

    return "$Prefix$sanitized"
}

function New-PublishedFilesWxs {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PublishDir,
        [Parameter(Mandatory = $true)]
        [string]$OutputPath
    )

    $publishRoot = (Resolve-Path $PublishDir).Path
    $publishRootWithSlash = "$publishRoot\"
    $directories = [System.Collections.Generic.List[string]]::new()
    $directoryIds = @{}
    $directoryIds[""] = "INSTALLFOLDER"
    $componentIds = [System.Collections.Generic.List[string]]::new()

    $builder = [System.Text.StringBuilder]::new()
    [void]$builder.AppendLine('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')
    [void]$builder.AppendLine('  <Fragment>')
    [void]$builder.AppendLine('    <DirectoryRef Id="INSTALLFOLDER">')

    $files = Get-ChildItem -Path $publishRoot -File -Recurse | Sort-Object FullName
    foreach ($file in $files) {
        $relativePath = $file.FullName.Substring($publishRootWithSlash.Length)
        $relativeDirectory = [System.IO.Path]::GetDirectoryName($relativePath)
        if ($null -eq $relativeDirectory) {
            $relativeDirectory = ""
        }

        $segments = @()
        if ($relativeDirectory -ne "") {
            $segments = $relativeDirectory -split '[\\/]'
        }

        $currentPath = ""
        foreach ($segment in $segments) {
            $currentPath = if ($currentPath) { Join-Path $currentPath $segment } else { $segment }
            if (-not $directoryIds.ContainsKey($currentPath)) {
                $directoryId = Convert-ToWixId -Value $currentPath -Prefix "Dir_"
                $directoryIds[$currentPath] = $directoryId
                $directories.Add($currentPath) | Out-Null
            }
        }
    }

    $childrenByParent = @{}
    foreach ($directory in $directories) {
        $parentPath = Split-Path -Path $directory -Parent
        if ($parentPath -eq ".") {
            $parentPath = ""
        }

        if (-not $childrenByParent.ContainsKey($parentPath)) {
            $childrenByParent[$parentPath] = [System.Collections.Generic.List[string]]::new()
        }

        $childrenByParent[$parentPath].Add($directory) | Out-Null
    }

    function Write-DirectoryNodes {
        param(
            [System.Text.StringBuilder]$TreeBuilder,
            [hashtable]$ChildMap,
            [hashtable]$IdMap,
            [string]$ParentPath,
            [int]$IndentLevel
        )

        if (-not $ChildMap.ContainsKey($ParentPath)) {
            return
        }

        $indent = (' ' * $IndentLevel)
        foreach ($childPath in ($ChildMap[$ParentPath] | Sort-Object)) {
            $directoryName = Split-Path -Path $childPath -Leaf
            $directoryId = $IdMap[$childPath]
            [void]$TreeBuilder.AppendLine("$indent<Directory Id=""$directoryId"" Name=""$directoryName"">")
            Write-DirectoryNodes -TreeBuilder $TreeBuilder -ChildMap $ChildMap -IdMap $IdMap -ParentPath $childPath -IndentLevel ($IndentLevel + 2)
            [void]$TreeBuilder.AppendLine("$indent</Directory>")
        }
    }

    Write-DirectoryNodes -TreeBuilder $builder -ChildMap $childrenByParent -IdMap $directoryIds -ParentPath "" -IndentLevel 6

    foreach ($file in $files) {
        $relativePath = $file.FullName.Substring($publishRootWithSlash.Length)
        $relativeDirectory = [System.IO.Path]::GetDirectoryName($relativePath)
        if ($null -eq $relativeDirectory -or $relativeDirectory -eq "") {
            $directoryId = "INSTALLFOLDER"
        } else {
            $directoryId = $directoryIds[$relativeDirectory]
        }

        $baseId = Convert-ToWixId -Value $relativePath -Prefix ""
        $componentId = "Cmp_$baseId"
        $fileId = "File_$baseId"
        $componentIds.Add($componentId) | Out-Null

        [void]$builder.AppendLine("      <Component Id=""$componentId"" Directory=""$directoryId"" Guid=""*"">")
        [void]$builder.AppendLine("        <File Id=""$fileId"" Source=""$($file.FullName)"" KeyPath=""yes"" Checksum=""yes"" />")
        [void]$builder.AppendLine('      </Component>')
    }

    [void]$builder.AppendLine('    </DirectoryRef>')
    [void]$builder.AppendLine('  </Fragment>')
    [void]$builder.AppendLine('  <Fragment>')
    [void]$builder.AppendLine('    <ComponentGroup Id="PublishedFilesGroup">')
    foreach ($componentId in $componentIds) {
        [void]$builder.AppendLine("      <ComponentRef Id=""$componentId"" />")
    }
    [void]$builder.AppendLine('    </ComponentGroup>')
    [void]$builder.AppendLine('  </Fragment>')
    [void]$builder.AppendLine('</Wix>')

    [System.IO.File]::WriteAllText($OutputPath, $builder.ToString())
}

if (Test-Path $releaseDir) {
    Remove-Item $releaseDir -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
New-Item -ItemType Directory -Force -Path $appDir | Out-Null
New-Item -ItemType Directory -Force -Path $installerDir | Out-Null

dotnet restore $projectFile -r win-x64
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

dotnet publish $projectFile `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishProfile=Release-win-x64 `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Copy-Item (Join-Path $publishDir "*") -Destination $appDir -Recurse -Force
New-PublishedFilesWxs -PublishDir $publishDir -OutputPath $generatedInstallerSource

$installerFileName = "$productName-Setup-$productVersion.msi"
$installerPath = Join-Path $installerDir $installerFileName

wix build $installerSource $generatedInstallerSource `
    -arch x64 `
    -ext WixToolset.UI.wixext `
    -ext WixToolset.Util.wixext `
    -d PublishDir=$publishDir `
    -d ProductName=$productName `
    -d Manufacturer=$companyName `
    -d ProductVersion=$productVersion `
    -d ProductDescription=$description `
    -d AppIconPath=$icoIconPath `
    -d LicenseRtfPath=$licensePath `
    -o $installerPath
if ($LASTEXITCODE -ne 0) { throw "wix build failed." }

$readme = Get-Content $readmeTemplate -Raw
$readme = $readme.Replace("{{PRODUCT_NAME}}", $productName)
$readme = $readme.Replace("{{PRODUCT_VERSION}}", $productVersion)
$readme = $readme.Replace("{{INSTALLER_PATH}}", $installerPath)
$readme = $readme.Replace("{{BUILD_COMMAND}}", "powershell -ExecutionPolicy Bypass -File .\scripts\Build-Release.ps1")
$readme = $readme.Replace("{{ICON_PATH}}", $icoIconPath)
$readme = $readme.Replace("{{CSPROJ_PATH}}", $projectFile)
[System.IO.File]::WriteAllText($readmeOutput, $readme)

Write-Host "Release build complete."
Write-Host "Publish output: $publishDir"
Write-Host "Portable app:   $appDir"
Write-Host "Installer:      $installerPath"
