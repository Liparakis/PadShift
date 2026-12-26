. (Join-Path $PSScriptRoot 'version.ps1')
$failed = 0
function Expect($what, $actual, $expected) {
    if ("$actual" -ne "$expected") { $script:failed++; "FAIL ${what}: got '$actual', expected '$expected'" } else { "ok   $what" }
}
Expect 'first beta' (Get-NextVersion @() beta minor) '0.1.0-beta.1'
Expect 'first release' (Get-NextVersion @() release minor) '0.1.0'
Expect 'next beta' (Get-NextVersion @('v0.1.0', 'v0.1.1-beta.1') beta patch) '0.1.1-beta.2'
Expect 'ten comes after nine' (Get-NextVersion @('v0.1.1-beta.9', 'v0.1.1-beta.10') beta patch) '0.1.1-beta.11'
Expect 'release finishes the betas' (Get-NextVersion @('v0.1.0', 'v0.2.0-beta.3') release patch) '0.2.0'
Expect 'larger step starts new betas' (Get-NextVersion @('v0.1.0', 'v0.1.1-beta.2') beta minor) '0.2.0-beta.1'
Expect 'old betas do not count' (Get-NextVersion @('v0.2.0', 'v0.1.1-beta.2') beta patch) '0.2.1-beta.1'
Expect 'other tags do not count' (Get-NextVersion @('v1', 'test', 'v0.1.0') release patch) '0.1.1'
Expect 'replaced' ((Get-ReplacedBetas @('v0.1.0', 'v0.1.1-beta.1', 'v0.2.0-beta.1', 'v0.2.0-beta.12', 'v0.3.0-beta.1', 'v0.2.0') '0.2.0') -join ' ') 'v0.1.1-beta.1 v0.2.0-beta.1 v0.2.0-beta.12'
Expect 'nothing replaced' (@(Get-ReplacedBetas @('v0.1.0') '0.2.0').Count) 0
if ($failed) { exit 1 }
