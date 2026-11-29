[CmdletBinding()]
param(
    [string]$Toolchain='C:/Users/nas/AppData/Local/Temp/high4tech-pos-build/android',
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$key=Join-Path $env:USERPROFILE '.android/debug.keystore'
$keyBackup=Join-Path $env:LOCALAPPDATA 'High4TechPosPublisher/ScannerKeys/scanner19-key.dpapi'
$expected='16964982948376d96044cab8e133acb872d33d1d5b261ac8d70a8d205d004c5f'
$env:JAVA_HOME=Join-Path $Toolchain 'java/jdk-21.0.13.1+2'
$env:ANDROID_HOME=Join-Path $Toolchain 'sdk';$env:ANDROID_SDK_ROOT=$env:ANDROID_HOME
$env:GRADLE_USER_HOME=Join-Path $Toolchain 'gradle-home'
$env:JAVA_TOOL_OPTIONS='-XX:ActiveProcessorCount=2'
$buildProcess=[Diagnostics.Process]::GetCurrentProcess();$oldPriority=$buildProcess.PriorityClass
$buildProcess.PriorityClass='BelowNormal'
try {
    # This is the existing scanner 1.9 key, never a newly generated replacement.
    if(!(Test-Path -LiteralPath $key)){
        if(!(Test-Path -LiteralPath $keyBackup)){throw 'The scanner 1.9 signing key is required. Do not generate a replacement.'}
        $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyBackup),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
        try{New-Item -ItemType Directory -Path (Split-Path $key) -Force|Out-Null;[IO.File]::WriteAllBytes($key,$bytes)}finally{[Array]::Clear($bytes,0,$bytes.Length)}
    }
    $cert=Join-Path ([IO.Path]::GetTempPath()) ('scanner-cert-'+[guid]::NewGuid().ToString('N')+'.der')
    try{
        & (Join-Path $env:JAVA_HOME 'bin/keytool.exe') -exportcert -keystore $key -storepass android -alias androiddebugkey -file $cert 2>&1|Out-Null
        if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $cert).Hash.ToLowerInvariant() -ne $expected){throw 'Signing key does not match the scanner 1.9 update identity.'}
    }finally{if(Test-Path -LiteralPath $cert){Remove-Item -LiteralPath $cert -Force}}
    $bytes=[IO.File]::ReadAllBytes($key)
    try{
        $protected=[Security.Cryptography.ProtectedData]::Protect($bytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
        New-Item -ItemType Directory -Path (Split-Path $keyBackup) -Force|Out-Null
        [IO.File]::WriteAllBytes($keyBackup,$protected)
    }finally{[Array]::Clear($bytes,0,$bytes.Length)}
    Push-Location (Join-Path $repo 'mobile-scanner')
    try{
        & (Join-Path $Toolchain 'gradle/gradle-8.7/bin/gradle.bat') --offline --no-daemon --max-workers=2 --console=plain '-Dorg.gradle.jvmargs=-Xmx1536m -XX:ActiveProcessorCount=2 -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process' --project-cache-dir (Join-Path $Toolchain 'project-cache') :app:testDebugUnitTest :app:assembleDebug :app:lintDebug
        if($LASTEXITCODE -ne 0){throw 'Android verification/build failed.'}
    }finally{Pop-Location}
    $apk=Join-Path $repo 'mobile-scanner/app/build/outputs/apk/debug/app-debug.apk'
    $signer=Join-Path $env:ANDROID_HOME 'build-tools/34.0.0/apksigner.bat'
    $proof=& $signer verify --print-certs $apk
    if($LASTEXITCODE -ne 0 -or !($proof -match ('SHA-256 digest: '+$expected))){throw 'APK signature failed the pinned 1.9 signer check.'}
    $outputPath=[IO.Path]::GetFullPath($Output)
    if(Test-Path -LiteralPath $outputPath){throw 'Choose a new APK output file.'}
    New-Item -ItemType Directory -Path (Split-Path $outputPath) -Force|Out-Null
    Copy-Item -LiteralPath $apk -Destination $outputPath
    Get-FileHash -LiteralPath $outputPath
}finally{$buildProcess.PriorityClass=$oldPriority}
