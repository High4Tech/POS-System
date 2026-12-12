[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination,[string]$VaultRoot=(Join-Path $env:LOCALAPPDATA 'High4TechLicensing/Signing'))
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$target=[IO.Path]::GetFullPath($Destination)
if($target.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase)-or(Test-Path -LiteralPath $target)){throw 'Choose a new encrypted recovery file outside the repository.'}
$record=Get-Content -LiteralPath (Join-Path $VaultRoot 'current.json') -Raw | ConvertFrom-Json
$password=Read-Host 'Recovery passphrase (keep it separately from the recovery file)' -AsSecureString
$confirm=Read-Host 'Confirm recovery passphrase' -AsSecureString
$pointer=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($password);$confirmation=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirm)
$key=[Security.Cryptography.ECDsa]::Create()
try{
 $phrase=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
 if($phrase.Length -lt 16 -or $phrase -cne [Runtime.InteropServices.Marshal]::PtrToStringBSTR($confirmation)){throw 'Use matching passphrases of at least 16 characters.'}
 $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($record.ProtectedKey),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
 try{$key.ImportFromPem([Text.Encoding]::UTF8.GetString($bytes))}finally{[Security.Cryptography.CryptographicOperations]::ZeroMemory($bytes)}
 $parameters=[Security.Cryptography.PbeParameters]::new([Security.Cryptography.PbeEncryptionAlgorithm]::Aes256Cbc,[Security.Cryptography.HashAlgorithmName]::SHA256,600000)
 [IO.File]::WriteAllBytes($target,$key.ExportEncryptedPkcs8PrivateKey($phrase,$parameters))
 'Encrypted PKCS#8 recovery file created. Store it off this computer; preserve the public-key bundle and key ID too.'
}finally{$key.Dispose();[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer);[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($confirmation);$phrase=$null;$password.Dispose();$confirm.Dispose()}
