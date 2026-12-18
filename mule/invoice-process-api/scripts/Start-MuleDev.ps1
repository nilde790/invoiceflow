#requires -Version 5.1
param([switch]$TestBackend)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$runtime = "$HOME\AnypointCodeBuilder\runtime\mule-enterprise-standalone-4.13.2"
$java = Get-Item -Path "$HOME\AnypointCodeBuilder\java\jdk-17*\bin\java.exe" |
    Select-Object -First 1
$package = Get-Item -LiteralPath "$project\target\invoice-process-api-0.1.0-SNAPSHOT-mule-application.jar"
if (!$java -or !(Test-Path -LiteralPath "$runtime\bin\mule.bat")) {
    throw 'Verificare il JDK 17 e il runtime di Code Builder.'
}
function Test-MuleListener {
    $client = [Net.Sockets.TcpClient]::new()
    try { return $client.ConnectAsync('127.0.0.1', 8081).Wait(750) }
    catch [AggregateException] { return $false }
    finally { $client.Dispose() }
}

if (Test-MuleListener) {
    throw 'Porta 8081 occupata. Ferma il precedente avvio di Mule prima di riprovare.'
}

# La variabile vive nel processo avviato, senza modificare Windows o la shell.
$start = [Diagnostics.ProcessStartInfo]::new()
$start.FileName = $env:ComSpec
$start.WorkingDirectory = $runtime
$start.Arguments = '/d /c bin\mule.bat'
$start.UseShellExecute = $false
$start.EnvironmentVariables['JAVA_HOME'] = $java.Directory.Parent.FullName
$start.EnvironmentVariables['MULE_HOME'] = $runtime
$start.EnvironmentVariables['MULE_BASE'] = $runtime
$start.EnvironmentVariables.Remove('INVOICEFLOW_MULE_LAB_KEY')
$key = Get-Secret -Name 'mule-dev-key' -Vault 'InvoiceFlowLab'
if ($key -isnot [securestring] -or $key.Length -ne 32) {
    throw 'Verificare mule-dev-key nel vault.'
}
try {
    $start.EnvironmentVariables['INVOICEFLOW_MULE_DEV_KEY'] = [Net.NetworkCredential]::new('', $key).Password
    Copy-Item -LiteralPath $package.FullName -Destination "$runtime\apps\"
    $mule = [Diagnostics.Process]::Start($start)
}
finally {
    $start.EnvironmentVariables.Remove('INVOICEFLOW_MULE_DEV_KEY')
    $key.Dispose()
}

# Solo per G6. Il POST di prova esegue un GET sul backend e restituisce il 201 simulato.
if ($TestBackend) {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    do {
        Start-Sleep -Seconds 1
        $ready = Test-MuleListener
    } until ($ready -or $mule.HasExited -or [DateTime]::UtcNow -gt $deadline)
    if ($ready) {
        $body = '{"supplierVat":"IT01234567890","invoiceNumber":"TEST-G6","invoiceDate":"13/12/2026","total":"1,00"}'
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Method Post -Uri 'http://127.0.0.1:8081/api/v1/invoices' `
                -Body $body -ContentType 'application/json' -MaximumRedirection 0 -TimeoutSec 20
            Write-Output "POST Mule - HTTP $($response.StatusCode) (simulato). Cerca il codice del GET nei log."
        }
        catch { Write-Warning 'POST di prova fallito. Controlla lo stato HTTP nel log di Mule.' }
    }
    else { Write-Warning 'Mule non ha aperto la porta 8081. Verifica il deploy.' }
}
$mule.WaitForExit()
$mule.Dispose()
