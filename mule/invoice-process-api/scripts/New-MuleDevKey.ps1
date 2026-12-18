#requires -Version 5.1
# Da eseguire una sola volta in Windows PowerShell, con il vault locale configurato.
$ErrorActionPreference = 'Stop'
$vault = 'InvoiceFlowLab'
$name = 'mule-dev-key'

if (Get-SecretInfo -Vault $vault -Name $name) {
    throw "La voce $name esiste gia' in $vault. Nessuna modifica."
}

# Mule usa il testo della chiave come byte. 24 byte in Base64 danno 32 caratteri ASCII.
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = [byte[]]::new(24)
$chars = [char[]]::new(32)
$key = [System.Security.SecureString]::new()
try {
    $rng.GetBytes($bytes)
    [void][Convert]::ToBase64CharArray($bytes, 0, $bytes.Length, $chars, 0)
    foreach ($char in $chars) {
        $key.AppendChar($char)
    }
    $key.MakeReadOnly()
    Set-Secret -Vault $vault -Name $name -SecureStringSecret $key -NoClobber
}
finally {
    [Array]::Clear($bytes, 0, $bytes.Length)
    [Array]::Clear($chars, 0, $chars.Length)
    $key.Dispose()
    $rng.Dispose()
}

# Verifica solo i metadati, senza recuperare la chiave.
$info = Get-SecretInfo -Vault $vault -Name $name
if ($info.Type -ne 'SecureString') {
    throw "Impossibile verificare la voce $name in $vault. Non rigenerare la chiave."
}
Write-Output "OK - $name presente in $vault (SecureString)."
