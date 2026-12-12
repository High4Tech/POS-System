[CmdletBinding()]
param([string]$VaultRoot=(Join-Path $env:LOCALAPPDATA 'High4TechLicensing/Signing'),[switch]$AccessConfigurationVerified)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publisher=Join-Path $repo 'publisher'
$config=Get-Content -LiteralPath (Join-Path $publisher 'wrangler.jsonc') -Raw | ConvertFrom-Json
if($config.name -ne 'high4tech-pos-license-api' -or $config.account_id -ne '25a9a9d64ba3b146eb21946997ab6f8f' -or $config.d1_databases[0].database_id -ne 'd2e3eb4e-73c9-4bfc-b946-980b1b44b336' -or $config.d1_databases[0].binding -ne 'DB' -or $config.r2_buckets){throw 'Unexpected production resource configuration.'}
if(-not $AccessConfigurationVerified -or $config.vars.ENVIRONMENT -ne 'production' -or $config.vars.ACCESS_ISSUER -notmatch '^https://[a-z0-9-]+\.cloudflareaccess\.com$' -or $config.vars.ACCESS_AUDIENCE -notmatch '^[A-Za-z0-9_-]{20,200}$' -or $config.vars.ADMIN_EMAILS -ne 'high4tech360@gmail.com'){
 throw 'Deployment blocked: save/verify the Access application, exact email rule and AUD, then review its public Wrangler configuration. No cloud changes have been made.'
}
if(git -C $repo status --porcelain -- publisher src engineering/Deploy-LicenseBackend.ps1){throw 'Checkpoint and review the source before production deployment.'}
$publicKeys=Invoke-RestMethod -Uri ($config.vars.ACCESS_ISSUER+'/cdn-cgi/access/certs')
if(-not @($publicKeys.keys | Where-Object {$_.kty -eq 'RSA'}).Count){throw 'Access issuer public keys could not be verified.'}
$api='https://high4tech-pos-license-api.high4tech360.workers.dev'
$handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false
$http=[Net.Http.HttpClient]::new($handler);$http.Timeout=[TimeSpan]::FromSeconds(30)
try{
 foreach($path in @('/admin','/admin/data')){
  $response=$http.GetAsync($api+$path).GetAwaiter().GetResult()
  try{if([int]$response.StatusCode -notin @(302,303,307) -or -not $response.Headers.Location -or $response.Headers.Location.Host -ne ([uri]$config.vars.ACCESS_ISSUER).Host){throw 'Access does not protect the complete admin path on the expected team. No cloud changes have been made.'}}finally{$response.Dispose()}
 }
 $response=$http.GetAsync($api+'/v1/health').GetAwaiter().GetResult()
 try{if([int]$response.StatusCode -ge 300 -and [int]$response.StatusCode -lt 400){throw 'Public customer API is incorrectly behind Access. No cloud changes have been made.'}}finally{$response.Dispose()}
}finally{$http.Dispose();$handler.Dispose()}
$record=Get-Content -LiteralPath (Join-Path $VaultRoot 'current.json') -Raw | ConvertFrom-Json
$node=(Get-Command node.exe).Source
$wrangler=Join-Path $publisher 'node_modules/wrangler/bin/wrangler.js'
$env:WRANGLER_SEND_METRICS='false';$env:WRANGLER_HIDE_BANNER='true';$env:CI='true'
function WranglerPrivate([string[]]$Arguments,[string]$InputText=''){
 $start=[Diagnostics.ProcessStartInfo]::new();$start.FileName=$node;$start.WorkingDirectory=$publisher;$start.UseShellExecute=$false;$start.CreateNoWindow=$true
 $start.RedirectStandardInput=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true;$start.ArgumentList.Add($wrangler)
 foreach($argument in $Arguments){$start.ArgumentList.Add($argument)}
 $process=[Diagnostics.Process]::new();$process.StartInfo=$start
 try{[void]$process.Start();$outTask=$process.StandardOutput.ReadToEndAsync();$errTask=$process.StandardError.ReadToEndAsync();if($InputText){$process.StandardInput.Write($InputText)};$process.StandardInput.Close();$process.WaitForExit();$output=$outTask.GetAwaiter().GetResult();[void]$errTask.GetAwaiter().GetResult();if($process.ExitCode -ne 0){throw 'Wrangler operation failed; sensitive command output was suppressed.'};return $output}finally{$process.Dispose()}
}
$credential=WranglerPrivate @('auth','token','--json') | ConvertFrom-Json
if(-not $credential.token){throw 'Existing Wrangler OAuth session unavailable.'}
$headers=@{Authorization='Bearer '+$credential.token}
try{
 $settings=Invoke-RestMethod -Uri ('https://api.cloudflare.com/client/v4/accounts/'+$config.account_id+'/workers/scripts/'+$config.name+'/settings') -Headers $headers
 if(-not $settings.success -or -not @($settings.result.bindings | Where-Object {$_.type -eq 'd1' -and $_.name -eq 'DB' -and $_.id -eq $config.d1_databases[0].database_id}).Count){throw 'The existing Worker/D1 binding could not be confirmed; no resource will be created.'}
 if(@($settings.result.bindings | Where-Object {$_.name -eq 'SIGNING_PRIVATE_KEY'}).Count -and -not $record.UploadedAt){throw 'Existing cloud signing material is not tracked by this vault. Stop rather than overwrite it.'}
}finally{$credential=$null;$headers=$null}
Push-Location $publisher
try{
 & npm.cmd test
 if($LASTEXITCODE -ne 0){throw 'Local licensing tests failed. Production unchanged.'}
 [void](WranglerPrivate @('deploy','--dry-run'))
 $backupFolder=Join-Path $VaultRoot 'D1-backups';New-Item -ItemType Directory -Path $backupFolder -Force | Out-Null
 $plain=Join-Path $backupFolder ('before-deploy-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'.sql')
 try{
  [void](WranglerPrivate @('d1','export','high4tech-pos-licensing','--remote','--output',$plain))
  $backupBytes=[IO.File]::ReadAllBytes($plain)
  try{[IO.File]::WriteAllBytes($plain+'.protected',[Security.Cryptography.ProtectedData]::Protect($backupBytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))}finally{[Security.Cryptography.CryptographicOperations]::ZeroMemory($backupBytes)}
 }finally{if(Test-Path -LiteralPath $plain){Remove-Item -LiteralPath $plain}}
 [void](WranglerPrivate @('d1','migrations','apply','high4tech-pos-licensing','--remote'))
 $privateBytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($record.ProtectedKey),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
 try{
  $bundle=Get-Content -LiteralPath (Join-Path $repo 'src/SupermarketPos.Wpf/Assets/publisher-license-keys.json') -Raw
  if([Text.Encoding]::UTF8.GetByteCount($bundle) -gt 5000){throw 'Public key history exceeds the Worker binding limit. Follow the rotation guide before deployment.'}
  $secrets=@{SIGNING_PRIVATE_KEY=[Text.Encoding]::UTF8.GetString($privateBytes);SIGNING_PUBLIC_KEY=$record.PublicKey;SIGNING_KEY_ID=$record.KeyId;VERIFICATION_KEYS=$bundle} | ConvertTo-Json -Compress
  [void](WranglerPrivate @('secret','bulk') $secrets)
 }finally{[Security.Cryptography.CryptographicOperations]::ZeroMemory($privateBytes);$secrets=$null}
 $record | Add-Member -NotePropertyName UploadedAt -NotePropertyValue ([DateTime]::UtcNow.ToString('O')) -Force
 $record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $VaultRoot 'current.json')
 [void](WranglerPrivate @('deploy'))
 $health=Invoke-RestMethod -Uri ($api+'/v1/health')
 if(-not $health.ok -or $health.schema -ne 2 -or $health.environment -ne 'production'){throw 'Production health verification failed.'}
 [pscustomobject]@{Api='https://high4tech-pos-license-api.high4tech360.workers.dev';Dashboard='https://high4tech-pos-license-api.high4tech360.workers.dev/admin';SigningKeyId=$record.KeyId;Health='Verified';BillingChanges=$false;NewResources=$false} | ConvertTo-Json
}finally{Pop-Location}
