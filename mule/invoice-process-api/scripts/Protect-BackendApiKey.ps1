#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$destination = Join-Path $project 'src\main\resources\secure-dev.yaml'
if (Test-Path -LiteralPath $destination) {
    throw 'secure-dev.yaml esiste gia. Nessuna modifica.'
}

# Usa il JDK di Code Builder e le librerie che Maven ha gia in locale.
$java = Get-Item -Path "$HOME\AnypointCodeBuilder\java\jdk-17*\bin\java.exe" |
    Select-Object -First 1
$repository = "$HOME\.m2\repository"
$plugin = "$repository\com\mulesoft\modules\mule-secure-configuration-property-module\1.4.1\mule-secure-configuration-property-module-1.4.1-mule-plugin.jar"
$encryption = "$repository\org\mule\mule-encryption\1.9.7\mule-encryption-1.9.7.jar"
$source = Join-Path $PSScriptRoot 'ProtectBackendKey.java'
if (!$java -or !(Test-Path -LiteralPath $plugin) -or !(Test-Path -LiteralPath $encryption)) {
    throw 'Verificare il JDK 17 e i moduli Mule nella cache locale.'
}

$key = Get-Secret -Vault 'InvoiceFlowLab' -Name 'mule-dev-key'
if ($key -isnot [securestring] -or $key.Length -ne 32) {
    throw 'Verificare la voce mule-dev-key nel vault.'
}
$apiKey = Read-Host 'API key di .NET (la stessa usata in Scalar)' -AsSecureString
$process = [System.Diagnostics.Process]::new()
try {
    if (!$apiKey.Length) { throw 'API key mancante.' }
    $process.StartInfo.FileName = $java.FullName
    $process.StartInfo.Arguments = '-cp "{0};{1}" "{2}" "{3}"' -f $plugin, $encryption, $source, $destination
    $process.StartInfo.UseShellExecute = $false
    $process.StartInfo.CreateNoWindow = $true
    $process.StartInfo.RedirectStandardInput = $true
    [void]$process.Start()

    # Il canale verso Java evita argomenti e file intermedi in chiaro.
    $writer = [IO.StreamWriter]::new($process.StandardInput.BaseStream, [Text.UTF8Encoding]::new($false))
    try {
        $writer.WriteLine([Net.NetworkCredential]::new('', $key).Password)
        $writer.WriteLine([Net.NetworkCredential]::new('', $apiKey).Password)
    }
    finally { $writer.Dispose() }
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw 'Cifratura non riuscita.' }
}
finally {
    $process.Dispose()
    $key.Dispose()
    $apiKey.Dispose()
}
Write-Output 'OK - secure-dev.yaml creato. Cifratura verificata.'
