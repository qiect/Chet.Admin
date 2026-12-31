param(
    [switch]$SkipBuild,
    [int]$ApiPort = 5000,
    [int]$WebPort = 5669
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$backendRoot = Join-Path $repositoryRoot 'apps\admin-api'
$solution = Join-Path $backendRoot 'Chet.Admin.slnx'
$databasePath = Join-Path $backendRoot 'src\Chet.Admin.Api\Chet.Admin.db'
$apiJob = $null
$webJob = $null

try {
    if (-not $SkipBuild) {
        Get-ChildItem $backendRoot -Recurse -Filter '*.csproj' | ForEach-Object {
            dotnet restore $_.FullName --ignore-failed-sources -p:RestoreDisableParallel=true -m:1
        }
        dotnet build $solution --no-restore -p:NuGetAudit=false -m:1 -v minimal
        dotnet test (Join-Path $backendRoot 'tests\Chet.Admin.ArchitectureTests\Chet.Admin.ArchitectureTests.csproj') --no-restore -p:NuGetAudit=false -m:1 -v minimal
        dotnet test (Join-Path $backendRoot 'tests\Chet.Admin.UnitTests\Chet.Admin.UnitTests.csproj') --no-restore -p:NuGetAudit=false -m:1 -v minimal
        dotnet test (Join-Path $backendRoot 'tests\Chet.Admin.IntegrationTests\Chet.Admin.IntegrationTests.csproj') --no-restore -p:NuGetAudit=false -m:1 -v minimal
    }

    $env:ASPNETCORE_URLS = "http://127.0.0.1:$ApiPort"
    $env:ConnectionStrings__DefaultConnection = "Data Source=$databasePath"
    $apiJob = Start-Job -ScriptBlock {
        param($apiDirectory)
        Set-Location $apiDirectory
        dotnet .\bin\Debug\net10.0\Chet.Admin.Api.dll
    } -ArgumentList (Join-Path $backendRoot 'src\Chet.Admin.Api')

    $webJob = Start-Job -ScriptBlock {
        param($webDirectory, $vitePath, $port)
        Set-Location $webDirectory
        node $vitePath --mode development --host 127.0.0.1 --port $port
    } -ArgumentList (
        (Join-Path $repositoryRoot 'apps\admin-web\apps\web-antd'),
        (Join-Path $repositoryRoot 'apps\admin-web\node_modules\vite\bin\vite.js'),
        $WebPort
    )

    $proxyHealth = $null
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        Start-Sleep -Seconds 1
        try {
            $proxyHealth = Invoke-WebRequest -Uri "http://127.0.0.1:$WebPort/api/v1/health" -UseBasicParsing -TimeoutSec 2
            break
        }
        catch {
        }
    }

    if ($null -eq $proxyHealth -or $proxyHealth.StatusCode -ne 200) {
        throw 'Frontend proxy health check failed.'
    }

    $loginBody = @{ email = 'admin@example.com'; password = 'Admin@123' } | ConvertTo-Json
    $login = Invoke-RestMethod -Uri "http://127.0.0.1:$WebPort/api/v1/auth/login" -Method Post -ContentType 'application/json' -Body $loginBody
    if (-not $login.success -or [string]::IsNullOrWhiteSpace($login.data.accessToken)) {
        throw 'Login smoke test failed.'
    }

    $headers = @{ Authorization = "Bearer $($login.data.accessToken)" }
    $users = Invoke-RestMethod -Uri "http://127.0.0.1:$WebPort/api/v1/users/paged?pageNumber=1&pageSize=10" -Headers $headers
    if (-not $users.success -or $users.data.items.Count -lt 1) {
        throw 'Authenticated user list smoke test failed.'
    }

    Write-Host "Stack verification passed. Proxy health, login, and authenticated user list are working."
}
finally {
    if ($webJob) {
        Stop-Job $webJob -ErrorAction SilentlyContinue
        Remove-Job $webJob -Force -ErrorAction SilentlyContinue
    }
    if ($apiJob) {
        Stop-Job $apiJob -ErrorAction SilentlyContinue
        Remove-Job $apiJob -Force -ErrorAction SilentlyContinue
    }
}
