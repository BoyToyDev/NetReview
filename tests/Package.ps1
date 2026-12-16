$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    ./src/Build.ps1
    $exe = Get-Item ./dist/NetReview.exe
    $version = ([version]$exe.VersionInfo.FileVersion).ToString(3)
    if ($exe.VersionInfo.ProductName -ne 'NetReview') { throw 'Invalid product name' }
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and "v$version" -cne $env:GITHUB_REF_NAME) { throw 'Tag version mismatch' }
    [xml]$manifest = Get-Content src/app.manifest -Raw
    if ($manifest.assembly.assemblyIdentity.version -ne "$version.0") { throw 'Manifest version mismatch' }
    ./tests/Scroll.ps1
    $test = Start-Process $exe.FullName -ArgumentList '--selftest' -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode -ne 0) { throw "Self-test failed ($($test.ExitCode))" }
    $out = New-Item -ItemType Directory -Force dist/package
    $notes = (Get-Content CHANGELOG.md -Raw) -split '(?m)^## ' | Where-Object { $_.StartsWith("[$version]") } | Select-Object -First 1
    if (!$notes) { throw 'Missing changelog entry' }
    ($notes -split "`n",2)[1].Trim() | Set-Content dist/package/notes.md -Encoding utf8
    Copy-Item $exe.FullName $out.FullName -Force
    $zip = "dist/package/NetReview-$version-win-x64.zip"
    Compress-Archive -Path dist/NetReview.exe,README.md,CHANGELOG.md,LICENSE,docs -DestinationPath $zip -Force
    $sums = Get-FileHash dist/package/NetReview.exe,$zip | ForEach-Object {
        $_.Hash.ToLowerInvariant() + '  ' + (Split-Path $_.Path -Leaf)
    }
    $sums | Set-Content dist/package/SHA256SUMS.txt -Encoding ascii
    if ($env:GITHUB_STEP_SUMMARY) {
        "NetReview $version / $env:GITHUB_SHA" >> $env:GITHUB_STEP_SUMMARY
        $sums >> $env:GITHUB_STEP_SUMMARY
    }
} finally { Pop-Location }
