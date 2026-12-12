[CmdletBinding()]
param([string]$VaultRoot=(Join-Path $env:LOCALAPPDATA 'High4TechLicensing/Signing'))
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$vault=[IO.Path]::GetFullPath($VaultRoot)
if($vault.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Keep signing material outside the repository.'}
New-Item -ItemType Directory -Path $vault -Force | Out-Null
if((Get-Item $vault).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Use a regular secure vault directory.'}
$current=Join-Path $vault 'current.json'
if(Test-Path -LiteralPath $current){throw 'A current signing key already exists. Follow the documented rotation procedure.'}
$key=[Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
 $keyId='license-'+[DateTime]::UtcNow.ToString('yyyyMMdd')+'-'+[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(4)).ToLowerInvariant()
 $public=$key.ExportSubjectPublicKeyInfoPem()
 $privateBytes=[Text.Encoding]::UTF8.GetBytes($key.ExportPkcs8PrivateKeyPem())
 try {$encrypted=[Security.Cryptography.ProtectedData]::Protect($privateBytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)}finally{[Security.Cryptography.CryptographicOperations]::ZeroMemory($privateBytes)}
 $secretPath=Join-Path $vault ($keyId+'.protected')
 [IO.File]::WriteAllBytes($secretPath,$encrypted)
 $identity=[Security.Principal.WindowsIdentity]::GetCurrent().User
 $acl=[Security.AccessControl.FileSecurity]::new();$acl.SetOwner($identity);$acl.SetAccessRuleProtection($true,$false)
 $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($identity,'FullControl','Allow'))
 Set-Acl -LiteralPath $secretPath -AclObject $acl
 $publicPath=Join-Path $repo 'src/SupermarketPos.Wpf/Assets/publisher-license-keys.json'
 $keys=Get-Content -LiteralPath $publicPath -Raw | ConvertFrom-Json -AsHashtable
 if($keys.Count){throw 'Existing trusted public keys require explicit rotation, not initialization.'}
 $keys['legacy']=$public;$keys[$keyId]=$public
 $keys | ConvertTo-Json | Set-Content -LiteralPath $publicPath
 [pscustomobject]@{KeyId=$keyId;ProtectedKey=$secretPath;PublicKey=$public} | ConvertTo-Json | Set-Content -LiteralPath $current
 [pscustomobject]@{KeyId=$keyId;ProtectedKey=$secretPath;PublicKeyBundle=$publicPath;CloudChanges=$false} | ConvertTo-Json
}finally{$key.Dispose()}
