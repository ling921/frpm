param(
    [Parameter(Mandatory = $true)]
    [string]$TenantId,

    [Parameter(Mandatory = $true)]
    [string]$ClientId,

    [Parameter(Mandatory = $true)]
    [string]$ClientSecret,

    [string]$ApplicationId = '9NQHDN7WR30L',

    [Parameter(Mandatory = $true)]
    [string]$PackagePath,

    [Parameter(Mandatory = $true)]
    [string]$ReleaseNotesPath,

    [string]$ScreenshotsDirectory = 'assets/store-screenshots',

    [switch]$SyncScreenshots
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$resolvedPackage = (Resolve-Path -LiteralPath $PackagePath).Path
$packageFileName = [System.IO.Path]::GetFileName($resolvedPackage)
$releaseNotes = Get-Content -LiteralPath $ReleaseNotesPath -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable

$baseApi = "https://manage.devcenter.microsoft.com/v1.0/my/applications/$ApplicationId"

Write-Host "1/6 Authenticating with Microsoft Entra ID..."
$tokenResponse = Invoke-RestMethod `
    -Method Post `
    -Uri "https://login.microsoftonline.com/$TenantId/oauth2/token" `
    -ContentType 'application/x-www-form-urlencoded' `
    -Body @{
        grant_type    = 'client_credentials'
        client_id     = $ClientId
        client_secret = $ClientSecret
        resource      = 'https://manage.devcenter.microsoft.com'
    }

$authHeaders = @{
    Authorization = "Bearer $($tokenResponse.access_token)"
}

Write-Host "2/6 Checking existing pending submissions for $ApplicationId..."
$appInfo = Invoke-RestMethod -Method Get -Uri $baseApi -Headers $authHeaders
$pendingProp = $appInfo.PSObject.Properties['pendingApplicationSubmission']
if ($null -ne $pendingProp -and $null -ne $pendingProp.Value) {
    $pendingIdProp = $pendingProp.Value.PSObject.Properties['id']
    if ($null -ne $pendingIdProp -and -not [string]::IsNullOrWhiteSpace([string]$pendingIdProp.Value)) {
        $pendingId = [string]$pendingIdProp.Value
        Write-Host "    Deleting stale pending submission $pendingId..."
        Invoke-RestMethod -Method Delete -Uri "$baseApi/submissions/$pendingId" -Headers $authHeaders | Out-Null
    }
}

Write-Host "3/6 Creating new draft submission..."
$submissionJson = Invoke-RestMethod `
    -Method Post `
    -Uri "$baseApi/submissions" `
    -Headers $authHeaders `
    -ContentType 'application/json' `
    -Body '{}'
$submission = $submissionJson | ConvertTo-Json -Depth 100 | ConvertFrom-Json -AsHashtable
$submissionId = [string]$submission['id']
$fileUploadUrl = [string]$submission['fileUploadUrl']

if ([string]::IsNullOrWhiteSpace($submissionId) -or [string]::IsNullOrWhiteSpace($fileUploadUrl)) {
    throw 'Partner Center did not return a valid submission id or fileUploadUrl.'
}
Write-Host "    Created submission: $submissionId"

# Collect screenshot files (optional per-locale subfolder + root fallback)
$screenshotEntries = @{} # zipEntryName -> fullLocalPath
function Get-ScreenshotsForLocale([string]$Locale) {
    if (-not $SyncScreenshots -or [string]::IsNullOrWhiteSpace($ScreenshotsDirectory) -or -not (Test-Path -LiteralPath $ScreenshotsDirectory)) {
        return @()
    }

    $localeDir = Join-Path $ScreenshotsDirectory $Locale
    $sourceDir = if (Test-Path -LiteralPath $localeDir) { $localeDir } else { $ScreenshotsDirectory }
    $files = @(Get-ChildItem -LiteralPath $sourceDir -File |
        Where-Object { $_.Extension -in '.png', '.jpg', '.jpeg' } |
        Sort-Object Name)

    $results = @()
    foreach ($file in $files) {
        $relPrefix = if ($sourceDir -eq $localeDir) { "screenshots/$Locale" } else { 'screenshots' }
        $zipEntry = "$relPrefix/$($file.Name)"
        $screenshotEntries[$zipEntry] = $file.FullName
        $results += $zipEntry
    }
    return $results
}

Write-Host "4/6 Updating submission metadata (packages, release notes, screenshots)..."
$packages = @()
if ($submission.ContainsKey('applicationPackages') -and $null -ne $submission['applicationPackages']) {
    foreach ($existingPkg in $submission['applicationPackages']) {
        $existingPkg['fileStatus'] = 'PendingDelete'
        $packages += $existingPkg
    }
}
$packages += @{
    fileName              = $packageFileName
    fileStatus            = 'PendingUpload'
    minimumDirectXVersion = 'None'
    minimumSystemRam      = 'None'
}
$submission['applicationPackages'] = $packages

if (-not $submission.ContainsKey('listings') -or $submission['listings'].Count -eq 0) {
    throw 'No Store listings found in submission.'
}

foreach ($language in @($submission['listings'].Keys)) {
    $listingEntry = $submission['listings'][$language]
    if ($null -eq $listingEntry -or -not $listingEntry.ContainsKey('baseListing')) { continue }
    $baseListing = $listingEntry['baseListing']
    if ($null -eq $baseListing) { continue }

    $notesText = if ($releaseNotes.ContainsKey($language)) { $releaseNotes[$language] } else { $releaseNotes['en-us'] }
    $baseListing['releaseNotes'] = $notesText

    $localeShots = @(Get-ScreenshotsForLocale -Locale $language)
    if ($localeShots.Count -gt 0) {
        Write-Host "    [$language] Syncing $($localeShots.Count) screenshot(s)..."
        $updatedImages = @()
        if ($baseListing.ContainsKey('images') -and $null -ne $baseListing['images']) {
            foreach ($img in $baseListing['images']) {
                if ($img.ContainsKey('imageType') -and $img['imageType'] -eq 'Screenshot') {
                    $img['fileStatus'] = 'PendingDelete'
                }
                $updatedImages += $img
            }
        }
        foreach ($zipEntry in $localeShots) {
            $updatedImages += @{
                fileName   = $zipEntry
                fileStatus = 'PendingUpload'
                imageType  = 'Screenshot'
            }
        }
        $baseListing['images'] = $updatedImages
    }
}

$putBody = $submission | ConvertTo-Json -Depth 100 -Compress
$putBytes = [System.Text.Encoding]::UTF8.GetBytes($putBody)
Invoke-RestMethod `
    -Method Put `
    -Uri "$baseApi/submissions/$submissionId" `
    -Headers $authHeaders `
    -ContentType 'application/json; charset=utf-8' `
    -Body $putBytes | Out-Null

Write-Host "5/6 Packing and uploading submission ZIP ($($screenshotEntries.Count) screenshot(s) + $packageFileName)..."
$zipPath = Join-Path ([System.IO.Path]::GetTempPath()) "frpm-store-submission-$submissionId.zip"
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }

$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $resolvedPackage, $packageFileName, [System.IO.Compression.CompressionLevel]::NoCompression) | Out-Null
    foreach ($entryName in ($screenshotEntries.Keys | Sort-Object)) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $screenshotEntries[$entryName], $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $zip.Dispose()
}

try {
    $uploadHeaders = @{
        'x-ms-blob-type' = 'BlockBlob'
        'Content-Type'   = 'application/octet-stream'
    }
    Invoke-RestMethod `
        -Method Put `
        -Uri $fileUploadUrl `
        -Headers $uploadHeaders `
        -InFile $zipPath | Out-Null
}
finally {
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
}

Write-Host "6/6 Committing submission $submissionId to Microsoft Store certification..."
Invoke-RestMethod `
    -Method Post `
    -Uri "$baseApi/submissions/$submissionId/commit" `
    -Headers $authHeaders `
    -ContentType 'application/json' `
    -Body '{}' | Out-Null

Write-Host "Microsoft Store submission $submissionId committed successfully!"
