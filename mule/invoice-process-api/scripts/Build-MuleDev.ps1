#requires -Version 5.1

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot

$java = Get-ChildItem -Path "$HOME\AnypointCodeBuilder\java\jdk-17*\bin\java.exe" -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
$maven = Get-ChildItem -Path "$HOME\.vscode\extensions\salesforce.mule-dx-dependencies-*\build\deps\apache-maven-*\bin\mvn.cmd" -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1

if (!$java -or !$maven) {
    throw 'Verificare il JDK 17 e Maven installati da Anypoint Code Builder.'
}

$previousJavaHome = $env:JAVA_HOME
Push-Location -LiteralPath $project
try {
    $env:JAVA_HOME = $java.Directory.Parent.FullName
    & $maven.FullName -o package -DskipTests
    if ($LASTEXITCODE -ne 0) {
        throw "Build Maven fallita (codice $LASTEXITCODE)."
    }
}
finally {
    Pop-Location
    $env:JAVA_HOME = $previousJavaHome
}
