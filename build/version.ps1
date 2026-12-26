# Works out the next version from the tags that exist. Used by the release workflow, and tested by version.tests.ps1.

# The next version. A release finishes the betas before it: 1.2.0-beta.3 becomes 1.2.0.
function Get-NextVersion([string[]]$Tags, [ValidateSet('beta', 'release')][string]$Kind, [ValidateSet('patch', 'minor', 'major')][string]$Step) {
    $versions = @($Tags | Where-Object { $_ -match '^v\d+\.\d+\.\d+(-beta\.\d+)?$' } | ForEach-Object { [semver]$_.Substring(1) })
    $last = $versions | Where-Object { -not $_.PreReleaseLabel } | Sort-Object | Select-Object -Last 1
    if (-not $last) { $last = [semver]'0.0.0' }
    $next = switch ($Step) {
        'major' { [semver]::new($last.Major + 1, 0, 0) }
        'minor' { [semver]::new($last.Major, $last.Minor + 1, 0) }
        'patch' { [semver]::new($last.Major, $last.Minor, $last.Patch + 1) }
    }
    $beta = $versions | Where-Object { $_.PreReleaseLabel -and $_ -gt $last } | Sort-Object { [semver]"$($_.Major).$($_.Minor).$($_.Patch)" }, { [int]($_.PreReleaseLabel -replace 'beta\.') } | Select-Object -Last 1
    $number = 1
    if ($beta) {
        $base = [semver]::new($beta.Major, $beta.Minor, $beta.Patch)
        # A larger step than the betas were made for starts new ones.
        if ($base -ge $next) { $next = $base; $number = [int]($beta.PreReleaseLabel -replace 'beta\.') + 1 }
    }
    if ($Kind -eq 'release') { "$next" } else { "$next-beta.$number" }
}

# The betas that a release replaces: all that came before it. Later ones, and releases, stay.
function Get-ReplacedBetas([string[]]$Tags, [string]$Release) {
    $Tags | Where-Object { $_ -match '^v(\d+\.\d+\.\d+)-beta\.\d+$' -and [semver]$Matches[1] -le [semver]$Release }
}
