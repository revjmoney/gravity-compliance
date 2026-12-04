$exe = Join-Path $env:TEMP "gravity_tests_$PID.exe"
& "$PSScriptRoot\Build.ps1" -Test -OutExe $exe
& $exe
$code = $LASTEXITCODE
Remove-Item $exe
exit $code
