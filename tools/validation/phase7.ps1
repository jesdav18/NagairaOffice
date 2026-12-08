param(
    [string]$ConfigurationPath = 'src/Nagaira.Office.Api/appsettings.Development.json',
    [string]$OutputDirectory = '.work/phase7-validation'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Push-Location $repositoryRoot
$previousDatabase = $env:NAGAIRA_ORCHESTRATION_TEST
$previousDocker = $env:NAGAIRA_DOCKER_EXE
$previousImage = $env:NAGAIRA_DOCKER_IMAGE
try {
    $configuration = Get-Content -LiteralPath $ConfigurationPath -Raw | ConvertFrom-Json
    if (-not $configuration.ConnectionStrings.Office) { throw 'Falta la conexión PostgreSQL de pruebas.' }
    if (-not $configuration.DockerWorker.Ejecutable -or -not $configuration.DockerWorker.ImagenesAutorizadas) {
        throw 'Falta configurar DockerWorker e imagen autorizada.'
    }
    $env:NAGAIRA_ORCHESTRATION_TEST = $configuration.ConnectionStrings.Office
    $env:NAGAIRA_DOCKER_EXE = $configuration.DockerWorker.Ejecutable
    $env:NAGAIRA_DOCKER_IMAGE = $configuration.DockerWorker.ImagenesAutorizadas[0]
    & $env:NAGAIRA_DOCKER_EXE --context $configuration.DockerWorker.Contexto image inspect $env:NAGAIRA_DOCKER_IMAGE --format '{{.Id}}'
    if ($LASTEXITCODE -ne 0) { throw 'La imagen autorizada no está disponible en Docker.' }
    dotnet test tests/Nagaira.Office.Tests --no-restore -o "$OutputDirectory/bin" --results-directory "$OutputDirectory/results" --logger 'trx;LogFileName=phase7.trx'
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron pruebas del motor. Consultá phase7.trx.' }
    node tests/browser/capabilities.mjs
    if ($LASTEXITCODE -ne 0) { throw 'Falló la interfaz de capacidades.' }
    node tests/browser/orchestration.mjs
    if ($LASTEXITCODE -ne 0) { throw 'Falló la interfaz de solicitudes.' }
    Write-Output 'Validación automatizada terminada. Revisá las pruebas omitidas en el TRX. Esto no valida cuentas externas ni modelos reales.'
}
finally {
    $env:NAGAIRA_ORCHESTRATION_TEST = $previousDatabase
    $env:NAGAIRA_DOCKER_EXE = $previousDocker
    $env:NAGAIRA_DOCKER_IMAGE = $previousImage
    Pop-Location
}
