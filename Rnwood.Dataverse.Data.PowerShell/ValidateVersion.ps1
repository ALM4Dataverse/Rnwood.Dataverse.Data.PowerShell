# Validate PowerShell version requirements based on edition
if ($PSEdition -eq 'Core') {
    $minimumVersion = [Version]::new(7, 4)
    $maximumVersion = [Version]::new(7, 7)
    $currentVersion = $PSVersionTable.PSVersion
    $currentMajorMinor = [Version]::new($currentVersion.Major, $currentVersion.Minor)

    if ($currentMajorMinor -lt $minimumVersion -or $currentMajorMinor -gt $maximumVersion) {
        throw "PowerShell Core versions 7.4 through 7.7 are supported for this module. Current version is $currentVersion. Please use a supported PowerShell version."
    }
}
